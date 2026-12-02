extends Node3D
## One offline match against bots. Builds the arena, spawns fighters and runs the
## rule set of the selected mode (see Data.MODES). Kinds: tdm, ffa, arms, capture,
## survival and the round based bomb/defuse engine.

const ARENA := 35.0
const BOT_NAMES := ["Волк", "Тень", "Ворон", "Лис", "Барс", "Крот", "Гром", "Рысь", "Дым", "Сокол", "Ястреб", "Бык"]
const TEAM_COLORS := [Color(0.2, 0.45, 0.95), Color(0.92, 0.25, 0.2)]
const SITE_RADIUS := 4.5

var mode_id := "tdm"
var mode: Dictionary
var kind := "tdm"
var diff: Dictionary
var fighters: Array = []
var player: Player
var hud: Hud
var bodycam: Bodycam
var frozen := true
var ended := false
var elapsed := 0.0
var time_left := 0.0
var freeze_t := 3.0
var scores := {}
var rng := RandomNumberGenerator.new()
var obstacles: Array = []   # Rect2 on XZ plane
var spawns_s: Array = []
var spawns_n: Array = []
var sites := {"A": Vector3(-18, 0, -17), "B": Vector3(18, 0, -17)}
var cap_point := Vector3(0, 0, 0)
var respawn_q: Array = []
var goal_t := 0.0
var bot_scene: PackedScene
var bot_count := 0
var autotest := ""
var shot_path := ""
var wall_start := 0.0
var paused := false
var peaceful := false  # test flag: bots deal no damage (exercises objective flow)

# round engine
var attacker_team := 0
var defender_team := 1
var round_no := 0
var round_state := "freeze"
var round_t := 0.0
var post_t := 0.0
var planted := false
var bomb_site := ""
var target_site := ""
var bomb_timer := 0.0
var plant_prog := 0.0
var defuse_prog := 0.0
var bomb_node: MeshInstance3D
var plant_site := ""
var player_busy := false

# capture / survival
var cap_acc := {0: 0.0, 1: 0.0}
var cap_holder := -1
var wave := 0
var wave_pause := 0.0
var survival_kills := 0


func _ready() -> void:
	rng.randomize()
	wall_start = Time.get_ticks_msec() / 1000.0
	mode_id = Profile.pending_mode
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--autotest="):
			autotest = a.substr(11)
			mode_id = autotest
		elif a.begins_with("--screenshot="):
			shot_path = a.substr(13)
			if mode_id == "":
				mode_id = "tdm"
		elif a == "--peaceful":
			peaceful = true
		elif a.begins_with("--mode="):
			mode_id = a.substr(7)
	mode = Data.MODES[mode_id]
	kind = mode.kind
	diff = Data.DIFFICULTY[Profile.difficulty]
	time_left = float(mode.time)
	bot_scene = load("res://assets/models/bot.glb")
	_build_world()
	player = Player.new()
	player.match_ref = self
	player.display_name = "Вы"
	player.team = 0
	player.died.connect(_on_died)
	player.damaged.connect(func(_a, _b): hud.damage_flash(); Sfx.play(self, "hit"))
	player.dealt_damage.connect(func(_v, head, _k): hud.hit_marker(head); Sfx.play(self, "hit", Vector3.INF, -6.0))
	add_child(player)
	fighters.append(player)
	hud = Hud.new()
	add_child(hud)
	hud.resume_requested.connect(_toggle_pause)
	hud.pause_pressed.connect(_toggle_pause)
	hud.leave_requested.connect(_leave)
	hud.settings_changed.connect(func(): bodycam.refresh(); Profile.save_profile())
	bodycam = Bodycam.new()
	add_child(bodycam)
	_setup_mode()
	if peaceful:
		for f in fighters:
			f.dmg_mult = 0.0
	if autotest != "" or shot_path != "":
		if kind != "survival":
			player.god = true
		if autotest != "":
			Engine.time_scale = 6.0
			Engine.max_physics_steps_per_frame = 24
	if DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	Profile.apply_settings()
	_apply_quality()


