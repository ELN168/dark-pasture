import math
import os
import sys
import time
import bpy
import mathutils

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
MODELS_DIR = os.path.join(PROJECT_ROOT, "Assets", "Art", "Models")
RENDERS_DIR = os.path.join(PROJECT_ROOT, "Tools", "renders")

ROGUE_FBX = os.path.join(MODELS_DIR, "Ranger", "RogueHooded.fbx")
ROGUE_TEX = os.path.join(MODELS_DIR, "Ranger", "rogue_texture.png")

ZOMBIE_FBX = os.path.join(MODELS_DIR, "Monsters", "Zombie.fbx")
SKELETON_ROGUE_FBX = os.path.join(MODELS_DIR, "Monsters", "Skeleton_Rogue.fbx")
WARRIOR_FBX = os.path.join(MODELS_DIR, "Monsters", "Skeleton_Warrior.fbx")
SKELETON_TEX = os.path.join(MODELS_DIR, "Monsters", "skeleton_texture.png")
SPIDER_FBX = os.path.join(MODELS_DIR, "Monsters", "Spider.fbx")
RAT_FBX = os.path.join(MODELS_DIR, "Monsters", "Rat.fbx")

# Hide duplicate/unequipped weapon sub-meshes inside RogueHooded.fbx (keep only 2H_Crossbow or none)
RANGER_HIDE_MESHES = {"1H_Crossbow", "Knife", "Knife_Offhand", "Throwable"}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def configure_render(engine="BLENDER_EEVEE", res=640):
    scene = bpy.context.scene
    scene.render.engine = engine
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    if engine == "BLENDER_EEVEE":
        scene.eevee.taa_render_samples = 16
        scene.eevee.use_gtao = True
        scene.eevee.shadow_cube_size = "1024"
        scene.eevee.shadow_cascade_size = "1024"
        scene.eevee.use_soft_shadows = True

    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.08, 0.09, 0.11, 1.0)
        bg.inputs["Strength"].default_value = 0.75


def create_textured_material(name, tex_path):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial")
    out.location = (400, 0)

    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    bsdf.inputs["Roughness"].default_value = 0.72
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.25

    tex_node = nodes.new("ShaderNodeTexImage")
    tex_node.location = (-250, 0)
    tex_node.image = bpy.data.images.load(tex_path, check_existing=True)

    links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def fix_broken_fbx_materials(objs):
    """Logs raw material issues and unlinks empty NormalMap nodes so Blender EEVEE shades vertex/diffuse colors."""
    notes = []
    seen = set()
    for obj in objs:
        if obj.type != "MESH":
            continue
        for slot in obj.material_slots:
            mat = slot.material
            if mat is None or mat.name in seen:
                continue
            seen.add(mat.name)
            if not mat.use_nodes or mat.node_tree is None:
                continue
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            has_tex = any(n.type == "TEX_IMAGE" and n.image is not None for n in nt.nodes)
            if not has_tex:
                notes.append(f"{mat.name}:no_texture")
            for link in list(nt.links):
                if link.to_socket.name == "Normal" and link.from_node.type == "NORMAL_MAP":
                    color_in = link.from_node.inputs.get("Color")
                    if color_in is None or not color_in.is_linked:
                        nt.links.remove(link)
                        notes.append(f"{mat.name}:unlinked_empty_normal_map")
            if bsdf:
                if "Alpha" in bsdf.inputs and bsdf.inputs["Alpha"].default_value < 0.01:
                    notes.append(f"{mat.name}:alpha={bsdf.inputs['Alpha'].default_value:.2f}(forced_1.0_for_render)")
                    bsdf.inputs["Alpha"].default_value = 1.0
                if bsdf.inputs["Metallic"].default_value > 0.9 and not has_tex:
                    notes.append(f"{mat.name}:metallic=1.0(kept_raw)")
    return notes


