import sys; sys.path.insert(0,'/home/user/BoundedByTheAir/mariner/tools/models/zaloga')
from scena import *; import cialo,dodatki as D
czysto(); studio()
K=dict(Skin=(.60,.38,.28),Komb=(.36,.29,.17),Chambray=(.22,.30,.42),Drelich=(.045,.065,.13),Khaki=(.42,.34,.20),Wlosy=(.06,.035,.02),Czapka=(.05,.07,.13),Helm=(.42,.34,.20),Guma=(.02,.02,.02),Skora=(.16,.07,.03),Metal=(.5,.5,.5),Szklo=(.05,.12,.07),Tasma=(.45,.40,.28),Poduszka=(.3,.17,.08),Bakelit=(.015,.015,.015),Pas=(.40,.34,.22),Kamizelka=(.75,.45,.05),Sznurek=(.35,.28,.18),But=(.17,.09,.045),Podeszwa=(.05,.03,.02),Oko=(.85,.85,.85))
M={k:material(k,c,{'Guma':.5,'Bakelit':.3,'Metal':.35,'Szklo':.1,'Skin':.5,'Kamizelka':.55}.get(k,.85),1. if k=='Metal' else 0) for k,c in K.items()}
def kompl(x,tw,ubr,cz):
    def put(m,v,f): o=siatka(m,v,f,mat=M[m]); o.location.x=x
    vb=cialo.do_metrow(cialo.ksztalt(tw)); g=cialo.baza()[2]
    for q in("body","helper-l-eye","helper-r-eye"):
        fa=g[q]
        if q=="body": fa=[s for s in fa if (vb[s[0]][:,2].min()>1.40 and abs(vb[s[0]][:,0]).max()<.16) or abs(vb[s[0]][:,0]).min()>(.24 if ubr[0][0]!='Komb' else .42)]
        vv,ff,_,_=wytnij(vb,fa); put("Skin" if q=="body" else "Oko",vv,ff)
    V=[];F=[];n=0
    for m,pl in ubr:
        d=np.load(f'/tmp/w/{pl}.npz'); put(m,d['v'],d['f'].tolist()); V.append(d['v']);F+= (d['f']+n).tolist(); n+=len(d['v'])
    U=D.Ubranie(np.vstack(V),F)
    for m,v,f in cz(U): put(m,v,f)
G=D.Glowa("ABCD")
kompl(0,"A",[("Komb","kombinezon")],lambda U:D.wlosy(G)+D.helm(G)+D.gogle(G)+D.pas(U)+D.kolnierz(U,"Komb")+D.kamizelka(U)+D.buty())
kompl(1.15,"B",[("Chambray","koszula"),("Drelich","spodnie")],lambda U:D.wlosy(G)+D.czapka(G)+D.sluchawki(G)+D.pas(U)+D.kolnierz(U,"Chambray")+D.buty())
kompl(2.3,"D",[("Khaki","koszula"),("Khaki","spodnie")],lambda U:D.wlosy(D.Glowa("D"))+D.pas(U)+D.kolnierz(U,"Khaki")+D.kamizelka(U)+D.buty())
kamera((1.15,6.2,1.2),(1.15,0,.88),62); render('/tmp/w/1.png',1500,880,20)
kamera((-1.1,-5.8,1.5),(1.15,0,.88),62); render('/tmp/w/2.png',1500,880,20)
zloz(['/tmp/w/1.png','/tmp/w/2.png'],'/tmp/w/s.jpg',1)
for i,x in enumerate((0,1.15,2.3)): kamera((x-.55,1.5,1.62),(x,.03,1.52),70); render(f'/tmp/w/g{i}.png',560,620,24)
zloz([f'/tmp/w/g{i}.png' for i in range(3)],'/tmp/w/g.jpg')
