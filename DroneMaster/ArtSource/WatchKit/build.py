import bpy as b,bmesh, numpy as np
from mathutils import Vector as V,Matrix
from math import *
from pathlib import Path
src=Path(__file__).resolve().parent
out=src.parents[1]/'Assets/WatchKit'
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
M=[]
for name,h,m,r in [('Obsidian','222733',.48,.32),('Titanium','626C80',.76,.29),('Carbon','303845',.38,.35),('Signal','ff6309',.22,.25),('Steel','adb6c6',.88,.24),('Rubber','10141b',.05,.48),('Copper','ca642e',.82,.23),('Optics','105174',.55,.1),('Iris','040d19',.32,.08)]:
 mat=b.data.materials.new('WK_'+name);M.append(mat);mat.use_nodes=True
 p=mat.node_tree.nodes.get('Principled BSDF')
 c=tuple((i/255)**2.2 for i in bytes.fromhex(h))+(1,)
 mat.diffuse_color=c;p.inputs['Base Color'].default_value=c;p.inputs['Metallic'].default_value=m;p.inputs['Roughness'].default_value=r
 if name in ['Carbon','Titanium']:
  y,x=np.indices((2048,2048));rng=np.random.default_rng(3)
  u=(x+y)/16;v=(x-y)/16
  a=np.where((np.floor(u)+np.floor(v))%4<2,.74+.59*np.sin(pi*(u%1))+.08*np.sin(32*pi*u),.43+.36*np.sin(pi*(v%1))+.06*np.sin(32*pi*v)) if name=='Carbon' else 1+rng.normal(0,.055,(2048,1))+rng.normal(0,.026,x.shape)
  im=b.data.images.new(name,2048,2048)
  im.pixels.foreach_set(np.stack([a*i for i in c[:3]]+[np.ones_like(a)],-1).astype('f').ravel());im.filepath_raw=str(out/(name+'.png'));im.file_format='PNG';im.save();im.pack()
  t=mat.node_tree.nodes.new('ShaderNodeTexImage');t.image=im;mat.node_tree.links.new(t.outputs[0],p.inputs[0])
S=(-1,1)
def R(a):return Matrix.Rotation(a,3,'Z')
X=Matrix.Rotation(pi/2,3,'Y');Y=Matrix.Rotation(pi/2,3,'X')
def geo(rows,k,d=0,loop=False):
 n=len(rows[0]);l=len(rows);bm=bmesh.new()
 vs=[[bm.verts.new(q) for q in row] for row in rows]
 for i in range(0 if loop else 1,l):
  for j in range(n):bm.faces.new([vs[i-1][j-1],vs[i-1][j],vs[i][j],vs[i][j-1]])
 if not loop:
  bm.faces.new(vs[0][::-1]);bm.faces.new(vs[-1])
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 if d:bmesh.ops.bevel(bm,geom=[e for e in bm.edges if e.calc_face_angle()>.55],offset=d,segments=3,affect='EDGES',clamp_overlap=True)
 bm.normal_update()
 for e in bm.edges:
  if not e.is_manifold:raise Exception('open')
  e.smooth=e.calc_face_angle(0)<.78
 bm.verts.index_update();o=len(P)
 P.extend([tuple(v.co*.001) for v in bm.verts])
 for f in bm.faces:F.append(([o+v.index for v in f.verts],k))
 E.extend(tuple(o+v.index for v in e.verts) for e in bm.edges if not e.smooth)
 bm.free()
def box(q,size,k=0,d=1,A=R(0)):
 geo([[V(q)+A@V((x*size[0]/2,y*size[1]/2,z*size[2]/2)) for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]] for z in S],k,d)
def lat(q,profile,k,A=R(0),n=64,loop=False,d=0):
 geo([[V(q)+A@V((r*cos(i*tau/n),r*sin(i*tau/n),z)) for i in range(n)] for r,z in profile],k,d,loop)
