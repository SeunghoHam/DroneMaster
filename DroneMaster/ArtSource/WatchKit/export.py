import bpy as b
from pathlib import Path
out=Path(__file__).resolve().parents[2]/'Assets/WatchKit'
for col in b.context.scene.collection.children:
 b.ops.object.select_all(action='DESELECT')
 for o in col.objects:
  o.select_set(True)
  if not o.parent:o.location=(0,0,0)
 b.ops.export_scene.fbx(filepath=str(out/(col.name+'.fbx')),use_selection=True,bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',bake_anim=False,use_triangles=True)
