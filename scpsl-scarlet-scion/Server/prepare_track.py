"""Package the owner's 120.8-second cue as one mono 10ms Opus frame per record."""
import hashlib, struct, subprocess, sys
from pathlib import Path

def packets(ogg):
    cursor = 0
    pending = bytearray()
    while cursor < len(ogg):
        assert ogg[cursor:cursor+4] == b'OggS'
        end = cursor+27+ogg[cursor+26]
        sizes = ogg[cursor+27:end]
        cursor = end
        for size in sizes:
            pending.extend(ogg[cursor:cursor+size])
            cursor += size
            if size != 255:
                yield bytes(pending)
                pending.clear()
    assert not pending and cursor == len(ogg)

def encode(source):
    ogg = subprocess.check_output(['ffmpeg','-nostdin','-v','error','-xerror','-ss','7.60',
        '-i',source,'-map','0:a:0','-af','aresample=48000,atrim=end_sample=5798400,asetpts=N/SR/TB,'
        'volume=-2dB,afade=t=in:d=0.15,afade=t=out:st=120.60:d=0.19',
        '-ac','1','-ar','48000','-c:a','libopus','-application','audio','-frame_duration','10',
        '-b:a','56000','-vbr','off','-f','ogg','pipe:1'])
    head,tags,*frames = packets(ogg)
    assert head[:8]==b'OpusHead' and head[9]==1 and tags[:8]==b'OpusTags'
    # libopus pads the last packet for the encoder lookahead. The fade ends first.
    assert len(frames) in (12080,12081)
    frames = frames[:12080]
    assert all(len(f)==70 and (f[0]&7)==0 and (f[0]>>3) in (0,4,8,12,14,18,22,26,30) for f in frames)
    data = b'SUN1'+struct.pack('<II',len(frames),70)+b''.join(frames)
    Path(__file__).with_name('Sun.opusframes').write_bytes(data)
    print(len(frames),'frames',len(data),'bytes',hashlib.sha256(data).hexdigest())

if __name__ == '__main__': encode(sys.argv[1])
