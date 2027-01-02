import bpy as b
from mathutils import Matrix,Vector
from pathlib import Path
src=Path(__file__).parent
s=b.context.scene
parts=[b.data.objects[k+'_'+g] for k in ['Frame','Engine','Battery','Camera','Accessory'] for g in 'CBAS']
def angle(x,z):return (Matrix.Rotation(-x,3,'X')@Matrix.Rotation(z,3,'Z')).to_euler()
s.view_settings.exposure=1.18
for o in s.objects:
 if o.type=='LIGHT':o.data.size_y=1.65
b.data.objects['Plane'].hide_render=False
floor=b.data.objects['Plane']
floor.location.z=-.65
dark=b.data.materials.new("Backdrop");dark.use_nodes=True
p=dark.node_tree.nodes.get("Principled BSDF");p.inputs['Specular IOR Level'].default_value=.06;p.inputs[0].default_value=(.003,.008,.021,1);p.inputs["Roughness"].default_value=.96
floor.data.materials[0]=dark
s.world.color=(.024,.043,.084)
s.cycles.samples=9
for i,o in enumerate(parts):
 o.rotation_euler=angle(1.03 if i//4!=0 else .86,.65)
 o.scale=([1.36,3.38,5.1,7,4.25][i//4]*(.78 if i==3 else 1),)*3
 o.location=((i%4-1.5)*.84,(2-i//4)*.7+[0,-.07,-.09,.2,.09][i//4],0)
s.render.resolution_x=1728;s.render.resolution_y=1800;s.render.filepath=str(src/'Catalog.png')
b.ops.render.render(write_still=True)

for o in parts:o.location=(10,0,0);o.scale=(1,)*3;o.rotation_euler=(0,0,0)
f=parts[2];f.location=(0,0,0);f.rotation_euler=angle(1.14,.27)
for socket in list(f.children):
 if socket.type!='EMPTY':continue
 o=parts[4 if socket.name.startswith('Motor') else 12 if socket.name.startswith('Camera') else 9 if socket.name.startswith('Battery') else 18]
 if o.parent:
  old=o;o=old.copy();s.collection.objects.link(o)
  for child in old.children:
   d=child.copy();s.collection.objects.link(d);d.parent=o
 o.parent=socket;o.location=(0,0,0)
 if socket.name.startswith('Motor'):o.rotation_euler.z=.64 if socket.location.x*socket.location.y>0 else -.64
floor.location.z=-.16;s.camera.data.ortho_scale=.62;s.render.resolution_x=1600;s.render.resolution_y=950;s.render.filepath=str(src/'Showcase.png');s.cycles.samples=14
b.ops.render.render(write_still=True)