def cy(q,r,h,k=0,d=.3,A=R(0),n=48,inner=0):
 lat(q,[(r,-h/2),(r,h/2)]+([(inner,h/2),(inner,-h/2)] if inner else []),k,A,n,bool(inner),d)
def screw(q,A=R(0)):
 cy(q,1.65,.65,4,.14,A,20);cy(V(q)+A@V((0,0,.34)),.86,.1,5,0,A,6)
def beam(a,b,w,h,k,d=1):
 v=V(b)-V(a);box((V(a)+V(b))/2,(w,h,v.length),k,d,v.to_track_quat('Z','Y').to_matrix())
def flush(name):
 me=b.data.meshes.new(name);offset=V((0,0,-.038 if name=='Pitch' else 0));me.from_pydata([V(q)-offset for q in P],[],[f for f,k in F]);me.update()
 assert not me.validate()
 keys=sorted(set(k for f,k in F))
 for k in keys:me.materials.append(M[k])
 sharp=set(tuple(sorted(e)) for e in E)
 for e in me.edges:e.use_edge_sharp=e.key in sharp
 uv=me.uv_layers.new()
 for f,(_,k) in zip(me.polygons,F):
  f.material_index=keys.index(k);f.use_smooth=True
  ax=max(range(3),key=lambda i:abs(f.normal[i]))
  for j in f.loop_indices:
   x,y,z=P[me.loops[j].vertex_index];uv.data[j].uv=V(((y,z),(x,z),(x,y))[ax])*4
 ob=b.data.objects.new(name,me);col.objects.link(ob);ob.parent=root;ob.location=offset
 md=ob.modifiers.new('Machined','WEIGHTED_NORMAL');md.keep_sharp=True
 P.clear();F.clear();E.clear()
def socket(name,q):
 ob=b.data.objects.new(name,None);col.objects.link(ob);ob.parent=root;ob.location=V(q)*.001;ob.empty_display_size=.005
