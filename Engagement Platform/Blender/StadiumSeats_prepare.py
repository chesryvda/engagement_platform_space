# Prepares the KV Mechelen stadium seats for Unity: one low-poly mesh per seat (90 tris), origin in its centre,
# real-world size, UVs, and a baked colour texture that already contains the seat number.
import bpy, bmesh, os, mathutils
OUT=os.environ["OUT"]; RES=int(os.environ.get("RES","512")); SIZE=float(os.environ.get("SIZE","0.03"))
bpy.ops.wm.open_mainfile(filepath="/Users/lasur/Downloads/stadion_stoelen.blend")
sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=16
seats={"Material2.002":"Geel_B_21","Material2.003":"Geel_A_22","Material2.034":"Rood_B_23","Material2.001":"Rood_A_24"}
fonts={o.parent.name:o for o in bpy.data.objects if o.type=='FONT'}
dg=bpy.context.evaluated_depsgraph_get()
export=[]
for src_name,label in seats.items():
    src=bpy.data.objects[src_name]; font=fonts[src_name]
    # number as real mesh (source for the bake only)
    fme=bpy.data.meshes.new_from_object(font.evaluated_get(dg)); fob=bpy.data.objects.new("num_"+label,fme); sc.collection.objects.link(fob); fob.matrix_world=font.matrix_world.copy()
    # low seat copy that gets UVs and the texture
    low=src.copy(); low.data=src.data.copy(); low.name="SM_StadiumSeat_"+label; sc.collection.objects.link(low)
    bpy.ops.object.select_all(action='DESELECT'); low.select_set(True); bpy.context.view_layer.objects.active=low
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.02); bpy.ops.object.mode_set(mode='OBJECT')
    img=bpy.data.images.new("T_StadiumSeat_"+label, RES, RES); img.filepath_raw=os.path.join(OUT,"T_StadiumSeat_%s.png"%label); img.file_format='PNG'
    m=bpy.data.materials.new("M_StadiumSeat_"+label); m.use_nodes=True; tn=m.node_tree.nodes.new("ShaderNodeTexImage"); tn.image=img
    m.node_tree.links.new(tn.outputs[0], m.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    low.data.materials.clear(); low.data.materials.append(m)
    for n in m.node_tree.nodes: n.select=False
    tn.select=True; m.node_tree.nodes.active=tn
    # bake: sources = original seat (procedural material) + number; target = low seat
    bpy.ops.object.select_all(action='DESELECT'); src.select_set(True); fob.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active=low
    bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_selected_to_active=True, cage_extrusion=0.3, max_ray_distance=1.0, margin=8)
    img.save()
    export.append(low)
    print("BAKED",label)
# centre origins, real size, line them up next to each other
for i,o in enumerate(export):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
    bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
    o.location=(0,0,0); o.scale=(SIZE,SIZE,SIZE)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    o.location=(i*1.0,0,0)
    ws=[v.co for v in o.data.vertices]; print("SIZE",o.name,[round(max(w[k] for w in ws)-min(w[k] for w in ws),3) for k in range(3)],"tris",sum(len(p.vertices)-2 for p in o.data.polygons))
bpy.ops.object.select_all(action='DESELECT')
for o in export: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT,"SM_StadiumSeats.fbx"), use_selection=True, object_types={'MESH'}, path_mode='STRIP', add_leaf_bones=False, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_UNITS')
print("EXPORTED")
