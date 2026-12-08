"""Headless Blender scene for the world thumbnail: a mannequin on a dark stage with a flame of food
objects packed above its head. Scratch scene only; touches nothing of the owner's.

blender -b --factory-startup -P scene.py -- <models dir> <out png> <samples>
"""
import math, os, random, sys
import bpy
from mathutils import Vector, Euler

argv = sys.argv[sys.argv.index("--") + 1:]
MODELS, OUT, SAMPLES = argv[0], argv[1], int(argv[2])
random.seed(23)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def material(name, color, rough=.5, metallic=0.0, emission=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metallic
    if emission:
        b.inputs["Emission Color"].default_value = (*emission, 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


def add(obj_op, mat, **kw):
    obj_op(**kw)
    o = bpy.context.active_object
    o.data.materials.append(mat)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


SKIN = material("skin", (.62, .62, .68), .42)
DARK = material("dark", (.004, .004, .006), .3)
WHITE = material("white", (1, 1, 1), .3, emission=(1, 1, 1), strength=.6)
FLOOR = material("floor", (.012, .012, .018), .16, metallic=.0)
WALL = material("wall", (.010, .010, .016), .7)
STAGE = material("stage", (.05, .03, .09), .35)
RING = material("ring", (0, 0, 0), .4, emission=(1, .12, .16), strength=22)
CYAN = material("cyan", (0, 0, 0), .4, emission=(.1, .75, 1), strength=9)

# ---- Room ------------------------------------------------------------------------------------------
add(bpy.ops.mesh.primitive_plane_add, FLOOR, size=60, location=(0, 0, 0))
w = add(bpy.ops.mesh.primitive_plane_add, WALL, size=60, location=(0, 9, 0))
w.rotation_euler = Euler((math.radians(90), 0, 0))
for z in (.06,):
    s = add(bpy.ops.mesh.primitive_cube_add, CYAN, size=1, location=(0, 8.9, z))
    s.scale = (30, .04, .035)

# ---- Stage and mannequin (it faces -Y, toward the camera) -----------------------------------------
st = add(bpy.ops.mesh.primitive_cylinder_add, STAGE, radius=1.2, depth=.2, vertices=96, location=(0, 0, .1))
add(bpy.ops.mesh.primitive_torus_add, RING, major_radius=1.31, minor_radius=.022, major_segments=160, location=(0, 0, .03))


def part(kind, name, loc, scale, mat=SKIN, rot=(0, 0, 0)):
    if kind == "sphere":
        o = add(bpy.ops.mesh.primitive_uv_sphere_add, mat, radius=.5, segments=48, ring_count=24, location=loc)
    else:
        o = add(bpy.ops.mesh.primitive_cylinder_add, mat, radius=.5, depth=1, vertices=48, location=loc)
        bev = o.modifiers.new("b", "BEVEL"); bev.width = .12; bev.segments = 6
    o.name = name
    o.scale = scale
    o.rotation_euler = Euler(rot)
    return o


Z0 = .2
part("cyl", "leg_l", (-.14, 0, Z0 + .42), (.21, .21, .84))
part("cyl", "leg_r", (.14, 0, Z0 + .42), (.21, .21, .84))
part("sphere", "torso", (0, 0, Z0 + 1.14), (.6, .4, .84))


def arm(side, degrees):
    """An arm from the shoulder, raised `degrees` out from the body (180 is straight up)."""
    a = math.radians(degrees)
    shoulder = Vector((side * .3, 0, Z0 + 1.4))
    direction = Vector((side * math.sin(a), -.12, -math.cos(a))).normalized()
    mid = shoulder + direction * .31
    o = part("cyl", "arm", mid, (.13, .13, .62))
    o.rotation_euler = direction.to_track_quat("Z", "Y").to_euler()
    part("sphere", "hand", shoulder + direction * .66, (.19, .19, .19))


arm(-1, 158)
arm(1, 132)
HEAD = Vector((0.02, -.01, Z0 + 1.74))
part("sphere", "head", HEAD, (.42, .42, .44), rot=(math.radians(-6), math.radians(5), math.radians(8)))
for sx in (-1, 1):
    part("sphere", "eye", HEAD + Vector((sx * .09, -.178, .055)), (.14, .08, .16), WHITE)
    part("sphere", "pupil", HEAD + Vector((sx * .092, -.214, .05)), (.055, .03, .06), DARK)
part("sphere", "mouth", HEAD + Vector((0, -.19, -.105)), (.12, .06, .15), DARK)

# ---- The storm: every prop packed into a flame above the head, a few still streaming in -----------
names = sorted(f[:-4] for f in os.listdir(MODELS) if f.lower().endswith(".fbx"))
flame_base = HEAD + Vector((0, 0, .42))
placed = []
for index, name in enumerate(names):
    before = set(bpy.data.objects)
    try:
        bpy.ops.wm.fbx_import(filepath=os.path.join(MODELS, name + ".fbx"))
    except Exception:
        bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    if not meshes:
        continue
    root = bpy.data.objects.new("prop_" + name, None)
    scene.collection.objects.link(root)
    lo = Vector((1e9, 1e9, 1e9)); hi = -lo
    bpy.context.view_layer.update()
    for o in meshes:
        for c in o.bound_box:
            p = o.matrix_world @ Vector(c)
            lo = Vector((min(lo.x, p.x), min(lo.y, p.y), min(lo.z, p.z)))
            hi = Vector((max(hi.x, p.x), max(hi.y, p.y), max(hi.z, p.z)))
    center, size = (lo + hi) / 2, max((hi - lo).x, (hi - lo).y, (hi - lo).z)
    root.location = center
    bpy.context.view_layer.update()
    for o in new:
        if o.parent is None:
            world = o.matrix_world.copy()
            o.parent = root
            o.matrix_parent_inverse = root.matrix_world.inverted()
            o.matrix_world = world
    k = (.36 / size) if size > 1e-5 else 1
    root.scale = (k, k, k)

    if index % 7 == 6:
        # A straggler, still on its way in from the right: reads as a stream.
        t = random.uniform(.25, 1.0)
        target = flame_base + Vector((.75 + 1.25 * t, 1.0 * t, .55 - .7 * t * t + .35 * t))
    else:
        h = random.random() ** 1.6
        r = .62 * (1 - h) ** .8 * math.sqrt(random.random())
        a = random.random() * math.tau
        lean = .22 * h
        target = flame_base + Vector((math.cos(a) * r + lean, math.sin(a) * r * .8, h * 1.45))
    root.location = target
    root.rotation_euler = Euler((random.uniform(0, math.tau), random.uniform(0, math.tau), random.uniform(0, math.tau)))
    placed.append(root)
print("props placed:", len(placed))

# ---- Light ------------------------------------------------------------------------------------------
def light(kind, loc, color, power, size=1.0, target=None):
    d = bpy.data.lights.new(kind, "AREA" if kind == "area" else "POINT")
    d.color = color; d.energy = power
    if kind == "area":
        d.size = size
    else:
        d.shadow_soft_size = size
    o = bpy.data.objects.new(kind, d)
    scene.collection.objects.link(o)
    o.location = loc
    if target is not None:
        o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


light("point", flame_base + Vector((0, -.25, .55)), (1, .14, .1), 34, .3)             # the storm glows red
light("area", (-3.4, 3.2, 3.6), (.15, .7, 1), 1500, 2.2, target=(0, 0, 2.2))               # cool rim from behind
light("area", (3.6, -4.2, 2.6), (1, .95, .9), 760, 3.0, target=(0, 0, 2.8))              # soft key, front right
light("area", (-2.5, -3.5, .8), (1, .1, .16), 110, 2.0, target=(0, 0, 1.4))                # low pink fill

world = bpy.data.worlds.new("w"); world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (.004, .004, .008, 1)
scene.world = world

# ---- Camera: the subject sits right of center, the left third stays dark for the title ------------
cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data)
scene.collection.objects.link(cam)
cam.location = (-.9, -6.8, 1.5)
look = Vector((.3, 0, 1.98))
cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
cam_data.lens = 40
cam_data.shift_x = -.19
cam_data.dof.use_dof = True
cam_data.dof.focus_distance = (Vector((0, 0, 2.2)) - cam.location).length
cam_data.dof.aperture_fstop = 3.2
scene.camera = cam

scene.render.engine = "CYCLES"
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.cycles.device = "CPU"
scene.render.resolution_x, scene.render.resolution_y = 2400, 1800
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
try:
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
except Exception as e:
    print("view transform:", e)
scene.render.image_settings.file_format = "PNG"
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("rendered", OUT)
