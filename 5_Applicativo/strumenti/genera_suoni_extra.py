# Suoni aggiuntivi del 18.12 (bersagli, conto alla rovescia, fine partita, bossoli, passi, sala, menu).
# Uso: python genera_suoni_extra.py  (i file .wav vengono creati nella cartella corrente).
# Non tocca gli spari e le ricariche, che sono registrazioni reali.
import numpy as np, wave
from scipy.signal import butter, sosfilt
SR=44100
rng=np.random.default_rng(7)
def T(sec): return np.arange(int(SR*sec))/SR
def bp(x,lo,hi,o=2): return sosfilt(butter(o,[lo,hi],btype='band',fs=SR,output='sos'),x)
def lp(x,f,o=2): return sosfilt(butter(o,f,btype='low',fs=SR,output='sos'),x)
def hp(x,f,o=2): return sosfilt(butter(o,f,btype='high',fs=SR,output='sos'),x)
def env(t,a,d): return np.minimum(1,t/max(a,1e-5))*np.exp(-t/d)
def place(buf,sig,at,g=1.0):
    i=int(at*SR); n=min(len(sig),len(buf)-i)
    if n>0: buf[i:i+n]+=sig[:n]*g
def norm(x,peak=0.85):
    k=int(0.01*SR); x=x.copy(); x[-k:]*=np.linspace(1,0,k)
    return x/np.max(np.abs(x))*peak
def save(name,x):
    with wave.open(name,'wb') as w:
        w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR)
        w.writeframes((np.clip(x,-1,1)*32767).astype(np.int16).tobytes())
def clack(f=1800,dec=0.012,low=180):
    t=T(0.08); n=rng.standard_normal(len(t))
    return bp(n,f*0.5,f*2.2)*env(t,0.0003,dec)+np.sin(2*np.pi*low*t)*env(t,0.001,0.02)*0.8

# Bersaglio: motorino che gira e colpo secco a fine corsa
def bersaglio(su=True):
    d=0.32; t=T(d+0.12); x=np.zeros(len(t))
    m=T(d); f=(140 if su else 170)+np.linspace(0,1,len(m))*(60 if su else -50)
    whir=np.sin(2*np.pi*np.cumsum(f)/SR)*0.25+bp(rng.standard_normal(len(m)),300,1200)*0.25
    whir*=np.minimum(1,m/0.04)*np.minimum(1,(d-m)/0.05)
    place(x,whir,0)
    place(x,clack(1600 if su else 1200,0.015,160 if su else 120),d-0.01,1.2)
    return norm(x,0.8)
save('bersaglio_su.wav',bersaglio(True))
save('bersaglio_giu.wav',bersaglio(False))

# Conto alla rovescia: bip corto, e uno più acuto e lungo per "VIA!"
def bip(f,d):
    # suono morbido: sinusoide quasi pura, attacco dolce e coda che sfuma
    t=T(d); x=(np.sin(2*np.pi*f*t)+0.12*np.sin(2*np.pi*2*f*t))*np.minimum(1,t/0.015)*np.exp(-t/(d*0.45))
    return norm(x,0.6)
save('bip.wav',bip(660,0.18))
save('via.wav',bip(990,0.45))

# Fine partita: due rintocchi morbidi che scendono (prima era una sirena, troppo invadente)
def fine():
    t=T(1.4); x=np.zeros(len(t))
    for at,f in [(0,784),(0.32,523)]:
        m=T(1.0); tone=(np.sin(2*np.pi*f*m)+0.3*np.sin(2*np.pi*2*f*m)+0.1*np.sin(2*np.pi*3*f*m))*np.minimum(1,m/0.01)*np.exp(-m/0.35)
        place(x,tone,at)
    return norm(x,0.6)
save('fine_partita.wav',fine())

