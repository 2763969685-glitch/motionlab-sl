#!/usr/bin/env python3
"""队长视角 · CAPTAIN   |   Original score and effects, all synthesized offline.
Python 3.11, numpy 1.26, scipy 1.17. Run python3 score.py next to this file.
Pass --stems to keep the six mix groups as 32-bit floating point WAVs for editing.
Every cue, including the final impulse-response tail, ends in a 21.5 s master.
"""
from pathlib import Path
import sys
import numpy as np
from scipy import signal, ndimage
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parent
R = 48000
DURATION = 21.5
TAU = np.pi * 2
rng = np.random.default_rng(820314)
n = round(R*DURATION)
T = np.arange(n)/R

def timeline(d):
    return np.arange(round(d*R)) / R

def env(t, *xy):
    return np.interp(t, xy[::2], xy[1::2])

def bl(t, attack, release, d=None):
    d = t[-1] if d is None else d
    return np.minimum(np.clip(t/attack,0,1),np.clip((d-t)/release,0,1))

def hz(note):
    return 440 * 2**((note-69)/12)

def phase(f,t,init=0):
    if np.ndim(f) == 0:
        return TAU*f*t+init
    return (TAU/R)*np.cumsum(f)+init

def filt(x, a, b=None, order=2):
    if a and b:
        mode = 'bandpass'
        cutoff = (a,b)
    else:
        mode = 'lowpass' if b else 'highpass'
        cutoff = a or b
    return signal.sosfilt(signal.butter(order, cutoff, mode,fs=R,output='sos'),x,axis=0)

def noise(t, a=0, b=0):
    v = rng.standard_normal(len(t))
    if a or b: v=filt(v,a,b)
    return v/max(np.std(v),1e-7)

def rands(t,rate):
    count=round(rate*t[-1])+3
    xx=np.linspace(0,t[-1],count)
    return np.interp(t,xx,rng.uniform(-1,1,count))

def stereo():
    return np.zeros((n,2))

music,foley,sky,drive,hall,room=[stereo() for _ in range(6)]

def put(bus,start,x,pan=0,send=0,amb=0):
    k=round(start*R)
    bottom=max(0,-k)
    top=min(len(x),n-k)
    sl=slice(k+bottom,k+top)
    if top<=bottom: return
    if np.ndim(pan)>0: pan=pan[bottom:top]
    theta=(pan+1)*(np.pi/4)
    lr=np.column_stack((x[bottom:top]*np.cos(theta),x[bottom:top]*np.sin(theta)))
    bus[sl]+=lr
    if send: hall[sl]+=lr*send
    if amb: room[sl]+=lr*amb

def modulated_noise(bus,start,d,spec,levels,gain,pan0=0,pan1=None,send=0,amb=0,scatter=.10,rate=8):
    """Independent coloured bands, with slow random movement to avoid a static hiss."""
    t=timeline(d)
    pos=pan0 if pan1 is None else pan0+(pan1-pan0)*t/d
    x=np.zeros(len(t))
    for a,b,g in spec:
        x+=g*noise(t,a,b)*(1+scatter*rands(t,rate))
    x*=env(t,*levels)*gain*bl(t,.001,.013)
    put(bus,start,x,pos,send,amb)

def alloy(bus,start,f,gain,pan=0,length=.45,tone=.7,amb=.28,send=.05):
    t=timeline(length)
    x=np.zeros_like(t)
    r=rng.uniform(.98,1.02)
    for i,(p,w) in enumerate([(1,.9),(1.28,.45),(1.99,.64),(2.82,.5),(3.91,.45),(5.13,.3),(6.61,.17),(9.2,.09)]):
        if p*f>14000: continue
        x+=w*np.sin(TAU*f*r*p*t+rng.uniform(-2,2))*np.exp(-t*(6+1.1*i)/length)
    x=tone*x+(.59*noise(t,600,4900)+.61*noise(t,120,600))*np.exp(-t/.019)
    put(bus,start,gain*bl(t,.0006,.018)*x,pan,send,amb)

def sub(start,note,d,gain,amp=None,pluck=.0,drop=.0):
    t=timeline(d)
    f=hz(note)
    p=phase(f*(1+pluck*np.exp(-t/.028)-drop*t/d),t)
    x=np.sin(p)+.41*np.sin(2*p+.06)+.18*np.sin(3*p+.23)+.096*np.sin(5*p)
    x=np.tanh(x*1.2)
    if amp: x*=env(t,*amp)
    put(drive,start,x*gain*bl(t,.008,min(d*.55,.2)))

def keys(start,note,gain,pan=0,d=3.6,mute=.0,echo=False):
    """Felted metal strings with staggered duplex partials, a hammer and key return."""
    t=timeline(d)
    f=hz(note)
    x=np.zeros_like(t)
    for partial,amp,life in [(1,1,1.25),(2,.47,.83),(3,.25,.76),(4,.17,.56),(5,.12,.33),
                              (6,.08,.39),(7,.065,.25),(8,.034,.23),(10,.035,.12),(12,.021,.11)]:
        if partial*f>14500: continue
        freq=f*partial*(1+partial**2*.000093)
        p=TAU*freq*t+rng.uniform(-2,2)
        x+=amp*(np.sin(p)+.43*np.sin(p*1.00137+.37))*np.exp(-t*(1+mute*3)/life)
    x+=noise(t,1400,4300)*.25*np.exp(-t/.012)+.33*noise(t,120,500)*np.exp(-t/.022)
    x*=gain*bl(t,.0025,.28)
    put(music,start,x,pan,.61,.12)
    if echo:
        put(music,start+.394,x*.23,-pan*.85,.85)
        put(music,start+.793,x*.114,pan*.85,.8)

