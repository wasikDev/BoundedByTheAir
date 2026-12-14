import re, numpy as np, trimesh, matplotlib
matplotlib.use('Agg'); import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle
src=open('/home/user/BoundedByTheAir/mariner/game/src/Sim/SystemyInstalacje.cs').read()
inst=[]
for m in re.finditer(r'Id = "(\w+)", Nazwa = "([^"]+)".*?Pudla = new\[\] \{(.*?)\} \}', src, re.S):
    boxes=[tuple(map(float,b.split(','))) for b in re.findall(r'P\(([^)]*)\)', m.group(3))]
    inst.append((m.group(1), m.group(2), boxes))
print(len(inst))
s=trimesh.load('/home/user/BoundedByTheAir/mariner/game/assets/samolot/PBM3D_gra.glb')
pts=[]
for nn in s.graph.nodes_geometry:
    T,gn=s.graph[nn]; g=s.geometry[gn]
    if len(g.vertices)<200: continue
    v=trimesh.transform_points(g.vertices,T)
    if len(v)>40000: v=v[np.random.default_rng(1).choice(len(v),40000,replace=False)]
    pts.append(v)
P=np.vstack(pts); print(P.shape, P.min(0).round(1), P.max(0).round(1))
kol={'LINKA':'#1f6fb4','PALIWO':'#d62728','OLEJ':'#8c564b','WIAZKA':'#e6a700','KABEL':'#2ca02c'}
def c(i): return next(v for k,v in kol.items() if i.startswith(k))
widoki=[('Z boku (od lewej burty)',2,1,'Z — od dziobu [m]','Y — od stępki [m]'),
        ('Z góry',2,0,'Z — od dziobu [m]','X — w prawo [m]'),
        ('Z przodu',0,1,'X — w prawo [m]','Y — od stępki [m]')]
fig,axs=plt.subplots(3,1,figsize=(16,22),gridspec_kw={'height_ratios':[1,1.6,1]})
for ax,(tyt,a,b,xl,yl) in zip(axs,widoki):
    ax.scatter(P[:,a],P[:,b],s=0.15,c='#bbbbbb',alpha=0.25,linewidths=0)
    for i,(id_,naz,boxes) in enumerate(inst):
        for (x0,y0,z0,x1,y1,z1) in boxes:
            mn=(x0,y0,z0); mx=(x1,y1,z1)
            ax.add_patch(Rectangle((mn[a],mn[b]),mx[a]-mn[a],mx[b]-mn[b],fc=c(id_),ec=c(id_),alpha=0.35,lw=1.2))
        x0,y0,z0,x1,y1,z1=boxes[0]; mn=(x0,y0,z0); mx=(x1,y1,z1)
        ax.annotate(id_,((mn[a]+mx[a])/2,(mn[b]+mx[b])/2),fontsize=7,ha='center',va='center',color='k')
    # miejsca pracy w skrzydle (właz przy dźwigarze)
    for sx in (-0.9,0.9):
        q=(sx,3.0,7.6); ax.plot(q[a],q[b],'k^',ms=7)
    if a==2 and b==1:
        for h,n in ((2.25,'pokład lotniczy'),(1.05,'pokład główny'),(3.10,'sufit P3')):
            ax.axhline(h,color='#666',lw=0.6,ls='--'); ax.text(-1.5,h+0.05,n,fontsize=7,color='#444')
    ax.set_title(tyt); ax.set_xlabel(xl); ax.set_ylabel(yl); ax.set_aspect('equal'); ax.grid(alpha=0.2)
    if a==0: ax.set_xlim(-18.5,18.5)
h=[plt.Line2D([],[],color=v,lw=8,alpha=0.5,label=k) for k,v in {'linki sterów':kol['LINKA'],'przewody paliwa':kol['PALIWO'],'przewody oleju':kol['OLEJ'],'wiązki elektryczne':kol['WIAZKA'],'kable wieżyczek':kol['KABEL']}.items()]
h.append(plt.Line2D([],[],color='k',marker='^',ls='',label='właz przy dźwigarze (naprawy w skrzydle do gondoli)'))
axs[0].legend(handles=h,loc='upper right',fontsize=8)
fig.suptitle('PBM-3D — trasy instalacji trafianych pociskami (pudełka trafień z SystemyInstalacje.cs, przebiegi przypuszczalne)',fontsize=12,y=0.995)
plt.tight_layout(rect=(0,0,1,0.985)); plt.savefig('/mnt/project-files/pbm3d/strzelcy/dziury/rzuty_instalacji.png',dpi=110)
