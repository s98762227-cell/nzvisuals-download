"""Generates the original low-poly models for TacOps (run with Blender in background mode).

    blender -b -P tools/make_models.py -- assets/models

All geometry is created procedurally here; no third-party assets are used.
Material names starting with "skin" are re-tinted in game (weapon skins / team colours).
Axes: barrel / forward is Blender +Y (becomes Godot -Z after glTF export).
"""
import sys
import bpy

out_dir = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "."


def mat(name, color, metallic=0.0, rough=0.7):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    return m


METAL = lambda: mat("metal", (0.08, 0.08, 0.09), 0.8, 0.4)
SKIN = lambda: mat("skin", (0.55, 0.55, 0.58), 0.3, 0.5)
GRIP = lambda: mat("grip", (0.05, 0.05, 0.05), 0.0, 0.9)
CLOTH = lambda: mat("cloth", (0.12, 0.13, 0.15), 0.0, 0.9)
FLESH = lambda: mat("flesh", (0.75, 0.55, 0.42), 0.0, 0.8)


def clear():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()


def box(name, loc, size, material, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    o.data.materials.append(material)
    return o


def cyl(name, loc, r, depth, material, axis="Y", verts=8):
    rot = {"Y": (1.5708, 0, 0), "X": (0, 1.5708, 0), "Z": (0, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.transform_apply(rotation=True)
    o.data.materials.append(material)
    return o


def export(name):
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    bpy.ops.export_scene.gltf(filepath=f"{out_dir}/{name}.glb", export_format="GLB", use_selection=True)
    clear()


def gun(name, body_len, barrel_len, mag, stock, scope, pump=False, grip_h=0.14):
    m, s, g = METAL(), SKIN(), GRIP()
    box("body", (0, body_len / 2, 0), (0.05, body_len, 0.08), s)
    cyl("barrel", (0, body_len + barrel_len / 2, 0.015), 0.012, barrel_len, m)
    box("grip", (0, 0.04, -grip_h / 2 - 0.03), (0.04, 0.06, grip_h), g, rot=(0.25, 0, 0))
    if mag:
        box("mag", (0, body_len * 0.45, -0.1), (0.035, 0.05, 0.14), m)
    if stock:
        box("stock", (0, -stock / 2, -0.01), (0.045, stock, 0.09), g)
    if scope:
        cyl("scope", (0, body_len * 0.5, 0.075), 0.025, 0.2, m)
        box("mount", (0, body_len * 0.5, 0.05), (0.02, 0.06, 0.03), m)
    if pump:
        box("pump", (0, body_len + 0.12, -0.03), (0.06, 0.16, 0.05), g)
    export(name)


clear()
gun("pistol", 0.16, 0.05, False, 0, False, grip_h=0.12)
gun("smg", 0.3, 0.08, True, 0.12, False)
gun("rifle", 0.45, 0.22, True, 0.22, False)
gun("shotgun", 0.4, 0.3, False, 0.2, False, pump=True)
gun("sniper", 0.5, 0.4, True, 0.28, True)


def bot():
    c, f, m, s = CLOTH(), FLESH(), METAL(), SKIN()
    box("legL", (-0.12, 0, 0.42), (0.16, 0.2, 0.84), c)
    box("legR", (0.12, 0, 0.42), (0.16, 0.2, 0.84), c)
    box("torso", (0, 0, 1.15), (0.5, 0.28, 0.62), s)
    box("vest", (0, 0.02, 1.2), (0.54, 0.3, 0.3), c)
    box("armL", (-0.34, 0.08, 1.2), (0.12, 0.14, 0.55), s)
    box("armR", (0.34, 0.08, 1.2), (0.12, 0.14, 0.55), s)
    box("head", (0, 0, 1.64), (0.24, 0.24, 0.26), f)
    box("helmet", (0, 0, 1.74), (0.28, 0.28, 0.12), m)
    box("gun", (0.2, 0.3, 1.2), (0.06, 0.55, 0.1), m)
    export("bot")


bot()
# Supply case used by the case-opening screen.
box("crate", (0, 0, 0.25), (0.8, 0.5, 0.5), SKIN())
box("lid", (0, 0, 0.55), (0.84, 0.54, 0.1), METAL())
box("latch", (0, 0.27, 0.45), (0.12, 0.04, 0.12), GRIP())
export("case")
print("models written to", out_dir)
