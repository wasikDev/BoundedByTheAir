"""AN/M2 .50: strzał z części (fala wylotowa, gazy, dół, zamek, odbicia, wybrzmienie). Perspektywy: strzelec / przez kadłub / z daleka."""
import numpy as np, scipy.signal as S
from silnik_r2600 import fs,lp,hp,bp,peak,slow
def mody(t,fr,rng,tau): return sum(rng.uniform(.5,1)*np.sin(2*np.pi*f*t+rng.uniform(0,6))*np.exp(-t/(tau*rng.uniform(.6,1.3))) for f in fr)
def delay(x,ms,g,fc):
    d=int(ms*fs/1000);return g*lp(np.concatenate([np.zeros(d),x[:-d]]),fc,1)
def strzal(seed,p='strzelec',dl=.62):
    r=np.random.default_rng(seed);n=int(dl*fs);t=np.arange(n)/fs;v=lambda s:1+s*r.standard_normal()
    T=.0019*v(.05);fr=(1-t/T)*np.exp(-1.1*t/T);fr[t>5*T]=0;fr*=1-np.exp(-t/.00002)           # fala Friedlandera
    ns=r.standard_normal(n)
    gaz=hp(lp(ns,5200,1),250,1)*(np.exp(-t/.0045)*1.1+np.exp(-t/.020)*.24)*(1-np.exp(-t/.0002))  # turbulentne gazy
    ph=2*np.pi*np.cumsum(58+120*np.exp(-t/.018))/fs*v(.03);dol=np.sin(ph)*np.exp(-t/.026)*(1-np.exp(-t/.0018))
    sr=bp(ns,140,620,1)*np.exp(-t/.013)*1.7
    z=np.zeros(n)                                                # zamek: odryglowanie, tylne położenie, zamknięcie
    for t0,a,fq,ta in((.0085,.5,(1450,2300,3650),.005),(.026*v(.04),1,(620,1130,1890,2980,4300),.010),(.056*v(.04),.8,(540,980,1720,2650,3900,5100),.009)):
        k=int(t0*fs);u=np.arange(n-k)/fs;z[k:]+=a*(mody(u,fq,r,ta)*.30+hp(r.standard_normal(n-k),900,1)*np.exp(-u/.0022)*.55)
    if p=='strzelec':
        x=1.5*fr+gaz*1.25+.42*dol+sr*1.0
        y=x+delay(x,2.6,.42,3500)+delay(x,7.4,-.25,1800)+delay(x,14.5,.20,1200)+z*.17
        th,k=.16,1.5
    elif p=='kadlub':
        x=.5*lp(fr,900,2)*2.2+.35*lp(gaz,700,2)+.42*dol+lp(sr,900,1)*1.2+.22*lp(gaz,2600,1)
        for f,q,db in((63,3,3),(92,3,3),(148,4,4),(236,4,4),(410,4,4)): x=peak(x,f,q,db)
        y=x+delay(x,4.8,.45,900)+delay(x,11,.25,600)+lp(z,2400,1)*.10
        th,k=.07,1.2
    else:
        x=.55*lp(fr,1500,1)+lp(gaz,900,2)*.55+.28*dol+lp(sr,900,1)*1.3+.2*gaz
        y=x+delay(x,9,.4,800)+delay(x,31,.28,600)+delay(x,67,.2,450);th,k=.24,1.1
    m=len(t);ir=r.standard_normal(m)*np.exp(-t/th);ir[:int(.004*fs)]=0;ir=lp(ir,{'strzelec':1400,'kadlub':700,'daleko':700}[p],1);ir/=np.sqrt((ir**2).sum())
    y=y+S.fftconvolve(y,ir)[:n]*{'strzelec':.20,'kadlub':.24,'daleko':.42}[p]
    y=hp(y,32);y=np.tanh(y*k)/k                                   # ściśnięcie szczytu jak w nagraniu
    y[-int(.08*fs):]*=np.linspace(1,0,int(.08*fs))**1.5
    return y/np.abs(y).max()
def ogon(seed,p,dl=1.8):
    r=np.random.default_rng(seed);n=int(dl*fs);t=np.arange(n)/fs
    x=lp(r.standard_normal(n),{'strzelec':1100,'kadlub':450,'daleko':600}[p],1)*(np.exp(-t/.22)+.35*np.exp(-t/.6))*(1-np.exp(-t/.03))*(1+.5*slow(r,n,7,.5))
    x=hp(x,60);x[-int(.3*fs):]*=np.linspace(1,0,int(.3*fs));return x/np.abs(x).max()
