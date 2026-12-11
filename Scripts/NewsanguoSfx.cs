using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Saves;

namespace newsanguo.Scripts;

/// <summary>
/// 全 mod 音效统一播放入口。
///
/// 说明：音效已全面脱离 FMOD——卡牌/能力/事件直接经这里用 Godot AudioStreamPlayer 播放
/// res://newsanguo/audios/ 下的音频资源（支持 .mp3/.wav/.ogg，自动探测扩展名，与“关羽之歌”同款做法）。
/// 角色选人/死亡两个由引擎触发的 FMOD 事件，则经 EngineSfxRedirectPatch 截获后同样走这里播放同名资源。
///
/// 音量构成（按序叠加）：
/// 1) 本 mod 总开关 SfxEnabled（关闭后不播放任何音效，已响起的即时压静音）；
/// 2) “三国杀出牌音效”开关 BasicCardSfxEnabled（仅静音“打击/防御/士兵/灵魂锁链”的出牌音效）；
/// 3) 跟随游戏内“音效”音量滑杆（CurrentSfxOptionDb，与原生 FMOD 音效总线同一“选项²”曲线）；
/// 4) 本 mod 专属倍率 ModVolumeMultiplier（RitsuLib Mod 设置页滑杆 或 控制台命令
///    newsanguo_sfx_volume 调整，持久化保存）；
/// 5) “扎聋我自己的耳朵！”（deafen_me）的听觉受损门（音量保留75%），只作用于本播放器，
///    原版 FMOD 事件由 HearingVolumeController 另行保留75%。
///
/// 例外：长音频（「关羽之歌」系列，见 <see cref="PlayOwnLevel"/>）自带母带电平，只叠加第 1/2/4/5 项，
/// 不叠加第 3 项的短语音效校准值与游戏「音效」选项曲线；但它会叠加自己那一档系列均衡
/// （<see cref="SongLoudnessGainDb"/>：原曲与 sp_1~sp_4 变种互相等响）。
/// </summary>
public static class NewsanguoSfx
{
    // 按异步调用链记录本次复制品启动的音效，不等待此前已响起的声音或循环音乐。
    private static readonly AsyncLocal<PlaybackCapture?> CurrentCapture = new();
    public static PlaybackCapture CapturePlayback() => new();
    public sealed class PlaybackCapture : IDisposable
    {
        private readonly PlaybackCapture? _parent;
        private readonly List<AudioStreamPlayer> _players = new();
        private bool _disposed;
        internal PlaybackCapture()
        {
            _parent = CurrentCapture.Value;
            CurrentCapture.Value = this;
        }
        internal void Record(AudioStreamPlayer player)
        {
            _players.Add(player);
            _parent?.Record(player);
        }
        public async Task WaitAsync(double leadSeconds = 0)
        {
            if (Engine.GetMainLoop() is not SceneTree tree) return;
            leadSeconds = Math.Max(0, leadSeconds);
            // 按播放进度计算剩余时间，可提前衔接；停止或释放的播放器不再参与等待。
            while (_sfxEnabled && _players.Any(player => HasMoreThanRemaining(player, leadSeconds)))
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        private static bool HasMoreThanRemaining(AudioStreamPlayer player, double leadSeconds)
        {
            if (!GodotObject.IsInstanceValid(player) || !player.Playing) return false;
            double duration = player.Stream?.GetLength() ?? 0;
            // 无法获取时长时仍等待自然结束。
            if (duration <= 0) return true;
            double remaining = (duration - player.GetPlaybackPosition()) / Math.Max(0.01, player.PitchScale);
            return remaining > leadSeconds;
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (CurrentCapture.Value == this) CurrentCapture.Value = _parent;
        }
    }
    // 音频资源目录；事件名即为文件名
    private const string AudioDirectory = "res://newsanguo/audios/";

    // 全体音效总音量微调（dB）：在等响度均衡的基础上统一加减所有音效的音量。
    // 需要整体更响/更轻时改这里即可（如出牌音效偏轻可调到 +4 ~ +5）。
    // 2026-09-06 校准：默认 1.0× 与游戏其它音效相比整体偏轻约 10 dB（实测需调到 3.25× ≈ +10.2 dB 才正常），
    // 因此把基准从 +3 上调到 +13，使 1.0× 即为校准后的正常响度（倍率滑杆含义不变，仍可 0~4 微调）。
    // 2026-09-07 二次校准：实测默认仍偏轻，开到 2×（≈+6 dB）才正常听见，基准 +13 → +19。
    private static readonly float MasterVolumeDb = 19f + Mathf.LinearToDb(0.67f);

    // 依次尝试的音频扩展名
    private static readonly string[] AudioExtensions = [".mp3", ".wav", ".ogg"];

    // 已加载资源的缓存（key 为真实资源路径）
    private static readonly Dictionary<string, AudioStream> Cache = new();
    // 正在播放的播放器（按资源路径分组），便于静音/清理
    private static readonly Dictionary<string, List<AudioStreamPlayer>> ActivePlayers = new();
    // 已提示过缺失的事件名，避免每次播放都刷日志
    private static readonly HashSet<string> MissingReported = new();