# Bossolo di ottone che rimbalza sul cemento
def bossolo():
    t=T(0.45); x=np.zeros(len(t))
    parz=[(3150,1.0),(5230,0.6),(7480,0.4),(9900,0.25)]
    for at,g,dec in [(0,1.0,0.05),(0.11,0.55,0.035),(0.19,0.3,0.025),(0.24,0.15,0.02)]:
        m=T(0.2); hit=sum(a*np.sin(2*np.pi*f*rng.uniform(0.98,1.02)*m) for f,a in parz)*env(m,0.0003,dec)
        hit+=hp(rng.standard_normal(len(m)),4000)*env(m,0.0002,0.003)*0.6
        place(x,hit,at,g)
    return norm(x,0.6)
save('bossolo.wav',bossolo())

# Passo su cemento (due varianti)
def passo(seed):
    r=np.random.default_rng(seed); t=T(0.18)
    thump=np.sin(2*np.pi*(90+r.uniform(-10,10))*t)*env(t,0.002,0.03)
    scuff=bp(r.standard_normal(len(t)),900,4500)*env(t,0.004,0.035)*0.5
    return norm(thump+scuff,0.7)
save('passo1.wav',passo(1))
save('passo2.wav',passo(2))

# Rumore di fondo della sala: ventilazione e ronzio delle luci, 6 s ripetibili senza stacco
def sala():
    d=6.0; t=T(d+0.5); n=rng.standard_normal(len(t))
    vent=lp(n,600)*0.5+bp(n,150,400)*0.3
    hum=np.sin(2*np.pi*100*t)*0.05+np.sin(2*np.pi*200*t)*0.02
    x=vent+hum
    k=int(0.5*SR); body=x[:int(d*SR)].copy()
    fade=np.linspace(0,1,k)
    body[:k]=body[:k]*fade+x[int(d*SR):int(d*SR)+k]*(1-fade)   # la fine sfuma nell'inizio
    return body/np.max(np.abs(body))*0.6
save('sala.wav',sala())

# Click dei pulsanti dei menu
def click():
    t=T(0.04); x=bp(rng.standard_normal(len(t)),2000,6000)*env(t,0.0002,0.004)+np.sin(2*np.pi*1500*t)*env(t,0.0005,0.006)*0.5
    return norm(x,0.6)
save('click.wav',click())
print('ok')

# --- Respiro (aggiunto il 18.12) ---
def soffio(d, lo, hi, attacco, rilascio, forza=1.0, seed=0):
    r=np.random.default_rng(seed); t=T(d); n=r.standard_normal(len(t))
    x=bp(n,lo,hi)*0.8+bp(n,hi*0.8,min(hi*2.2,16000))*0.08
    e=np.minimum(1,t/attacco)*np.minimum(1,np.maximum(0,(d-t))/rilascio)
    return x*e*forza
# Trattenere il fiato: inspirazione rapida dal naso, poi silenzio
def inspira():
    t=T(0.55); x=np.zeros(len(t))
    place(x,soffio(0.32,500,2400,0.12,0.1,1.0,3),0)
    return norm(x,0.55)
# Rilasciare il fiato con calma
def espira():
    return norm(soffio(0.6,250,1600,0.06,0.4,1.0,4),0.5)
# Fiato finito: espirazione forte e qualche respiro affannato
def affanno():
    d=2.4; x=np.zeros(int(SR*d))
    place(x,soffio(0.5,250,2600,0.02,0.3,1.3,5),0)
    at=0.6
    for i in range(4):
        place(x,soffio(0.22,600,3000,0.05,0.08,0.8-i*0.12,10+i),at)        # dentro
        place(x,soffio(0.28,300,2200,0.02,0.15,0.75-i*0.12,20+i),at+0.24)  # fuori
        at+=0.45+i*0.06
    return norm(x,0.6)
save('respiro_trattieni.wav',inspira())
save('respiro_rilascia.wav',espira())
save('respiro_affanno.wav',affanno())
print('respiro ok')
