"""DAYBREAK 07 | Original electronic score and sound design.

Run with Python 3, NumPy and SciPy. No samples, MIDI files or network calls.
One 48 kHz clock drives the stereo video master and the mono LabAPI resource.
"""
from pathlib import Path
import wave

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt, resample_poly
from scipy.ndimage import uniform_filter1d, maximum_filter1d

STUDIO = Path(__file__).resolve().parent
SR, N = 48000, 864000
TAU = np.pi * 2
RNG = np.random.default_rng(7041702)
SCORE, FOLEY, PLATE, ROOM = [np.zeros((N, 2)) for _ in range(4)]


def clock(seconds):
    return np.arange(round(SR * seconds)) / SR


def ease(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def swell(t, a, r):
    return ease(t / a) * ease((t[-1] - t) / r)


def hz(n):
    return 440 * 2 ** ((n - 69) / 12)


def phase(f):
    return (TAU / SR) * np.cumsum(f)


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, (lo, hi), fs=SR, btype="band", output="sos"), x)


def air(t, lo, hi):
    out = band(RNG.normal(size=t.size), lo, hi)
    return out / (np.sqrt((out * out).mean()) + 1e-10)


def place(bus, start, sig, pan=0, send=0):
    """Constant-power pan. Keep very low notes centered for the mono fold."""
    i = round(start * SR)
    count = min(len(sig), N-i)
    if count <= 0:
        return
    angle = (np.asarray(pan) + 1) * (np.pi / 4)
    y = np.stack((sig * np.cos(angle), sig * np.sin(angle)), axis=1)[:count]
    bus[i:i+count] += y
    if send:
        wet = PLATE if bus is SCORE else ROOM
        wet[i:i+count] += y * send


def echo(x, seconds):
    n = int(seconds * SR)
    return np.pad(x[:-n], (n, 0))


def chamber(dry, seconds, predelay, brightness):
    """Two decorrelated late fields and asymmetric reflections, no sampled IR."""
    out = np.zeros_like(dry)
    t = clock(seconds)
    for c in (0, 1):
        diffuse = air(t, 210, brightness)
        detail = air(t, 1800, 9500) * np.exp(-4.5*t/seconds)
        impulse = (diffuse + .25*detail) * np.exp(-6.1*t/seconds) * ease(t/.043)
        impulse *= .82 / np.linalg.norm(impulse)
        for offset, level in ((.006, .29), (.021, .24), (.042, -.12), (.061, .11)):
            impulse[round(SR*(offset + RNG.uniform(-.003, .004)))] += level
        wet = fftconvolve(.71 * dry[:,c] + .29 * dry[:,1-c], impulse)[:N]
        out[:,c] = echo(wet, predelay)
    return out


def cushion(start, dur, chord, gain, attack=.42, tail=.72):
    """A small virtual string ensemble. Each section has its own position and drift."""
    t = clock(dur + tail)
    env = swell(t, attack, tail + .15)
    for k, note in enumerate(chord):
        f = hz(note)
        for j, cents in enumerate((-6, 0, 5.6)):
            drift = .00096*np.sin(TAU*RNG.uniform(.25, .59)*t + RNG.uniform(0, TAU))
            drift += .00078*np.sin(TAU*RNG.uniform(4.05, 4.9)*t) * ease(t/.55)
            drift -= .005*np.exp(-t/.044)
            p = phase(f * 2**(cents/1200) * (1+drift)) + RNG.random()*TAU
            y = np.sin(p) + .38*np.sin(2*p+.19) + .18*np.sin(3*p+.27)
            y += (.4+.6*env) * (.113*np.sin(4*p+.4) + .065*np.sin(5*p+.8) +
                                 .05*np.sin(6*p+.15) + .034*np.sin(8*p-.2))
            y *= 1 + .085*np.sin(TAU*RNG.uniform(.5,1.9)*t + RNG.uniform(0,TAU))
            pan = (j-1)*.56 + (.18 if k%2 else -.18)
            place(SCORE, start, gain * env * y / (2.35 * np.sqrt(len(chord))), pan, .41)


def foundation(start, length, key, strength):
    t = clock(length+.27)
    p = phase(hz(key) * (1 + .015*np.exp(-t/.042)))
    low = np.sin(p) + .51*np.sin(2*p+.21) + .22*np.sin(3*p-.15) + .10*np.sin(4*p+.33)
    env = swell(t, .071, .39) * (.81+.19*np.exp(-t/.41))
    place(SCORE, start, strength * env * low)