    // 响度均衡增益表（单位 dB，播放时叠加到 VolumeDb）。
    // 自动生成：136 个音效，中位 RMS -23.1 dB，K=0.7（向中位靠拢），峰值余量 -3 dB。
    // 口径：ffmpeg volumedetect 的 mean_volume 作 RMS，gain = 0.7×(中位-RMS)，再受“峰值+gain ≤ -3 dB”钳制，取 0.5 dB 步进。
    // 替换音频文件后可照此重算整表。
    // 后续新增的音效按同一口径、同一中位基准（-23.1 dB）单独补进表里，不入中位重算（当前共 154 个）。
    // 2026-09-29 新增 you_dare_refuse（「竟然不许！」）：ffmpeg volumedetect 实测 RMS -24.0 / 峰值 -8.2
    //   → raw = 0.7×(中位 -23.1 - (-24.0)) = +0.63，峰值上限 -3-(-8.2) = +5.2 未触发钳制，取 0.5 dB 步进 = +0.5。
    // 2026-10-07 新增（同一口径：ffmpeg volumedetect 实测 RMS / 峰值 → raw = 0.7×(中位 -23.1 - RMS)，
    //   再受“峰值+gain ≤ -3 dB”钳制、取 0.5 dB 步进）：
    //   creative_mode -31.5 / -10.2 → raw +5.88，峰值上限 +7.2 未触发 → +6.0
    //   auto_pilot -22.1 / -7.2 → raw -0.7 → -0.5
    //   megalovania -25.9 / -6.4 → raw +1.96 → +2.0
    //   sovereign_form -26.1 / -4.3 → raw +2.1，峰值上限 +1.3 触发钳制 → +1.0
    //   sovereign_form_power -24.1 / -7.0 → raw +0.7 → +0.5
    //   megalovania_power 于 2026-10-09 从表内删除（「狂妄之人」能力不再每回合播放音效，该音频从未补齐）
    // 2026-10-09 全表复核 + 补齐（音频已全部到位，ffmpeg volumedetect 实测 RMS / 峰值）：
    //   heavenly_deluge（「天上大水」）-22.9 / -3.0 → raw -0.14，峰值上限 -3.0 未触发 → 0.0
    //   time_acid_rain（「时光酸雨」，原名「时空酸雨」）-19.7 / -3.3 → raw -2.38，峰值上限 +0.3 未触发 → -2.5
    //   charge_to_zhuge_liangs_cart（「直奔诸葛亮四轮车！」）-24.0 / -11.4 → raw +0.63 → +0.5
    //   four_wheeled_cart（「四轮车」）-22.6 / -11.4 → raw -0.35 → -0.5
    //   新增 bowang_slope_paradox -14.5 / -2.7 → raw -6.02，峰值上限 -0.3 未触发 → -6.0
    //   新增 hail_king_of_hanzhong -18.2 / -3.1 → raw -3.43 → -3.5
    //   新增 human_printer -24.4 / -6.4 → raw +0.91 → +1.0
    //   新增 marshals_terrace_feast -30.2 / -11.5 → raw +4.97 → +5.0
    //   同批复核：158 个音频里既有条目 146/150 与重算值逐条一致。四条例外一律保持原值：
    //   better_each_day / blood_loss / fall_on_own_sword 的 raw 恰为 +5.25 的半步（原表取 5.0），
    //   sovereign_form 受峰值钳制后原表取下限 +1.0（四舍五入会到 +1.5，突破 -3 dBFS 上限）。
    // 2026-10-11 全量复核（159 个音频）：新增 well_fed_well_clothed RMS -32.0 / 峰值 -15.1 → +6 dB；
    // worth_all_their_lives RMS -14.7 / 峰值 -0.3 → -6 dB。
    // 峰值钳制后按 0.5 dB 步进取值时向下保护余量：qin_jin_alliance / wolf_vs_dog → -1.5，
    // the_truest_mask → -0.5；其余既有短音效保留原校准。
    // 不参与自动测量的：character_death（引擎侧触发，手工保留原值）、
    // character_select（对应音频文件 2026-10-06 已删，仅作 EngineSfxRedirectPatch 的兜底目标）、
    // song_of_guan_yu（长音频，走 NewsanguoSfx.PlayOwnLevel 自带基准电平，不查本表）。
    //
    // 两个角色的选人音效 character_select_caowei / character_select_shuhan 是「同一用途的两个版本」，
    // 按下面 SongLoudnessGainDb 的口径做全额均衡（要求两者听起来一样响），而不是 0.7× 向中位靠拢。
    // 2026-10-06 实测（ffmpeg volumedetect，RMS / 峰值，通用 character_select.mp3 已被删除）：
    //   caowei -23.1 / -10.2、shuhan -18.6 / -0.3
    //   → 以全体音效中位 RMS -23.1 dB 为基准全额补偿 = +0 / -4.5；
    //     峰值检查 -10.2 / -4.8 均 ≤ -3 dBFS，未触发钳制；补偿后两者 RMS 都落在 -23.1 dB（互差 < 0.1 dB）。
    //   替换这两个音频后请按同一口径重算。
    // 2026-10-15：复核171个音频，更新12项补偿；短音效沿用-23.1 dB RMS、K=0.7、-3 dBFS峰值余量，选人音效K=1。
    // 2026-10-17：复核172个音频，更新25项补偿；沿用既有响度基准与峰值余量。
    // 2026-10-19：复核177个音频；短音效K=0.7、选人K=1，基准-23.1 dB RMS，峰值不超过-3 dBFS。
    private static readonly Dictionary<string, float> LoudnessGainDb = new()
    {
        ["chancellor_syndrome"] = 1.5f,
        ["execute_yuan_shao_1"] = -5.5f,
        ["execute_yuan_shao_2"] = -4f,
        ["execute_yuan_shao_3"] = -6f,
        ["flourishing"] = 2.5f,
        ["fine_spirit"] = 12.5f,
        ["think_it_over"] = 2.5f,
        ["who_are_you_insulting"] = 0f,
        ["who_are_you_insulting_intro"] = 3f,
        ["who_are_you_insulting_liubei"] = 1.5f,
        ["who_are_you_insulting_no"] = 0.5f,
        ["who_are_you_insulting_yes"] = 3f,
        ["impervious_to_arms"] = 11.5f,
        ["hah_no_retreat"] = 6.5f,
        ["dun_dun_dun"] = 0f,
        ["drink_till_drunk"] = 9f,
        ["sleeping_dragon_zhuge"] = 2.5f,
        ["baby_dragon_strategist"] = 5f,
        ["follow_heavens_will"] = 2f,
        ["human_footrest"] = -5f,
        ["iron_chain_fleet"] = 7.5f,
        ["lets_go_drinking"] = 4.5f,
        ["nursery_rhyme"] = 3.5f,
        ["nursery_rhyme_1"] = 4.5f,
        ["nursery_rhyme_2"] = 6.5f,
        ["nursery_rhyme_3"] = 4f,
        ["nursery_rhyme_3_special"] = -1f,
        ["nursery_rhyme_4"] = 3f,
        ["no_return"] = 12.5f,
        ["sun_ben"] = 1.5f,
        ["switch_allegiance"] = -0.5f,
        ["standard_camp"] = 2f,
        ["one_for_sorrow_two_for_joy"] = 7f,
        ["five_centuries"] = 3f,
        ["a_gift_of_wheels"] = 4f,
        ["character_death_shuhan"] = 5f,
        ["rest_site_smith_shuhan"] = 11f,
        ["win_the_peoples_hearts"] = 5f,
        ["yizhou"] = -3.5f,
        ["jingxiang"] = 3.5f,
        ["rest_site_rest_shuhan"] = 3.5f,
        ["player_hurt_shuhan"] = 6.5f,
        ["a_grand_toast"] = 1.5f,
        ["always_mine"] = -7.5f,
        ["anti_magic_field"] = -3f,
        ["assignment"] = -4.5f,
        ["assignment_power"] = -4.5f,
        ["auto_pilot"] = -0.5f,
        ["bai_qi"] = 6.5f,
        ["better_each_day"] = 5f,
        ["better_than_yiling_flames"] = 7f,
        ["blades_of_virtue_1"] = -2.5f,
        ["blades_of_virtue_2"] = -1f,
        ["blood_loss"] = 5f,
        ["bone_melting_palm"] = -3f,
        ["bowang_slope_paradox"] = -6f,
        ["brew_heals_all"] = 4.5f,
        ["brew_limit_break"] = -6.5f,
        ["bright_future"] = 3f,
        ["cao_art_of_war"] = 3f,
        ["central_plains_pass"] = 1.5f,
        ["central_plains_pass_power"] = 2f,
        ["chain_stratagem_1"] = 2.5f,
        ["chain_stratagem_2"] = 3.5f,
        ["character_death"] = 5f,
        ["character_select"] = 2f,
        ["character_select_caowei"] = -8f,
        ["character_select_shuhan"] = 7f,
        ["charge_to_zhuge_liangs_cart"] = 0.5f,
        ["check_the_premiere"] = -1f,
        ["chenliu_mess_hall"] = -2f,
        ["chenliu_mess_hall_heal"] = 9.5f,
        ["chenliu_mess_hall_max_hp"] = 0.5f,
        ["chenliu_mess_hall_relic"] = 0.5f,
        ["chow_down"] = 0f,
        ["commander_arrives"] = 3f,
        ["creative_mode"] = 6f,
        ["cricket_form"] = 4f,
        ["cricket_form_power"] = 4f,
        ["cross_the_river_too"] = 6f,
        ["cybertron_force"] = -2f,
        ["dare_you_to_slash"] = 1f,
        ["dont_be_angry"] = 6f,
        ["dark_horn_shark"] = 5f,
        ["dark_horn_shark_copy"] = 5f,
        ["deafen_me"] = -6.5f,
        ["defend_newsanguo"] = -3.5f,
        ["desecrate_heaven"] = -3.5f,
        ["divination"] = -4.5f,
        ["divine_insight"] = 7.5f,
        ["divine_insight_power"] = 6f,
        ["do_you_doubt_my_command"] = 6.5f,
        ["dog_eat_dog"] = 13f,
        ["dong_zhuo_the_traitor"] = -3f,
        ["dragon_omen"] = 2f,
        ["endless_energy"] = 11f,
        ["enter_combat_one_hp"] = 2f,
        ["fall_on_own_sword"] = 5f,
        ["father_can_claim_the_throne"] = -2.5f,
        ["father_can_claim_the_throne_power"] = -2.5f,
        ["feel_no_acid"] = -2.5f,
        ["feel_no_acid_power"] = -6.5f,
        ["fire_and_water_proof"] = 1.5f,
        ["fire_water_harmony"] = 7f,
        ["forty_sixty_tax"] = 8f,
        ["four_wheeled_cart"] = -0.5f,
        ["future_historian"] = 3f,
        ["golden_rebellion"] = -2.5f,
        ["great_evil"] = -0.5f,
        ["guan_pings_protection"] = -1f,
        ["gucheng"] = -5f,
        ["hail_king_of_hanzhong"] = 6f,
        ["han_xin"] = 7f,
        ["hanzhong"] = -3f,
        ["heaven_and_earth"] = 3.5f,
        ["heaven_hating_swordplay"] = 3.5f,
        ["heaven_revision"] = 0f,
        ["heavenly_deluge"] = 8.5f,
        ["heavenly_troops"] = 8.5f,
        ["heavenly_troops_power"] = 13f,
        ["heavens_decay"] = -4f,
        ["heavens_force"] = 9.5f,
        ["heavens_force_decay"] = 0f,
        ["helpless_worry"] = 8f,
        ["human_printer"] = 5.5f,
        ["human_transmutation_spell"] = -3f,
        ["i_cant_leave"] = -1f,
        ["im_getting_drunk"] = 2f,
        ["intoxicated"] = 7f,
        ["invincible"] = -1.5f,
        ["invincible_within_three_hundred_li"] = 8f,
        ["invoke_heaven"] = 2f,
        ["just_kidding"] = -3f,
        ["leave_it_to_fate"] = 1.5f,
        ["lets_discuss"] = -4.5f,
        ["lightning_strike"] = 3f,
        ["lightning_strike_2"] = 4.5f,
        ["loath_to_leave_the_table"] = -2f,
        ["loath_to_leave_the_table_damage"] = -2.5f,
        ["longevity_spell"] = -4.5f,
        ["ma_clan_quad_blast_1"] = 2f,
        ["ma_clan_quad_blast_2"] = 2.5f,
        ["ma_clan_quad_blast_3"] = 1.5f,
        ["ma_clan_quad_blast_4"] = 3.5f,
        ["marshals_terrace_feast"] = 4.5f,
        ["medical_mastery"] = -0.5f,
        ["megalovania"] = 6f,
        ["military_cudgel"] = -0.5f,
        ["mind_control_spell"] = -1f,
        ["my_three_generals"] = 8.5f,
        ["near_and_far"] = 3f,
        ["near_and_far_power"] = 4f,
        ["never_had_these"] = 4.5f,
        ["never_happened"] = -2.5f,
        ["new_game_plus"] = -3f,
        ["nonsense"] = -4f,
        ["off_with_your_head"] = -4.5f,
        ["off_with_your_head_double"] = -3f,
        ["one_man_stand"] = 3.5f,
        ["onset"] = 3.5f,
        ["party_on"] = 2f,
        ["peek_into_heaven"] = -3f,
        ["player_hurt"] = -7f,
        ["plot"] = -0.5f,
        ["proxy_strike"] = -4f,
        ["qin_jin_alliance"] = -1.5f,
        ["rat_poison_scheme"] = 0f,
        ["rat_poison_scheme_power"] = 0f,
        ["reanimation_spell"] = -4.5f,
        ["release"] = 1.5f,
        ["rest_site_rest"] = 1.5f,
        ["rest_site_smith"] = 10f,
        ["reward_every_escape"] = -1f,
        ["retire"] = -1f,
        ["ruthless_blade"] = 5f,
        ["scorching_starfall"] = -3f,
        ["sea_change"] = 5.5f,
        ["slam_the_bowl"] = -5.5f,
        ["slam_the_bowl_damage"] = -2.5f,
        ["slay_the_thief_lu_bu"] = 3f,
        ["show_him_out"] = 6f,
        ["smiling_tiger"] = 4f,
        ["smiling_tiger_copy"] = 3.5f,
        ["so_impressive"] = -2.5f,
        ["soldier"] = -3f,
        ["son_of_heaven"] = 4.5f,
        ["soul_shackles"] = 1f,
        ["sovereign_form"] = 0.5f,
        ["starry_night"] = 4f,
        ["strike_newsanguo"] = -3f,
        ["ten_thousand_transparent_holes"] = 0.5f,
        ["the_truest_mask"] = 1f,
        ["thirsty_axe"] = 1f,
        ["three_blades"] = 3f,
        ["threes_a_crowd"] = 7.5f,
        ["throw_him_out"] = 1.5f,
        ["tiger_wind_cloud_dragon"] = -2f,
        ["time_acid_rain"] = -2.5f,
        ["to_a_bigger_goblet"] = 6f,
        ["to_a_bigger_goblet_power"] = 0f,
        ["tremble"] = 6.5f,
        ["triumph_brew"] = 10f,
        ["tweak"] = 10f,
        ["uncles_and_aunts"] = 4.5f,
        ["venom_rat"] = 0f,
        ["victory_by_heavens_will"] = 9.5f,
        ["victory_by_heavens_will_power"] = 9.5f,
        ["well_fed_well_clothed"] = 6f,
        ["what_to_eat"] = -2f,
        ["wheres_wine"] = -4.5f,
        ["wheres_wine_power"] = -4.5f,
        ["who_rules"] = 6.5f,
        ["why_pick_that_up"] = -4f,
        ["why_pick_that_up_power"] = -5f,
        ["wild_neutral_ambushers"] = -4.5f,
        ["wine_cut"] = 0.5f,
        ["wine_is_the_old_hero"] = 7f,
        ["wolf_vs_dog"] = 7f,
        ["worth_all_their_lives"] = 3.5f,
        ["you_dare_refuse"] = 0.5f,
        ["zhao_zilong_of_changshan"] = -2f,
        ["zhou_yafu"] = 7.5f,

        ["zilong_locked"] = -1.5f,
    };

