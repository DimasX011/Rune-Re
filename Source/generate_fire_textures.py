from pathlib import Path
import math
import numpy as np
from PIL import Image,ImageDraw
from scipy.ndimage import map_coordinates
BASE=Path(__file__).resolve().parents[1]/'Assets/NordicFireV81/Textures'
FL=BASE/'Flames'; MT=BASE/'Materials'
rng=np.random.default_rng(4291)
W,H=256,384
Y,X=np.mgrid[:H,:W]; x=(X/(W-1)*2-1); y=1-Y/(H-1)
# Coherent periodic spatial noise, advection upward and looping through time.
def grid(a,b):return rng.random((a,b))
g1,g2,g3=grid(12,7),grid(21,17),grid(44,34)
def noise(g,u,v):return map_coordinates(g,[v*g.shape[0],u*g.shape[1]],order=3,mode='grid-wrap')
def smooth(a,b,v):
    t=np.clip((v-a)/(b-a),0,1);return t*t*(3-2*t)
def save(a,p):Image.fromarray(np.uint8(np.clip(a,0,1)*255+.5)).save(p)
for frame in range(24):
    t=frame/24; q=2*np.pi*t
    u=(x+1)*.5
    n=noise(g1,u*.8+.07*np.sin(q),y*.84-t)
    fine=noise(g2,u*1.7+.04*np.cos(q),y*1.25-t*2)
    micro=noise(g3,u*2.1,y*1.8-t*3)
    # Main plume plus narrower moving tongues with slightly different heights.
    core=np.zeros_like(x)
    for i,(cx,amp,width,height,offset) in enumerate([(-.03,.10,.48,.94,0),(-.30,.13,.27,.76,1.4),(.29,.16,.28,.87,2.8),(.03,.10,.15,1.0,4.1)]):
        h=height*(.91+.085*np.sin(q*2+offset))
        normalized=np.clip(y/h,0,1)
        center=cx*(1-.29*normalized)+amp*np.sin(q+normalized*7+offset)+.13*(n-.5)*normalized
        wide=width*(.94-.36*normalized)*np.maximum(.015,1-normalized)**.55
        wide*=.89+.18*np.sin(q*2+normalized*11+offset)+.27*(fine-.5)
        shape=1-np.abs(x-center)/(wide+.015)
        shape+=.24*(n-.5)+.17*(fine-.5)+.05*(micro-.5)
        shape*=1-smooth(h*.92,h,y)
        core=np.maximum(core,shape*(y<h))
    # Base is rooted in fuel, wisps are torn by turbulent advection.
    a=smooth(.015,.24,core)*smooth(0,.035,y)*(1-smooth(.93,1,y))
    a*=.84+.16*fine
    # color gradation from reddish edge to hot yellow-white centre at lower altitude
    hot=np.clip(core*.92+(1-y)*.33+.10*(fine-.5),0,1)
    rgb=np.zeros((H,W,3))
    stops=[(0,(.65,.025,.006)),(.22,(1,.12,.008)),(.48,(1,.39,.012)),(.72,(1,.78,.15)),(1,(1,.99,.75))]
    for ch in range(3):rgb[:,:,ch]=np.interp(hot,[s[0] for s in stops],[s[1][ch] for s in stops])
    rgb[:,:,1]*=.91+.09*micro
    save(np.dstack([rgb,a]),FL/f'Flame_{frame:02d}.png')
# warm small spark sprite
n=64;yy,xx=np.mgrid[:n,:n]/(n-1)*2-1;r=np.sqrt(xx*xx+yy*yy)
alpha=np.exp(-r*r*8)*(1-smooth(.65,1,r));rgb=np.stack([np.ones_like(r),.30+.65*np.exp(-r*r*5),.035+.52*np.exp(-r*r*7)],-1)
save(np.dstack([rgb,alpha]),BASE/'Spark.png')
# Native tileable bark, log-end rings, charcoal and hammered iron.
N=512;yy,xx=np.mgrid[:N,:N]/N
def ns(a,b):return map_coordinates(rng.random((a,b)),[yy*a,xx*b],order=3,mode='grid-wrap')
def norm(v):return (v-v.min())/(v.max()-v.min()+1e-9)
def material(n,color,detail,h,power=4):
    save(np.array(color)[None,None,:]/255*detail[:,:,None],MT/(n+'_Albedo.png'))
    gx=(np.roll(h,-1,1)-np.roll(h,1,1))*power;gy=(np.roll(h,-1,0)-np.roll(h,1,0))*power
    u=np.stack([-gx,gy,np.ones_like(gx)],-1);u/=np.linalg.norm(u,axis=-1,keepdims=True)
    save(u*.5+.5,MT/(n+'_Normal.png'))
a,b,c,d=ns(9,16),ns(18,77),ns(66,109),ns(210,290)
grain=.5+.5*np.sin(2*np.pi*(xx*31+.53*a+.13*np.cos(yy*17)))
fissure=smooth(.66,.92,grain)*(.45+.55*b)
h=norm(.31*a+.30*b+.23*c+.16*d-.38*fissure)
material('Bark',(104,76,48),.55+.34*a+.21*b+.20*c+.11*d-.35*fissure,h,3)
material('Charcoal',(47,39,32),.61+.30*a+.27*b+.21*c+.13*d-.24*fissure,h,4)
# concentric tree rings, splitting and dark outer bark on planar log ends
u=xx-.5;v=yy-.5;rr=np.sqrt((u*1.02)**2+(v*.95)**2);angle=np.arctan2(v,u)
rings=.5+.5*np.sin(2*np.pi*(rr*20+.18*a+.085*np.sin(angle*7)))
crack=np.maximum(0,np.cos(angle*8+.6*a)-.93)*7*smooth(.09,.30,rr)
h=norm(.43*rings+.25*b+.15*c+.17*d-.30*crack)
end=0.64+.30*rings+.19*a+.12*b-.55*crack-.35*smooth(.43,.50,rr)
material('CutEnd',(166,123,75),end,h,1.8)
material('Iron',(79,78,73),.72+.32*a+.18*c+.12*d,norm(.24*a+.36*c+.40*d),2)
# glowing organic coal cells/cracks; texture used as both base and emissive map in Unity
cell=ns(22,20); seam=smooth(.64,.84,cell)*smooth(.24,.68,c)
color=np.stack([.095+.84*seam,.052+.30*seam,.020+.019*seam],-1)
save(color,MT/'Ember_Albedo.png')
save(np.stack([.90*seam,.29*seam,.018*seam],-1),MT/'Ember_Emission.png')
print('24 flame frames, sparks and',len(list(MT.glob('*.png'))),'material maps')
