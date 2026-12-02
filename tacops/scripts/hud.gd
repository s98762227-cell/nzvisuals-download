class_name Hud
extends CanvasLayer
## In-match HUD: health, ammo, scores, kill feed, crosshair, scope, prompts, pause and results.

signal resume_requested
signal leave_requested
signal settings_changed
signal pause_pressed

var top_label: Label
var sub_label: Label
var hp_bar: ProgressBar
var hp_label: Label
var ammo_label: Label
var weapon_label: Label
var msg_label: Label
var prompt_label: Label
var prog_bar: ProgressBar
var feed: VBoxContainer
var cross: Control
var scope: Control
var flash: ColorRect
var hit_t := 0.0
var hit_head := false
var damage_t := 0.0
var scoped := false
var pause_panel: PanelContainer
var result_panel: PanelContainer
var result_text: RichTextLabel
var msg_t := 0.0


func _ready() -> void:
	layer = 2
	process_mode = Node.PROCESS_MODE_ALWAYS
	var root := Control.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)
	flash = ColorRect.new()
	flash.set_anchors_preset(Control.PRESET_FULL_RECT)
	flash.color = Color(0.8, 0, 0, 0)
	flash.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(flash)
	scope = Control.new()
	scope.set_anchors_preset(Control.PRESET_FULL_RECT)
	scope.mouse_filter = Control.MOUSE_FILTER_IGNORE
	scope.draw.connect(_draw_scope)
	root.add_child(scope)
	cross = Control.new()
	cross.set_anchors_preset(Control.PRESET_FULL_RECT)
	cross.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cross.draw.connect(_draw_cross)
	root.add_child(cross)
	top_label = _label(root, 26, Control.PRESET_CENTER_TOP, Vector2(-300, 60), Vector2(600, 40))
	top_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	sub_label = _label(root, 16, Control.PRESET_CENTER_TOP, Vector2(-300, 98), Vector2(600, 30))
	sub_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	msg_label = _label(root, 34, Control.PRESET_CENTER, Vector2(-400, -150), Vector2(800, 60))
	msg_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	prompt_label = _label(root, 20, Control.PRESET_CENTER, Vector2(-250, 70), Vector2(500, 30))
	prompt_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	prog_bar = ProgressBar.new()
	prog_bar.set_anchors_preset(Control.PRESET_CENTER)
	prog_bar.position = Vector2(-120, 100)
	prog_bar.size = Vector2(240, 14)
	prog_bar.show_percentage = false
	prog_bar.visible = false
	root.add_child(prog_bar)
	hp_bar = ProgressBar.new()
	hp_bar.set_anchors_preset(Control.PRESET_BOTTOM_LEFT)
	hp_bar.position = Vector2(30, -70)
	hp_bar.size = Vector2(260, 18)
	hp_bar.show_percentage = false
	root.add_child(hp_bar)
	hp_label = _label(root, 24, Control.PRESET_BOTTOM_LEFT, Vector2(30, -110), Vector2(260, 34))
	ammo_label = _label(root, 40, Control.PRESET_BOTTOM_RIGHT, Vector2(-330, -110), Vector2(300, 60))
	ammo_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	weapon_label = _label(root, 16, Control.PRESET_BOTTOM_RIGHT, Vector2(-330, -50), Vector2(300, 24))
	weapon_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	feed = VBoxContainer.new()
	feed.set_anchors_preset(Control.PRESET_TOP_RIGHT)
	feed.position = Vector2(-420, 20)
	feed.size = Vector2(400, 200)
	feed.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(feed)
	_build_pause(root)
	_build_result(root)


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_ESCAPE:
		pause_pressed.emit()


func _label(parent: Control, size: int, preset: int, pos: Vector2, sz: Vector2) -> Label:
	var l := Label.new()
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	l.add_theme_constant_override("outline_size", 6)
	l.set_anchors_preset(preset)
	l.position = pos
	l.size = sz
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _build_pause(root: Control) -> void:
	pause_panel = PanelContainer.new()
	pause_panel.set_anchors_preset(Control.PRESET_CENTER)
	pause_panel.position = Vector2(-200, -200)
	pause_panel.custom_minimum_size = Vector2(400, 380)
	pause_panel.visible = false
	root.add_child(pause_panel)
	var v := VBoxContainer.new()
	pause_panel.add_child(v)
	var t := Label.new()
	t.text = "ПАУЗА"
	t.add_theme_font_size_override("font_size", 28)
	v.add_child(t)
	for key in [["bodycam_fx", "Эффект bodycam (линза, шум)"], ["vignette", "Виньетка"], ["timestamp", "REC и время"], ["head_bob", "Покачивание камеры"], ["screen_shake", "Тряска при стрельбе"]]:
		var cb := CheckBox.new()
		cb.text = key[1]
		cb.button_pressed = Profile.settings[key[0]]
		cb.toggled.connect(func(on: bool): Profile.settings[key[0]] = on; settings_changed.emit())
		v.add_child(cb)
	var b1 := Button.new()
	b1.text = "Продолжить"
	b1.pressed.connect(func(): resume_requested.emit())
	v.add_child(b1)
	var b2 := Button.new()
	b2.text = "Покинуть матч (без награды)"
	b2.pressed.connect(func(): leave_requested.emit())
	v.add_child(b2)