def ensemble(start,d,notes,gain,amp,cut=3800,voices=4,brightness=1.0):
    """Bowed, gently unstable oscillators, with bow noise and a narrow midrange formant."""
    t=timeline(d)
    gaincurve=gain*env(t,*amp)*bl(t,.025,.16)
    for i,key in enumerate(notes):
        f=hz(key)
        for j in range(voices):
            pan=((-1)**j)*(.32+.5*rng.random())
            drift=.00095*rands(t,3)+rng.uniform(-.0041,.0041)
            vibrato=(.0017+rng.uniform(-.0007,.0007))*np.sin(TAU*rng.uniform(4.5,5.8)*t+rng.random()*TAU)
            p=phase(f*(1+drift+vibrato-.015*np.exp(-t/.07)),t,rng.random()*TAU)
            saw=(p/np.pi)%2-1
            # A slightly skewed wave with a gently rounded edge.
            v=saw-.4*saw**3
            growl=filt(v,380,1800)*.5
            soft=filt(v,0,min(cut,f*3.5))
            v=filt(v,110,cut,3)
            x=soft*.58+brightness*(v*.46+growl*.4)+.014*noise(t,1600,5200)
            x*=gaincurve*(1+.18*rands(t,4))/np.sqrt(len(notes)*voices)
            put(music,start+rng.uniform(-.021,.021),x,pan,.55)

def horn(start,d,note,gain,pan=0,soft=0,fall=0):
    """Resonant, slow attack brass. The upper band opens as the note swells."""
    t=timeline(d)
    f=hz(note)
    a=env(t,0,0,.038,.38,.091,.82,min(.195,.40*d),1,d*.67,.82,d*.92,.5,d,0)
    for j in range(3):
        v=rng.uniform(-.0031,.0031)+rands(t,4)*.0015
        pitch=f*(1+v+.0019*np.sin(TAU*4.9*t)-.048*np.exp(-t/.045)-fall*(t/d)**3)
        p=phase(pitch,t,rng.uniform(-1,1))
        # Non-linear exciting pressure, plus the instrument body resonances.
        q=np.sin(p+.59*a*np.sin(p+.1))
        rough=np.tanh(2.5*(q+.33*np.sin(2*p+.2))+.02*noise(t,150,800))
        x=.65*q+.40*rough+.41*filt(rough,410,1050)+.19*filt(rough,1150,2650)
        x+=.077*filt((p/np.pi)%2-1,400,2900)
        if soft: x=filt(x,0,soft)
        x*=gain*a*(1+.026*rands(t,25))/2.1
        put(music,start+rng.uniform(-.007,.008),x,np.clip(pan+(j-1)*.25,-.9,.9),.56,.075)

def shortbow(start,note,d,gain,pan=0):
    t=timeline(d)
    f=hz(note)
    p=phase(f*(1+.022*np.exp(-t/.047)+rands(t,7)*.002),t)
    x=np.sin(p)+.55*np.sin(2*p+.3)+.27*np.sin(3*p+.5)
    pointed=filt((p/np.pi)%2-1,230,3300)+.18*noise(t,1100,4500)
    x=x+.55*pointed*np.exp(-t/.067)+.23*pointed
    x*=gain*env(t,0,0,.018,.73,.044,1,d*.47,.63,d*.84,.1,d,0)
    put(music,start,x,pan,.26,.17)

def drum(start,gain,base=58,pan=0,kind='low'):
    """Hand-tuned drumhead, shell resonances and stick layers."""
    length={'low':1.15,'high':.78,'crack':.52,'kick':.41}[kind]
    t=timeline(length)
    fl=1+(.59 if kind!='kick' else 1.15)*np.exp(-t/.024)+1.44*np.exp(-t/.004)
    p=phase(base*fl,t)
    x=np.zeros_like(t)
    for i,(ratio,g) in enumerate([(1,1),(1.51,.25),(2.06,.345),(2.72,.21),(3.18,.16),(4.38,.09)]):
        x+=g*np.sin(p*ratio+.15*i)*np.exp(-t*(5+i*2)/length)
    x+=.50*noise(t,200,630)*np.exp(-t/.042)+.24*noise(t,1800,6400)*np.exp(-t/.017)
    if kind=='crack':
        x+=.87*noise(t,850,7100)*np.exp(-t/.059)+.68*noise(t,350,1550)*np.exp(-t/.084)
    if kind=='high':
        x+=.32*noise(t,780,3400)*np.exp(-t/.049)
    if kind in ('kick','low'):
        x+=.45*np.sin(3.015*p)*np.exp(-t/.058)+.18*noise(t,720,2600)*np.exp(-t/.011)
    x=gain*np.tanh(1.41*x)*bl(t,.0009,.035)
    put(drive,start,x,pan,.31 if kind!='kick' else .045,.26)

