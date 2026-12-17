"""Generate the stereo industrial cue using original synthesized tones, impacts and filtered noise."""
import numpy as np, wave
from pathlib import Path
rng=np.random.default_rng(19)
rate=48000
t=np.arange(int(10.6*rate))/rate
s=np.zeros((len(t),2))
def bend(t,a,b):
    v=np.clip((t-a)/(b-a),0,1)
    return v*v*(3-2*v)
def tone(freq):return np.sin(np.asarray(freq)*2*np.pi*t) if np.isscalar(freq) else np.sin(np.cumsum(freq)*2*np.pi/rate)
def noise(p):
    f=np.fft.rfftfreq(len(t),1/rate)
    w=np.fft.rfft(rng.standard_normal(len(t)))
    h=np.fft.irfft(w*np.exp(-((f-p)/(.54*p))**2))
    return h/h.std()
def hit(tm,level):
    x=np.maximum(t-tm,0)
    return (t>=tm)*level*(np.exp(-4.1*x)*tone(42+91*np.exp(-24*x))+.34*noise(390)*np.exp(-12*x)+noise(3000)*.18*np.exp(-38*x))
for channel in range(2):
    w=.098*tone(36.71+.08*channel)+.061*tone(73.42+channel*.27)+.032*noise(103)
    w+=(.065*tone(584.7)+.042*tone(592.2))*(bend(t,.16,.22)-bend(t,.46,.59)+bend(t,.72,.78)-bend(t,.99,1.08))
    w+=hit(1.04,.37)+hit(1.255,.43)+hit(1.55,.58)+hit(2.91,.3)
    w+=(noise(980)*.054+noise(180)*.09+tone(245+.5*channel)*.032)*(bend(t,1.35,1.87)-bend(t,2.38,3.32))
    w+=(.1*tone(55.05)+.043*tone(109.8)+.052*tone(164.81+channel*.25)+.017*tone(220.3))*(bend(t,2,3.7)-bend(t,6.4,7.32))
    for point in [3.54,4.3,5.06,5.82,6.28]:
        w+=hit(point,.15)
    w+=(noise(660)*.042+noise(3200)*.018+tone(220+65*(t-4)**2)*.016)*(bend(t,5.6,7.35)-bend(t,7.36,7.44))
    w+=hit(7.39,.83)
    for i,f in enumerate([36.71,73.42,110,146.83,220,293.66,440,554.36,880.1]):
        w+=tone(f+channel*.19)*.21/(1+.42*i)*(bend(t,7.39,7.48)-bend(t,7.61,10.55))
    w+=noise(1800)*.041*(bend(t,7.35,7.48)-bend(t,7.49,9.4))
    s[:,channel]=w
for delay,amp in [(.19,.22),(.413,.18),(.73,.083)]:
    idx=int(delay*rate)
    s[idx:]+=s[:-idx,::-1]*amp
s=np.tanh(1.45*s)*.85*(bend(t,0,.14)-bend(t,9.65,10.58))[:,None]
Path('work').mkdir(exist_ok=True)
with wave.open('work/sound.wav','wb') as f:
    f.setnchannels(2);f.setsampwidth(2);f.setframerate(rate);f.writeframes((s*32760).astype('<i2').tobytes())

