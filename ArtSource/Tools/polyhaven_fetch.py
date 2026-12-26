"""Скачивание CC0-моделей и фактур Poly Haven в проект (FBX + цвет/альфа → RGBA png + нормали jpg). Запуск: python ArtSource/Tools/polyhaven_fetch.py (нужен Pillow)."""
import json
import os
import urllib.request

from PIL import Image

ROOT = 'C:/project/PutMastera/Assets/_Project/Art/Environment/PolyHaven'
TEX = 'C:/project/PutMastera/Assets/_Project/Art/Environment/Dojo/Textures/PolyHaven'
TMP = os.path.join(os.environ.get('TEMP', '.'), 'polyhaven_dl')
os.makedirs(TMP, exist_ok=True)


def get(url, path):
    if not os.path.exists(path):
        req = urllib.request.Request(url, headers={'User-Agent': 'PutMastera-asset-fetch'})
        with urllib.request.urlopen(req, timeout=120) as r, open(path, 'wb') as f:
            f.write(r.read())
    return path


def files(asset):
    req = urllib.request.Request(f'https://api.polyhaven.com/files/{asset}', headers={'User-Agent': 'PutMastera-asset-fetch'})
    return json.load(urllib.request.urlopen(req, timeout=60))


def texture(asset, res):
    f = files(asset)
    for key, suffix in (('Diffuse', 'diff'), ('nor_gl', 'nor_gl')):
        get(f[key][res]['jpg']['url'], f'{TEX}/{asset}_{suffix}_{res}.jpg')
    print('texture', asset)


def model(asset, res='1k'):
    f = files(asset)
    out = f'{ROOT}/{asset}'
    os.makedirs(out, exist_ok=True)
    fbx = f['fbx'][res]['fbx']
    get(fbx['url'], f'{out}/{asset}.fbx')
    include = fbx['include']
    diffs = [k for k in include if '_diff_' in k]
    for d in diffs:
        base = d.split('/')[-1].replace('_diff_' + res + '.jpg', '')
        diff = get(include[d]['url'], f'{TMP}/{base}_diff.jpg')
        alpha_key = next((k for k in include if k.split('/')[-1].startswith(base + '_alpha')), None)
        img = Image.open(diff).convert('RGB')
        if alpha_key:
            a = Image.open(get(include[alpha_key]['url'], f'{TMP}/{base}_alpha.png')).convert('L').resize(img.size)
            img = Image.merge('RGBA', (*img.split(), a))
            img.save(f'{out}/{base}_rgba.png')
        else:
            img.save(f'{out}/{base}_diff.jpg', quality=92)
        # нормали — jpg из основного списка файлов (в include только exr)
        try:
            get(include[d]['url'].replace('_diff_', '_nor_gl_'), f'{out}/{base}_nor_gl.jpg')
        except Exception as e:
            print('  no normal for', base, e)
    print('model', asset, os.listdir(out))


texture('large_grey_tiles', '2k')
texture('leafy_grass', '2k')
for m in ('grass_medium_01', 'fern_02', 'rock_moss_set_01'):
    model(m)
