# Generates the KV Mechelen-coloured shirt (no logos) for the teddy bear that bumps the windscreen.
# Run headless:  PROJ=<unity project> SCR=<out dir> blender -b --factory-startup -P TeddyBearShirt_generate.py
import bpy, bmesh, mathutils, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=os.environ["PROJ"]; S=os.environ["SCR"]
NECK=float(os.environ.get("NECK","1.37")); HEM=float(os.environ.get("HEM","0.28")); SLEEVE=float(os.environ.get("SLEEVE","0.32"))
TRIM=float(os.environ.get("TRIM","0.06")); LEG=float(os.environ.get("LEG","0.3"))
MARGIN=float(os.environ.get("MARGIN","0.025")); MAXPUSH=float(os.environ.get("MAXPUSH","0.06")); LEVELS=int(os.environ.get("LEVELS","2")); RELAX=int(os.environ.get("RELAX","14"))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=P+"/Assets/Meshes/debris/Props/SM_PropTeddyBear.fbx")
M=bpy.data.objects["teddybearShape_lambert2_0"].matrix_world.copy()
cx=7.06
def bear_bm():
    b=bmesh.new()
    for n in ["teddybearShape_lambert2_0","teddybearShape_lambert3_0"]:
        o=bpy.data.objects[n]; tmp=o.data.copy(); tmp.transform(o.matrix_world); b.from_mesh(tmp)
    # tag the arms: separate pieces of the original model that lie completely outside the body, at shoulder height
    tag=b.faces.layers.int.new("arm"); seen=set()
    for f in b.faces:
        if f in seen: continue
        comp=[]; st=[f]; seen.add(f)
        while st:
            x=st.pop(); comp.append(x)
            for v in x.verts:
                for g in v.link_faces:
                    if g not in seen: seen.add(g); st.append(g)
        vs={v for g in comp for v in g.verts}
        if min(abs(v.co.x-cx) for v in vs)>=0.37 and max(v.co.z for v in vs)>0.9:
            for g in comp: g[tag]=1
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=0.003)
    for L in list(b.loops.layers.uv): b.loops.layers.uv.remove(L)
    b.normal_update(); return b
bear=bear_bm(); bearBVH=BVHTree.FromBMesh(bear)
# the bear's light belly patch: the shirt must always cover it, the hip/leg cuts may not touch it
def belly_bvh():
    o=bpy.data.objects["teddybearShape_lambert3_0"]; tmp=o.data.copy(); tmp.transform(o.matrix_world)
    b=bmesh.new(); b.from_mesh(tmp)
    def ok(c): return 6.55<c.x<7.57 and c.y<-0.42 and 0.25<c.z<1.43
    bmesh.ops.delete(b, geom=[f for f in b.faces if not ok(f.calc_center_median())], context='FACES')
    print("BELLYPATCH faces",len(b.faces)); return BVHTree.FromBMesh(b)
bellyBVH=belly_bvh(); PROTECT=float(os.environ.get("PROTECT","0.14"))
def on_belly(p):
    r=bellyBVH.find_nearest(p); return r[0] is not None and r[3]<PROTECT
bm=bear_bm()
def arm(sg): return Vector((cx+sg*0.42,-0.21,1.22)), Vector((sg*0.67,0,-0.74)).normalized()
def in_arm(p,sg):
    sh,d=arm(sg); r=p-sh; t=r.dot(d); return t>0.0 and (r-d*t).length<0.33
def leg(sg): return Vector((cx+sg*0.4,-0.35,0.38)), Vector((sg*0.57,-0.82,0)).normalized()
def in_leg(p,sg):
    h,d=leg(sg); r=p-h; t=r.dot(d); return t>-0.1 and (r-d*t).length<0.30 and p.z<0.7
def region(test):
    fs=[f for f in bm.faces if test(f.calc_center_median())]
    return list({v for f in fs for v in f.verts})+list({e for f in fs for e in f.edges})+fs