def impact(start,gain):
    drum(start,gain*1.16,46,0,'low')
    drum(start+.014,.83*gain,79,-.23,'high')
    drum(start+.034,.48*gain,121,.31,'high')
    for p in [-.7,.7]:
        modulated_noise(drive,start,1.65,[(130,800,.62),(1100,7500,.36),(7000,14500,.33)],
                        (0,0,.005,1,.063,.55,.3,.19,.82,.075,1.65,0),.4*gain,p,send=.51)
    alloy(drive,start+.009,235,.31*gain,-.21,1.5,.53,.22,.36)
    t=timeline(.46)
    p=phase(42+76*np.exp(-t/.068),t)
    put(drive,start,gain*.69*(np.sin(p)+.62*np.sin(p*2.03))*np.exp(-t/.12)*bl(t,.003,.07),0,.18)

def swell(start,d,gain,glitter=.4):
    for pan in [-1,1]:
        modulated_noise(sky,start,d,[(90,470,.63),(950,3200,.38),(4600,13000,glitter)],
                         (0,0,.33*d,.106,.61*d,.33,.85*d,.7,d-.029,1,d,0),gain,pan*.12,pan*.89,.1)
        t=timeline(d)
        p=phase(hz(50)*(1+.005*pan)*2**(1.65*(t/d)-1.65),t)
        x=(.46*np.sin(p)+.19*np.sin(2*p)+.08*np.sin(4*p))*bl(t,d,.045)
        put(sky,start,x*gain,pan*.34,.14)

def composition():
    # Overcast. The piano's leap from A to D returns at the green light.
    ensemble(-.9,3.94,[50,57,62,65,76],.162,(0,0,.82,.73,1.4,.52,2.55,.84,3.76,1,3.94,0),2550,3,.7)
    keys(.053,69,.075,-.21,2.1,.12)
    keys(.56,74,.103,.12,2.85,.13,True)
    keys(1.49,76,.066,.32,1.38,.18)
    keys(2.395,77,.074,.17,1.31,.18)
    impact(.436,.097)
    sub(.816,26,2.15,.143,(0,1,.45,.8,1.2,.57,2.12,.95),.28,.02)
    horn(.826,2.19,38,.095,-.12,1040,.031)
    horn(1.17,1.79,45,.067,.28,940,.016)
    swell(1.97,1.02,.064,.13)

    # A muted interior. Leave room around each latch and footstep.
    drum(3.012,.23,56,0,'kick')
    sub(3.014,26,1.58,.165,(0,1,.32,.55,1.16,.18,1.58,.53),.6)
    for k,(start,root,chord) in enumerate([(3.06,38,[50,57,65,69]),(4.69,34,[50,53,57,62]),(6.29,31,[43,50,58,65,69])]):
        ensemble(start-.08,1.98,chord,.113+.018*k,(0,0,.24,.39,.83,.56,1.46,1,1.98,0),1950,3,.58)
        if k!=0: sub(start,root,1.6,.18,(0,.5,.21,1,.76,.48,1.42,.71),.035)
        for j in range(4):
            shortbow(start+j*.4,root+(12 if j==3 else 0),.31,.061 if j%2==0 else .041,-.26 if j%2 else .16)
    for start,key,g,p in [(3.24,69,.078,-.21),(3.882,74,.118,-.06),(4.726,72,.101,.18),(5.878,69,.074,-.22),
                         (6.315,67,.11,.16),(7.076,65,.082,-.25),(7.47,64,.06,.22)]:
        keys(start,key,g,p,2.72,.15,True)
    drum(4.733,.184,76,-.19)
    drum(6.315,.19,60,.17)
    drum(7.507,.151,114,-.27,'high')
    swell(6.82,1.079,.065,.19)

    # Three measures at 150 BPM. The camera travels against the movement of the team.
    for bar,(root,chord,arp) in enumerate([
        (26,[50,53,57,64,69],[50,57,62,57,53,57,64,65]),
        (22,[46,53,57,62,65],[46,53,62,57,50,53,62,65]),
        (24,[48,55,60,64,67],[48,55,60,64,55,60,64,67])]):
        st=7.9+1.6*bar
        ensemble(st-.07,1.78,chord,.142+.035*bar,(0,0,.19,.58,.76,.65,1.42,1,1.78,0),3400,4,.78)
        sub(st,root,1.58,.23,(0,.73,.155,.92,.57,.5,.61,.94,.84,.64,1.2,.77,1.55,.5),.2)
        horn(st,.74,root+12,.083+.012*bar,-.19,1220)
        for i,note in enumerate(arp):
            b=st+i*.2+rng.uniform(-.005,.005)
            accents=[1,.51,.64,.9,.73,.54,.85,.72]
            shortbow(b,note,.222,.114*accents[i],-.33+.23*(i%3))
            if i%2==0 or i==3:
                shortbow(b+.013,root+12,.247,.131*accents[i],.24)
            if (bar>0 and i%2) or i==6:
                keys(b,note+12,.031,.36,.74,.82)
        drum(st,.313,52,0,'kick')
        drum(st+.583,.162,91,-.29,'high')
        drum(st+.794,.161,163,.17,'crack')
        drum(st+.812,.15,67,-.15)
        drum(st+1.202,.217,53,0,'kick')
        if bar==2:
            drum(st+1.385,.126,104,.32,'high')
            drum(st+1.493,.105,128,-.29,'high')
    for st,note in [(7.901,62),(8.514,69),(9.53,65),(10.287,62),(11.125,64),(11.905,67)]:
        keys(st,note,.083,rng.uniform(-.33,.33),1.8,.22,True)
    swell(11.49,1.21,.078,.35)

    # Drop into a held breath under the signal. The last chord is deliberately suspended.
    sub(12.702,33,.93,.145,None,.38,.4)
    drum(12.704,.154,61,-.14,'kick')
    keys(12.784,69,.101,-.19,2.97,.14,True)
    keys(13.608,81,.051,.34,2.17,.09,True)
    ensemble(12.83,1.495,[57,62,64,69],.146,(0,0,.4,.12,1.03,.39,1.41,1,1.495,0),3400,4)
    swell(13.31,.943,.085,.39)
    drum(13.984,.119,97,.34,'high')
    drum(14.094,.112,119,-.17,'high')

    # The same theme, doubled in octaves. The second measure is cut short by the pull out.
    for bar,(st,root,chord,d) in enumerate([
        (14.37,22,[46,53,57,62,65,69,74],1.79),
        (16.1,24,[48,55,60,64,67,72,76],1.51),
        (18.36,26,[50,57,62,65,69,74,76],2.98)]):
        impact(st,.405 if bar!=1 else .275)
        sub(st,root,d,.341,(0,1,.22,.93,.68,.64,.84,.9,d-.27,.7,d,0),.15)
        ensemble(st-.062,d+.09,chord,.294,(0,0,.11,.83,.53,.66,d*.72,1,d+.09,0),5100,5,1.13)
        horn(st,d,root+12,.169,-.17,2480,.012)
        horn(st+.03,d-.04,root+19,.104,.24,3020,.009)
        horn(st+.016,d-.04,root+24,.079,-.39,3170,.006)
        for j in range(6 if bar==1 else 8):
            if bar==2 and j>3: break
            b=st+j*.2125
            shortbow(b,root+12+[0,12,7,12,0,7,12,19][j],.257,.094 if j%2==0 else .065,.21)
            shortbow(b+.013,root+24+[0,7,12,7,0,12,7,12][j],.22,.058,-.32)
        if bar!=2:
            drum(st+.631,.207,64,.22)
            drum(st+.847,.212,149,-.21,'crack')
            drum(st+.864,.162,95,.28,'high')
            drum(st+1.268,.222,49,0,'kick')
    for st,key,d,g in [(14.371,74,.823,.167),(15.245,76,.398,.113),(15.658,77,.444,.136),
                       (16.085,76,.84,.16),(16.954,72,.615,.137),(18.366,74,2.61,.151)]:
        horn(st,d,key-12,g,-.09,2850)
        horn(st+.032,d-.03,key-24,g*.54,.28,2100)
        keys(st+.009,key,g*.82,.16,2.42,.05,True)
        keys(st+.019,key-12,g*.45,-.23,1.89,.04)
    swell(17.297,.989,.136,.49)
    drum(19.397,.154,79,-.2)
    keys(19.426,69,.089,-.17,2.085,.19)
    keys(19.831,76,.054,.19,1.61,.36)
    keys(20.252,74,.115,-.06,1.31,.04)
    sub(20.245,26,1.21,.185,None,.12,.17)

