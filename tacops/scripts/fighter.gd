class_name Fighter
extends CharacterBody3D
## Shared body for the player and bots: health, weapon state, hitscan shooting.

signal damaged(amount: float, attacker: Fighter)
signal dealt_damage(victim: Fighter, headshot: bool, killed: bool)
signal died(victim: Fighter, killer: Fighter, headshot: bool)

const EYE_HEIGHT := 1.6
const GRAVITY := 22.0

var team := 0
var display_name := "Fighter"
var max_hp := 100.0
var hp := 100.0
var alive := true
var god := false
var kills := 0
var deaths := 0
var score := 0
var level_idx := 0  # arms race progress
var role := ""      # mode specific role (planter, defuser, guard_a ...)
var match_ref: Node = null

var weapon_id := "rifle"
var ammo := 30
var reserve := 120
var infinite_reserve := false
var reloading := false
var reload_left := 0.0
var cooldown := 0.0
var dmg_mult := 1.0
var rng := RandomNumberGenerator.new()


func _init() -> void:
	rng.randomize()
	collision_layer = 2
	collision_mask = 1 | 2
	var cs := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = 0.35
	cap.height = 1.8
	cs.shape = cap
	cs.position.y = 0.9
	add_child(cs)


func wdef() -> Dictionary:
	return Data.WEAPONS[weapon_id]


func set_weapon(id: String, full: bool = true) -> void:
	weapon_id = id
	reloading = false
	if full:
		ammo = wdef().mag
		reserve = wdef().reserve
	_on_weapon_changed()


func _on_weapon_changed() -> void:
	pass


func eye_pos() -> Vector3:
	return global_position + Vector3(0, EYE_HEIGHT, 0)


func aim_basis() -> Basis:
	return global_transform.basis


func tick_weapon(delta: float) -> void:
	cooldown = maxf(0.0, cooldown - delta)
	if reloading:
		reload_left -= delta
		if reload_left <= 0.0:
			reloading = false
			var need: int = wdef().mag - ammo
			if infinite_reserve:
				ammo += need
			else:
				var take := mini(need, reserve)
				ammo += take
				reserve -= take


func start_reload() -> bool:
	if reloading or ammo >= wdef().mag or (reserve <= 0 and not infinite_reserve):
		return false
	reloading = true
	reload_left = wdef().reload
	Sfx.play(self, "click", global_position)
	return true


func can_fire() -> bool:
	return alive and not reloading and cooldown <= 0.0 and ammo > 0


## Fires the current weapon. Returns true when a shot was actually made.
func shoot(origin: Vector3, basis: Basis, spread_deg: float, extra_dmg: float = 1.0) -> bool:
	if not can_fire():
		if ammo <= 0:
			start_reload()
		return false
	var w := wdef()
	ammo -= 1
	cooldown = 1.0 / float(w.rate)
	Sfx.play(self, "heavy" if weapon_id in ["sniper", "shotgun"] else "shot", origin, -4.0)
	var fwd := -basis.z
	var space := get_world_3d().direct_space_state
	for i in int(w.pellets):
		var a := rng.randf() * TAU
		var r := sqrt(rng.randf()) * tan(deg_to_rad(spread_deg))
		var dir := (fwd + basis.x * cos(a) * r + basis.y * sin(a) * r).normalized()
		var to: Vector3 = origin + dir * float(w.range)
		var q := PhysicsRayQueryParameters3D.create(origin, to, 3, [get_rid()])
		var hit := space.intersect_ray(q)
		var end := to
		if hit:
			end = hit.position
			var c = hit.collider
			if c is Fighter and c.alive and c.team != team:
				var dist := origin.distance_to(end)
				var fall := clampf(1.25 - dist / float(w.range), 0.25, 1.0) if int(w.pellets) > 1 else 1.0
				var head: bool = (end.y - c.global_position.y) > 1.45
				var dmg := float(w.dmg) * fall * extra_dmg * dmg_mult * (2.0 if head else 1.0)
				c.take_damage(dmg, self, head)
		if match_ref:
			match_ref.spawn_tracer(origin + fwd * 0.6 + Vector3(0, -0.12, 0), end)
	return true


func take_damage(amount: float, attacker: Fighter, headshot: bool = false) -> void:
	if not alive:
		return
	if not god:
		hp -= amount
	damaged.emit(amount, attacker)
	var killed := hp <= 0.0
	if attacker:
		attacker.dealt_damage.emit(self, headshot, killed)
	if killed:
		alive = false
		deaths += 1
		if attacker and attacker != self:
			attacker.kills += 1
		died.emit(self, attacker, headshot)
		_on_death()


func _on_death() -> void:
	pass


func respawn(pos: Vector3, rot_y: float) -> void:
	alive = true
	hp = max_hp
	global_position = pos
	rotation = Vector3(0, rot_y, 0)
	velocity = Vector3.ZERO
	reloading = false
	cooldown = 0.5
	_on_respawn()


func _on_respawn() -> void:
	pass