    // 按音频文件名取响度补偿增益（dB）；未收录的文件视为 0
    private static float LoudnessOffsetDb(string resourcePath)
    {
        string stem = System.IO.Path.GetFileNameWithoutExtension(resourcePath);
        return LoudnessGainDb.TryGetValue(stem, out float gain) ? gain : 0f;
    }

    // 「关羽之歌」系列的相对音量均衡（dB），以原曲 song_of_guan_yu 为 0 基准。
    //
    // 口径与上面那 136 个短语音效不同：短音效是 0.7×(中位-RMS) 向“全体中位”靠拢（避免抹平各自的设计音量），
    // 而这里只要求“同一首歌的几个版本听起来一样响”，所以按各文件实测 RMS 与原曲的差值做全额补偿，
    // 再用与原表一样的“补偿后峰值仍 ≤ -3 dBFS”作上限（本次 4 个变种都没触发钳制），最后按 0.5 dB 步进取值。
    //
    // 数据来源：ffmpeg volumedetect，mean_volume 作 RMS（RMS / 峰值，dB）：
    //   原曲 -28.3 / -10.6、sp_1 -29.4 / -11.7、sp_2 -25.5 / -9.4、sp_3 -27.2 / -6.5、sp_4 -26.6 / -6.3。
    //   → 补偿量 +0 / +1.1 / -2.8 / -1.1 / -1.7，取 0.5 dB 步进后补偿到各版本 RMS 落在原曲 ±0.2 dB 内。
    // 替换或新增变种音频后，请按同一口径重算本表。
    private static readonly Dictionary<string, float> SongLoudnessGainDb = new()
    {
        ["song_of_guan_yu"] = 0f,
        ["song_of_guan_yu_sp_1"] = 1f,
        ["song_of_guan_yu_sp_2"] = -3f,
        ["song_of_guan_yu_sp_3"] = -1f,
        ["song_of_guan_yu_sp_4"] = -1.5f,
    };