def flyby(start,d,peak,pan_a,pan_b,gain,pitch):
    """Pitched blade pass, air displacement and the delayed broadband shock."""
    t=timeline(d)
    z=(t-peak)
    envelope=(1/(1+(z/.19)**2))**.66
    envelope*=bl(t,.16,.22)
    pos=pan_a+(pan_b-pan_a)*(.5+.5*np.tanh(z/.135))
    doppler=1-.31*np.tanh(z/.099)
    p=phase(pitch*doppler*(1+.012*rands(t,12)),t)
    body=.42*np.sin(p)+.29*np.sin(2*p+.22)+.21*np.sin(3*p)+.32*noise(t,38,188)
    x=body+(.35*noise(t,170,1300)+.14*noise(t,1200,6100))*(1+.2*rands(t,31))
    x+=.14*np.sin(10.33*p+.16*np.sin(2*p))+.058*np.sin(15.42*p)
    put(sky,start,gain*x*envelope,pos,.14)
    modulated_noise(sky,start+peak-.055,.65,[(36,170,.71),(190,900,.43),(1200,5500,.29)],
                    (0,0,.045,.83,.12,1,.293,.4,.65,0),gain*.53,pan_b*.63,pan_b,.21)
    sub(start+peak-.033,30,.49,gain*.46,None,.97,.31)

