"""Prepara o sedan esportivo (GLB) para o jogo: tamanho, materiais, versao de perto e de longe, sem marcas nem emblemas.
Uso: python3 modelo.py carro.glb Assets/RallyCar/Resources/sedanoturno.bytes     (precisa de numpy, pillow e pymeshlab)
Os numeros das pecas sao os deste arquivo GLB; quem le o resultado e ModelFile.cs, com a mesma ordem de cores."""
import io,json,os,struct,sys
import numpy as np
import pymeshlab as ml
from PIL import Image
f=sys.argv[1]
b=open(f,'rb').read();n=struct.unpack('<I',b[12:16])[0];j=json.loads(b[20:20+n]);B=b[28+n:]
A=j['accessors'];V=j['bufferViews']
T={5120:'i1',5121:'u1',5122:'i2',5123:'u2',5125:'u4',5126:'f4'};C={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}
def acc(i):
    a=A[i];v=V[a['bufferView']];o=v.get('byteOffset',0)+a.get('byteOffset',0);c=C[a['type']];d=np.dtype('<'+T[a['componentType']]);s=v.get('byteStride',0)
    if s and s!=c*d.itemsize: return np.stack([np.frombuffer(B,d,c,o+k*s) for k in range(a['count'])])
    return np.frombuffer(B,d,a['count']*c,o).reshape(-1,c)
def local(nd):
    if 'matrix' in nd: return np.array(nd['matrix']).reshape(4,4).T
    M=np.eye(4);x,y,z,w=nd.get('rotation',[0,0,0,1])
    R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    M[:3,:3]=R*np.array(nd.get('scale',[1,1,1]));M[:3,3]=nd.get('translation',[0,0,0]);return M
parts=[]
def walk(i,M):
    nd=j['nodes'][i];M=M@local(nd)
    if 'mesh' in nd:
        for p in j['meshes'][nd['mesh']]['primitives']:
            a=p['attributes'];P=acc(a['POSITION'])@M[:3,:3].T+M[:3,3];N=acc(a['NORMAL'])@np.linalg.inv(M[:3,:3])
            N=N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9);I=acc(p['indices']).reshape(-1,3).astype(int)
            if np.linalg.det(M[:3,:3])<0: I=I[:,::-1]
            parts.append(dict(name=nd.get('name'),mat=p.get('material',-1),P=P,N=N,I=I,uv=acc(a['TEXCOORD_0']) if 'TEXCOORD_0' in a else None))
    for c in nd.get('children',[]): walk(c,M)
for r in j['scenes'][j.get('scene',0)]['nodes']: walk(r,np.eye(4))
def weld(P,I,q=1e-3):
    k=np.round(P/q).astype(np.int64);u,inv=np.unique(k,axis=0,return_inverse=True);inv=inv.ravel();W=np.zeros((len(u),3));W[inv]=P
    J=inv[I];return W,J,(J[:,0]!=J[:,1])&(J[:,1]!=J[:,2])&(J[:,0]!=J[:,2])
def comps(P,I,q=1e-3):
    W,J,_=weld(P,I,q);up=list(range(len(W)))
    def r(i):
        while up[i]!=i:up[i]=up[up[i]];i=up[i]
        return i
    for a,b,c in J:
        a=r(a);up[r(b)]=a;up[r(c)]=a
    return np.array([r(a) for a in J[:,0]])
S=0.109;X0=0.008;OUT=sys.argv[2]
def U(P): # glTF -> jogo: +Z frente, +X direita, chao em 0
    return np.stack([(P[:,2]-0.06)*S,(P[:,1]+0.935)*S,(P[:,0]-X0)*S+0.03],1)
def Un(N): return np.stack([N[:,2],N[:,1],N[:,0]],1)
for p in parts:
    p['Q']=U(p['P']);p['M']=Un(p['N']);I=p['I'][:,::-1]
    p['F']=I
def tex(i):
    im=j['images'][j['textures'][i]['source']];v=V[im['bufferView']];o=v.get('byteOffset',0)
    return np.asarray(Image.open(io.BytesIO(B[o:o+v['byteLength']])).convert('RGB')).astype(float)/255
