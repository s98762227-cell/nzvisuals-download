class_name Bot
extends Fighter
## Simple tactical bot: sees enemies through ray casts, strafes, shoots with
## difficulty-scaled reaction/accuracy and otherwise walks to a goal set by the match mode.

const SPEED := 5.0

var goal := Vector3.ZERO
var has_goal := false
var target: Fighter = null
var aware := 0.0
var diff: Dictionary = Data.DIFFICULTY["normal"]
var model: Node3D
var strafe_dir := 1.0
var strafe_t := 0.0
var look_t := 0.0
var stuck_t := 0.0
var last_pos := Vector3.ZERO
var think_t := 0.0
var tint := Color.WHITE
var wander_ok := true
var hold := false   # stand still (planting / defusing) but keep shooting
var avoid_angle := 0.0
var avoid_t := 0.0


func setup(model_scene: PackedScene, color: Color) -> void:
	tint = color
	model = model_scene.instantiate()
	add_child(model)
	model.rotation.y = 0.0
	_apply_tint(model, color)
	infinite_reserve = true


static func _apply_tint(root: Node, color: Color) -> void:
	for n in root.find_children("*", "MeshInstance3D", true, false):
		var mi := n as MeshInstance3D
		for s in mi.mesh.get_surface_count():
			var m := mi.mesh.surface_get_material(s)
			if m and m.resource_name.begins_with("skin"):
				var nm := StandardMaterial3D.new()
				nm.albedo_color = color
				nm.roughness = 0.6
				mi.set_surface_override_material(s, nm)


func _on_death() -> void:
	target = null
	if model:
		model.visible = false
	set_physics_process(false)
	collision_layer = 0


func _on_respawn() -> void:
	if model:
		model.visible = true
	set_physics_process(true)
	collision_layer = 2
	target = null
	hp = max_hp
	ammo = wdef().mag
	has_goal = false


func _on_weapon_changed() -> void:
	pass


func take_damage(amount: float, attacker: Fighter, headshot: bool = false) -> void:
	if alive and attacker and attacker.team != team and (target == null or not target.alive):
		target = attacker
		aware = diff.react * 0.5
	super.take_damage(amount, attacker, headshot)


func _can_see(f: Fighter) -> bool:
	var from := eye_pos()
	var to := f.global_position + Vector3(0, 1.1, 0)
	var q := PhysicsRayQueryParameters3D.create(from, to, 3, [get_rid()])
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	return hit and hit.collider == f


func _pick_target() -> void:
	var best: Fighter = null
	var best_d := 45.0
	for f in match_ref.fighters:
		if f.alive and f.team != team:
			var d := global_position.distance_to(f.global_position)
			if d < best_d and _can_see(f):
				best = f
				best_d = d
	if best != target:
		aware = 0.0 if best != null else aware
	target = best if best != null else (target if target != null and target.alive and global_position.distance_to(target.global_position) < 20.0 and aware > 0.0 else null)