def bisect(geom,co,no,clear): bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no, clear_outer=clear)
everything=lambda: bm.verts[:]+bm.edges[:]+bm.faces[:]
# 1. cut the shirt out of the bear's own body surface
bisect(everything(),Vector((0,0,NECK)),Vector((0,0,1)),True)
# hem: tilted plane, low in front (covers the bottom of the belly), rising towards the back (no strip between the legs)
HEMTILT=float(os.environ.get("HEMTILT","0.0"))
bisect(everything(),Vector((cx,-0.45,HEM)),Vector((0,HEMTILT,-1)).normalized(),True)
for sg in (1,-1):
    sh,d=arm(sg)
    armtag=bm.faces.layers.int.get("arm")
    fs=[f for f in bm.faces if f[armtag]==1 and (f.calc_center_median().x-cx)*sg>0]
    geom=list({v for f in fs for v in f.verts})+list({e for f in fs for e in f.edges})+fs
    bisect(geom,sh+d*SLEEVE,d,True)
    h,d=leg(sg); bisect(region(lambda p:in_leg(p,sg) and not on_belly(p)),h+d*LEG,d,True)
# drop the thin flaps that lie on the thighs next to the hips
HIPX=float(os.environ.get("HIPX","0.36"))
HIPY=float(os.environ.get("HIPY","-0.4"))   # only at the front, where the thighs are; the sides of the body stay covered
def thigh_flap(c): return c.z<0.68 and abs(c.x-cx)>HIPX and c.y<HIPY and not on_belly(c)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if thigh_flap(f.calc_center_median())], context='FACES')
# the strip between the legs (underneath, behind the belly) would fold: leave it out, the belly itself stays covered
CROTCHZ=float(os.environ.get("CROTCHZ","0.42"))
CROTCHY=float(os.environ.get("CROTCHY","-0.38"))
def crotch(c): return abs(c.x-cx)<0.32 and c.z<CROTCHZ and c.y>CROTCHY and not on_belly(c)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if crotch(f.calc_center_median())], context='FACES')
bm.faces.ensure_lookup_table()
start=min(bm.faces,key=lambda f:(f.calc_center_median()-Vector((cx,-0.7,1.0))).length)
keep={start}; st=[start]
while st:
    f=st.pop()
    for e in f.edges:
        for g in e.link_faces:
            if g not in keep: keep.add(g); st.append(g)
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context='FACES')
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
# close the small holes where the arms meet the body (only neck, two sleeves and hem stay open)
def boundary_loops():
    out=[]; seen=set()
    for e in bm.edges:
        if not e.is_boundary or e in seen: continue
        comp=[]; st=[e]; seen.add(e)
        while st:
            x=st.pop(); comp.append(x)
            for v in x.verts:
                for y in v.link_edges:
                    if y.is_boundary and y not in seen: seen.add(y); st.append(y)
        out.append(comp)
    return out
bl=sorted(boundary_loops(), key=lambda c:-sum(e.calc_length() for e in c))
print("HOLES before", [(len(c), round(sum(e.calc_length() for e in c),2)) for c in bl])
# keep only the real openings: neck, two sleeves and the (longest) hem; every other gap gets closed
def centre(comp):
    vs={v for e in comp for v in e.verts}; return sum((v.co for v in vs),Vector())/len(vs)
# bl is sorted longest first: the first loop high up is the neck, the first one on each side is a sleeve, the first other one the hem
keep=[]; got=set()
for comp in bl:
    c=centre(comp)
    kind="neck" if c.z>NECK-0.12 else ("sleeveR" if c.x-cx>0.5 and c.z>0.7 else ("sleeveL" if cx-c.x>0.5 and c.z>0.7 else "hem"))
    if kind not in got: got.add(kind); keep.append(comp)
for comp in bl:
    if not any(comp is k for k in keep): bmesh.ops.holes_fill(bm, edges=comp, sides=0)
print("HOLES after", len(boundary_loops()))
# 2. more polygons: Catmull-Clark subdivision
tmpme=bpy.data.meshes.new("tmp"); bm.to_mesh(tmpme); bm.free()
tob=bpy.data.objects.new("tmp",tmpme); bpy.context.scene.collection.objects.link(tob)
mod=tob.modifiers.new("ss","SUBSURF"); mod.levels=LEVELS; mod.render_levels=LEVELS; mod.boundary_smooth='PRESERVE_CORNERS'
ev=tob.evaluated_get(bpy.context.evaluated_depsgraph_get())
bm=bmesh.new(); bm.from_mesh(ev.to_mesh()); bpy.data.objects.remove(tob)
# 3. relax + push every vertex at least MARGIN outside the bear surface
def push():
    # push away from EVERY bear face closer than MARGIN (creases: armpits, hips touch two surfaces at once)
    moved=0
    for v in bm.verts:
        for _ in range(12):
            worst=None
            for loc,nor,i,dist in bearBVH.find_nearest_range(v.co, MARGIN*1.5):
                s=(v.co-loc).dot(nor)
                if s<MARGIN and (worst is None or s<worst[0]): worst=(s,nor)
            if worst is None: break
            step=MARGIN-worst[0]+1e-4
            if step>MAXPUSH: break   # vertex deep inside another part (e.g. a leg): leave it tucked in, never spike out
            v.co+=worst[1]*step; moved+=1
    return moved