def mt(m): return tex(j['materials'][m]['pbrMetallicRoughness']['baseColorTexture']['index'])
def samp(t,uv):
    h,w=t.shape[:2];return t[(np.floor(uv[:,1]%1*h).astype(int)).clip(0,h-1),(np.floor(uv[:,0]%1*w).astype(int)).clip(0,w-1)]
# paleta: ver ModelFile.cs
PAINT,PLASTIC,GLOSS,GLASS,MIRROR,CHROME,DRL,BULB,RING,HEART,AMBER,RIM,NUT,TYRE,DISC,FLOOR=range(16)
lim=.93
def crease(W,J,N0,F0,P0): # normais do original, na posicao e no lado certos
    fn=np.cross(W[J[:,1]]-W[J[:,0]],W[J[:,2]]-W[J[:,0]]);fn/=np.maximum(np.linalg.norm(fn,axis=1,keepdims=True),1e-12)
    R=np.zeros((len(J),3,3));cell={}
    for i,k in enumerate(map(tuple,np.floor(P0/0.03).astype(int))):cell.setdefault(k,[]).append(i)
    import itertools
    near=list(itertools.product((-1,0,1),repeat=3));cache={}
    for t in range(len(J)):
        for c in range(3):
            v=J[t,c]
            if v not in cache:
                k=np.floor(W[v]/0.03).astype(int);l=[i for d in near for i in cell.get((k[0]+d[0],k[1]+d[1],k[2]+d[2]),())]
                cache[v]=np.array(l,int)
            l=cache[v];n=fn[t]
            if len(l):
                d=np.linalg.norm(P0[l]-W[v],axis=1);a=N0[l]@n;s=d+0.25*(1-a);b=s.argmin()
                if a[b]>0.45:n=N0[l[b]]
            R[t,c]=n
    # no mesmo ponto, direcoes quase iguais viram uma so: menos vertices e curva continua
    by={}
    for t in range(len(J)):
        for c in range(3):by.setdefault(J[t,c],[]).append((t,c))
    for l in by.values():
        g=[]
        for t,c in l:
            n=R[t,c]
            for q in g:
                if q[0]@n/np.linalg.norm(q[0])>lim:q[0]=q[0]+n;q[1].append((t,c));break
            else:g.append([n.copy(),[(t,c)]])
        for q in g:
            n=q[0]/np.linalg.norm(q[0])
            for t,c in q[1]:R[t,c]=n
    return R
def reduce(P,N,F,target):
    W,J,ok=weld(P,F,2e-4);J=J[ok]
    if target<len(J):
        ms=ml.MeshSet();ms.add_mesh(ml.Mesh(W,J))
        ms.meshing_decimation_quadric_edge_collapse(targetfacenum=int(target),qualitythr=.3,preserveboundary=not FAR,boundaryweight=.5 if FAR else 3,preservenormal=True,preservetopology=False,optimalplacement=True,planarquadric=True,planarweight=.0005)
        W=ms.current_mesh().vertex_matrix();J=ms.current_mesh().face_matrix().astype(int)
        a=np.linalg.norm(np.cross(W[J[:,1]]-W[J[:,0]],W[J[:,2]]-W[J[:,0]]),axis=1);J=J[a>1e-9]
    return W,J,crease(W,J,N,F,P)