func _physics_process(delta: float) -> void:
	if not alive or match_ref == null or match_ref.frozen:
		velocity.x = 0.0
		velocity.z = 0.0
		if not is_on_floor():
			velocity.y -= GRAVITY * delta
		move_and_slide()
		return
	tick_weapon(delta)
	think_t -= delta
	if think_t <= 0.0:
		think_t = 0.2 + rng.randf() * 0.1
		_pick_target()
	var move := Vector3.ZERO
	var w := wdef()
	if target and target.alive:
		var to_t := target.global_position - global_position
		var flat := Vector3(to_t.x, 0, to_t.z)
		var dist := flat.length()
		_face(flat, delta, 9.0)
		aware += delta
		strafe_t -= delta
		if strafe_t <= 0.0:
			strafe_t = rng.randf_range(0.8, 2.0)
			strafe_dir = -strafe_dir if rng.randf() < 0.6 else strafe_dir
		var side := Vector3(-flat.z, 0, flat.x).normalized() * strafe_dir
		var ideal := 7.0 if weapon_id == "shotgun" else (35.0 if weapon_id == "sniper" else 16.0)
		var fwd := flat.normalized()
		if dist > ideal + 4.0:
			move = fwd * 0.7 + side * 0.5
		elif dist < ideal - 5.0:
			move = -fwd * 0.6 + side * 0.6
		else:
			move = side
		if weapon_id == "sniper":
			move *= 0.2
		if (role == "planter" or role == "defuser") and has_goal:
			# objective carriers keep walking to the site while returning fire
			var tg := goal - global_position
			tg.y = 0.0
			move = tg.normalized() * 0.9 + side * 0.25
		if aware >= diff.react and ammo > 0:
			var ang := rad_to_deg((-global_transform.basis.z).angle_to(flat.normalized()))
			if ang < 8.0:
				var origin := eye_pos()
				var aim_pt := target.global_position + Vector3(0, rng.randf_range(0.7, 1.5), 0)
				var b := Basis.looking_at((aim_pt - origin).normalized(), Vector3.UP)
				var acc: float = w.bot_acc * diff.acc
				if shoot(origin, b, acc * 0.5 + 0.3, diff.dmg):
					pass
		elif ammo <= 0:
			start_reload()
	else:
		if ammo < wdef().mag / 2:
			start_reload()
		if has_goal:
			var to_g := goal - global_position
			to_g.y = 0.0
			if to_g.length() > 1.5:
				move = to_g.normalized()
				_face(to_g, delta, 6.0)
			elif wander_ok:
				has_goal = false
		if not has_goal and wander_ok:
			goal = match_ref.random_point()
			has_goal = true
	if hold:
		move = Vector3.ZERO
	if move.length() > 0.1:
		move = _steer(move.normalized()) * minf(move.length(), 1.0)
	# anti-stuck: pick new goal and hop
	stuck_t += delta
	if stuck_t > 1.2:
		if move.length() > 0.1 and global_position.distance_to(last_pos) < 0.6:
			if has_goal and wander_ok:
				goal = match_ref.random_point()
			if is_on_floor():
				velocity.y = 7.0
			strafe_dir = -strafe_dir
		last_pos = global_position
		stuck_t = 0.0
	velocity.x = move.x * SPEED
	velocity.z = move.z * SPEED
	if is_on_floor():
		velocity.y = maxf(velocity.y, 0.0) if velocity.y > 0.0 else 0.0
	else:
		velocity.y -= GRAVITY * delta
	move_and_slide()


func _face(dir: Vector3, delta: float, speed: float) -> void:
	if dir.length() < 0.01:
		return
	var want := atan2(-dir.x, -dir.z)
	rotation.y = lerp_angle(rotation.y, want, clampf(delta * speed, 0.0, 1.0))


func _blocked(dir: Vector3, dist: float) -> bool:
	var o := global_position + Vector3(0, 0.6, 0)
	var q := PhysicsRayQueryParameters3D.create(o, o + dir * dist, 1, [get_rid()])
	return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()


## Local obstacle avoidance: no navmesh, just probe rays and pick an open heading.
func _steer(dir: Vector3) -> Vector3:
	avoid_t -= get_physics_process_delta_time()
	if avoid_t > 0.0 and not _blocked(dir.rotated(Vector3.UP, avoid_angle), 1.6):
		return dir.rotated(Vector3.UP, avoid_angle)
	if not _blocked(dir, 1.8):
		avoid_angle = 0.0
		return dir
	var sign_first := 1.0 if rng.randf() < 0.5 else -1.0
	for a in [0.7, 1.4, 2.1, 2.8]:
		for sgn in [sign_first, -sign_first]:
			var d := dir.rotated(Vector3.UP, a * sgn)
			if not _blocked(d, 1.6):
				avoid_angle = a * sgn
				avoid_t = 0.8
				return d
	return dir