func _apply_quality() -> void:
	var q: int = Profile.settings.quality
	var sun := get_node_or_null("Sun") as DirectionalLight3D
	if sun:
		sun.shadow_enabled = q >= 1
		sun.directional_shadow_max_distance = 60.0 if q == 1 else 100.0


# ------------------------------------------------------------------ world
func _mat(c: Color, rough := 0.9) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.roughness = rough
	return m


func _add_box(center: Vector3, size: Vector3, color: Color, solid_nav := true) -> void:
	var sb := StaticBody3D.new()
	sb.collision_layer = 1
	sb.collision_mask = 0
	sb.position = center
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = size
	mi.mesh = bm
	mi.material_override = _mat(color)
	sb.add_child(mi)
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	sb.add_child(cs)
	add_child(sb)
	if solid_nav and size.y > 0.5:
		obstacles.append(Rect2(center.x - size.x / 2 - 1.2, center.z - size.z / 2 - 1.2, size.x + 2.4, size.z + 2.4))


func _build_world() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.55, 0.68, 0.8)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.7, 0.75, 0.85)
	env.ambient_light_energy = 0.7
	env.fog_enabled = true
	env.fog_light_color = Color(0.6, 0.7, 0.8)
	env.fog_density = 0.004
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var sun := DirectionalLight3D.new()
	sun.name = "Sun"
	sun.rotation_degrees = Vector3(-55, 35, 0)
	sun.light_energy = 1.1
	add_child(sun)
	_add_box(Vector3(0, -0.5, 0), Vector3(ARENA * 2 + 4, 1, ARENA * 2 + 4), Color(0.36, 0.4, 0.34), false)
	var wc := Color(0.55, 0.55, 0.52)
	_add_box(Vector3(0, 2.5, -ARENA - 1), Vector3(ARENA * 2 + 4, 5, 2), wc, false)
	_add_box(Vector3(0, 2.5, ARENA + 1), Vector3(ARENA * 2 + 4, 5, 2), wc, false)
	_add_box(Vector3(-ARENA - 1, 2.5, 0), Vector3(2, 5, ARENA * 2 + 4), wc, false)
	_add_box(Vector3(ARENA + 1, 2.5, 0), Vector3(2, 5, ARENA * 2 + 4), wc, false)
	# lane walls
	for z in [-10.0, 10.0]:
		_add_box(Vector3(-9.5, 1.75, z), Vector3(9, 3.5, 1), Color(0.62, 0.6, 0.55))
		_add_box(Vector3(9.5, 1.75, z), Vector3(9, 3.5, 1), Color(0.62, 0.6, 0.55))
	# centre pillars
	for p in [Vector2(-5, -5), Vector2(5, -5), Vector2(-5, 5), Vector2(5, 5)]:
		_add_box(Vector3(p.x, 2, p.y), Vector3(1.6, 4, 1.6), Color(0.45, 0.45, 0.5))
	# scattered cover (fixed seed -> same map every time)
	var r := RandomNumberGenerator.new()
	r.seed = 4242
	var placed := 0
	var tries := 0
	while placed < 26 and tries < 400:
		tries += 1
		var pos := Vector2(r.randf_range(-30, 30), r.randf_range(-30, 30))
		if absf(pos.y) > 25.0 or pos.length() < 8.0:
			continue
		if pos.distance_to(Vector2(sites.A.x, sites.A.z)) < 7.0 or pos.distance_to(Vector2(sites.B.x, sites.B.z)) < 7.0:
			continue
		var size := Vector3(r.randf_range(1.5, 4.0), r.randf_range(1.0, 2.6), r.randf_range(1.5, 4.0))
		var hue := r.randf_range(0.08, 0.14)
		_add_box(Vector3(pos.x, size.y / 2, pos.y), size, Color.from_hsv(hue, 0.35, r.randf_range(0.45, 0.7)))
		placed += 1
	# site cover
	for s in sites.values():
		_add_box(s + Vector3(-3, 0.6, 3.5), Vector3(2.5, 1.2, 1.2), Color(0.5, 0.42, 0.3))
		_add_box(s + Vector3(3.5, 0.6, -3), Vector3(1.2, 1.2, 2.5), Color(0.5, 0.42, 0.3))
	for i in 5:
		spawns_s.append(Vector3(-16 + i * 8, 0.1, 30))
		spawns_s.append(Vector3(-12 + i * 6, 0.1, 27.5))
		spawns_n.append(Vector3(-16 + i * 8, 0.1, -30))
		spawns_n.append(Vector3(-12 + i * 6, 0.1, -27.5))
	if kind in ["bomb", "defuse"]:
		for k in sites:
			_marker(sites[k], Color(1, 0.6, 0.1, 0.35), SITE_RADIUS, k)
		bomb_node = MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.5, 0.25, 0.35)
		bomb_node.mesh = bm
		var bmat := StandardMaterial3D.new()
		bmat.albedo_color = Color(0.1, 0.1, 0.1)
		bmat.emission_enabled = true
		bmat.emission = Color(1, 0.1, 0.05)
		bomb_node.material_override = bmat
		bomb_node.visible = false
		add_child(bomb_node)
	elif kind == "capture":
		_marker(cap_point, Color(0.3, 0.8, 1.0, 0.35), 6.0, "")


