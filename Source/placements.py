from pathlib import Path
import random, math, numpy as np
BASE=Path(__file__).resolve().parents[1]; PREV=BASE.parent/'v6/Assets/NordicLandscapeV6/Data'
r=random.Random(7514)
H=np.fromfile(PREV/'Height257.bytes',dtype='<u2').reshape(257,257)/65535*14-4
A=np.fromfile(PREV/'Layers512.bytes',dtype=np.uint8).reshape(512,512,4)/255
rocks=[]
for line in (PREV/'Placements.txt').read_text().splitlines():
    if not line or line.startswith('#'):continue
    model,x,z,sx,sy,sz,yaw=line.split(',');x,z,sx,sy,sz=map(float,[x,z,sx,sy,sz])
    # Conservative footprint for actual rock meshes; small pebbles need not exclude grass.
    rr={'Crag_A':1.72,'Crag_B':1.91,'Crag_C':1.35,'Shelf':1.86,'Boulder':.80}[model]*max(sx,sz)
    rocks.append((x,z,rr,model))
def idx(x,z,n):
    return int(max(0,min(n-1,round((z+42)/96*(n-1))))),int(max(0,min(n-1,round((x+45)/90*(n-1)))))
houses=[(5.4,9.5,4.4,3.6),(-6.2,14,2.7,2.5),(7.6,18,2.7,2.5)]
def avoid(x,z,pad,trees=False):
    if not(-40<x<40 and -37<z<49):return True
    hy,hx=idx(x,z,257);ay,ax=idx(x,z,512);h=H[hy,hx];a=A[ay,ax]
    if h<-.24 or a[1]>(.43 if trees else .35) or a[3]>.49: return True
    if abs(x)<5.5 and -16<z<-8: return True
    if any(abs(x-cx)<hw+pad and abs(z-cz)<hd+pad for cx,cz,hw,hd in houses):return True
    if abs(x)<5.9+pad and -7<z<18 and trees:return True
    if any(math.hypot(x-rx,z-rz)<rr+pad*.45 for rx,rz,rr,model in rocks if model!='Boulder' or rr>.46):return True
    # guard v4 torch/fire and crates; grass may grow alongside but not through them
    for px,pz in [(2,5.3),(-3.4,5.3),(-1.7,10.6),(-4.7,8.2),(4.2,6.5),(-9.5,8)]:
        if math.hypot(x-px,z-pz)<pad+.6:return True
    return False
P=[];trees=[]
def add(model,x,z,s,yaw=None):
    P.append((model,x,z,s,r.uniform(0,360) if yaw is None else yaw))
def tree(x,z,old=False):
    if avoid(x,z,.70,True) or any(math.hypot(x-a,z-b)<3.55 for a,b in trees):return False
    model=r.choices(['Spruce_A','Spruce_B','Pine_C'],[.45,.35,.20])[0]
    add(model,x,z,r.uniform(.69,1.03) if old else r.uniform(.83,1.23));trees.append((x,z));return True
for x,z in [(-13,4),(-14,10),(-11,20),(14,3),(14,13),(-10,-5),(11,-5),(12,23),(-16,25),(-8,27),(17,28),(16,-2)]:
    if not tree(x,z,True):
        for _ in range(15):
            if tree(x+r.uniform(-2.2,2.2),z+r.uniform(-2.2,2.2),True):break
# Additional forest along outer slopes and behind village; avoid rows.
for i in range(2400):
    if len(trees)>=48:break
    region=r.choice(['back','left','right'])
    if region=='back':x,z=r.uniform(-33,33),r.uniform(25,45)
    else:x,z=r.uniform(13,36)*(-1 if region=='left' else 1),r.uniform(-8,37)
    tree(x,z)
# no trees on central path gap; lower vegetation in mixed clusters.
for species,count in [('Fern',48),('Shrub',38)]:
    pts=[]
    for i in range(3500):
        if len(pts)>=count:break
        x,z=r.uniform(-23,23),r.uniform(-11,31)
        if avoid(x,z,.6) or any(math.hypot(x-a,z-b)<.65 for a,b in trees):continue
        if any(math.hypot(x-a,z-b)<1.5 for a,b in pts):continue
        add(species,x,z,r.uniform(.60,1.25));pts.append((x,z))
# 340 multi-tuft grass patches, biased to walkable meadow near houses and trail edges.
grass=[]
for i in range(6500):
    if len(grass)>=340:break
    x,z=r.uniform(-21,21),r.uniform(-11,29)
    if avoid(x,z,.38) or any(math.hypot(x-a,z-b)<.33 for a,b in trees):continue
    if any(math.hypot(x-a,z-b)<.82 for a,b in grass):continue
    add(r.choice(['Grass_A','Grass_B']),x,z,r.uniform(.62,1.16));grass.append((x,z))
out=BASE/'Assets/NordicForestV7/Data/Planting.txt'
out.write_text('# model,x,z,scale,yaw\n'+'\n'.join(','.join([n]+[f'{v:.4f}' for v in vals]) for n,*vals in P)+'\n')
from collections import Counter
print('plantings',len(P),Counter(n for n,*_ in P))
assert len(trees)==48 and len(grass)==340
