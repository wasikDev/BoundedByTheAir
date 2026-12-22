"""Synteza silnika Wright R-2600 ze śmigłem 4-łopatowym (Ø 4,08 m, reduktor 0,5625), liczona poza grą.

Każdy z 14 cylindrów zapala w swojej kolejności; impuls spalin idzie przez kolektor drogą innej długości, więc odstępy
między wybuchami są nierówne (warkot gwiazdy). Do tego szum spalin w takt impulsów, śmigło ostrzejące, gdy końcówki łopat
zbliżają się do prędkości dźwięku, i stuk zaworów. Zgadnięte: drogi i długości rur, rezonanse kadłuba, proporcje składników.
Używa: generuj_silniki_m2.py. Wymaga numpy i scipy."""
import numpy as np, scipy.signal as S
fs=48000; RED=.5625; D=4.08
ORDER=[1,10,5,14,9,4,13,8,3,12,7,2,11,6]
def sos(t,f,o=2): return S.butter(o,f,t,fs=fs,output='sos')
def lp(x,f,o=2): return S.sosfilt(sos('low',f,o),x)
def hp(x,f,o=2): return S.sosfilt(sos('high',f,o),x)
def bp(x,a,b,o=2): return S.sosfilt(sos('band',[a,b],o),x)
def peak(x,f,q,db):
    A=10**(db/40);w=2*np.pi*f/fs;al=np.sin(w)/2/q
    b=np.array([1+al*A,-2*np.cos(w),1-al*A]);a=np.array([1+al/A,-2*np.cos(w),1-al/A]);return S.lfilter(b/a[0],a/a[0],x)
def slow(rng,n,f,amp):
    m=max(8,int(n/fs*50)+8);z=S.sosfiltfilt(S.butter(2,min(f,20),fs=50,output='sos'),rng.standard_normal(m+200))[100:100+m]
    return np.interp(np.linspace(0,m-1,n),np.arange(m),z/z.std()*amp)
def puls(hard,L,refl):
    n=int(.035*fs);t=np.arange(n)/fs
    r,d,neg,dn=(.00022,.0011,.30,.0042) if hard else (.0009,.0026,.34,.0080)
    p=(1-np.exp(-t/r))*np.exp(-t/d)-neg*(1-np.exp(-t/.0025))*np.exp(-t/dn)
    p-=np.exp(-t/dn)*(1-np.exp(-t/.0025))*p.sum()/(np.exp(-t/dn)*(1-np.exp(-t/.0025))).sum()
    # kolektor: odbicia od otwartego końca rury (gorące spaliny ~560 m/s)
    k=int(2*L/560*fs);y=p.copy();e=p
    for j in range(5):
        e=refl*lp(np.concatenate([np.zeros(k),e])[:n],2200,1);y=y+e
    return y/np.abs(y).max()*(1.0 if hard else 1.15)