func _marker(pos: Vector3, color: Color, radius: float, label: String) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = radius
	cm.bottom_radius = radius
	cm.height = 0.06
	mi.mesh = cm
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = m
	mi.position = pos + Vector3(0, 0.04, 0)
	add_child(mi)
	if label != "":
		var l := Label3D.new()
		l.text = label
		l.font_size = 256
		l.pixel_size = 0.01
		l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		l.position = pos + Vector3(0, 3.5, 0)
		l.modulate = Color(1, 0.8, 0.3)
		add_child(l)


func random_point() -> Vector3:
	for i in 30:
		var p := Vector3(rng.randf_range(-30, 30), 0, rng.randf_range(-30, 30))
		var ok := true
		for o in obstacles:
			if o.has_point(Vector2(p.x, p.z)):
				ok = false
				break
		if ok:
			return p
	return Vector3.ZERO


func spawn_tracer(from: Vector3, to: Vector3) -> void:
	var d := to - from
	var len := d.length()
	if len < 0.5:
		return
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.025, 0.025, len)
	mi.mesh = bm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = Color(1, 0.9, 0.5)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	mi.global_position = from + d * 0.5
	if absf(d.normalized().y) < 0.99:
		mi.look_at(to, Vector3.UP)
	get_tree().create_timer(0.05).timeout.connect(mi.queue_free)


# ------------------------------------------------------------------ setup
func _make_bot(team: int, color: Color) -> Bot:
	var b := Bot.new()
	b.team = team
	b.match_ref = self
	b.diff = diff
	b.display_name = BOT_NAMES[bot_count % BOT_NAMES.size()]
	bot_count += 1
	b.max_hp = float(diff.hp)
	b.hp = b.max_hp
	add_child(b)
	b.setup(bot_scene, color)
	b.died.connect(_on_died)
	fighters.append(b)
	return b


func _bot_weapon() -> String:
	if mode.has("only"):
		return mode.only
	var pool := ["rifle", "rifle", "smg", "smg", "shotgun", "sniper"]
	return pool[rng.randi() % pool.size()]


func _setup_mode() -> void:
	var team_size: int = mode.get("team_size", 5)
	match kind:
		"tdm", "capture":
			for i in team_size - 1:
				_make_bot(0, TEAM_COLORS[0])
			for i in team_size:
				_make_bot(1, TEAM_COLORS[1])
		"ffa", "arms":
			for i in 7:
				_make_bot(10 + i, Color.from_hsv(float(i) / 7.0, 0.6, 0.9))
		"bomb", "defuse":
			attacker_team = 0 if kind == "bomb" else 1
			defender_team = 1 - attacker_team
			for i in 4:
				_make_bot(0, TEAM_COLORS[0])
			for i in 5:
				_make_bot(1, TEAM_COLORS[1])
		"survival":
			pass
	for f in fighters:
		scores[f.team] = 0
	scores[0] = 0
	scores[1] = 0
	_loadout_player()
	for f in fighters:
		if f is Bot:
			f.set_weapon(Data.ARMS_LADDER[0] if kind == "arms" else _bot_weapon())
	if kind in ["bomb", "defuse"]:
		_start_round()
	elif kind == "survival":
		for f in fighters:
			_spawn(f)
		_next_wave()
	else:
		for f in fighters:
			_spawn(f)
	frozen = true
	freeze_t = 3.0 if kind not in ["bomb", "defuse"] else 3.0


