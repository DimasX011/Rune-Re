from PIL import Image
import numpy as np
from pathlib import Path
root=Path(__file__).resolve().parents[1]/'Assets/NordicInteriorsV9/Textures'
N=512; rng=np.random.default_rng(1843)
x,y=np.meshgrid(np.arange(N)/N,np.arange(N)/N)
def noise(n):
 return np.asarray(Image.fromarray((rng.random((n,n))*255).astype('uint8')).resize((N,N),Image.Resampling.BICUBIC),float)/255-.5
def save(name,base,h,bump=.35):
 v=np.clip(np.array(base)[None,None,:]*(1+.66*h[...,None])+noise(128)[...,None]*11,0,255).astype('uint8')
 Image.fromarray(v).save(root/(name+'_Albedo.png'))
 dy,dx=np.gradient(h); normal=np.stack([-dx*bump*7,-dy*bump*7,np.ones_like(h)],-1);normal/=np.linalg.norm(normal,axis=-1,keepdims=True)
 Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(root/(name+'_Normal.png'))
weave=.25*np.sin(2*np.pi*x*93)*np.cos(2*np.pi*y*91)+.12*np.sin(2*np.pi*x*93)+.1*np.sin(2*np.pi*y*91)+noise(32)*.22+noise(256)*.1
save('WoolBlue',(50,82,84),weave,.6)
save('WoolRust',(119,57,37),weave,.6)
save('Linen',(151,130,93),weave,.5)
straw=.25*np.sin(2*np.pi*(x*38+np.sin(y*12)*.25))+.13*np.sin(2*np.pi*(x*113+y*1.5))+noise(70)*.5
save('Straw',(151,126,65),straw,.65)
save('Leather',(79,51,32),noise(20)*.5+noise(130)*.2+noise(256)*.25,.55)
clay=noise(15)*.45+noise(150)*.16+.12*np.sin(y*2*np.pi*56)
save('Clay',(120,72,47),clay,.3)
rug=np.stack([np.full_like(x,108.),np.full_like(x,71.),np.full_like(x,41.)],-1)
# simple woven border/chevrons; no copying existing artwork
border=(x<.09)|(x>.91)|(y<.065)|(y>.935)
inner=((x>.10)&(x<.145))|((x<.90)&(x>.855))|((y>.07)&(y<.115))|((y<.93)&(y>.885))
rug[border]=[52,65,63];rug[inner]=[164,140,88]
chev=(np.abs((x-.5))<.31)&(y>.18)&(y<.82)&(np.mod(y*6+np.abs(x-.5)*3,1)<.14)
rug[chev]=[154,135,87]
val=np.clip(rug*(1+weave[...,None]*.46),0,255).astype('uint8');Image.fromarray(val).save(root/'Rug_Albedo.png')
dy,dx=np.gradient(weave);normal=np.stack([-dx*4,-dy*4,np.ones_like(weave)],-1);normal/=np.linalg.norm(normal,axis=-1,keepdims=True);Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(root/'Rug_Normal.png')