def air():
    flyby(-.431,1.16,.521,.63,-.99,.368,114.3)
    flyby(-.242,1.167,.592,-.53,.98,.392,139.5)
    for p in [-.85,.85]:
        modulated_noise(sky,-.19,3.205,[(48,150,.47),(210,700,.32),(1300,5800,.12),(7200,14500,.066)],
                         (0,.53,.83,.63,1.57,.5,2.54,.78,3.14,1,3.205,0),.19,p,scatter=.22,rate=5)
    # Transport approaching head-on. Two engine banks, nearly synchronized.
    t=timeline(2.43)
    for j,pan in enumerate([-.21,.19]):
        speed=80.6*(1+.018*j+.081*t-.08*np.tanh((t-2.29)/.08)+.003*rands(t,18))
        p=phase(speed,t)
        blade=(.47+.25*np.sin(p*.25)+.2*np.sin(p))
        x=.68*np.sin(p)+.32*np.sin(2*p)+.15*np.sin(3*p)+.057*np.sin(14*p)+.03*np.sin(19*p)
        x+=blade*(.49*noise(t,31,145)+.43*noise(t,270,1260)+.21*noise(t,1300,4350))
        x*=env(t,0,0,.39,.11,1.45,.25,1.91,.43,2.185,.64,2.357,1,2.43,0)
        put(sky,.59,.315*x,pan*(1+3*t/2.43),.045)
    modulated_noise(sky,2.66,.397,[(50,190,.89),(205,850,.67),(2800,8400,.32)],
                    (0,0,.184,.35,.274,1,.331,.71,.36,.07,.397,0),.246,.08,-.31,.045)
    # Enclosed cabin. Fuselage flex and a pulsing filtered turbine note.
    t=timeline(14.79)
    for j,pan in enumerate([-.59,.59]):
        p=phase((73.71+j*.49)*(1+.003*rands(t,4)),t)
        chug=.86+.15*np.sin(p/4)+.091*np.sin(p/6.15)
        x=.71*np.sin(p)+.24*np.sin(1.987*p)+.13*np.sin(3*p+.48)+.11*np.sin(4.009*p)
        x+=noise(t,40,200)*.4+noise(t,230,740)*.16+noise(t,1280,4650)*.045
        x*=chug*env(t,0,0,.055,.95,1.96,.69,4.5,.57,8,.61,9.7,.5,10,.39,11.47,.47,14.43,.69,14.79,0)
        put(sky,2.984,x*.125,pan,0,.1)
    # Wind spilling into the interior and receding when the camera turns around.
    for p in [-.86,.86]:
        modulated_noise(sky,4.936,12.75,[(43,160,.66),(175,585,.39),(560,2200,.255),(2100,8500,.125)],
                       (0,0,.37,.14,1.21,.35,2.11,1,2.8,.7,3.16,.37,5,.24,7.6,.35,7.95,.18,9.4,.33,11.95,.46,12.75,0),
                       .175,p,p*.7,0,.13,.28,9)
    flyby(17.188,1.513,.674,-.29,.66,.36,94)
    for p in [-.89,.89]:
        modulated_noise(sky,17.46,4.077,[(44,144,.54),(220,720,.37),(1430,5500,.29),(6900,14500,.15)],
                        (0,0,.53,.88,.79,1,1.02,.61,1.39,.56,2.09,.47,3.54,.29,4.077,0),.205,p*.15,p,.19)
    t=timeline(3.1)
    for j,pan in enumerate([-.56,.56]):
        p=phase((92.1+.56*j)*(1+.29*np.exp(-t/.22)+rands(t,16)*.004),t)
        x=.53*np.sin(p)+.35*np.sin(2*p)+.087*np.sin(7.14*p)+.069*np.sin(11.37*p)
        x+=noise(t,55,210)*(.6+.22*np.sin(p*.25))
        put(sky,18.4,x*.105*bl(t,.14,.9),pan,.081)

def boot(start,gain,pan):
    d=.34
    t=timeline(d)
    p=phase((79+rng.uniform(-8,8))*(1+.67*np.exp(-t/.015)),t)
    x=np.sin(p)*np.exp(-t/.054)+.4*np.sin(p*1.48)*np.exp(-t/.077)
    x+=.62*noise(t,140,680)*np.exp(-t/.047)+.53*noise(t,660,2650)*np.exp(-t/.018)
    x+=.34*noise(t,2200,7200)*np.exp(-t/.022)
    x=np.tanh(1.36*x)*bl(t,.001,.02)
    put(foley,start,gain*x,pan,.064,.34)
    alloy(foley,start+.005,215,.23*gain,pan,.39,.43,.43)
    alloy(foley,start+.066,305,.19*gain,pan,.234,.37,.31)
    # Leather flex, webbing and the paired metallic tick of a loose strap.
    modulated_noise(foley,start-.191,.367,[(390,910,.59),(1400,5100,.65),(6100,13400,.44)],
                    (0,0,.073,.34,.148,.94,.182,.37,.24,.6,.367,0),.138*gain,pan*.71,pan,amb=.28,scatter=.43,rate=61)
    alloy(foley,start+.104,905,.094*gain,pan,.185,.76,.36)
    alloy(foley,start+.131,1334,.081*gain,pan,.119,.83,.24)

def signal_lamp(start,f,gain):
    t=timeline(.192)
    p=phase(f,t)
    x=np.sin(p)+.21*np.sin(2*p)+.14*np.sin(3*p)
    put(foley,start,x*bl(t,.005,.079)*gain,.39,.27,.24)