def frame(g):
 for i in S:
  for j in S:
   x=i*146;y=j*124
   socket('Motor_'+('F' if j<0 else 'B')+('L' if i<0 else 'R'),(x,y,0))
   a=(i*50,j*43,-10);c=(x,y,-10)
   beam(a,c,18+g*2,17,2,2)
   for t in [.12,.89]:
    q=V(a).lerp(V(c),t);v=(V(c)-V(a)).normalized()
    beam(q-v*10,q+v*10,22+g*2,18,0,2)
    beam(q-v,q+v,22.5+g*2,18.5,3 if g else 1,.4)
   for z,r,h,k in [(-11,19,18,0),(-3,19.2,1.6,3),(-1,18,2,1),(-20,16,3,5)]:cy((x,y,z),r,h,k)
   beam((x,y,-17),(x+i*13,y,-105),15,15,0,2)
   beam((x,y-7.7,-26),(x+i*10,y-7.5,-94),2,1.6,3,.7)
   cy((x+i*13,y,-106),9,5,5)
   if g==3:
    cy((x,y,25),110,35,2,1,R(0),128,105)
    for z,k in [(8,0),(42,1),(39,3)]:cy((x,y,z),111,3,k,.6,R(0),128,104)
    for u in [0,pi/2,pi,3*pi/2]:
     v=R(u)@V((1,0,0));beam(V(c)+v*14,V((x,y,11))+v*107,8,7,0)
 socket('CameraMount',(0,-72,-23));socket('AccessoryMount',(0,49,-23))
 socket('BatteryMount',(0,36,-14.6))
 for y in [-72,49]:box((0,y,-20),(65,54,6),0,2)
 box((0,25,-18.5),(85,143,5),0,1.4)
 # Longitudinal sections: station, half beam, crown, shoulder, keel.
 stations=[(-122,24,7,2,-9),(-118,35,10,4,-12),(-109,46,15,7,-16),(-94,54,22,10,-19),(-76,58,29,13,-21),(-54,59,35,15,-22),(-36,58,38,16,-22),(-8,56,40,17,-22),(28,54,40,17,-22),(58,54,39,16,-22),(82,53,38,14,-21),(94,52,36,12,-20),(105,48,32,10,-18),(118,40,24,7,-14),(127,29,16,3,-9),(130,20,12,2,-7)]
 rows=[(y,w+(g-1)*min(2,max(0,(w-48)*.35)),z+(g-1)*min(1,z/30),h,bottom) for y,w,z,h,bottom in stations]
 def deck(row):
  y,w,z,h,bottom=row
  a=min(w*.78,40)
  return [(x,y,u) for x,u in [(-w,h),(-w*.97,h+4),(-a,z-4),(-a*.76,z-1),(-a*.52,z),(a*.52,z),(a*.76,z-1),(a,z-4),(w*.97,h+4),(w,h),(w*.94,h-2),(a*.97,z-6),(-a*.97,z-6),(-w*.94,h-2)]]
 geo([deck(row) for row in rows],1,.75)
 for i in S:
  geo([[(i*x,y,u) for x,u in [(39,h-3),(39,z-5),(40,z-4),(w*.96,h),(w,h-4),(w-1,bottom+8),(w-7,bottom+1),(39,bottom+1)]] for y,w,z,h,bottom in rows[5:13]],0,.7)
  for k in range(5,11):
   def seam(row):
    y,w,z,h,bottom=row
    return (i*(w-.5),y,h-4)
   beam(seam(rows[k]),seam(rows[k+1]),2,2,3 if g==3 else 2,.5)
  for y in range(5,46,6):
   w=54+(g-1)*2+max(0,28-y)/18
   beam((i*w,y,-10),(i*(w+.6),y+4,7),3.3,3.4,5,.7)
  if g==0:
   for y in [-27,55,80]:
    cy((i*46,y,-2),4,31,4)
    screw((i*46,y,14))
 def solid(row):
  y,w,z,h,bottom=row
  a=min(w*.78,40)
  return [(x,y,u) for x,u in [(-w,h-2),(-a,z-5),(a,z-5),(w,h-2),(w-1,bottom+8),(w*.78,bottom),(-w*.78,bottom),(-w+1,bottom+8)]]
 geo([solid(row) for row in rows[:6]],0,1.3)
 geo([solid(row) for row in rows[11:]],0,1.3)
 # Flush woven insert follows the crown, including its fore/aft roll-off.
 def insert(row,width,dz):
  y,w,z,h,bottom=row
  return [(x,y,u+z+dz) for x,u in [(-width,-1),(-width,.05),(-width+.7,.38),(width-.7,.38),(width,.05),(width,-1)]]
 widths=[11,16,19,20,20,19,18,17,14,10]
 end=[8,10,11,12][g]
 geo([insert(rows[k],widths[k-2]+.85,.05) for k in range(2,end)],5,.14)
 geo([insert(rows[k],widths[k-2],.45) for k in range(2,end)],2,.15)
 for i in S:
  for k in range(1,4):
   def brow(row):
    y,w,z,h,bottom=row
    return (i*w,y,h+.3)
   beam(brow(rows[k]),brow(rows[k+1]),2.5,2.5,3,.7)
  if g>=2:lens(i*31,-118,-3,6)
  if g==3:
   for y in [62,69,76]:beam((i*31,y,38),(i*40,y+4,34),2,2,5,.5)
  for k in [12,13]:
   y,w,z,h,bottom=rows[k]
   box((i*14,y,z+.25),(19,2,1.2),5,.5)
 box((0,-122,-2),(36,2,8),5,.9)
 for j in range(-14,15,4):box((j,-123,-2),(1,1,6),0,.35)

