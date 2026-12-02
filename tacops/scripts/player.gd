class_name Player
extends Fighter
## First-person controller with weapons, ADS, recoil and optional bodycam-style motion.

signal weapon_changed_sig

const WALK := 6.0
const SPRINT := 8.6
const JUMP := 7.5

var head: Node3D
var cam: Camera3D
var viewmodel: Node3D
var pitch := 0.0
var recoil := 0.0
var shake := 0.0
var bob_t := 0.0
var slots: Array = []
var slot_idx := 0
var ammo_state := {}
var ads := false
var fire_latch := false
var input_enabled := true
var autopilot := false
var interact_held := false


func _ready() -> void:
	head = Node3D.new()
	head.position.y = EYE_HEIGHT
	add_child(head)
	cam = Camera3D.new()
	cam.current = true
	cam.near = 0.05
	cam.far = 300.0
	head.add_child(cam)
	cam.fov = Profile.settings.fov
	viewmodel = Node3D.new()
	cam.add_child(viewmodel)
	viewmodel.position = Vector3(0.2, -0.2, -0.45)


func eye_pos() -> Vector3:
	return cam.global_position


func aim_basis() -> Basis:
	return cam.global_transform.basis


func set_loadout(ids: Array) -> void:
	slots = ids
	ammo_state = {}
	for id in ids:
		ammo_state[id] = [Data.WEAPONS[id].mag, Data.WEAPONS[id].reserve]
	slot_idx = 0
	_equip_slot(0)


func _equip_slot(i: int) -> void:
	if i < 0 or i >= slots.size():
		return
	if not weapon_id.is_empty() and ammo_state.has(weapon_id):
		ammo_state[weapon_id] = [ammo, reserve]
	slot_idx = i
	var id: String = slots[i]
	weapon_id = id
	reloading = false
	ammo = ammo_state[id][0]
	reserve = ammo_state[id][1]
	_on_weapon_changed()


func refill_all() -> void:
	for id in ammo_state:
		ammo_state[id] = [Data.WEAPONS[id].mag, Data.WEAPONS[id].reserve]
	ammo = ammo_state[weapon_id][0]
	reserve = ammo_state[weapon_id][1]


func _on_weapon_changed() -> void:
	if viewmodel == null:
		return
	for c in viewmodel.get_children():
		c.queue_free()
	var scene: PackedScene = load("res://assets/models/%s.glb" % weapon_id)
	var m: Node3D = scene.instantiate()
	viewmodel.add_child(m)
	var skin: Dictionary = Data.SKINS[Profile.skin_for(weapon_id)]
	for n in m.find_children("*", "MeshInstance3D", true, false):
		var mi := n as MeshInstance3D
		for s in mi.mesh.get_surface_count():
			var mt := mi.mesh.surface_get_material(s)
			if mt and mt.resource_name.begins_with("skin"):
				var nm := StandardMaterial3D.new()
				nm.albedo_color = skin.color
				nm.metallic = skin.metal
				nm.roughness = 0.45
				mi.set_surface_override_material(s, nm)
	weapon_changed_sig.emit()


func _unhandled_input(event: InputEvent) -> void:
	if not input_enabled or not alive:
		return
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var s: float = Profile.settings.sens
		rotation.y -= event.relative.x * s
		var inv := -1.0 if Profile.settings.invert_y else 1.0
		pitch = clampf(pitch - event.relative.y * s * inv, -1.5, 1.5)
	elif event is InputEventKey and event.pressed:
		if event.is_action("slot1"):
			_equip_slot(0)
		elif event.is_action("slot2"):
			_equip_slot(1)
	elif event is InputEventMouseButton and event.pressed and slots.size() > 1:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP or event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_equip_slot((slot_idx + 1) % slots.size())


func scoped() -> bool:
	return ads and weapon_id == "sniper"