def chime(start, note, velocity, pan=0, decay=1.5):
    """Felt hammer, tuned glass and a quiet sympathetic double string."""
    t = clock(decay*2.65)
    f = hz(note)
    amp = (1-np.exp(-t/.005)) * ease((t[-1]-t)/.12)
    p = TAU * f * t + .045*np.sin(TAU*4.3*t)
    sig = (np.sin(p) + .31*np.sin(1.0027*p+.22)) * np.exp(-2.1*t/decay)
    for i, ratio in enumerate((2.004, 3.015, 4.08, 5.41)):
        sig += (0.4**(i+1)) * np.sin(p*ratio + .4*i) * np.exp(-(4+i*5)*t/decay)
    sig += .095*air(t, 1250, 5500)*np.exp(-t/.015)
    sig *= velocity*amp
    place(SCORE,start,sig,pan,.53)
    place(SCORE,start+.3625,sig*.145,-.54,.52)
    place(SCORE,start+.725,sig*.083,.64,.48)


def voice(start, note, length, level, pan=.04):
    """Breathy lead, two harmonics and a delayed narrow vibrato."""
    t = clock(length + .32)
    f = hz(note)
    p = phase(f * (1 - .009*np.exp(-t/.027) + .0027*ease(t/.38)*np.sin(TAU*4.55*t)))
    env = swell(t,.075,.37)
    x = np.sin(p)+.29*np.sin(2*p+.32)+.145*np.sin(3*p+.53)*env+.056*np.sin(4*p-.41)
    x += .025 * air(t, 1.9*f, 4.7*f)
    place(SCORE,start,x*env*level,pan,.46)


def thud(start, pitch, strength, bright=.21):
    t = clock(1.12)
    v = np.sin(phase(pitch + 97*np.exp(-t/.028) + 20*np.exp(-t/.14)))
    v = v*np.exp(-5.45*t) + bright*air(t,58,510)*np.exp(-17*t)
    v += bright*.25*air(t,1100,4900)*np.exp(-87*t)
    place(FOLEY,start,strength*v*swell(t,.004,.12),0,.35)


def latch(start, pitch, power, side):
    for offset, amp in ((0,1),(.026,.39),(.086,.21)):
        t = clock(.49)
        f = pitch * RNG.uniform(.97,1.03)
        x = .73*air(t,1150,9300)*np.exp(-143*t)
        x += 1.1*air(t,230,1050)*np.exp(-50*t)
        for k, ratio in enumerate((1,2.49,3.83,6.61,9.08)):
            x += .56*np.sin(TAU*f*ratio*t)*np.exp(-(15+4.5*k)*t)/(1+.61*k)
        place(FOLEY,start+offset,power*amp*x*swell(t,.0015,.052),side,.39)


def sweep(start, length, pitch, level, pan, down=False):
    t = clock(length)
    u = t/length
    f = pitch * (.19 + .81*np.sin(np.pi*u)**.65)
    if down:
        f *= 1.34-.74*u
    p = phase(f)
    shape = np.sin(np.pi*u)**.84
    x = np.sin(p)+.46*np.sin(2*p)+.2*np.sin(4*p)+.23*np.sin(6*p+.4)
    x *= .29 + .04*np.sin(.11*p)
    x += (.41*air(t,108,905)+.074*air(t,1280,4600))*(1+.12*np.sin(.33*p))
    place(FOLEY,start,level*x*shape,pan*(.3+.7*ease(u)),.28)


def doors(start, end, power, ground=False):
    dur = end-start
    latch(start-.056, 173 if ground else 267, power*.53, -.28)
    t = clock(dur)
    for side in (-1,1):
        sweep(start+.011*(side+1),dur, (160 if ground else 297)+side*7, power*.56, .79*side)
        hiss = .18*air(t,570,4200) + .058*air(t,2900,11900)
        place(FOLEY,start,power*hiss*swell(t,.029,.37)*np.exp(-1.8*t),.56*side,.51)
        latch(end-.026+side*.016,197+side*23,power*.38,side*.72)
    thud(end-.025, 59, .59*power)


def rush(start, duration, azimuth, power, peak=.6):
    t = clock(duration)
    u = t/duration
    envelope = ease(u/peak)*ease((1-u)/(1-peak))
    d = np.tanh((u-peak)*9)
    x = air(t,44,275)*.47 + air(t,295,1210)*.18 + air(t,1800,7800)*.057*envelope
    x += .22*np.sin(phase(139-56*d))*envelope
    place(FOLEY,start,power*x*envelope,azimuth*d,.26)


