"""Build the standalone player or both release archives after compilation/render."""
import argparse
import base64
from pathlib import Path
import shutil
from zipfile import ZipFile, ZIP_DEFLATED, ZIP_STORED

root = Path(__file__).resolve().parent
out = root / 'release'
preview = root / 'preview'
page = out / '雾港-双片预览.html'
prefix = 'FogHarbor-1.2.0/'
out.mkdir(exist_ok=True)

def make_player():
    doc = (preview/'index.html').read_text(encoding='utf-8')
    key = '<script src="frames.js"></script>'
    if doc.count(key) != 1:
        raise RuntimeError('Missing frame data link')
    doc = doc.replace(key, '<script>' + (preview/'frames.js').read_text(encoding='utf-8') + '</script>')
    for name in ('studio.mp4', 'scene.mp4'):
        if doc.count('"'+name+'"') != 1:
            raise RuntimeError('Unexpected media reference '+name)
        encoded = base64.b64encode((preview/name).read_bytes()).decode('ascii')
        doc = doc.replace('"'+name+'"', '"data:video/mp4;base64,'+encoded+'"')
    page.write_text(doc, encoding='utf-8')

def release(full):
    kind = '完整版' if full else '插件版'
    dest = out / ('雾港-九尾狐-'+kind+'-SL14.2.9.zip')
    with ZipFile(dest, 'w', compression=ZIP_DEFLATED, compresslevel=6) as z:
        for f in ('插件说明.txt','config.yml','仓库研读与实现对应.md'):
            z.write(root/f, prefix+f)
        z.write(out/'TandemEntry.dll', prefix+'TandemEntry.dll')
        patterns = ['TandemEntry.csproj','src/*.cs','src/*.pcm','tests/*.cs','tests/*.csproj']
        if full:
            for movie in ('雾港-九尾狐指挥官.mp4','雾港-插件舞台预演.mp4'):
                z.write(out/movie,prefix+movie,compress_type=ZIP_STORED)
            z.write(page,prefix+page.name)
            z.write(root/'制作说明.txt',prefix+'制作说明.txt')
            patterns += ['film/*.mm','film/*.metal','film/*.h','film/*.sh',
                         'film/audio/*.wav','film/audio/*.py','film/simulator/*.cs',
                         'film/simulator/*.csproj','preview/build.py','package.py',
                         '制作说明.txt','插件说明.txt','config.yml','仓库研读与实现对应.md']
        for pattern in patterns:
            paths = sorted(root.glob(pattern))
            if not paths: raise FileNotFoundError(pattern)
            for p in paths:
                z.write(p, prefix+'source/'+p.relative_to(root).as_posix())
    with ZipFile(dest) as z:
        if z.testzip() or len(z.namelist())!=len(set(z.namelist())):
            raise RuntimeError('Corrupt zip: '+str(dest))
        print(dest.name, len(z.namelist()), dest.stat().st_size)

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--page', action='store_true', help='Only build the HTML preview')
    args = parser.parse_args()
    make_player()
    if not args.page:
        shutil.copyfile(root/'bin/Release/net48/TandemEntry.dll',out/'TandemEntry.dll')
        release(False)
        release(True)