func _loadout_player() -> void:
	if mode.has("only"):
		player.set_loadout([mode.only])
	elif kind == "arms":
		player.set_loadout([Data.ARMS_LADDER[player.level_idx]])
	else:
		player.set_loadout([Profile.primary, "pistol"])


func _spawn_pool(f: Fighter) -> Array:
	if kind in ["bomb", "defuse"]:
		return spawns_s if f.team == attacker_team else spawns_n
	if kind == "survival":
		return spawns_s if f == player else spawns_n
	if f.team >= 10 or kind in ["ffa", "arms"]:
		return spawns_s + spawns_n
	return spawns_s if f.team == 0 else spawns_n


func _spawn(f: Fighter) -> void:
	var pool := _spawn_pool(f)
	var best: Vector3 = pool[rng.randi() % pool.size()]
	if kind in ["ffa", "arms"]:
		var best_d := -1.0
		for i in 6:
			var c: Vector3 = pool[rng.randi() % pool.size()]
			var md := 999.0
			for o in fighters:
				if o != f and o.alive:
					md = minf(md, c.distance_to(o.global_position))
			if md > best_d:
				best_d = md
				best = c
	elif kind in ["bomb", "defuse"]:
		var same := 0
		for o in fighters:
			if o == f:
				break
			if o.team == f.team:
				same += 1
		best = pool[(same * 2) % pool.size()]
	best += Vector3(rng.randf_range(-1, 1), 0, rng.randf_range(-1, 1))
	var face := 0.0 if best.z > 0 else PI
	if kind in ["ffa", "arms"]:
		face = atan2(best.x, best.z)
	f.respawn(best, face)
	if f == player:
		player.pitch = 0.0


func _next_wave() -> void:
	wave += 1
	var n := mini(3 + 2 * (wave - 1), 12)
	for f in fighters.duplicate():
		if f is Bot and not f.alive:
			fighters.erase(f)
			f.queue_free()
	for i in n:
		var b := _make_bot(1, TEAM_COLORS[1])
		b.max_hp = float(diff.hp) * minf(1.0 + 0.07 * wave, 2.0)
		b.set_weapon(_bot_weapon())
		_spawn(b)
		b.role = "hunter"
		b.wander_ok = false
	player.hp = player.max_hp
	player.refill_all()
	hud.message("Волна %d" % wave, 3.0)
	wave_pause = 0.0


# ------------------------------------------------------------------ input / pause
func _toggle_pause() -> void:
	if ended:
		return
	paused = not paused
	get_tree().paused = paused
	hud.set_pause(paused)
	if DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE if paused else Input.MOUSE_MODE_CAPTURED


func _leave() -> void:
	get_tree().paused = false
	Engine.time_scale = 1.0
	Profile.save_profile()
	get_tree().change_scene_to_file("res://scenes/main.tscn")


# ------------------------------------------------------------------ events
func _on_died(victim: Fighter, killer: Fighter, head: bool) -> void:
	var kn := killer.display_name if killer else "?"
	var col := Color(1, 0.4, 0.4) if victim == player else (Color(0.5, 1, 0.5) if killer == player else Color.WHITE)
	hud.add_feed("%s ✦ %s%s" % [kn, victim.display_name, " (в голову)" if head else ""], col)
	if killer and killer != victim and (killer.team != victim.team):
		match kind:
			"tdm", "ffa":
				scores[killer.team] = int(scores.get(killer.team, 0)) + 1
			"arms":
				_arms_level_up(killer)
	if victim == player:
		hud.message("Вы погибли" if kind in ["bomb", "defuse", "survival"] else "Вы погибли — респаун через 3 с", 3.0)
	if kind in ["tdm", "ffa", "arms", "capture"] and not ended:
		respawn_q.append([victim, 3.0])
	if kind == "survival" and victim is Bot:
		survival_kills += 1