def drive(start, duration, power, landing=False):
    t = clock(duration)
    u = t/duration
    ramp = ease(u/.92)
    f = 127 - 88*ramp if landing else 37 + 128*ramp
    p = phase(f)
    x = np.sin(p)+.46*np.sin(2*p+.15)+.31*np.sin(3*p+.27)
    x += .086*np.sin(9*p+.2) + .029*np.sin(17*p-.06)
    x += air(t,35,292)*.53 * (1+.14*np.sin(.46*p))
    place(FOLEY,start,x*power*swell(t,.27,.44),0,.21)


def rain():
    t = clock(5.69)
    shape = swell(t,.73,.94)
    for side in (-1,1):
        noise = .69*air(t,330,2410) + .4*air(t,1780,7610) + .13*air(t,6100,13620)
        noise *= 1 + .112*np.sin(TAU*(.65+.04*side)*t)+.13*np.sin(TAU*.27*t+.6)
        for _ in range(700):
            freq = RNG.uniform(720,4310)
            life = RNG.uniform(.004,.023)
            age = clock(life*5)
            hit = .45*np.sin(TAU*freq*age*(1+.067*age/life))
            hit += RNG.normal(0,.69,age.size)
            hit *= np.exp(-age/life)*ease(age/.0008)*RNG.uniform(.35,1.76)
            loc = RNG.integers(0,t.size-age.size)
            noise[loc:loc+len(age)] += hit
        place(FOLEY,11.12,.018*noise*shape,.79*side,.14)
    # Individual droplets strike the canopy, then taper as the camera passes the gate.
    for i in range(34):
        onset = RNG.uniform(11.7,16.11)
        t = clock(.17)
        f = RNG.uniform(450,1850)
        x = np.sin(TAU*f*t*(1+.38*t))+.34*np.sin(TAU*2.39*f*t)+.25*air(t,1050,7600)
        x *= np.exp(-t/RNG.uniform(.012,.034))*swell(t,.0012,.019)
        place(FOLEY,onset,x*RNG.uniform(.017,.056),RNG.uniform(-.82,.82),.28)


def composition():
    # Four 1.45-second measures in orbit. The upper line recurs over the final D.
    for offset, dur, bass, harmony, power in [
        (0,1.77,35,[54,57,61,66],.070), (1.77,1.49,31,[55,59,62,69],.088),
        (3.26,1.44,33,[52,57,62,64,71],.104),
        (4.7,1.45,38,[50,57,61,64,66,69],.158),
        (6.15,1.45,31,[50,55,59,62,66,69],.146),
        (7.60,1.45,35,[54,57,62,64,66,73],.153),
        (9.05,1.45,33,[52,57,59,62,64,69],.142),
        (10.5,1.15,37,[52,57,61,64,69],.076),
        (11.65,1.49,31,[50,55,59,62,66],.098),
        (13.14,1.46,40,[52,55,59,62,66],.091),
        (14.60,1.45,33,[52,57,59,61,64],.112),
        (16.05,1.72,38,[50,57,62,64,66,69,74],.143),
    ]:
        cushion(max(0,offset-.185), dur+.21, harmony, power)
        foundation(offset,dur,bass,power*1.26)
    for onset, note, velocity in [
        (.27,66,.043),(.91,69,.039),(1.67,73,.046),(2.57,71,.048),(3.26,69,.051),
        (4.695,74,.127),(5.42,76,.069),(5.78,78,.081),
        (6.16,81,.108),(6.88,78,.085),(7.245,76,.059),
        (7.59,74,.095),(8.312,69,.071),(8.69,73,.071),
        (9.06,76,.096),(9.78,74,.073),(10.122,73,.071),
        (11.72,71,.063),(12.42,69,.058),(13.15,66,.074),
        (13.85,64,.055),(14.62,69,.071),(15.33,73,.082),(15.7,76,.064),
        (16.06,74,.123),(16.79,81,.052),(17.12,86,.027),
    ]:
        chime(onset,note,velocity,RNG.uniform(-.27,.27))
    for start, note, length, level in [
        (4.68,62,.69,.122),(5.39,64,.34,.084),(5.75,66,.36,.101),
        (6.12,69,.69,.105),(6.84,66,.38,.095),(7.21,64,.36,.083),
        (7.57,62,.71,.111),(8.30,57,.35,.081),(8.66,61,.35,.086),
        (9.02,64,.73,.092),(9.75,62,.34,.08),(10.11,61,.32,.068),
        (14.59,57,.7,.062),(15.31,61,.36,.074),(15.68,64,.33,.082),
        (16.03,62,1.38,.124),
    ]:
        voice(start,note,length,level)
    for bar, notes in enumerate(((50,57,64,69),(55,59,62,66),(54,57,62,66),(52,57,59,64))):
        for k, note in enumerate((*notes, notes[0]+12, notes[1]+12, notes[2], notes[1])):
            chime(4.7+1.45*bar+.18125*k,note,.039 if k%4==0 else .021,(-1)**k*.33,.49)
    for a in (4.7,6.15,7.6,9.05,16.05):
        thud(a,54,.118,.09)


