import bpy,bmesh,os,json
from math import *
from mathutils import Vector,Euler
from pathlib import Path
os.chdir(Path(__file__).parent)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene;bpy.context.preferences.filepaths.save_version=0
mat=bpy.data.materials.new('Vale')
mat.use_nodes=True
n=mat.node_tree
tex=n.nodes.new('ShaderNodeTexImage')
tex.image=bpy.data.images.load(os.path.abspath('Vale.png'));tex.image.pack()
tex.location=(-530,250)
n.links.new(tex.outputs[0],n.nodes['Principled BSDF'].inputs['Base Color'])
V=[];F=[];U=[];items=[];report={}
def mesh(v,f,k,x,y,z,rot=(0,0,0),uv=None):
 m=Euler(tuple(radians(a) for a in rot)).to_matrix()
 off=len(V)
 V.extend(m@Vector(p)+Vector((x,y,z)) for p in v)
 for i,a in enumerate(f):
  F.append([off+j for j in a])
  t=k if type(k)==int else k[i]
  coords=uv[i] if uv and uv[i] else [(.5+.27*cos(j*tau/len(a)),.5+.27*sin(j*tau/len(a))) for j in range(len(a))]
  U.extend([((t%8+.035+.93*u)/8,1-(t//8+.965-.93*w)/4) for u,w in coords])
def B(k,x,y,z,w,d,h,b=0,r=(0,0,0)):
 bm=bmesh.new();bmesh.ops.create_cube(bm,size=1)
 for p in bm.verts:p.co.x*=w;p.co.y*=d;p.co.z*=h
 if b:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=min(b,.48*min(w,d,h)),segments=1,affect='EDGES')
 bm.verts.index_update()
 mesh([p.co[:] for p in bm.verts],[[p.index for p in f.verts] for f in bm.faces],k,x,y,z,r);bm.free()
def C(k,x,y,z,a,h,N=16,r=(0,0,0),top=None,hole=0,label=None):
 v=[];f=[];ks=[];uv=[]
 for rad,l in [(a,-h/2),(top if top else a,h/2)]+([(hole,-h/2),(hole,h/2)] if hole else []):
  for j in range(N):
   t=(j-N/2)*tau/N;v.append((rad*sin(t),-rad*cos(t),l))
 def face(q,c=k,u=None):f.append(q);ks.append(c);uv.append(u)
 for j in range(N):
  l=(j+1)%N
  s=(j-N/2)/ (N/4)+.5;e=s+4/N
  use=label and s>=0 and e<=1
  face([j,l,l+N,j+N],label if use else k,[(s,0),(e,0),(e,1),(s,1)] if use else None)
  if hole:
   face([l,j,j+2*N,l+2*N]);face([j+N,l+N,l+3*N,j+3*N]);face([l+2*N,j+2*N,j+3*N,l+3*N])
 if not hole:face(list(reversed(range(N))));face(list(range(N,N*2)))
 mesh(v,f,ks,x,y,z,r,uv)
def D(k,x,y,z,a,h,N=16,hole=0):C(k,x,y,z,a,h,N,(90,0,0),hole=hole)
def L(k,x,y,z,w,h,up=False):
 mesh([(-w/2,0,-h/2),(w/2,0,-h/2),(w/2,0,h/2),(-w/2,0,h/2)],[[0,1,2,3]],k,x,y,z,(-90 if up else 0,0,0),[[(0,0),(1,0),(1,1),(0,1)]])
def E(k,x,y,z,a,b,c,N=10,r=(0,0,0)):
 bm=bmesh.new();bmesh.ops.create_uvsphere(bm,u_segments=N,v_segments=7,radius=1)
 bm.verts.index_update()
 mesh([(p.co.x*a,p.co.y*b,p.co.z*c) for p in bm.verts],[[p.index for p in f.verts] for f in bm.faces],k,x,y,z,r);bm.free()
def handle(k,z,w,y,d,h):
 for i in [-1,1]:B(k,i*(w/2-1),y,z+h/2,2,d,h,.35)
 B(k,0,y,z+h,w,d,2,.5)
def end(name):
 lo=Vector(map(min,zip(*V)));hi=Vector(map(max,zip(*V)));center=(lo+hi)/2;center.z=lo.z
 me=bpy.data.meshes.new(name);me.from_pydata([(p-center)*.01 for p in V],[],F)
 layer=me.uv_layers.new()
 for p,u in zip(layer.data,U):p.uv=u
 me.materials.append(mat);me.update()
 assert not me.validate() and min(p.area for p in me.polygons)>0
 o=bpy.data.objects.new(name,me);sc.collection.objects.link(o)
 bpy.context.view_layer.objects.active=o;o.select_set(True)
 bpy.ops.export_scene.fbx(filepath=os.path.abspath(name+'.fbx'),use_selection=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,path_mode='STRIP',use_triangles=True)
 o.select_set(False)
 o.location=((len(items)%5-2)*.48,len(items)//5*.45,0)
 items.append(o);report[name]=dict(cm=list(hi-lo),tris=sum(len(f)-2 for f in F))
 V.clear();F.clear();U.clear()
for rad,h,k,t,name in [(4,11,7,24,'Soup_Can_Closed'),(4.7,7.5,9,25,'Canned_Beans')]:
 C(2,0,0,h/2,rad,h-.24)
 C(k,0,0,h/2,rad+.04,h-1,24,label=t)
 for z in [.22,h-.22]:C(3,0,0,z,rad+.22,.44,24)
 for z in [.67,h-.67]:C(5,0,0,z,rad+.07,.23,24)
 C(2,0,0,h+.04,rad-.42,.1,hole=rad-.65)
 C(1,0,.4,h+.16,1,.24,12,hole=.55)
 end(name)
B(5,0,0,8,10,5,14,.7)
for z in [.9,15.1]:
 B(6,0,0,z,10.5,1.4,1.8,.27)
 for i in range(-5,6):B(5,i*.91,-.71,z,.32,.14,1.1)
L(26,0,-2.51,8,8.8,11)
end('Cracker_Pack')
C(11,0,0,9,4,18)
for z in [1,3,5,13,15,17]:C(12,0,0,z,4.2,.66)
C(13,0,0,9,4.14,7,24,label=27)
C(11,0,0,19.7,4,3.4,top=1.65)
C(12,0,0,22,1.65,1.4);C(13,0,0,23.5,1.92,2.1);C(4,0,0,22.55,1.97,.36)
end('Water_Bottle_Full')
B(7,0,0,8,23,9,16,1.5);B(8,0,0,8,23.2,1,15.8,.4)
handle(0,15,11,0,2.6,4)
for i in [-1,1]:B(3,i*8,-4.4,14,3,1.2,3,.35)
D(4,0,-4.5,8,6,.42,12)
B(7,0,-4.79,8,8,.22,2.6);B(7,0,-4.82,8,2.6,.21,8)
end('First_Aid_Kit')
C(4,0,0,3,3.6,6,hole=1.3);C(16,0,0,3,1.31,6.02,hole=1)
for a in [2.6,3.15]:C(16,0,0,6.02,a,.05,hole=a-.09)
B(20,2.5,-3.45,3,6,.3,5.96,.1);B(9,4,-3.64,3,1.5,.12,5.95)
end('Bandage_Roll')
E(18,0,0,11,10,7,11,14)
for i in [-1,1]:
 B(0,i*9,0,12,2,6,4,.6)
 for a,y,k in [(4.55,-5,0),(3.93,-6,2),(3.36,-6.65,13),(2.95,-6.85,1)]:D(k,i*4.58,y,14,a,1.45)
 B(12,i*4.58-.88,-7.64,15,2.35,.2,.68,.08,(0,-36,0))
for a,y,k in [(5,-6,0),(4.7,-8,19),(5,-10,18),(4,-11,0)]:D(k,0,y,5.7,a,2.25)
for j in range(-2,3):B(2,0,-12.18,5.7+j*1.26,6.7-abs(j),.28,.48,.1)
end('Gas_Mask')
for k,y,a,h in [(0,7,2.4,2),(5,1,2.15,10),(0,-4,2.55,1.6),(5,-8,3.8,2),(0,-9.2,4,1),(3,-9.8,3.35,.4),(4,-10.1,2.85,.3)]:
 D(k,0,y,4,a,h)
C(6,0,-6,4,2.4,3,16,(90,0,0),3.8)
for j in range(4):D(1,0,2+j,4,2.24,.45)
B(0,0,-1.45,6.2,2,3,.7,.27);B(7,0,-1.8,6.65,1.5,1.6,.4,.14)
end('Hand_Flashlight')
for x in [-.83,.83]:
 C(0,x,0,2.3,.75,4.6);C(6,x,0,3.86,.77,1.51);C(3,x,0,4.8,.32,.42)
 C(3,x,0,.14,.77,.28)
 B(20,x,-.78,3.88,.89,.07,.22);B(20,x,-.79,3.88,.22,.07,.89)
 B(5,x,-.75,1.72,.44,.09,1.86,.04,(0,14,0))
end('Battery_Pair_AA')
B(9,0,0,7,24,8,14,1.1);handle(0,13,15,0,2,5)
B(4,0,-4,7,22.5,.75,12,.35)
D(0,-5,-4.5,7,5.29,.66,20)
for j in range(-4,5):B(2,-5,-4.92,7+j,2*sqrt(23-j*j),.33,.42,.12)
B(0,5.6,-4.5,10,9,.6,3.7,.2)
for j in range(13):B(23,2+j*.6,-4.82,10,.16,.1,1+j%2*.75)
B(6,6,-4.92,10,.35,.16,3)
for x in [3.3,8]:
 D(1,x,-5,5,2,1.25);D(6,x,-5.8,5,1.62,.55);B(4,x,-6.1,5.9,.38,.16,1.24)
C(1,10,0,14,1,2);C(3,12,0,20,.27,12,8,(0,20,0));E(0,14,0,25.6,.6,.6,.6,8)
end('Portable_Radio')
B(1,0,0,10,32,21,20,2);B(6,0,0,17,32.3,21.3,3,.95)
handle(0,19,20,0,4,5)
for i in [-1,1]:
 B(0,i*11,0,1,7,19,2,.5)
 for j in range(7):B(22,i*16,-6+j*2,10,.3,.86,7,.12)
B(0,0,-10.5,10,28,1,10,.45)
L(28,0,-11.04,10,8,7)
for x in [-9,9]:
 D(2,x,-11,10,3.7,.66);D(22,x,-11.4,10,3,.4)
 for i in [-1,1]:B(3,x+i*1.2,-11.64,10,.65,.13,1.95)
end('Portable_Power_Station')
# Flat tools
B(2,0,0,1,4,20,1.8,.44);B(13,0,0,1.9,2.35,15,.26,.12)
C(3,0,-12,1,3,2,12,hole=1.6)
B(3,0,10,1,7,4,2.08,.48)
for i in [-1,1]:B(3,i*3.3,13,1,2.5,6,2,.48,(0,0,-i*12))
end('Combination_Wrench')
B(15,0,-1,2.4,3.5,30,3.4,.6);B(0,0,-10,2.4,4.1,13,4,.6)
for y in [-15,-13,-6,-4]:B(6,0,y,2.4,4.18,.8,4.1,.32)
B(1,0,12,2.4,10,5,4.8,.68)
C(3,-6,12,2.4,2.4,3,10,(0,90,0))
for i in [-1,1]:B(2,6,12+i*1.29,1.85,6,1.92,2,.3,(0,18,i*5))
end('Claw_Hammer')
C(0,0,0,1.2,4.5,2.4,24,hole=2.7);C(16,0,0,1.2,2.71,2.42,24,hole=2.3)
B(1,3,-4.33,1.2,6,.32,2.4);B(6,5.6,-4.34,1.2,.85,.38,2.42)
end('Electrical_Tape')
B(6,0,0,3.5,12,6,7,.5);B(0,0,0,6.55,12.35,6.35,1,.25)
L(31,-2,-3.02,3.2,6,5)
for x in [2,4]:
 B(1,x,-3,3.2,1.4,.5,4.7)
 C(12,x,-3.4,3.2,.48,3.4,8)
 for z in [1.65,4.75]:C(3,x,-3.4,z,.59,1.1,8)
end('Fuse_Box')
for z in [.5,9.5]:C(0,0,0,z,5,1,hole=1.6)
C(1,0,0,5,2,8,hole=1.6)
for j in range(10):C([7,8,7][j%3],0,0,1.4+.8*j,4.22,.82,20,top=4.04)
B(7,3,-4.1,2,6,.66,.68,.21);B(15,6.7,-4.1,2,1.6,.42,.43)
end('Wire_Spool')
C(0,0,0,.43,1, .86);C(2,0,0,2,1.3,3)
for j in range(4):C(3,0,0,1+j*.59,1.46,.31)
C(4,0,0,4.6,1.48,3,16,top=2.61)
E(4,0,0,7.15,3,3,3.22,16)
E(20,-1,-2.65,7.9,.46,.25,.84)
end('Spare_Light_Bulb')
B(4,0,0,1.1,6.5,9,2.2,.2)
for z in [.15,.6,1.25,1.83,2.19]:B(8,0,0,z,6.64,9.1,.12,.05)
L(30,0,0,2.27,6.3,8.85,True)
end('Playing_Cards')
B(4,0,0,2,14,20,3.5,.27)
for z in [.2,3.8]:B(17,0,0,z,15,21,.4,.13)
B(13,-7,0,2,2,21,4,.39)
for y in [-8,-7,7,8]:B(5,-7,y,2,2.09,.54,4.09,.18)
B(7,3,-9,1.8,2,7,.19)
L(29,.6,0,4.02,11.9,17,True)
end('Field_Guide')
E(15,0,0,10,7,5,8);E(16,0,-3.5,10,5,2,6)
for i in [-1,1]:
 E(15,i*7,-1,11,2.8,3,5,10,(0,-i*33,0))
 E(15,i*4.9,-4,4,4,4.5,4);E(16,i*4.9,-7.75,4,2.6,1,2.76)
 E(15,i*6,0,25,3.5,2,3.6);E(16,i*6,-1.52,25,2.2,1,2.35)
E(15,0,0,20.5,8,6.3,7,14)
for i in [-1,1]:
 E(22,i*3.1,-5.64,21.6,.83,.75,1)
 E(4,i*3.1-.22,-6.29,21.93,.23,.18,.22,8)
 E(9,i*2,-5,14.3,2.5,1.3,1.7,8,(0,i*20,0))
E(23,0,-6,14.3,1.23,1,1.21)
E(16,0,-5.7,18.7,3.7,2.1,2.66);E(21,0,-7.7,19.54,1.43,.74,1)
B(21,0,-7.83,18.5,.25,.18,1.4)
end('Teddy_Bear')
json.dump(report,open('sizes.json','w'),indent=2)
sc.unit_settings.system='METRIC'
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Shelter20.blend'))
cam=bpy.data.cameras.new('Overview');cam.type='ORTHO';cam.ortho_scale=10
ob=bpy.data.objects.new('Camera',cam);sc.collection.objects.link(ob);sc.camera=ob
ob.location=(0,-12,0);ob.rotation_euler=(pi/2,0,0)
for i,o in enumerate(items):
 o.location=(0,0,0);o.rotation_euler=(radians(56 if i in [7,11,12,13,17,18] else 19),0,radians(-24 if i in [7,11,12,18] else 16))
 bpy.context.view_layer.update()
 pts=[o.matrix_world@p.co for p in o.data.vertices]
 a=Vector(map(min,zip(*pts)));b=Vector(map(max,zip(*pts)))
 s=1.62/max((b-a).x,(b-a).z)
 o.scale=(s,s,s);o.location=Vector((i%5*2-4,0,3-i//5*2))-(a+b)*s/2
sc.world=bpy.data.worlds.new('World');sc.world.color=(.67,.72,.83)
for pos,power in [((-4,-6,7),1150),((5,2,5),900),((2,-8,0),560)]:
 bpy.ops.object.light_add(type='AREA',location=pos)
 l=bpy.context.object;l.data.energy=power;l.data.shape='DISK';l.data.size=5;l.rotation_euler=(-l.location).to_track_quat('-Z','Y').to_euler()
sc.render.engine='CYCLES';sc.cycles.samples=9;sc.cycles.max_bounces=2
sc.view_settings.view_transform='Standard';sc.view_settings.exposure=-.85
sc.render.film_transparent=True
sc.render.resolution_x=1800;sc.render.resolution_y=1440;sc.render.resolution_percentage=100
sc.render.filepath=os.path.abspath('sheet.png')
bpy.ops.render.render(write_still=True)