    // 长音频的均衡补偿（按音频文件名取；未收录视为 0）
    private static float SongLoudnessOffsetDb(string resourcePath)
    {
        string stem = System.IO.Path.GetFileNameWithoutExtension(resourcePath);
        return SongLoudnessGainDb.TryGetValue(stem, out float gain) ? gain : 0f;
    }

    // —— 全局音量调节：跟随游戏“音效”音量滑杆 + 本 mod 独立倍率 ——
    //
    // 1) 游戏内“音效”音量（SettingsSave.VolumeSfx，0~1）：原生 FMOD 音效总线增益为“选项值²”，
    //    这里对 Godot 播放同步使用同一曲线（2×LinearToDb(option)），保证与原版音效同升同降。
    // 2) 本 mod 专属倍率：RitsuLib Mod 设置页的滑杆 或 游戏内控制台命令 newsanguo_sfx_volume <倍率>
    //    调整（默认 1.0），两者共用 ModVolumeMultiplier 同一真值源，持久化到
    //    user://newsanguo_sfx_volume.json，后续启动自动恢复。
    // 3) “听觉受损”门（deafen_me）在两者之上再乘0.75，互不冲突。

    private const string VolumeConfigFileName = "newsanguo_sfx_volume.json";

    private static string VolumeConfigPath => System.IO.Path.Combine(OS.GetUserDataDir(), VolumeConfigFileName);