func _build_result(root: Control) -> void:
	result_panel = PanelContainer.new()
	result_panel.set_anchors_preset(Control.PRESET_CENTER)
	result_panel.position = Vector2(-260, -230)
	result_panel.custom_minimum_size = Vector2(520, 420)
	result_panel.visible = false
	root.add_child(result_panel)
	var v := VBoxContainer.new()
	result_panel.add_child(v)
	result_text = RichTextLabel.new()
	result_text.bbcode_enabled = true
	result_text.fit_content = true
	result_text.custom_minimum_size = Vector2(500, 340)
	v.add_child(result_text)
	var b := Button.new()
	b.text = "В главное меню"
	b.pressed.connect(func(): leave_requested.emit())
	v.add_child(b)


func show_result(text: String) -> void:
	result_text.text = text
	result_panel.visible = true
	pause_panel.visible = false


func set_pause(on: bool) -> void:
	pause_panel.visible = on


func message(text: String, secs: float = 2.5) -> void:
	msg_label.text = text
	msg_t = secs


func add_feed(text: String, color: Color = Color.WHITE) -> void:
	var l := Label.new()
	l.text = text
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	l.add_theme_color_override("font_color", color)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	l.add_theme_constant_override("outline_size", 5)
	feed.add_child(l)
	if feed.get_child_count() > 6:
		feed.get_child(0).queue_free()
	var t := Timer.new()
	t.one_shot = true
	t.wait_time = 5.0
	t.autostart = true
	t.timeout.connect(l.queue_free)
	l.add_child(t)


func hit_marker(head: bool) -> void:
	hit_t = 0.2
	hit_head = head


func damage_flash() -> void:
	damage_t = 0.35


func set_progress(v: float, text: String = "") -> void:
	prog_bar.visible = v >= 0.0
	prog_bar.value = clampf(v, 0.0, 1.0) * 100.0
	if text != "":
		prompt_label.text = text


func update_player(p: Player) -> void:
	hp_bar.value = p.hp / p.max_hp * 100.0
	hp_label.text = "HP %d" % ceili(maxf(p.hp, 0.0))
	var w: Dictionary = Data.WEAPONS[p.weapon_id]
	ammo_label.text = ("↻ " if p.reloading else "") + "%d / %s" % [p.ammo, "∞" if p.infinite_reserve else str(p.reserve)]
	weapon_label.text = w.name
	scoped = p.scoped()
	scope.visible = scoped
	scope.queue_redraw()
	cross.visible = not scoped


func _process(delta: float) -> void:
	hit_t = maxf(0.0, hit_t - delta)
	damage_t = maxf(0.0, damage_t - delta)
	flash.color.a = damage_t * 1.2
	if msg_t > 0.0:
		msg_t -= delta
		if msg_t <= 0.0:
			msg_label.text = ""
	cross.queue_redraw()


func _draw_cross() -> void:
	var c := cross.size / 2.0
	var col := Color(1, 1, 1, 0.9)
	for d in [Vector2(1, 0), Vector2(-1, 0), Vector2(0, 1), Vector2(0, -1)]:
		cross.draw_line(c + d * 6.0, c + d * 14.0, col, 2.0)
	if hit_t > 0.0:
		var hc := Color(1, 0.2, 0.2) if hit_head else Color(1, 1, 1)
		for d in [Vector2(1, 1), Vector2(-1, 1), Vector2(1, -1), Vector2(-1, -1)]:
			cross.draw_line(c + d * 8.0, c + d * 18.0, hc, 3.0)


func _draw_scope() -> void:
	var c := scope.size / 2.0
	var r := scope.size.y * 0.42
	scope.draw_arc(c, r + 1500.0, 0, TAU, 96, Color.BLACK, 3000.0)
	scope.draw_arc(c, r, 0, TAU, 96, Color(0, 0, 0), 3.0)
	scope.draw_line(c - Vector2(r, 0), c + Vector2(r, 0), Color(0, 0, 0, 0.8), 1.5)
	scope.draw_line(c - Vector2(0, r), c + Vector2(0, r), Color(0, 0, 0, 0.8), 1.5)