push()
for it in range(RELAX):
    inner=[v for v in bm.verts if not v.is_boundary]
    bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    # straighten the open edges (neck, sleeves, hem): move each edge vertex toward its two edge neighbours
    newco={}
    for v in bm.verts:
        if v.is_boundary:
            nb=[e.other_vert(v).co for e in v.link_edges if e.is_boundary]
            if len(nb)==2: newco[v]=v.co*0.4+(nb[0]+nb[1])*0.3
    for v,c in newco.items(): v.co=c
    push()
for it in range(6): push()
# last word to the belly patch: inside the belly/thigh crease the hidden part of the leg (inside the body)
# can push the shirt behind the belly, so push away from the visible belly surface once more
BMARGIN=float(os.environ.get('BMARGIN','0.025'))
def push_belly():
    for v in bm.verts:
        for _ in range(12):
            worst=None
            for loc,nor,i,dist in bellyBVH.find_nearest_range(v.co, BMARGIN*1.5):
                s_=(v.co-loc).dot(nor)
                if s_<BMARGIN and (worst is None or s_<worst[0]): worst=(s_,nor)
            if worst is None or BMARGIN-worst[0]>MAXPUSH: break
            v.co+=worst[1]*(BMARGIN-worst[0]+1e-4)
for it in range(3):
    push_belly()
    inner=[v for v in bm.verts if not v.is_boundary and v.co.z<0.8]
    bmesh.ops.smooth_vert(bm, verts=inner, factor=0.3, use_axis_x=True, use_axis_y=True, use_axis_z=True)
push_belly()
bm.normal_update()
# peel off little folds at the hem (in the belly/thigh crease the fabric folds over itself -> thin dark lines);
# only from the open edge inwards, so no holes appear
def folded(f):
    loc,nor,i,dist=bearBVH.find_nearest(f.calc_center_median()); return f.normal.dot(nor)<0.2
