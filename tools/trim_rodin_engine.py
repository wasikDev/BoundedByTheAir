#!/usr/bin/env python3
"""Obróbka silnika R-1820 z Rodin Gen-2.5-Max (wygenerowanego ze zdjęcia muzealnego):
wycina stojak, tabliczkę i zmyślony lustrzany tył, muzealny niebieski -> stal,
tekstury 2048 px JPEG. Odchudzanie (TARGET < liczby trójkątów) psuje UV na
szwach; plik gry odchudza potem rodin_max_prep.Rodin.simplify (meshoptimizer, 79k).
Uruchom z katalogu tools/:
  python3 trim_rodin_engine.py ../assets/models/b17g/exterior/r1820/silnik_r1820.glb 9999999 2048 [źródło.glb]
"""
import io, sys, numpy as np, trimesh, fast_simplification
from PIL import Image
from scipy.spatial import cKDTree
from glbgeo import load
SRC=sys.argv[4] if len(sys.argv)>4 else '/mnt/project-files/rodin/silnik_max/silnik_r1820.glb'
OUT=sys.argv[1]; TARGET=int(sys.argv[2]); TEX=int(sys.argv[3])
js,V,F,UV=load(SRC); UV=UV.copy(); UV[:,1]=1-UV[:,1]
import struct, json
d=open(SRC,'rb').read(); jl=struct.unpack('<I',d[12:16])[0]; bin_=d[20+jl+8:]
def img(i):
    bv=js['bufferViews'][js['images'][i]['bufferView']]; o=bv.get('byteOffset',0)
    return Image.open(io.BytesIO(bin_[o:o+bv['byteLength']]))
cy=0.15
C=V[F].mean(1); r=np.hypot(C[:,0],C[:,1]-cy); z=C[:,2]
keep=(z>-0.15)&(C[:,1]>-0.68)&(r<0.86)
keep&=~((z>0.3)&(z<=0.56)&(r>0.32))     # podpory stojaka, tabliczka przed nosem
keep&=~((z>0.56)&(r>0.12))
# zielona farba stojaka i żółte paski tabliczki: po kolorze tekstury w środku trójkąta
tex=np.asarray(img(1).convert('RGB').resize((1024,1024)).convert('HSV')).astype(int)
uc=UV[F].mean(1); px=(uc[:,0]*1023).clip(0,1023).astype(int); py=((1-uc[:,1])*1023).clip(0,1023).astype(int)
hh,ss=tex[py,px,0],tex[py,px,1]
green=(hh>45)&(hh<110)&(ss>50); yellow=(hh>20)&(hh<=45)&(ss>90)&(z>0.25)
print('zielone',green.sum(),'żółte',yellow.sum())
keep&=~green&~yellow
F2=F[keep]
used=np.unique(F2); remap=-np.ones(len(V),int); remap[used]=np.arange(len(used))
V2=V[used].astype(np.float64); UV2=UV[used]; F2=remap[F2]
print('po wycięciu', len(F2))
if TARGET < len(F2):
    Vs,Fs=fast_simplification.simplify(V2,F2,target_reduction=1-TARGET/len(F2))
    _,idx=cKDTree(V2).query(Vs); UVs=UV2[idx]
else: Vs,Fs,UVs=V2,F2,UV2
print('po odchudzeniu', len(Fs))
def jp(im):
    b=io.BytesIO(); im.save(b,'JPEG',quality=90); b.seek(0); return Image.open(b)
bc=img(1).convert('RGB').resize((TEX,TEX),Image.LANCZOS)
h,s,v=[np.asarray(x,float) for x in bc.convert('HSV').split()]
blue=((h>110)&(h<180))|((h>45)&(h<110))   # niebieska farba muzealna i resztki zielonego stojaka -> stal
s=np.where(blue,s*0.18,s); v=np.where(blue,v*0.85,v)
bc=Image.merge('HSV',[Image.fromarray(x.astype(np.uint8)) for x in (h,s,v)]).convert('RGB')
# jak import_rodin_props: CinematicLook płowi tekstury, metal odbija jasne niebo
from PIL import ImageEnhance
bc=ImageEnhance.Brightness(ImageEnhance.Color(bc).enhance(1.35)).enhance(0.8)
a=np.asarray(img(2).convert('RGB').resize((TEX,TEX),Image.LANCZOS)).copy()
a[...,1]=np.maximum(a[...,1],int(0.6*255)); a[...,2]=(a[...,2]*0.6).astype(np.uint8)
mr=Image.fromarray(a)
mat=trimesh.visual.material.PBRMaterial(name='Rodin_silnik_r1820', baseColorTexture=jp(bc),
    metallicRoughnessTexture=jp(mr),
    normalTexture=jp(img(0).convert('RGB').resize((TEX,TEX),Image.LANCZOS)), metallicFactor=1.0, roughnessFactor=1.0)
m=trimesh.Trimesh(Vs,Fs,process=False); m.visual=trimesh.visual.TextureVisuals(uv=UVs,material=mat)
trimesh.Scene({'silnik_r1820':m}).export(OUT)
print(OUT, m.bounds.round(3).tolist())
