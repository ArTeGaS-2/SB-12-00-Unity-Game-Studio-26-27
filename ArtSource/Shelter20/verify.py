import bpy,json,os
from pathlib import Path
os.chdir(Path(__file__).parent)
data=json.load(open('sizes.json'))
assert len(data)==20
for name,row in data.items():
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.wm.fbx_import(filepath=os.path.abspath('../../Assets/Resources/Shelter20/'+name+'.fbx'))
 o,=bpy.context.selected_objects
 pts=[o.matrix_world@p.co for p in o.data.vertices]
 assert abs(min(p.z for p in pts))<.00001
 for i,size in enumerate(row['cm']):
  assert abs(max(p[i] for p in pts)-min(p[i] for p in pts)-size*.01)<.00001,(name,o.dimensions)
 assert len(o.data.uv_layers)==1 and len(o.data.polygons)==row['tris']
 assert o.data.materials[0].name=='Vale'
print('Verified',len(data),sum(r['tris'] for r in data.values()),max(r['tris'] for r in data.values()))