func _arms_level_up(killer: Fighter) -> void:
	killer.level_idx += 1
	if killer.level_idx >= Data.ARMS_LADDER.size():
		_finish(killer == player, "%s выигрывает гонку вооружений" % killer.display_name)
		return
	var id: String = Data.ARMS_LADDER[killer.level_idx]
	if killer == player:
		player.set_loadout([id])
		hud.message("Уровень %d: %s" % [killer.level_idx + 1, Data.WEAPONS[id].name], 2.0)
	else:
		killer.set_weapon(id)


func enemies_alive(team: int) -> Array:
	var out := []
	for f in fighters:
		if f.alive and f.team != team:
			out.append(f)
	return out


func team_alive(team: int) -> int:
	var n := 0
	for f in fighters:
		if f.alive and f.team == team:
			n += 1
	return n


# ------------------------------------------------------------------ main loop
func _physics_process(delta: float) -> void:
	if ended:
		return
	elapsed += delta
	if frozen and round_state != "post":
		freeze_t -= delta
		hud.message("Приготовьтесь: %d" % ceili(maxf(freeze_t, 0.0)), 0.2)
		if freeze_t <= 0.0:
			frozen = false
			round_state = "live"
			hud.message("В бой!" if kind not in ["bomb", "defuse"] else "Раунд %d" % round_no, 1.5)
	if not frozen or round_state == "post":
		_run_mode(delta)
	# respawn queue
	for e in respawn_q.duplicate():
		e[1] -= delta
		if e[1] <= 0.0:
			respawn_q.erase(e)
			if not ended:
				_respawn(e[0])
	# goals
	goal_t -= delta
	if goal_t <= 0.0:
		goal_t = 0.6
		_update_goals()
	_update_hud()
	if autotest != "" and Time.get_ticks_msec() / 1000.0 - wall_start > 300.0:
		print("AUTOTEST_TIMEOUT mode=%s elapsed=%.1f scores=%s" % [mode_id, elapsed, scores])
		get_tree().quit(2)
	if shot_path != "" and elapsed > 9.0:
		var img := get_viewport().get_texture().get_image()
		img.save_png(shot_path)
		print("SCREENSHOT ", shot_path)
		get_tree().quit(0)


func _respawn(f: Fighter) -> void:
	if kind == "arms" and f is Bot:
		f.set_weapon(Data.ARMS_LADDER[mini(f.level_idx, Data.ARMS_LADDER.size() - 1)])
	elif f is Bot:
		f.set_weapon(_bot_weapon() if not mode.has("only") else mode.only)
	_spawn(f)
	f.cooldown = 1.0


func _run_mode(delta: float) -> void:
	match kind:
		"tdm", "ffa", "arms":
			time_left -= delta
			if kind != "arms":
				for t in scores:
					if int(scores[t]) >= int(mode.target):
						_finish_by_score("Цель по убийствам достигнута")
						return
			if time_left <= 0.0:
				_finish_by_score("Время вышло")
		"capture":
			time_left -= delta
			_update_capture(delta)
			if time_left <= 0.0:
				_finish_by_score("Время вышло")
		"survival":
			_update_survival(delta)
		"bomb", "defuse":
			_update_rounds(delta)


func _finish_by_score(reason: String) -> void:
	var won := false
	var draw := false
	if kind == "ffa":
		var mine := player.kills
		var best := 0
		for f in fighters:
			if f != player:
				best = maxi(best, f.kills)
		won = mine > best
		draw = mine == best
	elif kind == "arms":
		var mine := player.level_idx
		var best := 0
		for f in fighters:
			if f != player:
				best = maxi(best, f.level_idx)
		won = mine > best
		draw = mine == best
	else:
		won = int(scores[0]) > int(scores[1])
		draw = int(scores[0]) == int(scores[1])
	_finish(won, reason, draw)


func _update_capture(delta: float) -> void:
	var counts := {0: 0, 1: 0}
	for f in fighters:
		if f.alive and Vector2(f.global_position.x - cap_point.x, f.global_position.z - cap_point.z).length() < 6.0:
			counts[f.team] += 1
	cap_holder = -1
	if counts[0] > 0 and counts[1] == 0:
		cap_holder = 0
	elif counts[1] > 0 and counts[0] == 0:
		cap_holder = 1
	if cap_holder >= 0:
		cap_acc[cap_holder] += delta
		scores[cap_holder] = int(cap_acc[cap_holder])
		if int(scores[cap_holder]) >= int(mode.target):
			_finish(cap_holder == 0, "Точка удержана")


