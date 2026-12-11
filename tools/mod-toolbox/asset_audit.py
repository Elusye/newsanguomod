"""素材检查：待补清单与保守的静态诊断分开显示。"""
from pathlib import Path
import re, hashlib, json
from PIL import Image


def strip_comments(text):
    # 保留字符串中的 res://，只移除真正的 C# 注释。
    pattern = r'@?"(?:""|\\.|[^"\\])*"|\x27(?:\\.|[^\x27\\])*\x27|//[^\n]*|/\*.*?\*/'
    return re.sub(pattern, lambda m: '' if m[0].startswith(('//', '/*')) else m[0], text, flags=re.S)


def pixels(path):
    with Image.open(path) as im:
        im = im.convert('RGBA')
        return hashlib.sha256(str(im.size).encode()+im.tobytes()).hexdigest()


def scan(root):
    root = Path(root)
    sources = [(p, strip_comments(p.read_text(encoding='utf-8-sig', errors='replace'))) for p in (root/'Scripts').rglob('*.cs')]
    alltext = '\n'.join(s for _, s in sources)
    labels = {}
    for table in ['cards', 'powers', 'relics', 'events', 'characters']:
        p = root/f'newsanguo/localization/zhs/{table}.json'
        if p.exists():
            for k, v in json.loads(p.read_text(encoding='utf-8-sig')).items():
                if k.endswith('.title'): labels[k[:-6]] = v
    def label(name):
        slug = re.sub(r'([a-z0-9])([A-Z])', r'\1_\2', re.sub(r'([A-Z]+)([A-Z][a-z])', r'\1_\2', name)).upper()
        return next((v for k,v in labels.items() if k.endswith('_'+slug)), name)
    missing, confirm, duplicates, known = {}, set(), [], set()
    def add(path, name, reason):
        missing.setdefault(path, {'name': label(name), 'path': path, 'reason': reason, 'type': '图片' if Path(path).suffix=='.png' else '音效'})
    audio = root/'newsanguo/audios'
    audiofiles = list(audio.glob('*')) if audio.exists() else []
    def exists(key):
        return any((audio/(key+ext)).is_file() for ext in ['.mp3','.ogg','.wav'])
    # 引擎重定向备用路径：主路径/同组专属路径存在时，不把备用文件当成必填。
    fallbacktext = next((s for p,s in sources if p.stem=='EngineSfxRedirectPatch'), '')
    fallbacks = re.findall(r'\["event:/newsanguo/sfx/([^"{}]+)"\]\s*=\s*"event:/newsanguo/sfx/([^"{}]+)"', fallbacktext)
    for p,s in sources:
        if p.stem == 'BracketCardAudio':
            continue  # 映射表本身不代表实际出牌需要播放，旧映射不作为缺失来源。
        for ref in re.findall(r'res://(newsanguo/(?:images|audios)/[^"\s]+\.(?:png|mp3|ogg|wav))',s):
            ref=ref.replace('{GetType().Name}',p.stem)
            if '{' in ref:
                confirm.add('动态资源路径：'+ref+'（'+p.name+'）');continue
            known.add(ref)
            if not (root/ref).is_file():add(ref,p.stem,'文件不存在')
        for match in re.finditer(r'event:/newsanguo/sfx/([^"\s]+)',s):
            key=match[1]
            if '{' in key:
                prefix=key.split('{',1)[0]
                found=[f for f in audiofiles if f.suffix in ['.mp3','.ogg','.wav'] and f.stem.startswith(prefix)]
                known.update(f.relative_to(root).as_posix() for f in found)
                confirm.add('动态音效系列：'+key+f'（找到{len(found)}个文件；分支完整性需确认）')
                continue
            if not re.fullmatch('[a-z0-9_]+',key):continue
            if exists(key):
                known.update(f.relative_to(root).as_posix() for f in audiofiles if f.stem==key);continue
            if any((key==a and exists(b)) or (key==b and exists(a)) for a,b in fallbacks):continue
            add('newsanguo/audios/'+key+'.mp3',p.stem,'文件不存在')
    # 已使用的占位来源；仅对对应素材分类生效，原图本身排除。
    placeholder_sources = {
        'cards': ['SunBen.png'],
        'powers': ['FollowHeavensWillPower.png', 'FollowHeavensWillPowerBig.png'],
        'relics': ['HeirloomCodex.png', 'HeirloomCodexBig.png', 'HeirloomCodexOutline.png'],
    }
    placeholder_hashes = {}
    baseline_paths = set()
    for category, names in placeholder_sources.items():
        for name in names:
            baseline = root/'newsanguo/images'/category/name
            if baseline.is_file():
                baseline_paths.add(baseline)
                placeholder_hashes.setdefault(category, set()).add(pixels(baseline))
    hashes={}
    for folder in ['images','audios']:
        for p in (root/f'newsanguo/{folder}').rglob('*'):
            if p.suffix.lower() not in ['.png','.mp3','.ogg','.wav']:continue
            ref=p.relative_to(root).as_posix()
            digest=hashlib.sha256(p.read_bytes()).hexdigest();hashes.setdefault(digest,[]).append(ref)
            if p.suffix.lower()=='.png':
                try:
                    category=p.relative_to(root/'newsanguo/images').parts[0]
                    if p not in baseline_paths and pixels(p) in placeholder_hashes.get(category,set()):
                        name=re.sub(r'(Big|Outline)$','',p.stem)
                        add(ref,name,'仍为占位图')
                except (OSError,ValueError):add(ref,p.stem,'图片无法读取')
            if ref not in known and p.stem not in alltext:confirm.add('疑似未引用：'+ref+'（动态加载可能使用）')
    duplicates=[' / '.join(group) for group in hashes.values() if len(group)>1]
    return {'missing':sorted(missing.values(),key=lambda x:(x['type'],x['name'],x['path'])), 'confirm':sorted(confirm), 'duplicates':duplicates}


def render(report, details=False, duplicates=False):
    rows=report['missing'];images=sum(r['type']=='图片' for r in rows)
    lines=[f'待补素材：{len(rows)}项　图片：{images}项　音效：{len(rows)-images}项', '']
    for r in rows:lines.append(f"{r['name']}｜{r['type']}｜{Path(r['path']).name}｜{r['reason']}\n  {r['path']}")
    if not rows:lines.append('未发现需要补充的素材。')
    if details:lines+=['','需要确认（不算缺失）：']+report['confirm']
    if duplicates:lines+=['','重复素材（不算缺失）：']+report['duplicates']
    return '\n'.join(lines)
