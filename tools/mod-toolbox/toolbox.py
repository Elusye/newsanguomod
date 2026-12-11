"""新三国本地制作工具箱：仅在用户点击对应按钮时写入或构建。"""
from pathlib import Path
import csv, hashlib, json, os, re, shutil, subprocess, tempfile, threading, zipfile
import tkinter as tk
from tkinter import ttk, filedialog, messagebox
ROOT = Path(__file__).resolve().parents[2]
TOOLBOX_DIR = Path(__file__).resolve().parent
CONFIG_PATH = TOOLBOX_DIR / 'config.json'
DEFAULT_FONT_SIZE = 11
MIN_FONT_SIZE = 8
MAX_FONT_SIZE = 24


def load_font_size(config_path=CONFIG_PATH):
    path = Path(config_path)
    try:
        if not path.is_file():
            return DEFAULT_FONT_SIZE
        data = json.loads(path.read_text(encoding='utf-8-sig'))
    except (OSError, UnicodeDecodeError, json.JSONDecodeError):
        return DEFAULT_FONT_SIZE
    if not isinstance(data, dict):
        return DEFAULT_FONT_SIZE
    value = data.get('font_size')
    if isinstance(value, bool) or not isinstance(value, int):
        return DEFAULT_FONT_SIZE
    if not MIN_FONT_SIZE <= value <= MAX_FONT_SIZE:
        return DEFAULT_FONT_SIZE
    return value


def save_font_size(size, config_path=CONFIG_PATH):
    if isinstance(size, bool) or not isinstance(size, int):
        raise ValueError('字号必须为整数')
    size = max(MIN_FONT_SIZE, min(MAX_FONT_SIZE, size))
    path = Path(config_path)
    data = {}
    try:
        if path.is_file():
            loaded = json.loads(path.read_text(encoding='utf-8-sig'))
            if isinstance(loaded, dict):
                data = loaded
    except (OSError, UnicodeDecodeError, json.JSONDecodeError):
        pass
    data['font_size'] = size
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp_path = None
    try:
        with tempfile.NamedTemporaryFile(
            'w',
            encoding='utf-8',
            newline='\n',
            dir=path.parent,
            prefix=path.name + '.',
            suffix='.tmp',
            delete=False,
        ) as f:
            tmp_path = Path(f.name)
            json.dump(data, f, ensure_ascii=False, indent=2)
            f.write('\n')
        os.replace(tmp_path, path)
    except Exception:
        if tmp_path is not None:
            try:
                tmp_path.unlink(missing_ok=True)
            except OSError:
                pass
        raise


def load_export_dirs(config_path=CONFIG_PATH):
    try:
        data=json.loads(Path(config_path).read_text(encoding='utf-8-sig'))
        dirs=data.get('export_dirs',{}) if isinstance(data,dict) else {}
        return {k:v for k,v in dirs.items() if isinstance(k,str) and isinstance(v,str) and v.strip()} if isinstance(dirs,dict) else {}
    except (OSError,ValueError,UnicodeError): return {}


def save_export_dir(key,value,config_path=CONFIG_PATH):
    if not value.strip(): return
    path=Path(config_path); data={}
    try:
        loaded=json.loads(path.read_text(encoding='utf-8-sig'))
        if isinstance(loaded,dict): data=loaded
    except (OSError,ValueError,UnicodeError): pass
    dirs=data.get('export_dirs',{})
    if not isinstance(dirs,dict): dirs={}
    dirs[key]=value; data['export_dirs']=dirs
    path.parent.mkdir(parents=True,exist_ok=True)
    fd,temp=tempfile.mkstemp(prefix=path.name+'.',suffix='.tmp',dir=path.parent)
    try:
        with os.fdopen(fd,'w',encoding='utf-8') as f: json.dump(data,f,ensure_ascii=False,indent=2)
        os.replace(temp,path)
    finally:
        Path(temp).unlink(missing_ok=True)


