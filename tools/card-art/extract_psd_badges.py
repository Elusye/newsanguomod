"""从 Photoshop 模板提取四种角标；仅重新提取时需要 psd-tools。"""
from pathlib import Path
import json
import sys
sys.path.insert(0, str(Path(__file__).parent / '.vendor'))
from psd_tools import PSDImage


def extract(source):
    psd = PSDImage.open(source)
    folder = Path(__file__).parent / 'assets'
    folder.mkdir(exist_ok=True)
    layers = list(psd.descendants())
    names = [('jinglueshi', '经略使', '角标-经略使'),
             ('r9', 'R9', '角标-R9'),
             ('zhebang', '折棒', '角标-折棒'),
             ('premiere', '首播版', '*首播版')]
    items = []
    for key, label, name in names:
        layer = next(l for l in layers if l.name == name)
        image = layer.composite(viewport=(0, 0, *psd.size), layer_filter=lambda _: True)
        if image is None:
            raise RuntimeError(f'无法提取图层：{name}')
        image.convert('RGBA').save(folder / (key + '.png'))
        items.append({'id': key, 'label': label, 'file': key + '.png'})
    (folder / 'badges.json').write_text(
        json.dumps({'canvas': list(psd.size), 'badges': items}, ensure_ascii=False, indent=2) + '\n',
        encoding='utf-8')


if __name__ == '__main__':
    extract(sys.argv[1])