func _update_survival(delta: float) -> void:
	if not player.alive:
		_finish(false, "Вы погибли на волне %d" % wave, false, wave - 1)
		return
	var left := 0
	for f in fighters:
		if f is Bot and f.alive:
			left += 1
	if left == 0:
		wave_pause += delta
		if wave_pause < 0.1:
			pass
		hud.message("Волна %d пройдена. Следующая через %d" % [wave, ceili(5.0 - wave_pause)], 0.2)
		if wave_pause >= 5.0:
			_next_wave()


# ------------------------------------------------------------------ rounds (bomb / defuse)
func _start_round() -> void:
	round_no += 1
	round_state = "freeze"
	frozen = true
	freeze_t = 3.0
	planted = false
	plant_prog = 0.0
	defuse_prog = 0.0
	bomb_timer = 40.0
	round_t = float(Data.MODES["bomb"].time)
	target_site = "A" if rng.randf() < 0.5 else "B"
	bomb_site = ""
	var atk_bot := true
	for f in fighters:
		f.role = ""
		if f is Bot:
			f.set_weapon(_bot_weapon())
			f.wander_ok = false
		_spawn(f)
		if f is Bot and f.team == attacker_team and atk_bot:
			f.role = "planter"
			atk_bot = false
	var i := 0
	for f in fighters:
		if f is Bot and f.team == defender_team:
			f.role = "guard_a" if i % 2 == 0 else "guard_b"
			i += 1
	if player.team == attacker_team:
		hud.message("Раунд %d — заложите бомбу на A или B (E)" % round_no, 3.0)
	if kind == "defuse":
		_plant(target_site)
		hud.message("Раунд %d — обезвредьте бомбу на %s (E)" % [round_no, target_site], 3.0)
	if bomb_node:
		bomb_node.visible = planted
	player.input_enabled = true


func _plant(site: String) -> void:
	planted = true
	bomb_site = site
	bomb_timer = 40.0
	plant_prog = 0.0
	if bomb_node:
		bomb_node.visible = true
		bomb_node.global_position = sites[site] + Vector3(0, 0.15, 0)
	if kind == "bomb":
		hud.message("Бомба заложена на %s!" % site, 2.5)
	Sfx.play(self, "beep")


func _site_near(pos: Vector3) -> String:
	for k in sites:
		if Vector2(pos.x - sites[k].x, pos.z - sites[k].z).length() < SITE_RADIUS:
			return k
	return ""


func _update_rounds(delta: float) -> void:
	if round_state == "post":
		post_t -= delta
		if post_t <= 0.0:
			var target: int = mode.target
			if int(scores[0]) >= target or int(scores[1]) >= target:
				_finish(int(scores[0]) >= target, "Матч завершён")
			else:
				_start_round()
		return
	if round_state != "live":
		return
	if planted:
		bomb_timer -= delta
		if bomb_node:
			bomb_node.scale = Vector3.ONE * (1.0 + 0.1 * sin(elapsed * (4.0 + 20.0 / maxf(bomb_timer, 1.0))))
		if bomb_timer <= 0.0:
			_end_round(attacker_team, "Бомба взорвалась")
			return
	else:
		round_t -= delta
	# planting
	var planting := false
	player_busy = false
	plant_site = ""
	if not planted:
		for f in fighters:
			if not f.alive or f.team != attacker_team:
				continue
			var near := _site_near(f.global_position)
			if near == "":
				continue
			if f == player and player.interact_held:
				planting = true
				player_busy = true
				plant_site = near
				hud.set_progress(plant_prog / 3.0, "Установка бомбы…")
			elif f is Bot and f.role == "planter" and near == target_site and f.hold:
				planting = true
				if plant_site == "":
					plant_site = near
	# defusing
	var defusing := false
	if planted:
		for f in fighters:
			if not f.alive or f.team != defender_team:
				continue
			if f.global_position.distance_to(bomb_node.global_position) < 2.5:
				if f == player and player.interact_held:
					defusing = true
					player_busy = true
					hud.set_progress(defuse_prog / 5.0, "Обезвреживание…")
				elif f is Bot and f.role == "defuser" and f.hold:
					defusing = true
	if planting:
		plant_prog += delta
		if plant_prog >= 3.0:
			_plant(plant_site if plant_site != "" else target_site)
	elif not planted:
		plant_prog = 0.0
	if defusing:
		defuse_prog += delta
		if defuse_prog >= 5.0:
			_end_round(defender_team, "Бомба обезврежена")
			return
	else:
		defuse_prog = 0.0
	if not player_busy:
		hud.set_progress(-1.0)
	# elimination / time
	if team_alive(defender_team) == 0:
		_end_round(attacker_team, "Защитники уничтожены")
	elif team_alive(attacker_team) == 0 and not planted:
		_end_round(defender_team, "Атакующие уничтожены")
	elif not planted and round_t <= 0.0:
		_end_round(defender_team, "Время вышло — бомба не заложена")


