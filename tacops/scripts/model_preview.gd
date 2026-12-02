class_name ModelPreview
extends SubViewportContainer
## Small rotating 3D preview of a weapon (or the supply case) with a skin applied.

var pivot: Node3D
var holder: Node3D


func _init() -> void:
	stretch = true
	custom_minimum_size = Vector2(360, 220)
	var vp := SubViewport.new()
	vp.size = Vector2i(360, 220)
	vp.own_world_3d = true
	vp.transparent_bg = true
	add_child(vp)
	var cam := Camera3D.new()
	cam.position = Vector3(0, 0.12, 1.05)
	cam.fov = 40
	vp.add_child(cam)
	var l := DirectionalLight3D.new()
	l.rotation_degrees = Vector3(-35, -30, 0)
	vp.add_child(l)
	var env := Environment.new()
	env.background_mode = Environment.BG_CLEAR_COLOR
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.8, 0.8, 0.85)
	var we := WorldEnvironment.new()
	we.environment = env
	vp.add_child(we)
	pivot = Node3D.new()
	vp.add_child(pivot)


func show_model(model_name: String, skin_id: String) -> void:
	for c in pivot.get_children():
		c.queue_free()
	var scene: PackedScene = load("res://assets/models/%s.glb" % model_name)
	var m: Node3D = scene.instantiate()
	pivot.add_child(m)
	var skin: Dictionary = Data.SKINS[skin_id]
	var box := AABB()
	var first := true
	for n in m.find_children("*", "MeshInstance3D", true, false):
		var mi := n as MeshInstance3D
		var bb := mi.get_aabb()
		box = bb if first else box.merge(bb)
		first = false
		for s in mi.mesh.get_surface_count():
			var mt := mi.mesh.surface_get_material(s)
			if mt and mt.resource_name.begins_with("skin"):
				var nm := StandardMaterial3D.new()
				nm.albedo_color = skin.color
				nm.metallic = skin.metal
				nm.roughness = 0.4
				mi.set_surface_override_material(s, nm)
	m.position = -box.get_center()
	var longest := maxf(box.size.x, maxf(box.size.y, box.size.z))
	pivot.scale = Vector3.ONE * (0.55 / maxf(longest, 0.1))


func _process(delta: float) -> void:
	if pivot:
		pivot.rotation.y += delta * 0.8