peeled=0
for it in range(30):
    fs=[f for f in bm.faces if f.calc_center_median().z<0.75 and any(e.is_boundary for e in f.edges) and folded(f) and not on_belly(f.calc_center_median())]
    if not fs: break
    peeled+=len(fs)
    bmesh.ops.delete(bm, geom=fs, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.normal_update()
print("PEELED",peeled, "folds left low", sum(1 for f in bm.faces if f.calc_center_median().z<0.75 and folded(f)))
# 4. UV: u = vertical stripes projected from x; v = distance to the collar / sleeve openings,
#    so the yellow collar and cuffs are drawn by the texture with a clean, straight edge.
loops=[]; seen=set()
for e in bm.edges:
    if not e.is_boundary or e in seen: continue
    comp=[]; st=[e]; seen.add(e)
    while st:
        x=st.pop(); comp.append(x)
        for v in x.verts:
            for y in v.link_edges:
                if y.is_boundary and y not in seen: seen.add(y); st.append(y)
    loops.append(comp)
def info(comp):
    vs={v for e in comp for v in e.verts}; c=sum((v.co for v in vs),Vector())/len(vs); return c
trimsegs=[]
for comp in loops:
    c=info(comp)
    kind = "neck" if c.z>NECK-0.12 and len(comp)>40 else ("sleeve" if abs(c.x-cx)>0.5 and c.z>0.7 else "hem")
    print("LOOP",kind,len(comp),[round(x,2) for x in c])
    if kind!="hem": trimsegs+= [(e.verts[0].co.copy(),e.verts[1].co.copy()) for e in comp]
VMAX=0.25
# distance measured over the shirt surface (Dijkstra over edges), not straight through the body
import heapq
src={v for a_,b_ in [(0,0)] for v in []}
trimverts=set()
for comp in loops:
    c=info(comp)
    vs={v for e in comp for v in e.verts}
    if c.z>NECK-0.12:      # collar: only the real neck edge
        trimverts.update(v for v in vs if v.co.z>NECK-0.06)
    elif abs(c.x-cx)>0.5 and c.z>0.7:   # cuff: only the edge on the sleeve cut, not the notch in the armpit
        sg=1 if c.x>cx else -1; sh,d=arm(sg)
        trimverts.update(v for v in vs if (v.co-sh).dot(d)>SLEEVE-0.06)
dist={v:(0.0 if v in trimverts else 9.0) for v in bm.verts}
pq=[(0.0,i,v) for i,v in enumerate(trimverts)]; heapq.heapify(pq); cnt=len(pq)
while pq:
    d,_,v=heapq.heappop(pq)
    if d>dist[v] or d>VMAX: continue
    for e in v.link_edges:
        w=e.other_vert(v); nd=d+e.calc_length()
        if nd<dist[w]: dist[w]=nd; cnt+=1; heapq.heappush(pq,(nd,cnt,w))
dv={v:0.02+0.96*min(1.0,dist[v]/VMAX) for v in bm.verts}   # stay off the texture edge (no wrap bleeding)
uvl=bm.loops.layers.uv.new("UVMap")
for f in bm.faces:
    for l in f.loops:
        c=l.vert.co
        l[uvl].uv=(max(0.02,min(0.98,0.5+(c.x-cx)/1.6)), dv[l.vert])
bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
bm.normal_update()
# 6. check: no bear surface point may lie outside the shirt where the shirt covers it
shirtBVH=BVHTree.FromBMesh(bm)
bnd=[(e.verts[0].co.copy(),e.verts[1].co.copy()) for e in bm.edges if e.is_boundary]
chk=bear.copy(); bmesh.ops.subdivide_edges(chk, edges=chk.edges[:], cuts=3, use_grid_fill=True)
def near_boundary(q):
    for a,b in bnd:
        ab=b-a; t=max(0,min(1,(q-a).dot(ab)/max(ab.length_squared,1e-12)))
        if (a+ab*t-q).length<0.04: return True
    return False
worst=-1; pokes=0; tested=0
for v in chk.verts:
    q,n,i,dist=shirtBVH.find_nearest(v.co)
    if q is None or dist>0.15: continue
    s=(v.co-q).dot(n)
    if s>-0.004 and not near_boundary(q):
        pokes+=1; worst=max(worst,s)
    tested+=1
print("CHECK tested",tested,"pokes",pokes,"worst",round(worst,4))
bellyS=bmesh.new()
o=bpy.data.objects["teddybearShape_lambert3_0"]; tmp=o.data.copy(); tmp.transform(o.matrix_world); bellyS.from_mesh(tmp)
bmesh.ops.subdivide_edges(bellyS, edges=bellyS.edges[:], cuts=4, use_grid_fill=True)
unc=0
for v in bellyS.verts:
    c=v.co
    if not (6.55<c.x<7.57 and c.y<-0.42 and 0.25<c.z<1.43): continue
    q,n,i,dist=shirtBVH.find_nearest(c)
    if dist>0.06: unc+=1; print("UNCOVERED",[round(x,3) for x in c],round(dist,3))
print("UNCOVERED total",unc)
gaps=[(v.co-bearBVH.find_nearest(v.co)[0]).length for v in bm.verts]
print("CHECK shirt-to-bear distance min",round(min(gaps),4),"max",round(max(gaps),4))
# 7. export in the original FBX units (cm), same object transform as the bear meshes
me=bpy.data.meshes.new("TeddyShirt"); bm.to_mesh(me); bm.free()
Mc=M@mathutils.Matrix.Scale(0.01,4)
me.transform(Mc.inverted())
ob=bpy.data.objects.new("teddybearShape_shirt", me); bpy.context.scene.collection.objects.link(ob); ob.matrix_world=Mc
for p in me.polygons: p.use_smooth=True
mat=bpy.data.materials.new("M_PropTeddyBearShirt"); me.materials.append(mat)
for o in list(bpy.data.objects): o.select_set(o==ob)
bpy.context.view_layer.objects.active=ob
ws=[Mc@v.co for v in me.vertices]
print("STATS tris",len(me.polygons),"verts",len(me.vertices),"min",[round(min(w[i] for w in ws),3) for i in range(3)],"max",[round(max(w[i] for w in ws),3) for i in range(3)])
bpy.ops.export_scene.fbx(filepath=S+"/SM_PropTeddyBearShirt.fbx", use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE', path_mode='STRIP', bake_space_transform=False, add_leaf_bones=False)