def motor(g):
 for z,r,h,k in [(2,16,4,5),(5,19,3,0),(7,19,1,3),(16,10,18,0),(26,9,6,1),(30,7,5,5)]:cy((0,0,z),r,h,k)
 lat((0,0,0),[(19,8),(20,9),(20,21),(19,23),(17.5,23),(17.5,8)],1 if g!=2 else 2,loop=True,d=.45)
 for i in range(12):
  a=R(i*pi/6)
  for j in range(6):
   cy(a@V((14,0,10+j*2)),3.45,1.94,6,.65,a,20,1.5)
  beam(a@V((8,0,25)),a@V((19,0,22)),2,2,0,.45)
 if g==3:
  for z,r,h,k in [(20,92,32,2),(36,93,4,1),(6,93,4,0),(12,92.5,2,3)]:cy((0,0,z),r,h,k,.65,R(0),128,86)
  for i in range(8):
   a=R(i*pi/4);beam(a@V((12,0,6)),a@V((89,0,7)),6,4,1)
   box(a@V((92,0,20)),(5,8,35),0,1,a);screw(a@V((90,0,38)))
 flush('Stator')
 n=[2,3,4,10][g]
 for i in range(n):
  a=R(tau*i/n+.32)
  def blade(t):
   w=(5+9*sin(t*pi*.82))*(.88 if g==2 else 1)
   return [a@V((6+t*(78 if g==3 else 92),8*t*t+w*cos(j*pi/8), (29 if g==3 else 34)+w*cos(j*pi/8)*(.56-.37*t)+1.1*sin(j*pi/8)-cos(j*pi/8)**2)) for j in range(16)]
  geo([blade(i/24) for i in range(24)],2 if g==2 else 0)
  geo([blade(23/24),blade(1)],3 if g<3 else 1)
 z=29 if g==3 else 34
 cy((0,0,z),11,6,0,1)
 lat((0,0,z),[(9,3),(9,5),(7,7),(4,9),(1,10)],4,d=.4)
 for i in range(3):screw(R(tau*i/3)@V((6,0,z+7.6)))
 flush('Rotor')
