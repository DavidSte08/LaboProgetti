# Genera i suoni del gioco (cartella shooting-trainer/sounds) con numpy e scipy.
# Uso: python genera_suoni.py  (i file .wav vengono creati nella cartella corrente)
import numpy as np, wave
from scipy.signal import butter, sosfilt, fftconvolve
SR=44100
rng=np.random.default_rng(42)
def T(sec): return np.arange(int(SR*sec))/SR
def bp(x,lo,hi,o=2): return sosfilt(butter(o,[lo,hi],btype='band',fs=SR,output='sos'),x)
def lp(x,f,o=2): return sosfilt(butter(o,f,btype='low',fs=SR,output='sos'),x)
def hp(x,f,o=2): return sosfilt(butter(o,f,btype='high',fs=SR,output='sos'),x)
def env(t,a,d): return np.minimum(1,t/max(a,1e-5))*np.exp(-t/d)
def place(buf,sig,at):
    i=int(at*SR); n=min(len(sig),len(buf)-i)
    if n>0: buf[i:i+n]+=sig[:n]
def room_ir(rt=0.7,size=1.0):
    t=T(rt*1.3); n=rng.standard_normal(len(t))
    ir=n*np.exp(-6.9*t/rt)
    ir=lp(ir,4500)*0.6+lp(ir,1200)*0.4
    # prime riflessioni (pareti vicine della sala)
    for d,g in [(0.011,0.6),(0.019,0.45),(0.027,0.35),(0.041,0.3),(0.063,0.22)]:
        i=int(d*size*SR); ir[i]+=g
    ir[0]=0
    return ir/np.max(np.abs(ir))
def reverb(x,wet,rt=0.7):
    w=fftconvolve(x,room_ir(rt))[:len(x)+int(SR*rt)]
    w=w/np.max(np.abs(w))*np.max(np.abs(x))
    out=np.zeros(len(w)); out[:len(x)]+=x*(1-wet*0.3); out+=w*wet
    return out
def finish(x,peak=0.9,drive=1.6):
    x=np.tanh(x/np.max(np.abs(x))*drive)
    fade=np.ones(len(x)); k=int(0.02*SR); fade[-k:]=np.linspace(1,0,k)
    x=x*fade
    return x/np.max(np.abs(x))*peak
def save(name,x):
    with wave.open(name,'wb') as w:
        w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR)
        w.writeframes((x*32767).astype(np.int16).tobytes())

def gunshot(crack_hi, body_f0, body_f1, body_dec, crack_dec, mech_at, mech_gain, tail_rt, wet, length):
    t=T(length); x=np.zeros(len(t))
    n=rng.standard_normal(len(t))
    crack=hp(n,crack_hi,4)*env(t,0.0002,crack_dec)*1.3            # onda d'urto: schiocco secco
    f=body_f1+(body_f0-body_f1)*np.exp(-t/0.02)                     # botto che scende di tono
    boom=np.sin(2*np.pi*np.cumsum(f)/SR)*env(t,0.0008,body_dec)*1.1
    blast=lp(n,1800,2)*env(t,0.0005,body_dec*0.8)*1.6               # gas della volata
    mid=bp(n,600,3500,2)*env(t,0.0003,crack_dec*3)*0.9
    x=crack+boom+blast+mid
    if mech_gain>0:                                                 # carrello / otturatore
        m=T(0.04); click=bp(rng.standard_normal(len(m)),2500,7000,2)*env(m,0.0002,0.004)
        click+=np.sin(2*np.pi*1900*m)*env(m,0.0002,0.006)*0.5
        place(x,click*mech_gain,mech_at)
    x=reverb(x,wet,tail_rt)
    return finish(x,0.92,1.8)

save('pistola_sparo.wav', gunshot(2500, 260, 70, 0.045, 0.004, 0.035, 0.35, 0.75, 0.55, 0.45))
save('fucile_sparo.wav',  gunshot(3200, 300, 85, 0.035, 0.003, 0.028, 0.25, 0.55, 0.45, 0.32))

def metal_click(f=2600, dec=0.006, noise=0.8, length=0.05, low=0):
    t=T(length); n=rng.standard_normal(len(t))
    x=bp(n,f*0.6,min(f*2.5,18000),2)*env(t,0.0002,dec)*noise
    for k,(mul,g) in enumerate([(1,1),(1.47,0.6),(2.31,0.4)]):
        x+=np.sin(2*np.pi*f*mul*t)*env(t,0.0002,dec*(1.2-0.2*k))*g*0.5
    if low: x+=np.sin(2*np.pi*low*t)*env(t,0.0005,0.02)*0.6
    return x
def slide(dur, lo, hi, gain=0.4):
    t=T(dur); n=rng.standard_normal(len(t))
    e=np.sin(np.pi*np.clip(t/dur,0,1))**1.5
    return bp(n,lo,hi,2)*e*gain

def reload(kind):
    length=1.5; x=np.zeros(int(SR*length))
    if kind=='pistola':
        place(x,metal_click(3200,0.004,0.7),0.05)            # pulsante di sgancio
        place(x,slide(0.12,900,4000,0.35),0.08)              # caricatore che esce
        place(x,metal_click(1500,0.01,0.4,0.06,low=180),0.2)  # caricatore che cade nella mano
        place(x,slide(0.15,800,3500,0.3),0.62)               # nuovo caricatore che entra
        place(x,metal_click(2100,0.008,1.0,0.06,low=220)*1.4,0.78)  # clack di inserimento
        place(x,slide(0.1,1500,6000,0.35),1.08)              # carrello tirato indietro
        place(x,metal_click(2800,0.006,1.0,0.05,low=260)*1.3,1.22)  # carrello che torna avanti
    else:
        place(x,metal_click(2700,0.005,0.7),0.04)
        place(x,slide(0.16,700,3000,0.4),0.07)
        place(x,metal_click(1200,0.012,0.5,0.07,low=150),0.25)
        place(x,slide(0.18,600,2800,0.35),0.58)
        place(x,metal_click(1800,0.01,1.0,0.07,low=170)*1.5,0.78)
        place(x,slide(0.12,1200,5000,0.4),1.02)               # maniglia di armamento
        place(x,metal_click(2300,0.008,1.0,0.06,low=200)*1.5,1.2)
    x=reverb(x,0.18,0.35)[:len(x)]
    return finish(x,0.85,1.2)
save('ricarica.wav',reload('pistola'))
save('ricarica_fucile.wav',reload('fucile'))

x=np.zeros(int(SR*0.15)); place(x,metal_click(3400,0.004,0.6,0.05),0.0); place(x,metal_click(2200,0.006,0.4,0.05),0.012)
save('vuoto.wav',finish(reverb(x,0.1,0.25)[:len(x)],0.8,1.1))

x=np.zeros(int(SR*0.25)); place(x,metal_click(900,0.015,0.6,0.08,low=110)*1.2,0.0); place(x,metal_click(700,0.02,0.5,0.08,low=90),0.06)
save('bloccata.wav',finish(reverb(x,0.12,0.25)[:len(x)],0.8,1.2))

t=T(0.18); n=rng.standard_normal(len(t))
x=bp(n,250,1400,2)*env(t,0.0004,0.012)*1.2+np.sin(2*np.pi*140*t)*env(t,0.0005,0.02)*0.7
x+=hp(n,3000,2)*env(t,0.001,0.03)*0.15                                  # fruscio della carta
save('colpo_bersaglio.wav',finish(reverb(x,0.15,0.3)[:len(x)],0.8,1.3))
print('ok')