def run(args, cwd=ROOT):
    result = subprocess.run(args, cwd=cwd, capture_output=True, text=True, encoding='utf-8', errors='replace', creationflags=0x08000000)
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)
    return result.stdout + result.stderr


def localization(lang='zhs', table='cards'):
    return json.loads((ROOT/f'newsanguo/localization/{lang}/{table}.json').read_text(encoding='utf-8-sig'))


def slug(name):
    return re.sub(r'([a-z0-9])([A-Z])', r'\1_\2', re.sub(r'([A-Z]+)([A-Z][a-z])', r'\1_\2', name)).upper()


def cards():
    loc = localization(); rows = []
    for p in sorted((ROOT/'Scripts/Cards').glob('*.cs')):
        text = p.read_text(encoding='utf-8-sig')
        for match in re.finditer(r'(?:public\s+)?(?:sealed\s+|abstract\s+)?class\s+(\w+)\s*:\s*(\w+)', text):
            name, parent = match.groups(); key = 'NEWSANGUO_CARD_'+slug(name)
            if key+'.title' not in loc: continue
            constructor = re.search(r'public\s+'+name+r'\s*\([^)]*\)\s*:\s*base\(([^\n]+)\)', text)
            rows.append({'名称':loc[key+'.title'], '类名':name, '费用/类型/稀有度/目标':constructor.group(1) if constructor else '继承或动态，需查看源码', '注册池':','.join(re.findall(r'RegisterCard\(typeof\((\w+)\)', text[:match.start()])[-1:]) or '继承/动态', '描述模板':loc.get(key+'.description',''), '数值声明':'；'.join(re.findall(r'new\s+(?:\w+Var(?:<[^>]+>)?)\([^\n]+',text)), '源码':str(p)})
    # 补充分类；继承构造声明沿父类查找，动态逻辑不猜测。
    by_name={r['类名']:r for r in rows}
    parents={}
    for path in (ROOT/'Scripts/Cards').glob('*.cs'):
        text=path.read_text(encoding='utf-8-sig')
        parents.update(re.findall(r'class\s+(\w+)\s*:\s*(\w+)',text))
    for row in rows:
        decl=row['费用/类型/稀有度/目标']; current=row['类名']; seen=set()
        while '继承或动态' in decl and current not in seen:
            seen.add(current); current=parents.get(current,'')
            if current not in by_name: break
            decl=by_name[current]['费用/类型/稀有度/目标']
        kind=re.search(r'CardType\.(\w+)',decl); rarity=re.search(r'CardRarity\.(\w+)',decl)
        row['类型']={'Attack':'攻击','Skill':'技能','Power':'能力','Status':'状态','Curse':'诅咒'}.get(kind.group(1),'其他') if kind else '待核对'
        row['稀有度']={'Common':'普通','Uncommon':'罕见','Rare':'稀有','Basic':'基础','Ancient':'先古','Event':'事件','Token':'衍生','Status':'状态','Curse':'诅咒'}.get(rarity.group(1),rarity.group(1)) if rarity else '待核对'
        pool=row['注册池']
        row['角色/卡池']={'NewsanguoCardPool':'曹魏','ShuHanCardPool':'蜀汉','NeutralCardPool':'中立（双方共有）','RetiredCardPool':'已移出卡池','TokenCardPool':'衍生'}.get(pool,'其他/待核对')
        row['费用']=decl.split(',')[0].strip() if ',' in decl else '待核对'
        current=row['类名']; visited=set(); constraint=None
        while current in by_name and current not in visited:
            visited.add(current)
            code=Path(by_name[current]['源码']).read_text(encoding='utf-8-sig')
            start=re.search(r'class\s+'+re.escape(current)+r'\b',code)
            if start:
                section=code[start.start():]
                following=re.search(r'\bclass\s+\w+',section[start.end()-start.start():])
                if following: section=section[:start.end()-start.start()+following.start()]
                section=re.sub(r'//[^\n]*|/\*.*?\*/','',section,flags=re.S)
                found=re.search(r'override\s+CardMultiplayerConstraint\s+MultiplayerConstraint\s*=>\s*CardMultiplayerConstraint\.(\w+)',section)
                if found: constraint=found.group(1); break
            current=parents.get(current,'')
        row['多人限制']={'MultiplayerOnly':'仅多人','SingleplayerOnly':'仅单人','None':'无专属限制'}.get(constraint,'无专属限制' if constraint is None else '待核对')
    return rows