def effects():
    t = clock(4.4)
    cabin = .022*air(t,61,359) + .006*air(t,905,1550) + .023*np.sin(TAU*61.735*t)
    place(FOLEY,0,cabin*swell(t,.095,.68))
    latch(.18,269,.17,-.28)
    latch(.255,295,.082,.32)
    sweep(.34,1.41,219,.125,.22)
    for i in range(7):
        x = np.arccos(1-2*((i+.5)/7))/np.pi
        latch(.36+x*1.35,430+32*i,.037+i*.002,(-1)**i*.42)
    for i, note in enumerate((83,83,90)):
        t = clock(.23 if i<2 else .34)
        p = TAU*hz(note)*t
        y = (.071*np.sin(p)+.016*np.sin(2*p))*swell(t,.008,.15)*np.exp(-6.5*t)
        place(FOLEY,.38+i*.565,y,0,.45)
    thud(1.696,62,.195)
    doors(1.835,3.171,.21)
    drive(2.74,2.27,.124)
    thud(3.29,42,.36,.16)
    rush(3.52,.98,-.82,.194,.77)
    rush(3.97,1.25,.87,.218,.59)
    rush(5.95,2.06,.88,.054,.51)
    rush(8.24,1.95,-.68,.055,.52)
    rush(9.71,2.10,-.39,.173,.69)
    rush(10.37,1.65,.72,.183,.48)
    thud(11.17,43,.155,.11)
    drive(11.13,3.81,.093,True)
    rain()
    thud(14.405,48,.314,.29)
    latch(14.434,177,.146,-.32)
    latch(14.504,224,.104,.37)
    doors(14.69,16.18,.16,True)
    for i, at in enumerate((15.7,16.16,16.61,17.06,17.48)):
        t = clock(.21)
        y = .069*air(t,70,319)*np.exp(-26*t)+.025*air(t,985,5900)*np.exp(-33*t)
        place(FOLEY,at,y*swell(t,.007,.05),(-1)**i*.22,.41)


def master():
    music = SCORE + chamber(PLATE, 3.5, .039, 5500)
    fx = FOLEY + chamber(ROOM, .89, .014, 4700)
    mix = music + fx
    for channel in range(2):
        mix[:,channel] = band(mix[:,channel], 29, 16600)
    # The linked compressor and peak guard preserve inter-channel balance.
    mean_power = np.mean(mix**2,axis=1)
    slow = np.sqrt(np.maximum(uniform_filter1d(mean_power, int(.31*SR)),1e-12))
    mix *= (1+(slow/.164)**3)[:,None]**(-.11)
    mix *= .132 / np.sqrt(np.mean(mix**2))
    window = maximum_filter1d(abs(mix).max(axis=1), round(.094*SR))
    control = uniform_filter1d(np.minimum(1,.785/np.maximum(.001,window)), round(.072*SR))
    mix *= control[:,None]
    t = clock(18)
    mix *= (ease(t/.065)*ease((17.995-t)/.47))[:,None]
    mono = mix.mean(axis=1)
    assert np.isfinite(mix).all() and len(mono)==864000
    for name, array in (("stereo",mix), ("mono",mono)):
        peak = max(np.max(np.abs(resample_poly(y,4,1))) for y in np.atleast_2d(array.T))
        rms = np.sqrt(np.mean(array**2))
        print(f"{name}: {len(array)} frames, rms={20*np.log10(rms):.2f} dBFS, x4 peak={20*np.log10(peak):.2f} dBTP")
        assert peak < .89
    encode = lambda x: np.rint(x*32767).astype("<i2").tobytes()
    with wave.open(str(STUDIO/"score.wav"),"wb") as f:
        f.setnchannels(2)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes(encode(mix))
    out = STUDIO.parent/"src"/"score.pcm"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(encode(mono))
    assert out.stat().st_size == 1728000


if __name__ == "__main__":
    composition()
    effects()
    master()