def hardware():
    alloy(foley,3.051,144,.118,-.21,.735,.44,.58)
    alloy(foley,3.132,351,.067,-.27,.43,.38,.39)
    # Unloading the two locks.
    for k,pan in enumerate([-.61,.65]):
        st=4.577+.173*k
        alloy(foley,st,621,.069,pan,.25,.87,.44)
        alloy(foley,st+.039,205,.108,pan,.59,.59,.48)
        alloy(foley,st+.095,148,.132,pan,.64,.62,.44)
        modulated_noise(foley,st+.062,.74,[(440,1680,.35),(1640,6400,.44),(5500,14800,.52)],
                       (0,0,.025,.98,.089,.84,.406,.29,.74,0),.056,pan,pan*.57,amb=.34)
    # Opening ramp. A slightly uneven pump note and decreasing hydraulic pressure.
    t=timeline(2.707)
    f=131*(1-.315*np.exp(-t/.125)+.069*rands(t,2.7)-.18*(t/2.707)**3)
    p=phase(f,t)
    x=.54*np.sin(p)+.165*np.sin(2*p)+.28*np.sin(3*p+.19)+.18*np.sin(6.01*p)
    x+=.106*np.sin(7.79*p+.2*np.sin(3*p))+.33*noise(t,85,470)+.116*noise(t,1300,3400)
    x*=env(t,0,0,.109,.93,.34,.77,1.28,.69,1.86,.52,2.43,.39,2.707,0)
    put(foley,4.889,x*.149,-.58+.89*t/2.707,.06,.39)
    for j in range(15):
        alloy(foley,4.883+.132*j+.00365*j*j,180+rng.uniform(-8,8),rng.uniform(.019,.047),-.57+.97*j/15,.27,.49,.42)
    alloy(foley,7.485,137,.126,.29,.65,.52,.48)
    alloy(foley,7.55,253,.098,.38,.54,.44,.55)
    for st in [7.782,10.521,11.73,13.255,15.704,16.533]:
        p=rng.uniform(-.76,.76)
        modulated_noise(foley,st-.181,.401,[(150,495,.63),(650,2150,.55),(3900,9900,.29)],
                         (0,0,.131,.57,.216,1,.244,.65,.401,0),.069,p,-p,0,.29,.27,24)
    # An uneven gait in two planes of depth, stronger as each person passes.
    for st,g,p in [(8.06,.213,-.32),(8.428,.264,.27),(8.845,.306,-.19),(9.304,.151,-.36),(9.589,.19,.46),
                   (10.047,.191,.61),(10.51,.2,-.57),(10.962,.153,-.37),(11.367,.192,.05),(11.82,.223,.15),
                   (12.277,.211,.25),(12.773,.145,.27),(13.514,.198,-.34),(13.847,.186,.48),(14.381,.204,-.12),
                   (14.722,.127,.65),(15.321,.099,-.75),(16.264,.128,.24)]:
        boot(st,g,p)
    for st,p in [(8.526,-.41),(9.101,.35),(10.765,.56),(11.583,-.36),(12.398,.19),(13.959,.37),(16.06,-.37)]:
        alloy(foley,st,594,.059,p,.34,.58,.37)
        alloy(foley,st+.053,1106,.049,p,.21,.76,.37)
        alloy(foley,st+.127,312,.055,p,.39,.6,.35)
    alloy(foley,12.696,385,.117,.38,.38,.58,.35)
    signal_lamp(12.743,hz(81),.097)
    signal_lamp(12.986,hz(86),.117)


# A separate, largely dry bus gives the two rapid changes in distance distinct stops.
motion = stereo()

def push_camera(start, end, weight, sign):
    """Moving passbands follow the wake. On the cut, a downward pitch bend catches it."""
    d = end-start
    t = timeline(d)
    u = t/d
    curve = env(u,0,0,.13,.23,.37,.63,.68,1,.81,.82,.94,.15,1,0)
    # Narrow turbine harmonics changing to broad air as the lens draws in.
    for j,s in enumerate((-1,1)):
        jitter = .016*rands(t,31)
        f = (1+jitter+.018*j)*env(u,0,210,.30,460,.60,907,.73,1090,.85,540,1,124)
        p = phase(f,t)
        whine = np.sin(p+.23*np.sin(p*.361))+.41*np.sin(p*1.91)
        # Complex modulation translates a narrow band of noise along the moving formant.
        narrow = signal.hilbert(noise(t,0,248+71*j))
        wake = np.real(narrow*np.exp(1j*p))
        blade = phase((1+jitter)*env(u,0,110,.47,205,.69,190,.88,90,1,56),t)
        rush = (.5*noise(t,65,370)+.38*noise(t,410,2450)+.22*noise(t,2920,10500))
        rush *= .84+.16*np.sin(.19*blade)+.09*np.sin(.41*blade)
        wind = .45*wake+.121*whine+rush+.29*np.sin(blade)+.15*np.sin(2*blade)
        pan = np.clip(s*(.95-.73*u)+sign*.31*(2*u-1),-.96,.96)
        put(motion,start,wind*weight*.297*curve,pan,.095)
    # An aerodynamic, low-mid downward swoop remains audible on small speakers.
    p = phase(env(u,0,226,.28,219,.62,162,.834,74,1,51),t)
    drag = np.sin(p)+.41*np.sin(2*p+.15)+.25*np.sin(3.05*p+.2)
    put(motion,start,weight*.163*curve*np.tanh(drag*1.29),sign*(.58-u),.12)
    # A nearly silent brake precedes a weighty two-stage chest hit at the locked framing.
    t = timeline(.384)
    freq = (46 if sign==-1 else 38.2) + 96*np.exp(-t/.032) + 116*np.exp(-t/.006)
    p = phase(freq,t)
    body = np.sin(p)+.43*np.sin(2*p+.01)+.32*np.sin(3.015*p+.18)+.14*np.sin(4.99*p)
    body = np.tanh(body*1.55)*np.exp(-t/.125)
    crack = (.38*noise(t,160,710)+.29*noise(t,1250,5400))*np.exp(-t/.024)
    thud = .55*np.sin(p*1.59)*np.exp(-t/.04)+.39*noise(t,52,159)*np.exp(-t/.075)
    put(motion,end-.006,weight*bl(t,.0012,.05)*(.626*body+.41*thud+.49*crack),0,.081,.045)
    alloy(motion,end+.006,138 if sign==-1 else 106,.105*weight,.17*sign,.38,.56,.25,.06)
    alloy(motion,end+.041,344,.042*weight,-.35*sign,.221,.43,.21,.04)
    for s in [-1,1]:
        modulated_noise(motion,end+.003,.32,[(130,520,.86),(630,2700,.37),(4500,9500,.19)],
            (0,0,.032,.78,.073,1,.143,.36,.29,.04,.32,0),.104*weight,s*.23,s*.83,.12)