def image_content_hash(path):
    """按实际像素比较，忽略 PNG 压缩和元数据差异。"""
    from PIL import Image
    with Image.open(path) as image:
        rgba = image.convert('RGBA')
        return hashlib.sha256(str(rgba.size).encode('ascii') + rgba.tobytes()).hexdigest()


def asset_scan():
    sources = [(p,p.read_text(encoding='utf-8-sig', errors='replace')) for p in (ROOT/'Scripts').rglob('*.cs')]
    alltext = '\n'.join(t for _,t in sources)
    rows=[]; known=set()
    for p,t in sources:
        refs=re.findall(r'res://(newsanguo/(?:images|audios)/[^"\s]+\.(?:png|mp3|ogg|wav))',t)
        for ref in refs:
            if '{' in ref:
                ref=ref.replace('{GetType().Name}',p.stem)
            if '{' in ref:
                rows.append(f'动态路径，人工核对：{ref} ({p.name})'); continue
            known.add(ref)
            if not (ROOT/ref).exists(): rows.append('缺失：'+ref)
        for key in re.findall(r'event:/newsanguo/sfx/([a-z0-9_]+)',t):
            if not any((ROOT/f'newsanguo/audios/{key}.{ext}').exists() for ext in ['mp3','ogg','wav']): rows.append(f'音效接口无文件：{key} ({p.name})')
    placeholder = ROOT/'newsanguo/images/cards/SunBen.png'
    placeholder_hash = image_content_hash(placeholder) if placeholder.is_file() else None
    hashes={}
    for folder in ['images','audios']:
        for p in (ROOT/f'newsanguo/{folder}').rglob('*'):
            if p.suffix.lower() not in ['.png','.mp3','.ogg','.wav']: continue
            digest=hashlib.sha256(p.read_bytes()).hexdigest(); hashes.setdefault(digest,[]).append(p.relative_to(ROOT).as_posix())
            if p.suffix.lower() == '.png' and placeholder_hash and p != placeholder:
                try:
                    if image_content_hash(p) == placeholder_hash:
                        rows.append('缺失（仍为占位图，与 SunBen.png 内容相同）：'+p.relative_to(ROOT).as_posix())
                except (OSError, ValueError) as exc:
                    rows.append(f'图片无法读取：{p.relative_to(ROOT).as_posix()}（{exc}）')

            if p.relative_to(ROOT).as_posix() not in known and p.stem not in alltext:
                rows.append('疑似未引用（动态路径可能使用）：'+p.relative_to(ROOT).as_posix())
    rows += ['相同内容：'+' / '.join(group) for group in hashes.values() if len(group)>1]
    return '\n'.join(dict.fromkeys(rows)) or '未发现问题'


