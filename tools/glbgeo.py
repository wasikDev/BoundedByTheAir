import json, struct, numpy as np
def load(path):
    d=open(path,'rb').read()
    jl=struct.unpack('<I',d[12:16])[0]; js=json.loads(d[20:20+jl]); bin_=d[20+jl+8:]
    def acc(i):
        a=js['accessors'][i]; bv=js['bufferViews'][a['bufferView']]
        n={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
        dt={5126:np.float32,5125:np.uint32,5123:np.uint16}[a['componentType']]
        off=bv.get('byteOffset',0)+a.get('byteOffset',0)
        return np.frombuffer(bin_,dt,a['count']*n,off).reshape(-1,n) if n>1 else np.frombuffer(bin_,dt,a['count'],off)
    p=js['meshes'][0]['primitives'][0]
    return js, acc(p['attributes']['POSITION']), acc(p['indices']).reshape(-1,3), acc(p['attributes']['TEXCOORD_0'])
