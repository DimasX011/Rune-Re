from pathlib import Path
import numpy as np
from scipy.ndimage import map_coordinates
from PIL import Image
BASE=Path(__file__).resolve().parents[1]
AS=BASE/'Assets/NordicLandscapeV6'; TEX=AS/'Textures'; DATA=AS/'Data'
rng=np.random.default_rng(6236)
# Seamless multi-scale material maps in metres, generated independently of terrain.
N=768
Y,X=np.mgrid[:N,:N]/N
def noise(h,w):
    return map_coordinates(rng.random((h,w)),[Y*h,X*w],order=3,mode='grid-wrap')
def norm(a): return (a-a.min())/(a.max()-a.min()+1e-9)
def save(a,p): Image.fromarray(np.uint8(np.clip(a,0,1)*255+.5)).save(p)
def surface(name, rgb, detail, h, rough, tint=None, strength=5):
    c=np.asarray(rgb)[None,None,:]/255*detail[:,:,None]
    if tint is not None: c+=tint
    save(c,TEX/(name+'_Albedo.png'))
    dx=(np.roll(h,-1,1)-np.roll(h,1,1))*strength
    dy=(np.roll(h,-1,0)-np.roll(h,1,0))*strength
    n=np.stack([-dx,dy,np.ones_like(dx)],-1); n/=np.linalg.norm(n,axis=-1,keepdims=True)
    save(n*.5+.5,TEX/(name+'_Normal.png'))

a,b,c,d,e=[noise(k,k) for k in (6,17,47,121,320)]
# tiny granular moss patches on dark brown ground
m=norm(.38*a+.32*b+.2*c+.1*d)
moss=np.clip((m-.28)*1.35,0,1)
col=np.stack([.035*moss,.07*moss,.012*moss],-1)
surface('Moss',(79,87,53),.70+.28*a+.31*b+.28*c+.15*d+.08*e,norm(.24*b+.40*c+.26*d+.10*e),.83,col)
surface('Earth',(103,83,59),.69+.27*a+.25*b+.28*c+.22*d+.08*e,norm(.27*b+.34*c+.28*d+.11*e),.86)
# fractured stone with seams: periodic warped bands and multiscale noise
strata=.5+.5*np.sin(2*np.pi*(Y*8+0.20*np.sin(X*2*np.pi)+.18*b))
fiss=np.maximum(0,(strata-.89)*8)*(.38+.62*c)
h=norm(.40*a+.25*b+.17*c+.12*d+.06*e-.18*fiss)
surface('Granite',(111,116,111),.61+.28*a+.21*b+.23*c+.16*d+.10*e-.20*fiss,h,.82,strength=4)
# pebble field: periodic Voronoi stone cells with varying size; grain fills gaps
G=45
ux=X*G; uy=Y*G
ix=np.floor(ux).astype(int); iy=np.floor(uy).astype(int)
jx=rng.uniform(.12,.88,(G,G)); jy=rng.uniform(.12,.88,(G,G)); values=rng.uniform(.65,1.25,(G,G))
dist=np.full(X.shape,99.); val=np.zeros_like(X)
for ox in [-1,0,1]:
 for oy in [-1,0,1]:
    gx=ix+ox; gy=iy+oy
    q=(ux-gx-jx[gy%G,gx%G])**2+(uy-gy-jy[gy%G,gx%G])**2
    sel=q<dist; val[sel]=values[gy[sel]%G,gx[sel]%G]; dist=np.minimum(q,dist)
pebb=np.clip(1-np.sqrt(dist)*1.9,0,1)
surface('Shore',(124,119,104),.63+.29*a+.17*d+.29*pebb*val,norm(.52*pebb+.15*b+.23*d+.10*e),.9,strength=3.5)
waterH=norm(.45*noise(12,43)+.25*noise(25,75)+.18*noise(46,130)+.12*e)
surface('Water',(38,72,80),.92+.11*a+.13*b+.08*waterH,waterH,.24,strength=1.4)
# terrain: authored world design, original site layout maintained.
xmin,zmin=-45.,-42.; width,depth=90.,96.; minY,maxY=-4.,10.
def smooth(a,b,v):
    t=np.clip((v-a)/(b-a),0,1); return t*t*(3-2*t)
def gauss(x,z,cx,cz,sx,sz):
    return np.exp(-((x-cx)/sx)**2-((z-cz)/sz)**2)
def coast(x):
    return -14.9 + .95*np.sin(x*.16) + .65*np.sin(x*.34+1.3)