def find_action_exact(actions, preferred_names):
    for target in preferred_names:
        for act in actions:
            if act.name == target:
                return act
    for target in preferred_names:
        for act in actions:
            if act.name.endswith("|" + target):
                return act
    for target in preferred_names:
        for act in actions:
            if target in act.name:
                return act
    return None


def import_model(fbx_path, texture_path, preferred_actions, hide_meshes=None, label="Model"):
    before_objs = set(bpy.data.objects)
    before_acts = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    imported = [o for o in bpy.data.objects if o not in before_objs]
    new_actions = [a for a in bpy.data.actions if a not in before_acts]
    roots = [o for o in imported if o.parent not in imported]

    # Parent all imported roots under a clean un-animated wrapper Empty so transforms are never overwritten by actions
    wrapper = bpy.data.objects.new(label + "_Wrapper", None)
    bpy.context.collection.objects.link(wrapper)
    for r in roots:
        r.parent = wrapper

    if hide_meshes:
        for obj in imported:
            if obj.type == "MESH" and obj.name in hide_meshes:
                obj.hide_render = True
                obj.hide_viewport = True

    mat_notes = []
    if texture_path:
        mat = create_textured_material(label + "_Mat", texture_path)
        for obj in imported:
            if obj.type == "MESH":
                obj.data.materials.clear()
                obj.data.materials.append(mat)
    else:
        mat_notes = fix_broken_fbx_materials(imported)

    pose_desc = "Rest/Bind Pose"
    armatures = [o for o in imported if o.type == "ARMATURE"]
    if armatures and preferred_actions:
        arm = armatures[0]
        act = find_action_exact(new_actions, preferred_actions)
        if act is not None:
            if arm.animation_data is None:
                arm.animation_data_create()
            arm.animation_data.action = act
            f_start, f_end = act.frame_range
            frame = int(round(f_start + (f_end - f_start) * 0.25))
            pose_desc = f"Action='{act.name}' target_frame={frame}"
        else:
            pose_desc = f"Rest Pose (none of {preferred_actions} in {[a.name for a in new_actions[:6]]})"

    return wrapper, imported, pose_desc, mat_notes


def compute_visible_bounds(objs):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    mins = [1e9, 1e9, 1e9]
    maxs = [-1e9, -1e9, -1e9]
    visible_meshes = []
    for obj in objs:
        if obj.type != "MESH" or obj.hide_render:
            continue
        visible_meshes.append(obj.name)
        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        if mesh is None:
            continue
        mat = eval_obj.matrix_world
        for v in mesh.vertices:
            w = mat @ v.co
            for i in range(3):
                if w[i] < mins[i]:
                    mins[i] = w[i]
                if w[i] > maxs[i]:
                    maxs[i] = w[i]
        eval_obj.to_mesh_clear()
    return mathutils.Vector(mins), mathutils.Vector(maxs), visible_meshes


def ground_and_place(wrapper, objs, target_x=0.0, target_y=0.0):
    bpy.context.view_layer.update()
    mins, maxs, visible_meshes = compute_visible_bounds(objs)
    cx = (mins.x + maxs.x) * 0.5
    cy = (mins.y + maxs.y) * 0.5
    wrapper.location += mathutils.Vector((target_x - cx, target_y - cy, -mins.z))
    bpy.context.view_layer.update()
    mins2, maxs2, _ = compute_visible_bounds(objs)
    return mins2, maxs2, visible_meshes