def pack(g,supply=False):
 if supply:
  supply_case()
  return
 # Rounded longitudinal cell case with inset ends
 def slab(y,w,h,z,depth,k,d):box((0,y,z),(w,depth,h),k,d)
 def panel(x,y,z,w,h,k,th=1,d=.6):box((x,y,z),(w,th,h),k,d)
 def jack(x,z,r):
  for y,rad,h,k,hole in [(-51,r+1.3,2,5,0),(-52,r,2,4,.72*r),(-54,r*.78,4,1,.55*r),(-55,r*.54,1,5,0),(-55.6,r*.28,1,6,0)]:
   cy((x,y,z),rad,h,k,.2,Y,48,hole)
 if g==0:
  # Plain polymer wrap, folded seam and pair of balance leads
  slab(5,51,35,18,86,1,4)
  slab(-34,51.8,35.8,18,10,0,2)
  panel(0,-39,18,47,32,1,2,1)
  panel(-12,-40,24,14,10,5,2)
  panel(-12,-41,24,11,7,0,2)
  panel(11,-40,24,9,9,5,1.6)
  panel(11,-41,24,6,5,3)
  panel(0,-40,13,40,11,0,1.3)
  for j in S:
   x=-12+2*j
   cy((x,-42,24),2.1,3,5,.3,Y)
   a,b1,c,d=map(V,[(x,-43,24),(x,-78,23),(-9,-68+j*2,6),(3,-64+j*2,6)])
   def spline(t):return a*(1-t)**3+3*b1*t*(1-t)**2+3*c*t*t*(1-t)+d*t**3
   rings=[]
   for n in range(41):
    t=n/40;axis=(spline(t+.001)-spline(t-.001)).normalized()
    v=axis.cross(V((1,0,0))).normalized();u=axis.cross(v)
    rings.append([spline(t)+1.46*(u*cos(i*pi/10)+v*sin(i*pi/10)) for i in range(20)])
   geo(rings,5 if j<0 else 0)
  box((8,-64,6),(14,12,8),0,1.4)
  box((15,-64,6),(5,13,9),1,.75)
  for j in S:
   cy((17.6,-64+j*3,6),2.4,1,5,.1,X)
   cy((18,-64+j*3,6),1.65,.6,6,.1,X,32,1)
  box((10,-64,10),(9,5,1.6),4,.35)
 elif g==1:
  # Clamshell, gasket, corner boots, wrap straps and sprung side clasp
  slab(0,60,24,12,98,0,5)
  slab(0,60.5,4,24,98.5,5,1.8)
  slab(0,60,16,33,98,1,5)
  for z in [22,26]:slab(0,61,1.6,z,99,1,.75)
  box((0,0,41),(39,38,1),5,.45)
  box((0,0,41.5),(37,36,1),2,.45)
  for i in S:
   slab(i*30,65,44,21,10,0,2)
   slab(i*30,66,44.6,21,6,1,1)
   for j in S:
    for z in [5,36]:
     box((i*25,j*44,z),(14,14,11),0,3)
     box((i*27,j*46,z),(10,11,9),1,2)
     screw((i*27,j*46,z+4.5))
   for delta,w,h,k in [(0,28,19,5),(2,25,17,4),(3,21,13,0),(4,17,10,1)]:
    box((i*(30+delta),0,23),(3,w,h),k,1.2)
   box((i*35,0,18),(2,16,1.3),3,.45)
   cy((i*34,0,31),1.6,23,4,.25,Y)
 elif g==2:
  slab(0,54,34,21,93,0,3)
  for x in range(-24,25,4):box((x,0,39),(1.8,84,5),1,.75)
  for i in S:
   for z in range(5,39,4):box((28*i,0,z),(5,84,1.9),1,.75)
   slab(i*45,64,43,21,10,1,2.8)
   slab(i*43,65,43.5,21,2,0,.8)
   for j in S:
    for z in [4,38]:
     box((28*j,45*i,z),(9,12,8),1,1.8)
     screw((28*j,51*i,z),Y)
  panel(0,-50,21,53,32,0,1.3)
  for z in [12,29]:jack(12,z,5.6)
  for z,h in [(12,7),(29,12)]:
   panel(-13,-51,z,19,h,4,3)
   panel(-13,-53,z,16,h-2,5,2)
   for j in range(5):panel(-19+j*3,-54,z,1,h-4,6 if z==12 else 1,1,.2)
  panel(-13,-52,19,12,1.6,3)
 else:
  # Recessed side channels between sloped armour cheeks
  slab(0,59,40,21,97,2,5)
  for i in S:
   for z in [7,35]:
    geo([[(i*x,y,z+v) for y,v in [(-41,-6),(-22,-6),(-17,-2),(17,-2),(22,-6),(41,-6),(41,6),(-41,6)]] for x in [28,32]],1,.8)
   box((30*i,0,22),(2,58,10),5,.9)
   box((31*i,0,22),(1,42,2),3,.45)
   box((16*i,0,41),(27,81,3),1,1.2)
   box((16*i,0,42.6),(1.4,75,.7),0,.3)
   slab(i*32,68,44,21,13,0,2.6)
   slab(i*32,69,44.6,21,9,1,1.4)
   for j in S:
    for z in [9,33]:
     box((34*j,i*32,z),(2,7,6),5,.65)
     screw((35*j,i*32,z),X)
    box((j*19,i*32,43),(10,7,1.3),0,.45)
    screw((j*19,i*32,43.6))
  slab(-46,65,43,21,11,1,4)
  panel(0,-51,21,59,39,0,2,1)
  for z,h,w in [(21,17,31),(38,6,28),(4,6,28)]:
   panel(0,-52,z,w,h,4,2,1)
   panel(0,-53,z,w-2,h-2,5,2,.8)
   panel(0,-54,z,w-5,h-3,1 if z==21 else 0,1.5)
  for j in S:
   for z in [8,34]:screw((j*23,-52.5,z),Y)
   box((j*28,-47,21),(8,13,16),1,2)
   panel(j*28,-54,21,5,12,0)