    // 配置文件字段：mod_volume（独立倍率，默认 1.0）+ sfx_enabled（总开关，默认开）
    // + basic_card_sfx_enabled（“打击/防御/士兵/灵魂锁链”的出牌音效开关，默认开）。
    // 仅做一次磁盘读取，供下面几个静态字段初始化共用。
    private static readonly (float Multiplier, bool Enabled, bool BasicCardSfx) _loadedConfig = LoadConfig();

    private static float _modVolumeMultiplier = _loadedConfig.Multiplier;

    private static float _modVolumeDb = ToDb(_modVolumeMultiplier);

    private static bool _sfxEnabled = _loadedConfig.Enabled;

    private static bool _basicCardSfxEnabled = _loadedConfig.BasicCardSfx;

    // 当前游戏“音效”音量选项对应的 dB 补偿（选项² 作为线性增益）
    private static float CurrentSfxOptionDb()
    {
        float option = SaveManager.Instance?.SettingsSave?.VolumeSfx ?? 0.5f;
        if (option <= 0f)
        {
            return -80f;
        }
        option = Mathf.Max(option, 0.0001f);
        return 2f * Mathf.LinearToDb(option);
    }

    /// <summary>本 mod 卡牌/能力音效的独立倍率（线性，默认 1.0；0 = 静音，上限 4）。</summary>
    public static float ModVolumeMultiplier
    {
        get => _modVolumeMultiplier;
        set
        {
            float clamped = Mathf.Clamp(value, 0f, 4f);
            if (Mathf.Abs(clamped - _modVolumeMultiplier) < 0.0001f)
            {
                return;
            }
            float newDb = ToDb(clamped);
            ShiftActiveVolumes(newDb - _modVolumeDb); // 已响起的声音也即时调整
            _modVolumeMultiplier = clamped;
            _modVolumeDb = newDb;
            SaveConfig();
        }
    }

    // 关闭总开关时对正在播放的音效一次性压低到不可闻的量（dB）；
    // 与 ToDb()/CurrentSfxOptionDb() 的 -80 静音约定一致，双向偏移可无损还原。
    private const float MuteShiftDb = 80f;

    /// <summary>本 mod 卡牌/能力音效总开关（默认开启；关闭后不再播放任何 mod 音效）。</summary>
    public static bool SfxEnabled
    {
        get => _sfxEnabled;
        set
        {
            if (_sfxEnabled == value)
            {
                return;
            }
            // 已响起的声音：关闭压低到静音，打开恢复（还原量 = MuteShiftDb）
            ShiftActiveVolumes(value ? MuteShiftDb : -MuteShiftDb);
            _sfxEnabled = value;
            SaveConfig();
        }
    }

    private static float ModVolumeOffsetDb() => _modVolumeDb;

    // 受 BasicCardSfxEnabled 单独控制的三国杀式语音出牌音效（音频文件名）
    private static readonly HashSet<string> BasicCardSfxNames =
        ["strike_newsanguo", "defend_newsanguo", "soldier", "soul_shackles"];

    /// <summary>
    /// “打击/防御/士兵/灵魂锁链”的出牌音效开关（默认开启）。
    /// 这几张牌的语音重复度高（基础牌每回合都可能打出多次），可用此开关单独静音；
    /// 其它卡牌/能力音效不受影响（总开关见 <see cref="SfxEnabled"/>）。
    /// </summary>
    public static bool BasicCardSfxEnabled
    {
        get => _basicCardSfxEnabled;
        set
        {
            if (_basicCardSfxEnabled == value)
            {
                return;
            }
            _basicCardSfxEnabled = value;
            SaveConfig();
        }
    }

    // 该音效是否属于受该开关控制的几张牌（res:// 路径不带事件名，天然不命中）
    private static bool IsBasicCardSfx(string sfx) =>
        GetEventName(sfx) is { } name && BasicCardSfxNames.Contains(name);

    private static float ToDb(float linear) => linear <= 0f ? -80f : Mathf.LinearToDb(linear);

    // 读取磁盘配置（一次性）；文件缺失或损坏时退回默认（倍率 1.0、两个开关均开）
    private static (float Multiplier, bool Enabled, bool BasicCardSfx) LoadConfig()
    {
        float multiplier = 1f;
        bool enabled = true;
        bool basicCardSfx = true;
        try
        {
            string path = VolumeConfigPath;
            if (!System.IO.File.Exists(path))
            {
                return (multiplier, enabled, basicCardSfx);
            }
            using JsonDocument doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("mod_volume", out JsonElement volumeEl)
                && volumeEl.TryGetSingle(out float loaded))
            {
                multiplier = Mathf.Clamp(loaded, 0f, 4f);
            }
            // 只有显式 false 才算关闭；缺失/非布尔值一律按开启处理
            if (doc.RootElement.TryGetProperty("sfx_enabled", out JsonElement enabledEl))
            {
                enabled = enabledEl.ValueKind != JsonValueKind.False;
            }
            if (doc.RootElement.TryGetProperty("basic_card_sfx_enabled", out JsonElement basicEl))
            {
                basicCardSfx = basicEl.ValueKind != JsonValueKind.False;
            }
        }
        catch
        {
            // 配置损坏时回退默认
        }
        return (multiplier, enabled, basicCardSfx);
    }