def point_at(obj, target):
    direction = mathutils.Vector(target) - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def setup_stage_and_lights(center, size):
    max_dim = max(size.x, size.y, size.z, 1.0)

    bpy.ops.mesh.primitive_plane_add(size=max_dim * 14.0, location=(center.x, center.y, 0.0))
    ground = bpy.context.active_object
    ground.name = "GroundShadowCatcher"
    gmat = bpy.data.materials.new("GroundMat")
    gmat.use_nodes = True
    bsdf = gmat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.09, 0.10, 0.12, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.90
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.15
    ground.data.materials.append(gmat)

    key_data = bpy.data.lights.new(name="KeyLight", type="SUN")
    key_data.energy = 3.2
    key_data.color = (1.0, 0.95, 0.88)
    key_data.angle = math.radians(8.0)
    key_obj = bpy.data.objects.new(name="KeyLight", object_data=key_data)
    bpy.context.collection.objects.link(key_obj)
    key_obj.rotation_euler = (math.radians(48), math.radians(12), math.radians(-35))

    fill_data = bpy.data.lights.new(name="FillLight", type="AREA")
    fill_data.energy = 32.0 * (max_dim ** 1.4)
    fill_data.color = (0.72, 0.85, 1.0)
    fill_data.size = max_dim * 2.5
    fill_obj = bpy.data.objects.new(name="FillLight", object_data=fill_data)
    bpy.context.collection.objects.link(fill_obj)
    fill_obj.location = (center.x + max_dim * 2.2, center.y - max_dim * 2.6, center.z + max_dim * 1.3)
    point_at(fill_obj, center)

    rim_data = bpy.data.lights.new(name="RimLight", type="AREA")
    rim_data.energy = 26.0 * (max_dim ** 1.4)
    rim_data.color = (0.96, 0.92, 1.0)
    rim_data.size = max_dim * 2.2
    rim_obj = bpy.data.objects.new(name="RimLight", object_data=rim_data)
    bpy.context.collection.objects.link(rim_obj)
    rim_obj.location = (center.x - max_dim * 1.3, center.y + max_dim * 2.5, center.z + max_dim * 1.8)
    point_at(rim_obj, center)


def setup_camera(center, size, view="front", dist_mult=1.65):
    cam_data = bpy.data.cameras.new("Camera")
    cam_data.lens = 50.0
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new("Camera", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    if view == "front":
        span = max(size.x * 1.15, size.z)
        dist = max(span * dist_mult, 1.8)
        cam_obj.location = (center.x, center.y - dist, center.z + size.z * 0.20)
    elif view == "front_elevated":
        span = max(size.x * 1.25, size.y * 0.85, size.z * 1.15)
        dist = max(span * 1.55, 2.5)
        cam_obj.location = (center.x + dist * 0.36, center.y - dist * 0.93, center.z + size.z * 0.85)
    elif view == "side":
        span = max(size.y * 1.15, size.z)
        dist = max(span * dist_mult, 1.8)
        cam_obj.location = (center.x + dist, center.y, center.z + size.z * 0.16)
    elif view == "group":
        span = max(size.x * 0.72, size.z * 1.25)
        dist = max(span * 1.75, 4.5)
        cam_obj.location = (center.x, center.y - dist, center.z + size.z * 0.30)

    point_at(cam_obj, mathutils.Vector((center.x, center.y, center.z * 0.96)))


def render_solo(out_name, fbx_path, tex_path, actions, view="front", hide_meshes=None):
    t0 = time.time()
    clear_scene()
    configure_render("BLENDER_EEVEE", 640)

    wrapper, imported, pose_desc, mat_notes = import_model(
        fbx_path, tex_path, actions, hide_meshes=hide_meshes, label=out_name
    )
    bpy.context.scene.frame_set(12)
    mins, maxs, vis_meshes = ground_and_place(wrapper, imported, 0.0, 0.0)
    size = maxs - mins
    center = (mins + maxs) * 0.5

    setup_stage_and_lights(center, size)
    setup_camera(center, size, view=view)

    out_path = os.path.join(RENDERS_DIR, out_name)
    bpy.context.scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)

    elapsed = time.time() - t0
    fsize = os.path.getsize(out_path) if os.path.exists(out_path) else 0
    print(f"[RENDER] {out_name} | {elapsed:.2f}s | {fsize} B | dims={[round(v,3) for v in size]} | {pose_desc}")
    print(f"         visible_meshes={vis_meshes} | mat_notes={mat_notes}")