def silnik(rpm,load,seed=1,zdrowie=1.0,okres=None):
    """rpm, load: tablice na próbkę. Zwraca (wydech, śmigło, mechanika) osobno.
    okres: długość pętli w próbkach — wahania obrotów powtarzają się co okres, więc faza wału zgadza się na styku."""
    n=len(rpm);rng=np.random.default_rng(seed);g=np.random.default_rng(100+seed)
    m0=okres or n
    wah=slow(rng,m0,1.2,.0012)+slow(rng,m0,9,.0010)*np.clip(2.2-rpm[:m0]/900,.4,1.6)*2
    if okres:   # łagodny styk i dokładnie ta sama liczba obrotów w okresie
        k=fs//10;wah[-k:]+=(wah[0]-wah[-1])*np.linspace(0,1,k);wah=np.resize(wah-wah.mean(),n)
    rpmj=rpm*(1+wah)
    rev=np.cumsum(rpmj/60)/fs; cyc=rev/2+g.random()
    ld=np.clip(load,0,1.1);idle=np.clip((1150-rpm)/550,0,1)
    amp_c=1+.16*g.standard_normal(14); path=g.uniform(.15,2.1,14); path[::2]+=.35  # m: droga w kolektorze do wylotu
    L=g.uniform(.32,1.5,14)
    y=np.zeros(n+4096);env=np.zeros(n+4096)
    te=np.arange(n)/fs
    for k,c in enumerate(ORDER):
        c-=1;m=np.arange(np.ceil(cyc[0]-k/14),np.floor(cyc[-1]-k/14)+1)+k/14
        if len(m)==0: continue
        m=m[(m>=cyc[0])&(m<=cyc[-1])];t=np.interp(m,cyc,te)
        i0=np.minimum((t*fs).astype(int),n-1);l=ld[i0];idl=idle[i0];r=rpm[i0]
        jit=(.05+.05*l)*rng.standard_normal(len(m))
        a=(.22+.78*l**.8)*amp_c[c]*(1+jit+.22*idl*rng.standard_normal(len(m)))
        zp=rng.random(len(m));a*=np.where(zp<.004+.05*idl+(1-zdrowie),.12,1);a*=np.where((zp>.985)&(idl>.3),1.7,1);a*=r>120
        pos=(t+path[c]/560+rng.standard_normal(len(m))*(.00008+.0005*idl))*fs
        h=np.clip(.12+.95*l+.0*r,0,1)
        for hard,w in((1,h),(0,1-h)):
            tr=np.zeros(n+4096);ip=np.clip(pos.astype(int),0,n+4000);fr=pos-pos.astype(int)
            np.add.at(tr,ip,a*w*(1-fr));np.add.at(tr,ip+1,a*w*fr)
            y+=S.fftconvolve(tr,puls(hard,L[c],-.30))[:n+4096]
            if hard:
                e=np.zeros(n+4096);np.add.at(e,ip,a*(.35+.65*l));env+=e
    y=y[:n]
    te_=np.arange(int(.02*fs))/fs;ke=(1-np.exp(-te_/.0004))*np.exp(-te_/.0021);env=S.fftconvolve(env,ke)[:n]
    w=rng.standard_normal(n)
    sz=bp(w,240,1100,1)*1.35+bp(w,1100,3000,1)*.30
    wyd=y*1.0+sz*env*(.50+.62*ld)
    # nieliniowość wylotu: sprężenie dodatnich szczytów = „darcie” przy mocy
    g0=.9+1.1*ld;wyd*=.62;wyd=np.tanh(wyd*g0+.18)-np.tanh(.18);wyd*=.42+.58*ld**.8
    wyd*=1+slow(rng,n,2.5,.035)
    wyd=peak(peak(wyd,95,1,3),620,.7,3);wyd=lp(wyd,5200,1);wyd=lp(wyd,3600,1)
    # śmigło: impulsy łopat, im bliżej prędkości dźwięku na końcówce, tym ostrzejsze
    pr=rev*RED*2*np.pi;M=np.pi*D*rpm/60*RED/343;ld2=.3+.7*ld
    sm=np.zeros(n);nrm=np.zeros(n);ph=g.uniform(0,6.28,14)*.35
    for h in range(1,15):
        A=h**.35*np.exp(-h*np.clip(2.9*(1.10-M),.36,4));nrm+=A**2
        sm+=A*(1+slow(rng,n,6,.10))*np.sin(4*h*pr+ph[h-1])
    sm/=np.sqrt(nrm/2+1e-12)
    for h,A in((1,.05),(2,.07),(3,.05),(5,.06),(6,.05)): sm+=A*np.exp(-2*np.clip(1.02-M,0,1))*np.sin(h*pr+h)  # łopaty nie są identyczne
    fl=(.5+.5*np.cos(4*pr+.6))**3
    szs=bp(rng.standard_normal(n),180,1300,1)*(.25+.75*fl)
    sm=sm*.34*M**3.2*ld2+szs*M**3.2*(.55+.35*ld)*.60
    # mechanika: zawory i przekładnia (słychać na jałowych)
    ft=(cyc*14+.5)%1;cl=bp(np.where(ft<.10,1,0)*rng.standard_normal(n),1700,4200,1)
    zeb=np.sin(2*np.pi*rev*34)*(1+.3*np.sin(pr))*.012*np.clip(rpm/2600,0,1)
    me=(cl*.10+zeb*.6)*np.clip(rpm/500,0,1)
    return wyd,sm,me
def zewn(wyd,sm,me,seed=3,wz=(1.0,.8,1.0)):
    x=wyd*wz[0]+sm*wz[1]*.9+me*wz[2]
    rng=np.random.default_rng(seed)
    d=int(.0047*fs);x=x+.45*lp(np.concatenate([np.zeros(d),x[:-d]]),2500,1)   # odbicie od wody
    n=int(.5*fs);t=np.arange(n)/fs;ir=rng.standard_normal(n)*np.exp(-t/.09);ir[:int(.012*fs)]=0
    ir=lp(ir,1800,1);ir/=np.sqrt((ir**2).sum())
    return hp(x+.20*S.fftconvolve(x,ir)[:len(x)],24)
MODY=[(41,4,5),(58,4,5),(77,5,4),(104,5,4),(139,6,3),(187,7,2),(247,7,3),(331,7,3),(455,6,3)]
def kabina(wyd,sm,me,seed=4,w=(1.0,1.0,.5)):
    """Przez kadłub: dudnienie przedziału (mody), poszycie tłumi górę, śmigło mocniejsze niż na zewnątrz."""
    x=wyd*w[0]*.8+sm*w[1]*1.25+me*w[2]
    a=lp(x,360,1)*.9+.24*lp(x,1700,2)+.03*lp(x,4200,1)
    for f,q,db in MODY: a=peak(a,f,q,db)
    rng=np.random.default_rng(seed);n=int(.35*fs);t=np.arange(n)/fs
    ir=rng.standard_normal(n)*np.exp(-t/.05);ir[:int(.003*fs)]=0;ir=lp(ir,2200,1);ir/=np.sqrt((ir**2).sum())
    a=a+.38*S.fftconvolve(a,ir)[:len(a)]
    obw=np.abs(S.sosfilt(sos('low',30,2),np.abs(sm)))            # drgania blach w takt łopat
    b=bp(rng.standard_normal(len(a)),900,2600,1)*obw*np.clip(slow(rng,len(a),3,.6)+.6,0,2)*.10
    return hp(a+b,22)