    // 把倍率 + 开关一起写盘（任一变化都会触发；写盘失败不影响本次会话内的音量）
    private static void SaveConfig()
    {
        try
        {
            string json = "{\"mod_volume\":"
                + _modVolumeMultiplier.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ",\"sfx_enabled\":" + (_sfxEnabled ? "true" : "false")
                + ",\"basic_card_sfx_enabled\":" + (_basicCardSfxEnabled ? "true" : "false") + "}";
            System.IO.File.WriteAllText(VolumeConfigPath, json);
        }
        catch
        {
            // 写盘失败不影响本次会话内的音量
        }
    }

    // 把当前倍率 + 开关重新写盘（RitsuLib 设置页 Save 委托复用；属性赋值时已即时保存，这里幂等）
    public static void SaveSfxConfig() => SaveConfig();

    // “听觉受损”门：置位后本 mod 的 Godot 音效整体降低约2.5 dB（线性音量0.75），战斗结束/回主菜单时复位。
    private static float ReducedVolumeDb = 2.498775f; // -20*log10(0.75)，保留75%线性音量

    private static bool _volumeReduced;

    public static bool VolumeReduced => _volumeReduced;

    public static void SetHearingReduction(int percent)
    {
        float previous = _volumeReduced ? ReducedVolumeDb : 0f;
        percent = Math.Clamp(percent, 0, 100);
        ReducedVolumeDb = percent >= 100 ? 80f : -Mathf.LinearToDb(1f - percent / 100f);
        _volumeReduced = percent > 0;
        ShiftActiveVolumes(previous - ReducedVolumeDb);
    }

    public static void ApplyVolumeReduction() => SetHearingReduction(25);

    // 恢复本 mod 的 Godot 音效音量（未降则幂等跳过）
    public static void RestoreVolume()
    {
        if (!_volumeReduced)
        {
            return;
        }
        _volumeReduced = false;
        ShiftActiveVolumes(ReducedVolumeDb);
    }

    // 对所有正在播放的播放器统一增减 dB，让已响起的声音也立即变轻/恢复
    private static void ShiftActiveVolumes(float deltaDb)
    {
        foreach (List<AudioStreamPlayer> list in ActivePlayers.Values)
        {
            foreach (AudioStreamPlayer player in list)
            {
                if (GodotObject.IsInstanceValid(player))
                {
                    player.VolumeDb += deltaDb;
                }
            }
        }
    }

    // 把“事件路径 / res:// 路径”统一解析成资源与真实路径；解析不到时返回 false（已记录缺失日志）
    private static bool ResolveAudio(string sfx, out AudioStream? stream, out string resourcePath)
    {
        stream = null;
        resourcePath = string.Empty;
        // 事件路径 → 在音频目录下按候选扩展名找资源；res:// 路径原样使用
        string? eventName = GetEventName(sfx);
        return eventName is not null
            ? TryLoadResource(eventName, sfx, out stream, out resourcePath)
            : TryLoadResource(sfx, sfx, out stream, out resourcePath);
    }

    /// <summary>
    /// 播放一次音效（不等待播放完毕）。返回正在播放的播放器，便于"先播放、稍后再等它结束"的节奏场景。
    /// </summary>
    /// <param name="sfx">兼容两种传参：事件路径（event:/newsanguo/sfx/xxx）或 res:// 资源路径。</param>
    /// <returns>正在播放的 AudioStreamPlayer；总开关关闭或资源缺失/解析失败时为 null（不播放）。</returns>
    public static AudioStreamPlayer? Play(string sfx, float volume = 1f, float pitch = 1f)
        => PlayInternal(sfx, volume, pitch, ownLevelDb: null, loop: false);

    /// <summary>
    /// 播放一段“自带基准电平”的长音频（目前只有「关羽之歌」）。
    /// 与 <see cref="Play"/> 的唯一区别：不叠加 <see cref="MasterVolumeDb"/> 与游戏「音效」选项曲线
    /// —— 这两项是为短语音效校准的（免得被游戏总线压得听不见），而长音频有自己的母带电平，
    /// 再叠一次会在滑杆拉低时反而比其它音效响得多。
    /// mod 自身的控制照常生效：总开关 <see cref="SfxEnabled"/>、倍率 <see cref="ModVolumeMultiplier"/>、
    /// 「扎聋我自己的耳朵！」的听觉受损门，以及 <see cref="Stop"/> 打断。
    /// 另外会叠加该音频在 <see cref="SongLoudnessGainDb"/> 里的系列均衡补偿（原曲与变种互相等响），
    /// 所以变种之间不需要调用方各自去调 <paramref name="volumeDb"/>。
    /// </summary>
    /// <param name="sfx">事件路径（event:/newsanguo/sfx/xxx）或 res:// 资源路径。</param>
    /// <param name="volumeDb">该音频在总线上的固定基准音量（dB）。</param>
    /// <param name="loop">循环播放；循环的播放器不自动释放，须用 <see cref="Stop"/> 显式停止。</param>
    public static AudioStreamPlayer? PlayOwnLevel(string sfx, float volumeDb, bool loop = false)
        => PlayInternal(sfx, 1f, 1f, ownLevelDb: volumeDb, loop: loop);