class Out:
    def __init__(s):s.v=[];s.n=[];s.c=[];s.t=0
    def add(s,W,J,R,pal):
        pal=np.broadcast_to(pal,(len(J),));s.v.append(W[J].reshape(-1,3));s.n.append(R.reshape(-1,3));s.c.append(np.repeat(pal,3));s.t+=len(J)
    def raw(s,p,F,pal):s.add(p['Q'],F,p['M'][F],pal)
    def write(s,f):
        v=np.round(np.concatenate(s.v)*10000).astype(np.int16);n=np.concatenate(s.n);n=n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9);n=np.round(n*127).astype(np.int8);c=np.concatenate(s.c).astype(np.int8)
        k=np.concatenate([v.astype(np.int32),n,c[:,None]],1);u,i,inv=np.unique(k,axis=0,return_index=True,return_inverse=True);inv=inv.ravel()
        o=np.argsort(i);r=np.empty(len(o),int);r[o]=np.arange(len(o));u=u[o];x=r[inv]
        f.write(struct.pack('<ii',len(u),len(x)));f.write(u[:,:3].astype('<i2').tobytes());f.write(u[:,3:6].astype('i1').tobytes());f.write(u[:,6].astype('u1').tobytes());f.write(x.astype('<u2').tobytes());print(len(u),'v',len(x)//3,'t')
name=lambda p:int(p['name'].split('.')[-1])
B_=[p for p in parts if p['name'].startswith('f97')];byn={name(p):p for p in B_}
FAR=0
def body(far):
    global FAR,lim;FAR=far;lim=.8 if far else .93
    o=Out();k=(lambda a,b:b if far else a)
    def red(p,t,pal,F=None):
        F=p['F'] if F is None else F;W,J,R=reduce(p['Q'],p['M'],F,t)
        if pal==PAINT and not far:
            # As dobras finas dos vaos (portas, capo, tampa) refletem como a chapa vizinha: com a direcao delas, piscariam com o sol.
            e=np.stack([np.linalg.norm(W[J[:,(k+1)%3]]-W[J[:,k]],axis=1) for k in range(3)]).max(0)
            c=np.cross(W[J[:,1]]-W[J[:,0]],W[J[:,2]]-W[J[:,0]]);h=np.linalg.norm(c,axis=1)/np.maximum(e,1e-9);thin=(h<.0045)&(e>.012)
            m=np.zeros_like(W)
            for k in range(3):np.add.at(m,J[:,k],c*~thin[:,None]+c*.01)
            m/=np.maximum(np.linalg.norm(m,axis=1,keepdims=True),1e-12);R[thin]=m[J[thin]]
        o.add(W,J,R,pal)
    red(byn[6],k(18500,2900),PAINT)
    red(byn[7],k(3000,420),PLASTIC);red(byn[70],k(1900,160),PLASTIC);red(byn[78],k(320,40),PLASTIC)
    red(byn[8],k(900,220),GLASS)
    red(byn[148],k(186,40),FLOOR)
    red(byn[145],k(206,40),PLASTIC);red(byn[133],k(54,14),PLASTIC)
    for i in (4,105,9,22):red(byn[i],k(9999,int(len(byn[i]['F'])*.3)),GLOSS)
    for i in (19,5):red(byn[i],k(9999,16),GLOSS)
    for i in (14,21):red(byn[i],9999,BULB)
    red(byn[2],k(300,60),MIRROR)
    # lanternas: aro sempre aceso por dentro, resto acende no freio
    p=byn[3];c=comps(p['P'],p['I'])
    for g in set(c):
        F=p['F'][c==g];v=p['Q'][F];m=(v.reshape(-1,3).min(0)+v.reshape(-1,3).max(0))/2;r=np.linalg.norm((v.mean(1)-m)[:,:2],axis=1)
        red(p,9999 if not far else 50,RING,F[r<=np.median(r)]);red(p,9999 if not far else 50,HEART,F[r>np.median(r)])
    for i in (101,102):red(byn[i],k(96,20),CHROME)
    for i in (103,104):red(byn[i],k(90,16),CHROME)
    if not far:
        for i in (12,13):red(byn[i],9999,PLASTIC)
        for i in (123,125):red(byn[i],9999,AMBER)
    # assinatura de LED: tracos claros da textura do fundo do farol
    t=mt(5).mean(2);h,w=t.shape;yy,xx=np.nonzero(t>.5);print('led',xx.min()/w,xx.max()/w,yy.min()/h,yy.max()/h,len(xx)) if not far else 0
    lab=np.zeros_like(t,int);n=0
    for y,x in zip(yy,xx):
        if lab[y,x]:continue
        n+=1;st=[(y,x)];lab[y,x]=n
        while st:
            a,b=st.pop()
            for c_,d in((a+1,b),(a-1,b),(a,b+1),(a,b-1)):
                if 0<=c_<h and 0<=d<w and t[c_,d]>.5 and not lab[c_,d]:lab[c_,d]=n;st.append((c_,d))
    for i in (19,5):
        p=byn[i];uv=p['uv']
        for g in range(1,n+1):
            ys,xs=np.nonzero(lab==g)
            if len(ys)<20:continue
            cols=np.linspace(xs.min(),xs.max(),7 if not far else 3);E=[]
            for cx in cols:
                q=ys[np.abs(xs-cx)<=1];E.append(((cx+.5)/w,(q.min())/h,(q.max()+1)/h))
            def at(u,v):
                best=(-9,None)
                for f in p['F']:
                    a,b,c_=uv[f];T=np.array([b-a,c_-a]).T
                    if abs(np.linalg.det(T))<1e-9:continue
                    s=np.linalg.solve(T,np.array([u,v])-a);l=np.array([1-s.sum(),s[0],s[1]])
                    q=a*0;k=l.clip(0);k/=k.sum();d=-np.linalg.norm(k@uv[f]-[u,v])
                    if d>best[0]:best=(d,f,k)
                f,k=best[1],best[2];m=p['M'][f].mean(0);return k@p['Q'][f],m/np.linalg.norm(m)
            W=[];N=[]
            for u,a,b in E:
                for v in(a,b):
                    q=at(u,v)
                    if q is None:print('fora',i,g,u,v);break
                    W.append(q[0]+q[1]*.006);N.append(q[1])
            if len(W)<2*len(E):continue
            W=np.array(W);N=np.array(N);J=[]
            for s in range(len(E)-1):
                for f in((2*s,2*s+1,2*s+3),(2*s,2*s+3,2*s+2)):
                    f=list(f);J.append(f if np.cross(W[f[1]]-W[f[0]],W[f[2]]-W[f[0]])@N[f[0]]>0 else f[::-1])
            J=np.array(J);o.add(W,J,N[J],DRL)
    return o
def wheel(far,side):
    o=Out();zs=side
    w=[p for p in parts if p['mat']==13 and np.sign(p['P'][:,2].mean())==side and p['P'][:,0].mean()>0][0]
    t=[p for p in parts if p['mat'] in(12,14) and np.sign(p['P'][:,2].mean())==side and p['P'][:,0].mean()>0][0]
    c=(t['Q'].min(0)+t['Q'].max(0))/2
    for p,n in((w,(2700,330)),(t,(900,170))):
        q=dict(p);q['Q']=p['Q']-c
        cen=q['uv'][p['F']].mean(1)
        W,J,R=reduce(q['Q'],q['M'],p['F'],n[far])
        if p is t:o.add(W,J,R,TYRE);continue
        r=np.linalg.norm(W[J].mean(1)[:,1:],axis=1)
        # porcas claras pela textura do triangulo original mais perto
        lum=samp(mt(13),cen).mean(1);oc=q['Q'][p['F']].mean(1);br=oc[lum>.35];br=br[np.linalg.norm(br[:,1:],axis=1)>.045];print('porcas',len(br),np.linalg.norm(br[:,1:],axis=1)[:5])
        pal=np.full(len(J),RIM)
        if len(br)and not far:
            d=np.linalg.norm(W[J].mean(1)[:,None]-br[None],axis=2).min(1);pal[d<.006]=NUT
        o.add(W,J,R,pal)
    if True:
        d=byn[99 if side>0 else 221];print('disco',len(d['F']),(d['Q']-c).min(0).round(3),(d['Q']-c).max(0).round(3))
        q=d['Q']-c;W,J,R=reduce(q,d['M'],d['F'],260 if not far else 40);o.add(W,J,R,DISC)
    print('roda',c,(t['Q'].max(0)-t['Q'].min(0)));return o
with open(OUT,'wb') as f:
    for far in(0,1):
        body(far).write(f)
        for s in(-1,1):wheel(far,s).write(f)
print(os.path.getsize(OUT))