def render_group(out_name):
    t0 = time.time()
    clear_scene()
    configure_render("BLENDER_EEVEE", 640)

    # Target world heights matched to game proportions:
    # Ranger ~2.0m (0.90x), Chaser Skeleton_Rogue ~1.96m (0.85x), Brute Skeleton_Warrior ~2.48m (1.05x), Spider ~0.47m tall (0.24x)
    specs = [
        ("Ranger", ROGUE_FBX, ROGUE_TEX, ["Rig|Idle", "Idle"], 0.90, RANGER_HIDE_MESHES, -2.40),
        ("Chaser", SKELETON_ROGUE_FBX, SKELETON_TEX, ["Rig|Idle", "Idle"], 0.85, None, -0.80),
        ("Brute", WARRIOR_FBX, SKELETON_TEX, ["Rig|Idle_Combat", "Idle_Combat"], 1.05, None, 0.85),
        ("Spider", SPIDER_FBX, None, ["SpiderArmature|Spider_Idle", "Spider_Idle"], 0.24, None, 2.55),
    ]

    entries = []
    for label, fbx_path, tex_path, actions, scale_mult, hide_m, x_pos in specs:
        wrapper, imported, pose_desc, mat_notes = import_model(
            fbx_path, tex_path, actions, hide_meshes=hide_m, label=label
        )
        wrapper.scale = (scale_mult, scale_mult, scale_mult)
        entries.append((label, wrapper, imported, pose_desc, x_pos))

    # Evaluate actions at frame 12 once, then ground & space wrappers cleanly
    bpy.context.scene.frame_set(12)
    bpy.context.view_layer.update()

    all_objs = []
    for label, wrapper, imported, pose_desc, x_pos in entries:
        mins, maxs, _ = ground_and_place(wrapper, imported, x_pos, 0.0)
        size = maxs - mins
        print(f"  [GROUP MEMBER] {label} @ x={x_pos} dims={[round(v,3) for v in size]} | {pose_desc}")
        all_objs.extend(imported)

    mins_g, maxs_g, _ = compute_visible_bounds(all_objs)
    size_g = maxs_g - mins_g
    center_g = (mins_g + maxs_g) * 0.5

    setup_stage_and_lights(center_g, size_g)
    setup_camera(center_g, size_g, view="group")

    out_path = os.path.join(RENDERS_DIR, out_name)
    bpy.context.scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)

    elapsed = time.time() - t0
    fsize = os.path.getsize(out_path) if os.path.exists(out_path) else 0
    print(f"[RENDER] {out_name} | {elapsed:.2f}s | {fsize} B | group_dims={[round(v,3) for v in size_g]}")


def main():
    os.makedirs(RENDERS_DIR, exist_ok=True)
    if "--only-chaser-group" in sys.argv:
        render_solo("chaser_front.png", SKELETON_ROGUE_FBX, SKELETON_TEX, ["Rig|Idle", "Idle"], view="front")
        render_group("group_shot.png")
        return

    render_solo("ranger_front.png", ROGUE_FBX, ROGUE_TEX, ["Rig|Idle", "Idle"], view="front", hide_meshes=RANGER_HIDE_MESHES)
    render_solo("ranger_side.png", ROGUE_FBX, ROGUE_TEX, ["Rig|Idle", "Idle"], view="side", hide_meshes=RANGER_HIDE_MESHES)
    render_solo("zombie_front.png", ZOMBIE_FBX, None, ["Zombie|ZombieIdle", "ZombieIdle"], view="front")
    render_solo("chaser_front.png", SKELETON_ROGUE_FBX, SKELETON_TEX, ["Rig|Idle", "Idle"], view="front")
    render_solo("brute_front.png", WARRIOR_FBX, SKELETON_TEX, ["Rig|Idle_Combat", "Idle_Combat"], view="front")
    render_solo("spider_front.png", SPIDER_FBX, None, ["SpiderArmature|Spider_Idle", "Spider_Idle"], view="front")
    render_solo("rat_front.png", RAT_FBX, None, ["RatArmature|Rat_Idle", "Rat_Idle"], view="front_elevated")
    render_group("group_shot.png")


if __name__ == "__main__":
    main()