def loc_scan():
    out=[]; folder=ROOT/'newsanguo/localization/zhs'
    for p in folder.glob('*.json'):
        duplicate=[]
        def pairs(items):
            d={}
            for k,v in items:
                if k in d: duplicate.append(k)
                d[k]=v
            return d
        try:
            a=json.loads(p.read_text(encoding='utf-8-sig'),object_pairs_hook=pairs)
            b=json.loads((ROOT/'newsanguo/localization/eng'/p.name).read_text(encoding='utf-8-sig'),object_pairs_hook=pairs)
        except Exception as e: out.append(f'{p.name} JSON错误：{e}'); continue
        out += [f'{p.name} 重复键：{k}' for k in duplicate]
        out += [f'{p.name} 英文缺键：{k}' for k in a.keys()-b.keys()]
        out += [f'{p.name} 中文缺键：{k}' for k in b.keys()-a.keys()]
        for lang,data in [('zhs',a),('eng',b)]:
            for k,v in data.items():
                if not isinstance(v,str): continue
                if 'IsInCombat' in v: out.append(f'{lang}/{p.name} {k}：应使用 InCombat 而非 IsInCombat')
                if '\ufffd' in v or '\\n' in v: out.append(f'{lang}/{p.name} {k}：替换字符或字面量换行')
                if v.count('{')!=v.count('}'): out.append(f'{lang}/{p.name} {k}：花括号不配对')
                stack=[]
                for closing,tag in re.findall(r'\[(/?)(gold|blue|red|green|purple|b|i)\]',v):
                    if not closing: stack.append(tag)
                    elif not stack or stack.pop()!=tag: out.append(f'{lang}/{p.name} {k}：标签嵌套错误 {tag}')
                if stack: out.append(f'{lang}/{p.name} {k}：标签未闭合 {stack}')
        for k in a.keys()&b.keys():
            if not isinstance(a[k],str) or not isinstance(b[k],str): continue
            variables=lambda s:set(re.findall(r'\{(\w+)',s))
            if variables(a[k])!=variables(b[k]): out.append(f'{p.name} {k}：中英变量不一致')
    return '静态检查（不能替代游戏内描述格式化验证）\n'+'\n'.join(out or ['未发现问题'])


def analyze_log(path):
    lines=Path(path).read_text(encoding='utf-8-sig',errors='replace').splitlines()
    environment=[f'{i+1}: {s}' for i,s in enumerate(lines) if re.search(r'game version|游戏版本|Loaded.*mod|Loading.*mod|RitsuLib.*version|BaseLib.*version',s,re.I)]
    errors=[i for i,s in enumerate(lines) if re.search(r'\[ERROR\]|Exception|desync|divergence|could not be mapped|checksum mismatch',s,re.I)]
    groups={}
    for i in errors: groups.setdefault(lines[i],[]).append(i+1)
    out=['环境线索：',*environment[:70],'\n异常汇总（频次/首行）：']
    out += [f'{len(v)}次 / 第{v[0]}行：{k}' for k,v in sorted(groups.items(),key=lambda x:-len(x[1]))[:50]]
    out += ['\n首个异常上下文：']
    if errors:
        first=errors[0]; out += [f'{i+1}: {lines[i]}' for i in range(max(0,first-4),min(len(lines),first+24))]
    else: out.append('未匹配到已知异常标记；这不代表运行正常。')
    if any('IsInCombat' in s for s in lines): out.append('\n已知线索：描述可能引用了不存在的 IsInCombat，应核对 InCombat。')
    return '\n'.join(out)


def changelog(ref):
    if not re.fullmatch(r'[A-Za-z0-9_./~^@{}-]+',ref) or ref.startswith('-'): raise ValueError('提交引用格式无效')
    diff=run(['git','diff','--no-ext-diff',ref,'--','Scripts','newsanguo/localization','newsanguo.json'])
    names=run(['git','diff','--name-only',ref,'--'])
    changes=[s for s in diff.splitlines() if s.startswith(('+','-')) and not s.startswith(('+++','---'))]
    return '[h2]更新日志草稿（需核对）[/h2]\n\n变动文件：\n'+names+'\n数值、机制及文案变动证据：\n'+'\n'.join(changes)+'\n\n以上为代码差异摘录，不自动推断完整游戏行为。'