    private static AudioStreamPlayer? PlayInternal(string sfx, float volume, float pitch, float? ownLevelDb, bool loop)
    {
        if (string.IsNullOrEmpty(sfx))
        {
            return null;
        }
        // 总开关关闭时不播放任何 mod 音效（已响起的声音由 SfxEnabled setter 即时压静音）
        if (!_sfxEnabled)
        {
            return null;
        }
        // “打击/防御/士兵”三张基础牌的出牌音效可单独关闭
        if (!_basicCardSfxEnabled && IsBasicCardSfx(sfx))
        {
            return null;
        }

        if (ResolveAudio(sfx, out AudioStream? stream, out string resourcePath) && stream is not null)
        {
            return PlayStream(resourcePath, stream, volume, pitch, ownLevelDb, loop);
        }
        return null;
    }

    /// <summary>
    /// 停止并释放一个由 <see cref="Play"/> / <see cref="PlayOwnLevel"/> 返回的播放器。
    /// 循环播放的长音频必须经此停止，否则会一直响；传入 null 或已失效的播放器时无副作用。
    /// </summary>
    public static void Stop(AudioStreamPlayer? player)
    {
        if (player is null)
        {
            return;
        }
        UnregisterPlayer(player);
        if (GodotObject.IsInstanceValid(player))
        {
            player.Stop();
            player.QueueFree();
        }
    }

    // 从“正在播放”登记表里摘掉一个播放器（按对象反查其资源路径）
    private static void UnregisterPlayer(AudioStreamPlayer player)
    {
        string? emptiedKey = null;
        foreach ((string path, List<AudioStreamPlayer> list) in ActivePlayers)
        {
            if (list.Remove(player))
            {
                if (list.Count == 0)
                {
                    emptiedKey = path;
                }
                break;
            }
        }
        if (emptiedKey is not null)
        {
            ActivePlayers.Remove(emptiedKey);
        }
    }

    /// <summary>
    /// 播放一次音效并等待它自然播放完毕后再返回。
    /// 供“播放 → 等待自然结束 → 再继续下一步”这类需要卡点节奏的效果使用；
    /// 总开关关闭或资源缺失时立即返回（不播放、不等待）。
    /// </summary>
    /// <param name="sfx">兼容两种传参：事件路径（event:/newsanguo/sfx/xxx）或 res:// 资源路径。</param>
    public static async Task PlayAndWaitAsync(string sfx, float volume = 1f, float pitch = 1f)
    {
        AudioStreamPlayer? player = Play(sfx, volume, pitch);
        await WaitFinishedAsync(player);
    }

    /// <summary>
    /// 等待一个已开始播放的音效自然播放完毕后再返回。
    /// 供“先播放（不等待）→ 处理其它效果 → 在进入下一段前再等它播完”的场景使用
    /// （如分段连击：每段先播音效再结算，段间 await 本方法即可保证各段语音不重叠）。
    /// 播放器为 null、已失效或已播放完毕时立即返回，避免永久等待。
    /// </summary>
    /// <param name="player">由 <see cref="Play"/> 返回、正在播放的播放器。</param>
    public static async Task WaitFinishedAsync(AudioStreamPlayer? player)
    {
        if (player is null || !GodotObject.IsInstanceValid(player))
        {
            return;
        }

        TaskCompletionSource finished = new();
        player.Finished += () => finished.TrySetResult();
        // 极短音效可能在挂上 Finished 前就已播完：此时直接放行，避免永久等待
        if (!player.Playing)
        {
            finished.TrySetResult();
        }
        await finished.Task;
    }

