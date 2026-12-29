from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
p=Path('build/Assets/NordicArchitectureV5/Textures')
N=768
rng=np.random.default_rng(59382)
y,x=np.mgrid[:N,:N]/N
def noise(h,w):
    grid=rng.random((h,w))
    return map_coordinates(grid,[y*h,x*w],order=3,mode='grid-wrap')
def norm(a):
    return (a-a.min())/(a.max()-a.min()+1e-9)
def save(a,path):
    Image.fromarray(np.uint8(np.clip(a,0,1)*255+.5)).save(p/path)
def material(name,base,detail,height,rough,metal=0):
    rgb=np.array(base)[None,None,:]/255 * detail[:,:,None]
    save(rgb,name+'_Albedo.png')
    dy=(np.roll(height,-1,axis=0)-np.roll(height,1,axis=0))*5
    dx=(np.roll(height,-1,axis=1)-np.roll(height,1,axis=1))*5
    n=np.stack([-dx,dy,np.ones_like(dx)],axis=-1); n/=np.linalg.norm(n,axis=-1,keepdims=True)
    save(n*.5+.5,name+'_Normal.png')
    smooth=1-np.clip(rough,.04,.98)
    save(np.stack([np.full_like(smooth,metal)]*3+[smooth],axis=-1),name+'_MetallicSmoothness.png')
    ao=np.clip(.68+.32*norm(height),0,1)
    save(np.stack([ao]*3,axis=-1),name+'_AO.png')
# seamless fibres, growth rings and subtle weathering
warp=.025*(noise(7,7)-.5)+.011*np.sin(2*np.pi*(y*2+x))
grain=.5+.5*np.sin(2*np.pi*(x*37+warp*37+.12*np.sin(2*np.pi*y*3)))
streak=noise(7,100); pores=noise(35,220)
weather=noise(8,10); grain2=noise(20,70)
cracks=np.maximum(0,(streak-.79)*5)
h=norm(.45*grain+.45*streak+.1*pores-.30*cracks)
material('Timber',(116,85,60),.63+.44*weather+.22*grain2+.15*grain-.42*cracks,h,.76+.14*weather)
material('Trim',(77,56,43),.7+.40*weather+.20*grain2-.24*cracks,h,.73+.14*weather)
material('Shingle',(78,76,62),.65+.48*weather+.22*grain+.20*streak-.30*cracks,h,.78+.14*weather)
coarse=noise(12,11); med=noise(38,36); fine=noise(96,99); grit=noise(320,320)
h=norm(.44*coarse+.28*med+.20*fine+.08*grit)
material('Stone',(120,121,112),.63+.35*coarse+.28*med+.22*fine+.12*grit,h,.77+.17*med)
h=norm(.25*coarse+.3*med+.25*fine+.2*grit)
material('Iron',(67,66,61),.69+.35*med+.30*fine+.13*grit,h,.48+.24*med,.82)
print('textures:',len(list(p.glob('*.png'))))