def close_ups():
    push_camera(.93,1.32,.914,-1)
    push_camera(1.82,2.34,1.317,1)
    # Compress the last third of a second into the black-frame cut. No tail into the cabin.
    t=timeline(.32)
    p=phase(env(t,0,206,.12,156,.22,68,.302,32,.32,29),t)
    gate=env(t,0,0,.044,.15,.199,.73,.272,1,.3,.22,.32,0)
    x=.29*np.sin(p)+.13*np.sin(2*p)+.14*noise(t,50,320)+.11*noise(t,310,1650)
    put(motion,2.68,x*gate,0)
    for side in (-1,1):
        modulated_noise(motion,2.684,.306,[(89,430,.65),(580,2600,.49),(5300,9700,.15)],
            (0,0,.091,.32,.245,1,.27,.93,.306,0),.165,side*.85,side*.05)
    # Damped plate under each sole, and the scuff before the heel settles.
    for time,k,pan in [(8.06,.78,-.303),(8.428,1.0,.282),(8.845,1.16,-.201)]:
        t=timeline(.236)
        p=phase(62+58*np.exp(-t/.023),t)
        x=(np.sin(p)+.53*np.sin(2.04*p)+.39*np.sin(3.36*p)+.49*noise(t,120,560))*np.exp(-t/.071)
        put(motion,time+.007,x*.192*k*bl(t,.001,.019),pan*.66,.115,.325)
        alloy(motion,time+.059,188,.071*k,-pan,.209,.45,.37)
        modulated_noise(motion,time-.098,.164,[(550,1540,.72),(2300,6500,.56)],
                         (0,0,.053,.38,.081,1,.098,.16,.164,0),.062*k,pan*1.3,pan,amb=.32)
    # Headset switch, compressed breath of squelch, then a glove and webbing crossing the frame.
    for time,s in [(10.10,1),(11.70,-1)]:
        modulated_noise(motion,time-.159,.312,[(250,775,.69),(1090,3200,.56),(4600,9400,.32)],
                        (0,0,.073,.35,.117,1,.16,.35,.208,.49,.312,0),.104,-.41*s,.48*s,.05,.24,.31,48)
        alloy(motion,time-.004,486,.126,.275*s,.229,.48,.2)
        alloy(motion,time+.039,253,.079,.243*s,.198,.39,.25)
        alloy(motion,time+.126,938,.041,.384*s,.174,.43,.29)
    t=timeline(.259)
    p=phase(1320+9*rands(t,34),t)
    x=.17*np.sin(p)+.075*np.sin(p*1.5)+.33*noise(t,785,3400)
    x*=env(t,0,0,.008,1,.036,.22,.067,.78,.086,.17,.176,.36,.215,.63,.25,0)
    put(motion,10.126,x*.126,.38,.032,.145)
    t=timeline(.486)
    x=noise(t,288,810)*.32+noise(t,1130,6150)*.23
    x*=env(t,0,0,.076,.71,.165,.23,.236,.84,.341,.37,.473,0)
    put(motion,11.474,.183*x,-.62+1.22*t/.486,.068,.188)
    # A low chambered weight under the hero frame and the destination card.
    for st,note in [(14.372,34),(18.364,38)]:
        t=timeline(.78)
        p=phase(hz(note)*(1+1.6*np.exp(-t/.037)-.11*t/.78),t)
        x=np.tanh(np.sin(p)+.58*np.sin(2*p)+.24*np.sin(4.012*p))
        put(motion,st,x*.237*bl(t,.004,.224)*np.exp(-t/.29),0,.22)
        for s in [-1,1]:
            modulated_noise(motion,st+.01,.844,[(96,280,.83),(345,810,.64),(1380,5400,.23)],
                         (0,0,.014,1,.077,.55,.246,.39,.61,.081,.844,0),.134,s*.08,s*.82,.36,.14)

def reflection(x,rt,pre,early,low,high):
    """Stereo convolution with independent, exponentially decaying room responses."""
    t=timeline(rt)
    wet=stereo()
    for j in range(2):
        p=noise(t,low,high)*np.exp(-6.9*t/rt)*bl(t,rt*.011,.02)
        p=.78*p/np.sqrt(np.sum(p*p))
        for time,amp in early:
            p[int(time*R*rng.uniform(.95,1.05))]+=amp
        p=np.pad(p,(round(pre*R),0))
        wet[:,j]=signal.fftconvolve(x[:,j]*.84+x[:,1-j]*.37,p)[:n]
    return filt(wet,low,high,2)

