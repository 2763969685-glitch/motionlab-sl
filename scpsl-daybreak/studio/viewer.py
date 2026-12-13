"""Build a single file, locally playable companion. Requires ffmpeg with libvpx-vp9 and libopus."""
from pathlib import Path
import subprocess, base64, sys
root=Path(__file__).resolve().parent
def encode(name):return base64.b64encode((root/name).read_bytes()).decode('ascii')
def read(name):return (root/name).read_text(encoding='utf8')
def convert(*args):subprocess.run(['ffmpeg','-v','error','-nostdin','-y',*args],cwd=root,check=True)
if '--cached' not in sys.argv:
    convert('-ss','5.86','-i','Daybreak.mp4','-frames:v','1','-vf','scale=960:408','-q:v','2','cover.jpg')
    convert('-i','Daybreak.mp4','-vf','scale=960:408','-threads','6','-c:v','libvpx-vp9','-row-mt','1','-tile-columns','2','-crf','30','-b:v','1100k','-speed','4','-g','60','-c:a','libopus','-b:a','112k','player.webm')
text=read('viewer.html')
for key,val in dict(POSTER=encode('cover.jpg'),FILM=encode('player.webm'),BINARY=encode('../src/flight.bin'),
                    LICENSE=read('THREE-LICENSE.txt'),CLIENT=read('viewer.js'),ENGINE=read('engine.min.js')).items():
    assert text.count('@@'+key+'@@')==1
    text=text.replace('@@'+key+'@@',val)
(root/'Daybreak.html').write_text(text,encoding='utf8')
print('Offline viewer bytes',len(text.encode()))