def pathcenter(z): return 1.6*np.sin((z+7)*.175)
def height(x,z):
    dd=z-coast(x)
    # coast descends beneath the water, flat village gradually climbs into the woods
    shore=-3.55+3.55*smooth(-8.5,3.1,dd)
    live=smooth(-.4,4.5,dd)
    wav=(.24*np.sin(x*.33+z*.15)+.19*np.cos(z*.31-x*.13)+.10*np.sin(x*.87+z*.56))
    # small level areas under each existing building and the main settlement.
    clear=gauss(x,z,0,9,11.8,16)
    safe=1-np.maximum.reduce([clear*.89,gauss(x,z,5.4,9.5,5.4,4.4),gauss(x,z,-6.2,14,3.5,3.4),gauss(x,z,7.6,18,3.5,3.4)])
    flanks=smooth(15,31,np.abs(x))*smooth(-12,5,z)*(2.4+1.25*np.sin(z*.16+x*.09)**2)
    rear=smooth(25,48,z)*(4.3+1.1*np.sin(x*.13)**2)
    knolls=2.1*gauss(x,z,-29,24,7,12)+2.5*gauss(x,z,27,30,9,10)
    # protect old pine roots; terrain rises outside their existing coordinates.
    oldtrees=[(-13,4),(-14,10),(-11,20),(14,3),(14,13),(-10,-5),(11,-5),(12,23),(-16,25),(-8,27),(17,28),(16,-2)]
    treeguard=np.maximum.reduce([gauss(x,z,a,b,1.5,1.5) for a,b in oldtrees])
    h=shore + live*(wav*safe+flanks+rear+knolls)*(1-treeguard*.94)-.06
    # flatten footprint rectangle, smooth transition, floor base preserved
    for cx,cz,hw,hd in [(5.4,9.5,4.2,3.4),(-6.2,14,2.55,2.4),(7.6,18,2.55,2.4)]:
        k=(1-smooth(hw,hw+1.1,np.abs(x-cx)))*(1-smooth(hd,hd+1.1,np.abs(z-cz)))
        h=h*(1-k)-.075*k
    # dock and spawn terrain transition
    dock=(1-smooth(3.9,5.8,np.abs(x)))*(1-smooth(0.8,2.2,np.abs(z+12.7)))
    h=h*(1-dock)+(-.11)*dock
    return np.clip(h,minY+.03,maxY-.05)
def weights(x,z,h):
    dd=z-coast(x)
    wave=.20*np.sin(x*.92+z*.44)+.12*np.sin(z*1.34-x*.28)+.11*np.cos(x*2.21+z*1.6)
    path=(1-smooth(1.35,2.55,np.abs(x-pathcenter(z))+wave))*smooth(-13,-10,z)*(1-smooth(18,24,z))
    square=(1-smooth(5.2,8,np.abs(x+.1)+wave))*(1-smooth(3.9,6.1,np.abs(z-11.7)+wave))
    # access from pathway toward the western and eastern entrances; avoid straight hard edges
    access=(1-smooth(.65,1.65,np.abs(z-6.1+.11*x)+wave))*(1-smooth(5.3,8.6,np.abs(x)))
    dirt=np.maximum.reduce([path,square*.86,access*.82])
    # ground is patchy and mixed, not simply one solid green blanket
    patch=.5+.25*np.sin(x*.6+z*.53)+.18*np.sin(x*1.3-z*.7)
    dirt=np.clip(dirt*.89+(1-dirt)*smooth(.52,.91,patch)*.28,0,1)
    beach=1-smooth(0.25,4.0,dd+.6*np.sin(x*.61)+wave)
    rock=smooth(1.4,4.4,h)*(.50+.35*smooth(.1,.8,patch))
    moss=1-dirt
    w=np.stack([moss*(1-beach)*(1-rock),dirt*(1-beach)*(1-rock),rock*(1-beach),beach],axis=-1)
    return w/np.maximum(w.sum(-1,keepdims=True),1e-8)
H=257
x,z=np.meshgrid(np.linspace(xmin,xmin+width,H),np.linspace(zmin,zmin+depth,H))
h=height(x,z)
np.round((h-minY)/(maxY-minY)*65535).astype('<u2').tofile(DATA/'Height257.bytes')
A=512
xa,za=np.meshgrid(np.linspace(xmin,xmin+width,A),np.linspace(zmin,zmin+depth,A))
w=weights(xa,za,height(xa,za))
np.rint(w*255).astype(np.uint8).tofile(DATA/'Layers512.bytes')
# actual baked preview atlas of the same layer textures + alpha maps, not shipped as game texture
R=2048
xp,zp=np.meshgrid(np.linspace(xmin,xmin+width,R),np.linspace(zmin,zmin+depth,R))
wp=weights(xp,zp,height(xp,zp)); rgb=np.zeros((R,R,3),np.float32)
for i,(name,tile) in enumerate([('Moss',4),('Earth',3.2),('Granite',4.5),('Shore',2.6)]):
    tex=np.array(Image.open(TEX/(name+'_Albedo.png')))/255.
    uu=np.floor(((xp-xmin)/tile%1)*N).astype(int)%N
    vv=np.floor(((zp-zmin)/tile%1)*N).astype(int)%N
    rgb+=tex[vv,uu,:]*wp[:,:,i,None]
save(rgb[::-1],BASE/'Source/Terrain_preview_atlas.png')
print('height bounds',float(h.min()),float(h.max()),'alpha bounds',w.min(),w.max())
for p in [(0,-1.5),(5.4,9.5),(-6.2,14),(7.6,18),(0,-12.7),(0,-16.4),(0,-22)]: print(p,float(height(*p)))
assert np.isfinite(h).all() and np.abs(w.sum(-1)-1).max()<1e-6