def window_rms(a,block):
    return np.sqrt(np.maximum(1e-12,ndimage.uniform_filter1d(np.mean(a*a,axis=1),block)))

def compress(a,threshold,ratio,window):
    rms=window_rms(a,round(R*window))
    # Gradual transition into gain reduction, with identical processing on both channels.
    comp=(1+(rms/threshold)**4)**((1/ratio-1)/4)
    return a*comp[:,None]

def db(x):
    return 20*np.log10(np.maximum(1e-9,np.abs(x)))

def render():
    composition()
    air()
    hardware()
    close_ups()
    roomret=reflection(room,.73,.007,[(.003,.31),(.012,-.28),(.021,.39),(.034,.31),(.068,.22)],175,6850)
    hallret=reflection(hall,3.45,.038,[(.013,.21),(.029,-.26),(.056,.18),(.09,-.17)],145,6300)
    parts={'orchestra':music,'rhythm':drive,'atmosphere':sky,'foley':foley,'rooms':roomret+hallret}
    # Mix automation. A sudden cut at three seconds, silence before the reveal.
    dip=env(T,0,.81,.381,.74,.537,.49,.91,.61,1.247,.76,1.298,.25,1.396,.48,1.74,.44,1.97,.66,
            2.241,.72,2.311,.17,2.41,.54,2.561,.31,2.69,.33,2.939,.57,2.99,.1,3.016,.25,3.332,.55,3.88,1,
            7.89,1,8.045,.66,8.856,.71,9.136,1,9.93,1,10.089,.71,10.308,.78,10.476,1,11.515,1,11.674,.71,
            11.899,.83,12.195,1,12.628,1,12.741,.51,13.173,.81,13.886,1,14.216,.58,14.291,.16,14.346,.14,
            14.37,1,17.485,1,17.771,.42,18.26,.26,18.33,.095,18.36,1)
    tail=env(T,0,0,.021,1,20.68,1,20.99,.83,21.31,.37,21.49,0)
    parts['orchestra']=compress(music,.16,1.55,.12)*dip[:,None]*1.19
    rhythm_gain=env(T,0,.85,.42,.79,.56,.39,2.68,.45,2.937,.56,2.989,.12,3.005,1,7.97,1,8.072,.74,
                    8.823,.78,8.97,1,12.624,1,12.82,.75,13.945,1,14.163,.91,14.302,.24,14.36,.23,14.372,1,21.5,1)
    parts['rhythm']=compress(drive,.185,1.45,.043)*rhythm_gain[:,None]
    airgain=env(T,0,.91,.38,.91,.493,.4,.57,.21,.898,.19,1.135,.41,1.265,.28,1.31,.12,1.607,.21,
                1.81,.17,2.119,.41,2.257,.32,2.304,.086,2.525,.135,2.646,.066,2.743,.28,2.937,.75,2.998,.075,
                3.067,.64,4.52,.76,5.47,.76,6.99,.83,7.83,.73,8.14,.69,12.65,.7,12.78,.41,
                13.59,.49,14.23,.63,14.32,.19,14.407,.77,17.45,.83,17.67,1,18.18,.89,18.31,.12,18.37,.47,18.61,.87,21.5,.8)
    parts['atmosphere']=compress(sky,.158,1.55,.11)*airgain[:,None]
    parts['foley']=foley*1.19
    parts['motion']=compress(motion,.272,1.23,.041)
    parts['rooms']=(roomret*.89+hallret*.82)*dip[:,None]
    if '--stems' in sys.argv:
        for name,a in parts.items(): wavfile.write(ROOT/(name+'.wav'),R,(a*tail[:,None]).astype('float32'))
    a=sum(parts.values())
    a=filt(a,28,18000,3)
    # Keep sub-bass mono to protect the centre on a phone speaker.
    side=filt(a[:,0]-a[:,1],0,107,2)*.5
    a[:,0]-=side
    a[:,1]+=side
    a+=.15*filt(a,1700,7800)
    a=compress(a,.183,1.56,.096)
    a=np.tanh(a*1.225)*tail[:,None]
    # 4 ms lookahead limiter and deterministic triangular 16-bit dither.
    future=ndimage.maximum_filter1d(np.max(np.abs(a),axis=1),size=round(.034*R),origin=round(.010*R))
    limiter=np.minimum(1,.825/np.maximum(future,.01))
    limiter=ndimage.uniform_filter1d(limiter,round(.008*R))
    a*=limiter[:,None]
    a*=min(1.075,.822/np.max(np.abs(a)))
    quantized=np.rint(a*32767+(rng.random(a.shape)-rng.random(a.shape))*.94).astype('<i2')
    quantized[-256:]=0
    wavfile.write(ROOT/'master.wav',R,quantized)
    print('sample frames',n,'peak dBFS',round(db(np.max(abs(a))),2),
          'rms',round(db(np.sqrt(np.mean(a*a))),2),'correlation',round(np.corrcoef(a.T)[0,1],3))
    print('Time    '+'   '.join(parts)+'   master  / RMS dBFS')
    for k in np.arange(0,DURATION,.5):
        sl=slice(round(k*R),round((k+.5)*R))
        levels=[db(np.sqrt(np.mean(aa[sl]**2))) for aa in [*parts.values(),a]]
        print('%4.1f   '%k+' '.join('%8.1f'%v for v in levels))

if __name__=='__main__':
    render()