    private static AudioStreamPlayer? PlayStream(string resourcePath, AudioStream stream, float volume, float pitch,
        float? ownLevelDb = null, bool loop = false)
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            return null;
        }

        // 基准电平：普通音效 = 线性音量 + mod 校准值 + 该音效的等响度补偿 + 游戏「音效」选项曲线；
        // 自带基准电平的长音频（PlayOwnLevel）直接用调用方给定的 dB，只再叠加它自己那一档系列均衡补偿
        // （ShortSfx 的全局校准与游戏「音效」选项曲线都不叠，原因见 PlayOwnLevel 的注释）。
        float levelDb = ownLevelDb is { } songLevelDb
            ? songLevelDb + SongLoudnessOffsetDb(resourcePath)
            : (volume <= 0f
                ? -80f
                : Mathf.LinearToDb(volume) + MasterVolumeDb + LoudnessOffsetDb(resourcePath) + CurrentSfxOptionDb());

        AudioStreamPlayer player = new AudioStreamPlayer
        {
            Stream = stream,
            Bus = "SFX",
            PitchScale = pitch,
            // mod 倍率与听觉受损门对两种播放方式一律生效
            VolumeDb = levelDb + ModVolumeOffsetDb() + (_volumeReduced ? -ReducedVolumeDb : 0f)
        };
        tree.Root.AddChild(player);
        if (!ActivePlayers.TryGetValue(resourcePath, out var list))
        {
            list = [];
            ActivePlayers[resourcePath] = list;
        }
        list.Add(player);
        if (!loop) CurrentCapture.Value?.Record(player);
        player.Play();

        if (loop)
        {
            // 循环播放：播完立刻重播，且不自动释放（由 Stop() 显式结束）
            player.Finished += () =>
            {
                if (GodotObject.IsInstanceValid(player) && IsStillRegistered(resourcePath, player))
                {
                    player.Play();
                }
            };
        }
        else
        {
            // 播放完毕自动清理
            player.Finished += () => FinishAndFree(resourcePath, player);
        }
        return player;
    }

    // 播放器是否仍在“正在播放”登记表中（被 Stop() 摘牌后不再续播）
    private static bool IsStillRegistered(string resourcePath, AudioStreamPlayer player) =>
        ActivePlayers.TryGetValue(resourcePath, out var list) && list.Contains(player);

    // 依次尝试 .mp3/.wav/.ogg；mp3 额外用原始文件读取兜底（兼容未导入的裸 mp3）
    private static bool TryLoadResource(string pathOrEvent, string originalSfx, out AudioStream? stream, out string resourcePath)
    {
        if (!pathOrEvent.StartsWith("res://"))
        {
            // 事件路径：在音频目录内探测扩展名
            string basePath = AudioDirectory + pathOrEvent;
            foreach (string ext in AudioExtensions)
            {
                string candidate = basePath + ext;
                if (TryLoadSingle(candidate, out stream))
                {
                    resourcePath = candidate;
                    return true;
                }
            }

            if (MissingReported.Add(pathOrEvent))
            {
                GD.PrintErr($"NewsanguoSfx: audio resource not found for {originalSfx} (tried {AudioDirectory}{pathOrEvent}.mp3/.wav/.ogg)");
            }
            stream = null;
            resourcePath = basePath;
            return false;
        }

        // res:// 路径：按给定扩展名加载
        if (TryLoadSingle(pathOrEvent, out stream))
        {
            resourcePath = pathOrEvent;
            return true;
        }

        if (MissingReported.Add(pathOrEvent))
        {
            GD.PrintErr($"NewsanguoSfx: audio resource not found for {pathOrEvent}");
        }
        resourcePath = pathOrEvent;
        return false;
    }

    // 依次尝试 .mp3/.wav/.ogg；导入过的资源走 ResourceLoader，裸文件（未导入、仅被打进 pck）则按原始文件读取
    private static bool TryLoadSingle(string path, out AudioStream? stream)
    {
        if (Cache.TryGetValue(path, out stream))
        {
            return true;
        }

        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (Godot.FileAccess.FileExists(path))
        {
            // 裸文件存在（pck 里的原始音频，未经 Godot 导入）：直接按原始文件读取。
            // mp3 由内建解码器读取；wav 需手工解析成 AudioStreamWav（运行时无原生 wav 加载器）。
            stream = ext switch
            {
                ".mp3" => AudioStreamMP3.LoadFromFile(path),
                ".wav" => LoadRawWav(path),
                _ => ResourceLoader.Load<AudioStream>(path)
            };
        }
        else
        {
            // 裸文件不存在：说明已被编辑器导入（res:// 路径 remap 到 .godot/imported），走资源系统
            stream = ResourceLoader.Load<AudioStream>(path);
        }
        if (stream is null)
        {
            return false;
        }

        Cache[path] = stream;
        return true;
    }

    // 解析裸 WAV（RIFF 未压缩 PCM），不依赖 Godot 编辑器的导入管线。
    // Godot 运行时没有针对 .wav 的原生资源加载器，未被导入的 wav 必须手工解码成 AudioStreamWav。
    private static AudioStreamWav? LoadRawWav(string path)
    {
        byte[] bytes = Godot.FileAccess.GetFileAsBytes(path);
        if (bytes is null || bytes.Length < 44)
        {
            return null;
        }

        // RIFF / WAVE 魔数
        if (bytes[0] != (byte)'R' || bytes[1] != (byte)'I' || bytes[2] != (byte)'F' || bytes[3] != (byte)'F' ||
            bytes[8] != (byte)'W' || bytes[9] != (byte)'A' || bytes[10] != (byte)'V' || bytes[11] != (byte)'E')
        {
            return null;
        }

        int sampleRate = 0;
        int bitsPerSample = 16;
        int channels = 1;
        ushort formatTag = 0;
        int dataStart = -1;
        int dataLength = 0;

        // 遍历子块，定位 fmt 与 data
        int pos = 12;
        while (pos + 8 <= bytes.Length)
        {
            uint chunkId = BitConverter.ToUInt32(bytes, pos);
            int chunkSize = BitConverter.ToInt32(bytes, pos + 4);
            int payloadStart = pos + 8;
            if (payloadStart + chunkSize > bytes.Length)
            {
                return null;
            }

            switch (chunkId)
            {
                case 0x20746D66u: // "fmt "
                    if (chunkSize >= 16)
                    {
                        formatTag = BitConverter.ToUInt16(bytes, payloadStart);
                        channels = BitConverter.ToUInt16(bytes, payloadStart + 2);
                        sampleRate = BitConverter.ToInt32(bytes, payloadStart + 4);
                        bitsPerSample = BitConverter.ToUInt16(bytes, payloadStart + 14);
                    }
                    break;
                case 0x61746164u: // "data"
                    dataStart = payloadStart;
                    dataLength = chunkSize;
                    break;
            }

            if (chunkId == 0x61746164u)
            {
                break; // data 块之后的都是尾部元数据
            }
            pos = payloadStart + chunkSize + (chunkSize & 1);
        }

        // 仅支持未压缩 PCM（8/16 位）。FMOD 导出的音效即 16 位 PCM；Godot 的 AudioStreamWav
        // 只支持 8/16 位 PCM（另有 ADPCM/QOA），不支持 32 位 float 与压缩格式。
        if (formatTag != 1 || bitsPerSample is not (8 or 16) ||
            sampleRate <= 0 || dataStart < 0 || dataLength <= 0)
        {
            return null;
        }

        byte[] data = new byte[dataLength];
        Array.Copy(bytes, dataStart, data, 0, dataLength);

        return new AudioStreamWav
        {
            Data = data,
            Format = bitsPerSample == 8
                ? AudioStreamWav.FormatEnum.Format8Bits
                : AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = sampleRate,
            Stereo = channels == 2,
            LoopMode = AudioStreamWav.LoopModeEnum.Disabled
        };
    }

    // 从事件路径里取出末段作为文件名；res:// 路径返回 null
    private static string? GetEventName(string sfx)
    {
        if (sfx.StartsWith("res://"))
        {
            return null;
        }
        int lastSlash = sfx.LastIndexOf('/');
        return lastSlash >= 0 ? sfx.Substring(lastSlash + 1) : sfx;
    }

    private static void FinishAndFree(string resourcePath, AudioStreamPlayer player)
    {
        if (ActivePlayers.TryGetValue(resourcePath, out var list))
        {
            list.Remove(player);
            if (list.Count == 0)
            {
                ActivePlayers.Remove(resourcePath);
            }
        }
        if (GodotObject.IsInstanceValid(player))
        {
            player.QueueFree();
        }
    }
}