func _end_round(winner: int, reason: String) -> void:
	scores[winner] = int(scores[winner]) + 1
	if autotest != "":
		print("ROUND_END n=%d winner=%d reason=%s planted=%s" % [round_no, winner, reason, planted])
	round_state = "post"
	post_t = 4.0
	frozen = true
	hud.set_progress(-1.0)
	hud.message(("Раунд выигран! " if winner == 0 else "Раунд проигран. ") + reason, 4.0)


# ------------------------------------------------------------------ bot goals
func _update_goals() -> void:
	var live_bots := []
	for f in fighters:
		if f is Bot and f.alive:
			live_bots.append(f)
	match kind:
		"tdm", "ffa", "arms":
			for b in live_bots:
				if not b.has_goal or rng.randf() < 0.08:
					var en := enemies_alive(b.team)
					if en.size() > 0:
						var e: Fighter = en[rng.randi() % en.size()]
						b.goal = e.global_position + Vector3(rng.randf_range(-4, 4), 0, rng.randf_range(-4, 4))
						b.has_goal = true
		"capture":
			for b in live_bots:
				if not b.has_goal or rng.randf() < 0.05:
					if rng.randf() < 0.75:
						b.goal = cap_point + Vector3(rng.randf_range(-4, 4), 0, rng.randf_range(-4, 4))
					else:
						b.goal = random_point()
					b.has_goal = true
		"survival":
			for b in live_bots:
				b.goal = player.global_position
				b.has_goal = true
		"bomb", "defuse":
			_update_round_goals(live_bots)


func _update_round_goals(bots: Array) -> void:
	if round_state != "live":
		return
	var defusers := 0
	if planted:
		var cand := []
		for b in bots:
			if b.team == defender_team:
				cand.append(b)
		cand.sort_custom(func(a, c): return a.global_position.distance_to(sites[bomb_site]) < c.global_position.distance_to(sites[bomb_site]))
		for i in mini(2, cand.size()):
			cand[i].role = "defuser"
	for b in bots:
		var jitter := Vector3(rng.randf_range(-3, 3), 0, rng.randf_range(-3, 3))
		if b.team == attacker_team:
			if not planted:
				var site: Vector3 = sites[target_site]
				b.goal = site + (Vector3.ZERO if b.role == "planter" else jitter * 1.5)
			else:
				b.goal = sites[bomb_site] + jitter * 1.6
		else:
			if planted:
				if b.role == "defuser":
					b.goal = sites[bomb_site] + Vector3(0.8, 0, 0.8)
				else:
					b.goal = sites[bomb_site] + jitter * 2.0
			else:
				var s: Vector3 = sites["A"] if b.role == "guard_a" else sites["B"]
				b.goal = s + jitter * 1.4
		b.has_goal = true
		b.hold = false
		if b.role == "planter" and not planted:
			b.hold = b.global_position.distance_to(sites[target_site]) < 3.0
		elif b.role == "defuser" and planted:
			b.hold = b.global_position.distance_to(bomb_node.global_position) < 2.2


# ------------------------------------------------------------------ HUD
func _team_name(t: int) -> String:
	return "Синие" if t == 0 else "Красные"