class App:
    def __init__(self,root,config_path=CONFIG_PATH):
        self.root=root; self.config_path=Path(config_path); self.card_rows=[]; self.reports={}
        initial_font_size=load_font_size(self.config_path)
        self.export_dirs=load_export_dirs(self.config_path)
        root.title('新三国 · 制作工具箱'); root.geometry('1160x800')
        ttk.Style(root).configure('.',font=('Microsoft YaHei UI',initial_font_size))
        settings=ttk.Frame(root); settings.pack(fill='x',padx=12,pady=(8,0))
        ttk.Label(settings,text='字号：').pack(side='left')
        self.font_size=tk.IntVar(value=initial_font_size)
        self.font_spin=ttk.Spinbox(settings,from_=MIN_FONT_SIZE,to=MAX_FONT_SIZE,width=5,textvariable=self.font_size,command=self.apply_font)
        self.font_spin.pack(side='left')
        self.font_spin.bind('<Return>',lambda _event:self.apply_font())
        ttk.Button(settings,text='应用字号',command=self.apply_font).pack(side='left',padx=6)
        notebook=ttk.Notebook(root); notebook.pack(fill='both',expand=True,padx=10,pady=10)
        self.pages={}
        for name in ['素材检查','音效处理','卡牌查询','本地化检查','发布助手','日志分析','更新日志']:
            page=ttk.Frame(notebook,padding=10); notebook.add(page,text=name)
            bar=ttk.Frame(page); bar.pack(fill='x')
            text=tk.Text(page,wrap='none',font=('Consolas',10)); text.pack(fill='both',expand=True,pady=10)
            scroll=ttk.Scrollbar(text,command=text.yview); scroll.pack(side='right',fill='y'); text.configure(yscrollcommand=scroll.set)
            self.pages[name]=(bar,text)
            ttk.Button(bar,text='保存报告…',command=lambda n=name:self.save_report(n)).pack(side='right')
        self.apply_font(save=False)
        # 嵌入同一窗口，复用独立工具的排版/导出代码，避免维护两套处理逻辑。
        import importlib.util
        art_path=ROOT/'tools/card-art/card_art.py'
        spec=importlib.util.spec_from_file_location('newsanguo_card_art',art_path)
        art_module=importlib.util.module_from_spec(spec)
        spec.loader.exec_module(art_module)
        self.card_art_page=ttk.Frame(notebook)
        notebook.insert(0,self.card_art_page,text='卡图制作')
        self.card_art=art_module.CardArtApp(self.card_art_page,embedded=True)
        self.card_art.file_list.configure(font=('Microsoft YaHei UI',initial_font_size))
        self.card_art.output.set(self.export_dirs.get('card_art',''))
        self.card_art.output.trace_add('write',lambda *_:self.remember_dir('card_art',self.card_art.output.get()))
        event_spec=importlib.util.spec_from_file_location('newsanguo_event_art',TOOLBOX_DIR/'event_art.py')
        event_module=importlib.util.module_from_spec(event_spec)
        event_spec.loader.exec_module(event_module)
        self.event_art_page=ttk.Frame(notebook)
        notebook.insert(1,self.event_art_page,text='事件图制作')
        self.event_art=event_module.EventArtApp(self.event_art_page,
            output=self.export_dirs.get('event_art',''),
            remember=lambda folder:self.remember_dir('event_art',folder))
        root.minsize(1120,850)
        self.button('素材检查','扫描素材',lambda:self.work('素材检查',asset_scan))
        self.button('本地化检查','检查中英文本',lambda:self.work('本地化检查',loc_scan))
        self.button('日志分析','选择日志并分析…',self.log)
        self.query=tk.StringVar(); ttk.Entry(self.pages['卡牌查询'][0],textvariable=self.query,width=25).pack(side='left')
        self.filters={}
        filter_bar=ttk.Frame(self.pages['卡牌查询'][0].master)
        filter_bar.pack(fill='x',before=self.pages['卡牌查询'][1],pady=4)
        for field,values in [('角色/卡池',['全部','曹魏','蜀汉','中立（双方共有）','已移出卡池','衍生','其他/待核对']),('稀有度',['全部','普通','罕见','稀有','基础','先古','事件','衍生','状态','诅咒','待核对']),('类型',['全部','攻击','技能','能力','状态','诅咒','待核对']),('多人限制',['全部','排除多人专属','仅多人'])]:
            ttk.Label(filter_bar,text=field+'：').pack(side='left')
            variable=tk.StringVar(value='全部'); self.filters[field]=variable
            box=ttk.Combobox(filter_bar,textvariable=variable,values=values,width=14,state='readonly'); box.pack(side='left',padx=(0,12)); box.bind('<<ComboboxSelected>>',lambda event:self.find_cards())
        self.button('卡牌查询','查询/刷新',self.find_cards); self.button('卡牌查询','导出CSV…',self.export_cards)
        self.ref=tk.StringVar(value='HEAD'); ttk.Entry(self.pages['更新日志'][0],textvariable=self.ref,width=22).pack(side='left')
        self.button('更新日志','对比此提交与当前文件',lambda:self.work('更新日志',lambda:changelog(self.ref.get())))
        self.audio_files=[]; self.audio_output=tk.StringVar(value=self.export_dirs.get('audio',str(ROOT/'tool-output/audio')))
        self.audio_output.trace_add('write',lambda *_:self.remember_dir('audio',self.audio_output.get()))
        self.audio_target=tk.StringVar(value='-18'); self.audio_name=tk.StringVar()
        self.button('音效处理','选择音频…',self.choose_audio)
        self.button('音效处理','试听原音频',self.listen_audio)
        for label,var,width in [('目标LUFS',self.audio_target,5),('单文件英文名',self.audio_name,18),('输出',self.audio_output,25)]:
            ttk.Label(self.pages['音效处理'][0],text=label).pack(side='left'); ttk.Entry(self.pages['音效处理'][0],textvariable=var,width=width).pack(side='left')
        self.button('音效处理','测量',lambda:self.audio(False)); self.button('音效处理','均衡并输出',lambda:self.audio(True))
        self.version=tk.StringVar(value=json.loads((ROOT/'newsanguo.json').read_text(encoding='utf-8'))['version'])
        ttk.Entry(self.pages['发布助手'][0],textvariable=self.version,width=20).pack(side='left')
        self.button('发布助手','写入版本号',self.set_version)
        self.button('发布助手','编译并校验部署',lambda:self.work('发布助手',self.build))
        self.button('发布助手','导出PCK',lambda:self.work('发布助手',lambda:run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',str(ROOT/'export-pck.ps1')])) )
        self.button('发布助手','制作下载ZIP…',self.package)
        self.show('发布助手',f'项目固定为：{ROOT}\n所有动作独立执行。编译会按现有项目配置部署到游戏目录。\nZIP从已部署文件生成；打包前请编译、导出并确认游戏实测。\n此工具不自动提交或推送 GitHub。')
        self.show('音效处理','原文件保留。采用FFmpeg两遍 loudnorm，真峰值上限 -1.5 dBTP。\n多文件保留原英文名；单文件可填写新名称。输出同名文件自动编号。\n目标 -18 LUFS 是初始值，仍需试听确认；不会修改模组增益表。')
    def apply_font(self,save=True):
        try: size=int(self.font_size.get())
        except (ValueError,tk.TclError): return
        size=max(MIN_FONT_SIZE,min(MAX_FONT_SIZE,size)); self.font_size.set(size)
        ttk.Style(self.root).configure('.',font=('Microsoft YaHei UI',size))
        for _,text in self.pages.values(): text.configure(font=('Microsoft YaHei UI',size))
        if hasattr(self,'card_art'):
            self.card_art.file_list.configure(font=('Microsoft YaHei UI',size))
            ttk.Style(self.root).configure('Heading.TLabel',font=('Microsoft YaHei UI',size+2,'bold'))
        if save:
            try: save_font_size(size,self.config_path)
            except OSError: pass
    def button(self,page,label,cmd): ttk.Button(self.pages[page][0],text=label,command=cmd).pack(side='left',padx=3)
    def show(self,page,value):
        self.reports[page]=str(value); t=self.pages[page][1]; t.delete('1.0','end'); t.insert('end',value)
    def work(self,page,fn):
        self.show(page,'处理中…')
        def worker():
            try: value=fn()
            except Exception as e: value='失败：'+str(e)
            self.root.after(0,lambda:self.show(page,value))
        threading.Thread(target=worker,daemon=True).start()
    def remember_dir(self,key,value):
        if not value.strip(): return
        self.export_dirs[key]=value
        try: save_export_dir(key,value,self.config_path)
        except OSError: pass
    def save_dialog(self,key,**kwargs):
        folder=self.export_dirs.get(key,'')
        # 目录被移动/删除时回退到存在的父目录，避免对话框打开失败。
        candidate=Path(folder) if folder else Path.home()
        while not candidate.is_dir() and candidate!=candidate.parent: candidate=candidate.parent
        result=filedialog.asksaveasfilename(initialdir=str(candidate),**kwargs)
        if result:self.remember_dir(key,str(Path(result).parent))
        return result
    def save_report(self,page):
        p=self.save_dialog('report:'+page,defaultextension='.txt')
        if p: Path(p).write_text(self.reports.get(page,''),encoding='utf-8-sig')
    def find_cards(self):
        query=self.query.get().lower()
        def matches(row):
            for field,var in self.filters.items():
                value=var.get()
                if value=='全部': continue
                if field=='多人限制' and value=='排除多人专属':
                    if row[field]=='仅多人': return False
                    continue
                if field=='角色/卡池' and value in ['曹魏','蜀汉'] and row[field]=='中立（双方共有）': continue
                if row[field]!=value: return False
            return query in json.dumps(row,ensure_ascii=False).lower()
        self.card_rows=[r for r in cards() if matches(r)]
        self.show('卡牌查询',f'共{len(self.card_rows)}项；基础声明提取，动态/继承行为请以源码为准。\n\n'+'\n\n'.join('\n'.join(f'{k}：{v}' for k,v in r.items()) for r in self.card_rows))
    def export_cards(self):
        self.find_cards(); p=self.save_dialog('cards_csv',defaultextension='.csv')
        if p and self.card_rows:
            with open(p,'w',encoding='utf-8-sig',newline='') as f:
                writer=csv.DictWriter(f,fieldnames=list(self.card_rows[0])); writer.writeheader(); writer.writerows(self.card_rows)
    def log(self):
        p=filedialog.askopenfilename(filetypes=[('日志','*.log *.txt'),('全部','*.*')])
        if p:self.work('日志分析',lambda:analyze_log(p))
    def listen_audio(self):
        import os
        if self.audio_files: os.startfile(self.audio_files[0])
    def choose_audio(self):
        self.audio_files=filedialog.askopenfilenames(filetypes=[('音频','*.mp3 *.wav *.ogg *.flac')]); self.show('音效处理','\n'.join(self.audio_files))
    def audio(self,write):
        files=list(self.audio_files); target=self.audio_target.get(); name=self.audio_name.get(); output=self.audio_output.get()
        self.work('音效处理',lambda:process_audio(files,output,target,name,write))
    def set_version(self):
        value=self.version.get().strip()
        if not re.fullmatch(r'\d+\.\d+\.\d+(?:-[A-Za-z0-9.]+)?',value):messagebox.showerror('版本号错误','例如 0.3.12-beta.3'); return
        p=ROOT/'newsanguo.json'; d=json.loads(p.read_text(encoding='utf-8')); d['version']=value
        if messagebox.askyesno('更新版本号',f'将Beta清单版本改为 {value}？'):
            shutil.copy2(p,p.with_suffix('.json.toolbox.bak')); p.write_text(json.dumps(d,ensure_ascii=False,indent=2)+'\n',encoding='utf-8'); self.show('发布助手','已修改newsanguo.json；尚未编译部署。旧清单已备份。')
    def build(self):
        log=run(['dotnet','build','-v:q'])
        import xml.etree.ElementTree as ET
        game=Path(ET.parse(ROOT/'local.props').findtext('.//Sts2Dir'))
        a=ROOT/'.godot/mono/temp/bin/Debug/newsanguo.dll'; b=game/'mods/newsanguo/newsanguo.dll'
        digest=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
        if digest(a)!=digest(b):raise RuntimeError('部署DLL哈希不一致\n'+log)
        return log+'\n部署SHA256一致：'+digest(a)
    def package(self):
        p=self.save_dialog('release_zip',defaultextension='.zip',initialfile='newsanguo-'+self.version.get()+'.zip')
        if p:self.work('发布助手',lambda:package(p))


def process_audio(files,output,target,name,write):
    if not shutil.which('ffmpeg'):raise RuntimeError('找不到FFmpeg')
    target=float(target)
    if not -36<=target<=-5:raise ValueError('目标LUFS需在-36到-5之间')
    if name and (len(files)!=1 or not re.fullmatch('[a-z][a-z0-9_]*',name)):raise ValueError('仅单文件可改名，使用小写英文与下划线')
    out=[]; folder=Path(output)
    for file in files:
        measured=run(['ffmpeg','-hide_banner','-nostdin','-i',file,'-af',f'loudnorm=I={target}:TP=-1.5:LRA=11:print_format=json','-f','null','-'])
        data=json.loads(measured[measured.rfind('{'):measured.rfind('}')+1]); out.append(Path(file).name+'\n'+json.dumps(data,ensure_ascii=False))
        if write:
            if any(data[k] in ['-inf','inf','nan'] for k in ['input_i','input_tp','input_lra','input_thresh']):raise ValueError('音频为静音或无法测量')
            folder.mkdir(parents=True,exist_ok=True); dest=folder/((name or Path(file).stem)+Path(file).suffix); number=2
            while dest.exists(): dest=folder/f'{name or Path(file).stem}_{number}{Path(file).suffix}'; number+=1
            filt=f'loudnorm=I={target}:TP=-1.5:LRA=11:measured_I={data["input_i"]}:measured_TP={data["input_tp"]}:measured_LRA={data["input_lra"]}:measured_thresh={data["input_thresh"]}:offset={data["target_offset"]}:linear=true'
            run(['ffmpeg','-hide_banner','-nostdin','-n','-i',file,'-af',filt,'-ar','44100',str(dest)]); out.append('已输出：'+str(dest))
    return '\n\n'.join(out) or '请先选择音频'


def package(destination):
    import xml.etree.ElementTree as ET
    game=Path(ET.parse(ROOT/'local.props').findtext('.//Sts2Dir')); folder=game/'mods/newsanguo'
    paths=[folder/f'newsanguo.{ext}' for ext in ['dll','json','pck']]
    for p in paths:
        if not p.is_file():raise FileNotFoundError(p)
    source=json.loads((ROOT/'newsanguo.json').read_text(encoding='utf-8'))
    deployed=json.loads(paths[1].read_text(encoding='utf-8-sig'))
    if source['version']!=deployed['version']:raise ValueError('部署版本与项目版本不同，请先编译')
    if Path(destination).exists():raise ValueError('输出ZIP已存在，请选择新文件名')
    with zipfile.ZipFile(destination,'x',zipfile.ZIP_DEFLATED) as z:
        for p in paths:z.write(p,'newsanguo/'+p.name)
    return f'已打包部署版本 {deployed["version"]}：{destination}\n未自动上传GitHub。'


if __name__=='__main__':
    root=tk.Tk(); App(root); root.mainloop()