def supply_case():
 g=1;supply=True
 w=30+g if not supply else 29
 box((0,0,20),(2*w,92,40),2 if g==2 else 0,6)
 for i in S:
  box((0,i*45,20),(2*w+1,9,40),1,3)
  box((0,i*49,20),(2*w-7,3,33),0,2)
  for j in S:
   for z in [7,33]:screw((j*(w-8),i*50.6,z),Y)
  if g:
   y=i*30
   box((0,y,20),(2*w+4,10,41),1,2)
   box((0,y,20),(2*w+5,5,42),0,2)
   for j in S:screw((j*(w-5),y,41))
  box((w*i,0,21),(2,50,17),5,1)
  for z in range(15,29,3 if g==2 else 6):box(((w+1)*i,0,z),(2,43,1.6),3 if g in (1,3) else 1,.5)
 box((0,0,39),(w*1.48,49,4),2 if g else 1,2)
 if g==3:
  for i in S:
   box((i*24,0,41),(11,96,6),1,2)
   box((i*24,0,44),(3,78,1),3,.4)
   for y in S:box((i*32,y*39,21),(8,18,40),1,2)
  for y in range(-18,20,6):box((0,y,42),(30,3,2),0,.7)
 if g==2:
  for x in range(-21,22,4):box((x,0,42),(2,80,3),1,.65)
 if supply:
  for i in S:box((0,i*30,3),(16,13,8),4,1)
  box((0,-51,20),(30,3,11),1,1)
def lens(x,y,z,r):
 for a,h,u,v,k in [(0,.42,1,.7,0),(.28,.19,.97,.72,1),(.4,.08,.94,.7,4),(.46,.05,.9,.72,0),(.13,.46,.73,.52,5),(.28,.11,.58,.47,7)]:
  cy((x,y-a*r,z),r*u,r*h,k,.19,Y,64,r*v)
 lat((x,y,z),[(r*.53,r*.15),(r*.53,r*.29),(r*.36,r*.36),(r*.18,r*.39),(.1,r*.4)],7,Y)
 cy((x-r*.19,y-r*.39,z+r*.21),r*.064,.2,4,.04,Y)
def cam(g):
 box((0,0,-3),(42,36,6),1,2)
 for i in S:
  for j in S:cy((18*i,15*j,-4),6,7,0);screw((18*i,15*j,-8))
 cy((0,0,-10),14,9,0);cy((0,0,-12),14.2,1.4,3)
 if g==3:
  lat((0,0,-37),[(31*sin(i*pi/40),31*cos(i*pi/40)) for i in range(1,40)],1)
  cy((0,0,-39),32,6,0);cy((0,0,-39),32.2,1,3)
  lens(0,-29,-28,10)
  for i in S:
   for z in [-24,-51]:lens(i*15,-23,z,5)
  return
 w=[19,27,24][g]
 box((0,0,-16),(2*w+12,13,6),0,2)
 for i in S:
  box(((w+4)*i,0,-28),(6,13,27),1,2)
  for a,r,k in [(4,12,0),(8,10,3),(9,9,1),(11,6,2)]:cy(((w+a)*i,0,-38),r,3,k,.5,X)
 flush('Yoke')
 box((0,0,-38),(w*2,35,34 if g!=2 else 42),0,6)
 box((0,-16,-38),(w*2-3,5,30 if g!=2 else 38),1,2)
 if g==1:
  for i in S:lens(i*11,-20,-38,10)
 else:lens(-4 if g else 0,-20,-38,15 if g==0 else 18)
 if g==2:
  for z in [-27,-38,-49]:lens(17,-19,z,3.6)
  for y in range(-10,15,4):box((0,y,-17),(36,2,2),1,.5)