func _update_hud() -> void:
	hud.update_player(player)
	var top := ""
	var sub := ""
	var mm := int(maxf(time_left, 0.0)) / 60
	var ss := int(maxf(time_left, 0.0)) % 60
	match kind:
		"tdm":
			top = "Синие %d  —  %d Красные" % [scores[0], scores[1]]
			sub = "%s · до %d · %d:%02d" % [mode.name, mode.target, mm, ss]
		"ffa":
			var best := 0
			for f in fighters:
				best = maxi(best, f.kills)
			top = "Ваши убийства: %d  (лидер: %d)" % [player.kills, best]
			sub = "%s · до %d · %d:%02d" % [mode.name, mode.target, mm, ss]
		"arms":
			top = "Уровень %d / %d" % [mini(player.level_idx + 1, Data.ARMS_LADDER.size()), Data.ARMS_LADDER.size()]
			sub = "%s · %d:%02d" % [mode.name, mm, ss]
		"capture":
			var h := "никто" if cap_holder < 0 else _team_name(cap_holder)
			top = "Синие %d  —  %d Красные" % [scores[0], scores[1]]
			sub = "Точку держат: %s · до %d · %d:%02d" % [h, mode.target, mm, ss]
		"survival":
			var left := 0
			for f in fighters:
				if f is Bot and f.alive:
					left += 1
			top = "Волна %d" % wave
			sub = "Врагов осталось: %d · убито: %d" % [left, survival_kills]
		"bomb", "defuse":
			var rt := bomb_timer if planted else round_t
			top = "Раунд %d · Вы %d : %d Враг" % [round_no, scores[0], scores[1]]
			var role := "Атака" if player.team == attacker_team else "Защита"
			sub = "%s · %s · %s %d с" % [mode.name, role, "БОМБА" if planted else "до закладки", ceili(maxf(rt, 0.0))]
	hud.top_label.text = top
	hud.sub_label.text = sub
	# interaction prompt
	var prompt := ""
	if kind in ["bomb", "defuse"] and player.alive and round_state == "live":
		if player.team == attacker_team and not planted and _site_near(player.global_position) != "":
			prompt = "Удерживайте E — заложить бомбу"
		elif player.team == defender_team and planted and bomb_node and player.global_position.distance_to(bomb_node.global_position) < 2.5:
			prompt = "Удерживайте E — обезвредить"
	if prompt == "" and hud.prog_bar.visible:
		hud.set_progress(-1.0)
	hud.prompt_label.text = prompt


# ------------------------------------------------------------------ end
func _finish(won: bool, reason: String, draw := false, extra := 0) -> void:
	if ended:
		return
	ended = true
	frozen = true
	if kind == "survival":
		extra = maxi(extra, 0)
		Profile.stats.best_wave = maxi(int(Profile.stats.best_wave), extra)
		won = false
	var r := Profile.compute_reward(kind, won, player.kills, player.deaths, extra, Profile.difficulty)
	var title := "ПОБЕДА" if won else ("НИЧЬЯ" if draw else ("ИТОГ" if kind == "survival" else "ПОРАЖЕНИЕ"))
	var txt := "[center][font_size=32]%s[/font_size][/center]\n%s\n\n" % [title, reason]
	txt += "Режим: %s (%s)\nУбийства: %d   Смерти: %d" % [mode.name, Data.DIFFICULTY[Profile.difficulty].name, player.kills, player.deaths]
	if kind == "survival":
		txt += "   Волн пройдено: %d" % extra
	txt += "\n\n[b]Награда[/b]\nСеребро: +%d\nЗолото: +%d\nОпыт: +%d\n" % [r.silver, r.gold, r.xp]
	if autotest == "":
		Profile.apply_reward(r, won, player.kills, player.deaths)
	hud.show_result(txt)
	hud.set_progress(-1.0)
	if DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	if autotest != "":
		print("AUTOTEST_RESULT mode=%s kind=%s won=%s draw=%s reason=%s kills=%d deaths=%d scores=%s reward=%s sim_time=%.1f" % [mode_id, kind, won, draw, reason, player.kills, player.deaths, scores, r, elapsed])
		get_tree().quit(0)