func _physics_process(delta: float) -> void:
	tick_weapon(delta)
	var frozen: bool = match_ref != null and match_ref.frozen
	var dir := Vector2.ZERO
	var sprinting := false
	var want_fire := false
	if alive and input_enabled and not frozen:
		dir = Input.get_vector("move_left", "move_right", "move_forward", "move_back")
		sprinting = Input.is_action_pressed("sprint") and dir.y < 0.0
		ads = Input.is_action_pressed("aim") and not sprinting
		interact_held = Input.is_action_pressed("interact")
		if Input.is_action_just_pressed("reload"):
			start_reload()
		if wdef().auto:
			want_fire = Input.is_action_pressed("fire")
		else:
			want_fire = Input.is_action_pressed("fire") and not fire_latch
			fire_latch = Input.is_action_pressed("fire")
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			want_fire = false
	else:
		ads = false
		interact_held = false
	var speed := (SPRINT if sprinting else WALK) * (0.6 if ads else 1.0)
	var wish := (global_transform.basis * Vector3(dir.x, 0, dir.y)).normalized() * speed
	velocity.x = move_toward(velocity.x, wish.x, 60.0 * delta)
	velocity.z = move_toward(velocity.z, wish.z, 60.0 * delta)
	if is_on_floor():
		if alive and input_enabled and not frozen and Input.is_action_just_pressed("jump"):
			velocity.y = JUMP
	else:
		velocity.y -= GRAVITY * delta
	move_and_slide()
	if want_fire and can_fire():
		var spread: float = wdef().spread
		if weapon_id == "sniper" and not ads:
			spread = 3.5
		spread *= 0.4 if ads and weapon_id != "sniper" else 1.0
		spread *= 1.0 + Vector2(velocity.x, velocity.z).length() / 8.0
		if shoot(cam.global_position, cam.global_transform.basis, spread):
			recoil += float(wdef().kick) * 0.012
			if Profile.settings.screen_shake:
				shake = minf(shake + float(wdef().kick) * 0.004, 0.03)
			viewmodel.position.z = -0.38
	elif want_fire and ammo <= 0:
		start_reload()
	_update_camera(delta, sprinting)


func _update_camera(delta: float, sprinting: bool) -> void:
	recoil = move_toward(recoil, 0.0, delta * 0.12)
	shake = move_toward(shake, 0.0, delta * 0.1)
	var spd := Vector2(velocity.x, velocity.z).length()
	var bob := Vector3.ZERO
	if Profile.settings.head_bob and is_on_floor() and spd > 0.5 and alive:
		bob_t += delta * (spd * 1.6)
		bob = Vector3(sin(bob_t * 0.5) * 0.03, absf(sin(bob_t)) * 0.045, 0)
	head.position = Vector3(0, EYE_HEIGHT if alive else 0.4, 0) + bob
	cam.rotation = Vector3(pitch + recoil, 0, 0)
	if Profile.settings.screen_shake and shake > 0.0:
		cam.rotation.x += rng.randf_range(-shake, shake)
		cam.rotation.z = rng.randf_range(-shake, shake)
	else:
		cam.rotation.z = 0.0
	var base_fov: float = Profile.settings.fov
	var target_fov := base_fov
	if ads:
		target_fov = 18.0 if weapon_id == "sniper" else base_fov * 0.75
	if sprinting:
		target_fov = base_fov + 4.0
	cam.fov = lerpf(cam.fov, target_fov, clampf(delta * 14.0, 0.0, 1.0))
	viewmodel.position = viewmodel.position.lerp(Vector3(0.0 if ads else 0.2, -0.17 if ads else -0.2, -0.45), clampf(delta * 14.0, 0.0, 1.0))
	viewmodel.visible = alive and not scoped()
	viewmodel.rotation.x = lerpf(viewmodel.rotation.x, -recoil * 2.0, clampf(delta * 10.0, 0.0, 1.0))
	if reloading:
		viewmodel.rotation.x = -0.5


func _on_death() -> void:
	ads = false


func _on_respawn() -> void:
	pitch = 0.0
	recoil = 0.0
	hp = max_hp
	for id in ammo_state:
		ammo_state[id] = [Data.WEAPONS[id].mag, Data.WEAPONS[id].reserve]
	if slots.size() > 0:
		_equip_slot(slot_idx)