def payload(g):
 if g==2:
  pack(1,True)
  for n,q in enumerate(P):P[n]=(q[0],q[1],-q[2])
  for f,k in F:f.reverse()
  return
 for y in S:box((0,22*y,-4),(74,11,8),1,2)
 for i in S:
  box((i*18,0,-6),(10,63,10),2,2)
  if g==1:
   for j in S:
    a=(i*16,j*30,-27);v=V((i*31,j*6,19*j))
    beam(a,V(a)+v,2,2,1,.7);beam(a,V(a)+v*.32,5,5,0,1)
 if g==1:
  lat((0,0,-30),[(4,-54),(16,-49),(21,-39),(21,39),(17,49),(6,54)],0,Y,d=2)
  for j in S:
   cy((0,j*36,-30),21.4,3,3,.5,Y)
   box((20*j,0,-30),(4,46,17),1,1)
   for y in range(-15,17,5):box((22*j,y,-30),(2,2,11),5,.5)
  return
 for i in S:
  x=i*23;r=17 if g==0 else 11
  box((x,0,-12),(11,46,12),0,2)
  q=(x,0,-30)
  lat(q,[(r*.75,-60),(r,-37),(r,33),(r*.92,44),(r*.67,54),(r*.3,62 if not g else 75),(1,64 if not g else 81)],1,Y,d=1)
  for y in [-36,23,34]:cy((x,y,-30),r+.3,3,3 if y==34 else 0,.4,Y)
  cy((x,60,-30),r*.78,4,0,.4,Y,48,r*.51)
  for j in range(4):
   a=Y@R(pi/4+j*pi/2)
   geo([[V(q)+a@V((u,v,t)) for u,t in [(r*.55,-32),(r+9,-51),(r+10,-62),(r*.55,-58)]] for v in S],0,.4)
P=[];F=[];E=[];parts=[]
for row,fn in enumerate([frame,motor,pack,cam,payload]):
 for g in range(4):
  name=['Frame','Engine','Battery','Camera','Accessory'][row]+'_'+'CBAS'[g]
  col=b.data.collections.new(name);s.collection.children.link(col)
  root=b.data.objects.new(name,None);col.objects.link(root);root.empty_display_size=.01
  fn(g)
  if P:flush('Pitch' if row==3 and g<3 else 'SM_'+name)
  tris=sum(len(o.data.loop_triangles) for o in root.children if o.type=='MESH')
  print(name,tris)
  assert tris<250000
  b.ops.object.select_all(action='DESELECT')
  for o in col.objects:o.select_set(True)
  b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',bake_anim=False,use_triangles=True)
  parts.append(root)
  root.location=((g-1.5)*.65,(2-row)*.6,0)
from mathutils.bvhtree import BVHTree
def tree(root,offset):
 o=next(o for o in root.children if o.type=='MESH')
 mesh=o.data
 return BVHTree.FromPolygons([v.co+offset for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons],epsilon=0)
for f in parts[:4]:
 a=tree(f,V((0,0,0)))
 for battery in parts[8:12]:
  bvh=tree(battery,V((0,.036,-.0146)))
  print('CLEARANCE',f.name,battery.name,len(a.overlap(bvh)))

s.world=b.data.worlds.new('Studio');s.world.color=(.18,.22,.31)
s.render.engine='CYCLES';s.cycles.samples=5;s.cycles.use_denoising=True
s.render.resolution_percentage=100
s.view_settings.view_transform='AgX'
s.view_settings.look='AgX - Medium High Contrast'
b.ops.object.camera_add(location=(0,0,6));c=s.camera=b.context.object;c.data.type='ORTHO'
def light(x,y,z,w,size,color):
 b.ops.object.light_add(type='AREA',location=(x,y,z));o=b.context.object;o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler();o.data.energy=w;o.data.shape='RECTANGLE';o.data.size=size;o.data.size_y=size*.32;o.data.color=color
light(-2,3,4,580,5,(1,.94,.9));light(3,-1,2,420,4,(.56,.73,1));light(-2,-3,1,320,3,(.74,.84,1))
b.ops.mesh.primitive_plane_add(size=30,location=(0,0,-.41));b.context.object.data.materials.append(M[5])
c.data.ortho_scale=3.6
b.ops.wm.save_as_mainfile(filepath=str(src/'WatchKit.blend'))
exec(compile((src/'photos.py').read_text(encoding='utf-8-sig'),str(src/'photos.py'),'exec'))





