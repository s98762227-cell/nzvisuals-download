extends Control
## Main menu: play, cases, inventory, local market, settings and controls.

var tabs: TabContainer
var top_label: Label
var mode_list: ItemList
var mode_desc: RichTextLabel
var case_preview: ModelPreview
var case_result: RichTextLabel
var case_box: VBoxContainer
var inv_list: ItemList
var inv_preview: ModelPreview
var inv_info: RichTextLabel
var inv_btns: HBoxContainer
var market_grid: GridContainer
var eq_label: Label
var sel_uid := 0
var opening := false

const MODE_NOTES := {
	"snipers": "Честно: это вариант командного боя с ограничением оружия (только снайперка, 4×4).",
	"pistols": "Честно: это вариант командного боя с ограничением оружия (только пистолеты).",
	"shotguns": "Честно: это вариант командного боя с ограничением оружия (только дробовики).",
	"bomb": "Раундовый движок: закладка и взрыв/разминирование бомбы, без экономики внутри раунда.",
	"defuse": "Тот же раундовый движок, но бомба уже заложена, вы — защитник.",
}


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	theme = Theme.new()
	theme.default_font_size = 18
	var bg := ColorRect.new()
	bg.color = Color(0.09, 0.11, 0.14)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(bg)
	var root := VBoxContainer.new()
	root.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.offset_left = 20
	root.offset_right = -20
	root.offset_top = 12
	root.offset_bottom = -12
	add_child(root)
	var head := HBoxContainer.new()
	root.add_child(head)
	var title := Label.new()
	title.text = "TACOPS · BODYCAM"
	title.add_theme_font_size_override("font_size", 30)
	title.add_theme_color_override("font_color", Color(0.93, 0.72, 0.29))
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	head.add_child(title)
	top_label = Label.new()
	top_label.add_theme_font_size_override("font_size", 20)
	head.add_child(top_label)
	tabs = TabContainer.new()
	tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	root.add_child(tabs)
	_build_play()
	_build_cases()
	_build_inventory()
	_build_market()
	_build_settings()
	_build_controls()
	tabs.tab_changed.connect(func(_i): _refresh())
	Profile.changed.connect(_refresh)
	if DisplayServer.get_name() != "headless":
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	Engine.time_scale = 1.0
	_refresh()
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--tab="):
			tabs.current_tab = int(a.substr(6))
		if a.begins_with("--screenshot="):
			_shot(a.substr(13))


## Test helper: grab a frame after layout settled, then quit.
func _shot(path: String) -> void:
	if tabs.current_tab == 1:
		Profile.silver = 5000
		Profile.open_case("tactical")
	await get_tree().create_timer(1.5).timeout
	get_viewport().get_texture().get_image().save_png(path)
	get_tree().quit()


func _tab(name: String) -> VBoxContainer:
	var v := VBoxContainer.new()
	v.name = name
	tabs.add_child(v)
	return v


# ------------------------------------------------------------------ play
func _build_play() -> void:
	var t := _tab("Играть")
	var h := HBoxContainer.new()
	h.size_flags_vertical = Control.SIZE_EXPAND_FILL
	t.add_child(h)
	mode_list = ItemList.new()
	mode_list.custom_minimum_size = Vector2(340, 0)
	for id in Data.MODE_ORDER:
		mode_list.add_item(Data.MODES[id].name)
	mode_list.item_selected.connect(_on_mode_selected)
	h.add_child(mode_list)
	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	h.add_child(right)
	mode_desc = RichTextLabel.new()
	mode_desc.bbcode_enabled = true
	mode_desc.size_flags_vertical = Control.SIZE_EXPAND_FILL
	right.add_child(mode_desc)
	var row := HBoxContainer.new()
	right.add_child(row)
	row.add_child(_lbl("Сложность ботов:"))
	var ob := OptionButton.new()
	var keys := Data.DIFFICULTY.keys()
	for k in keys:
		ob.add_item(Data.DIFFICULTY[k].name)
	ob.selected = keys.find(Profile.difficulty)
	ob.item_selected.connect(func(i): Profile.difficulty = keys[i]; Profile.save_profile())
	row.add_child(ob)
	row.add_child(_lbl("   Основное оружие:"))
	var pw := OptionButton.new()
	for w in Data.PRIMARIES:
		pw.add_item(Data.WEAPONS[w].name)
	pw.selected = Data.PRIMARIES.find(Profile.primary)
	pw.item_selected.connect(func(i): Profile.primary = Data.PRIMARIES[i]; Profile.save_profile())
	row.add_child(pw)
	var go := Button.new()
	go.text = "В БОЙ"
	go.custom_minimum_size = Vector2(0, 54)
	go.add_theme_font_size_override("font_size", 26)
	go.pressed.connect(_start_match)
	right.add_child(go)
	mode_list.select(0)
	_on_mode_selected(0)


func _lbl(text: String) -> Label:
	var l := Label.new()
	l.text = text
	return l


func _on_mode_selected(i: int) -> void:
	var id: String = Data.MODE_ORDER[i]
	var m: Dictionary = Data.MODES[id]
	var txt := "[font_size=28][b]%s[/b][/font_size]\n\n%s\n" % [m.name, m.desc]
	if MODE_NOTES.has(id):
		txt += "\n[color=#e8b84a]%s[/color]\n" % MODE_NOTES[id]
	txt += "\n[b]Награды:[/b] серебро и опыт за каждый бой, золото за победу (в «Выживании» — за волны)."
	mode_desc.text = txt
	Profile.pending_mode = id


func _start_match() -> void:
	Profile.save_profile()
	get_tree().change_scene_to_file("res://scenes/match.tscn")


# ------------------------------------------------------------------ cases
func _build_cases() -> void:
	var t := _tab("Кейсы")
	var h := HBoxContainer.new()
	h.size_flags_vertical = Control.SIZE_EXPAND_FILL
	t.add_child(h)
	case_box = VBoxContainer.new()
	case_box.custom_minimum_size = Vector2(460, 0)
	h.add_child(case_box)
	for id in Data.CASES:
		var c: Dictionary = Data.CASES[id]
		var p := PanelContainer.new()
		var v := VBoxContainer.new()
		p.add_child(v)
		var l := Label.new()
		l.text = "%s — %d %s" % [c.name, c.price, "серебра" if c.currency == "silver" else "золота"]
		l.add_theme_font_size_override("font_size", 22)
		v.add_child(l)
		var odds := []
		for r in Data.RARITY_ORDER:
			if float(c.weights[r]) > 0.0:
				odds.append("%s %s%%" % [Data.RARITIES[r].name, str(snappedf(float(c.weights[r]), 0.1))])
		var ol := Label.new()
		ol.text = "Шансы: " + ", ".join(odds)
		ol.autowrap_mode = TextServer.AUTOWRAP_WORD
		ol.add_theme_font_size_override("font_size", 14)
		v.add_child(ol)
		var b := Button.new()
		b.text = "Открыть"
		b.name = "open_" + id
		b.pressed.connect(_open_case.bind(id))
		v.add_child(b)
		case_box.add_child(p)
	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	h.add_child(right)
	case_preview = ModelPreview.new()
	case_preview.custom_minimum_size = Vector2(420, 260)
	right.add_child(case_preview)
	case_preview.show_model("case", "factory")
	case_result = RichTextLabel.new()
	case_result.bbcode_enabled = true
	case_result.size_flags_vertical = Control.SIZE_EXPAND_FILL
	case_result.text = "Откройте кейс. Только внутриигровая валюта, реальных платежей нет."
	right.add_child(case_result)


func _open_case(id: String) -> void:
	if opening:
		return
	var c: Dictionary = Data.CASES[id]
	if not Profile.can_afford(c.currency, c.price):
		case_result.text = "[color=#ff6666]Недостаточно %s.[/color]" % ("серебра" if c.currency == "silver" else "золота")
		return
	opening = true
	# roulette animation, then the real (already decided) roll is shown
	var it := Profile.open_case(id)
	var ids := Data.SKINS.keys()
	for i in 14:
		var sid: String = ids[randi() % ids.size()]
		var r: Dictionary = Data.RARITIES[Data.SKINS[sid].rarity]
		case_result.text = "Открываем…\n[font_size=26][color=#%s]%s[/color][/font_size]" % [r.color.to_html(false), Data.SKINS[sid].name]
		await get_tree().create_timer(0.05 + i * 0.012).timeout
	var rar: Dictionary = Data.RARITIES[Data.SKINS[it.skin].rarity]
	case_preview.show_model(it.weapon, it.skin)
	case_result.text = "Выпало:\n[font_size=28][color=#%s]%s · %s[/color][/font_size]\n%s\nЦена продажи на рынке: %d серебра" % [
		rar.color.to_html(false), Data.WEAPONS[it.weapon].name, Data.SKINS[it.skin].name, rar.name, Profile.item_sell_price(it)]
	Profile.save_profile()
	opening = false


# ------------------------------------------------------------------ inventory
func _build_inventory() -> void:
	var t := _tab("Инвентарь")
	eq_label = Label.new()
	eq_label.add_theme_font_size_override("font_size", 14)
	t.add_child(eq_label)
	var h := HBoxContainer.new()
	h.size_flags_vertical = Control.SIZE_EXPAND_FILL
	t.add_child(h)
	inv_list = ItemList.new()
	inv_list.custom_minimum_size = Vector2(420, 0)
	inv_list.item_selected.connect(_on_inv_selected)
	h.add_child(inv_list)
	var right := VBoxContainer.new()
	right.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	h.add_child(right)
	inv_preview = ModelPreview.new()
	inv_preview.custom_minimum_size = Vector2(420, 260)
	right.add_child(inv_preview)
	inv_info = RichTextLabel.new()
	inv_info.bbcode_enabled = true
	inv_info.size_flags_vertical = Control.SIZE_EXPAND_FILL
	right.add_child(inv_info)
	inv_btns = HBoxContainer.new()
	right.add_child(inv_btns)
	var eq := Button.new()
	eq.text = "Экипировать"
	eq.name = "equip"
	eq.pressed.connect(func(): if sel_uid != 0: Profile.equip(sel_uid); Profile.save_profile())
	inv_btns.add_child(eq)
	var un := Button.new()
	un.text = "Снять скин"
	un.pressed.connect(func():
		var it := Profile.find_item(sel_uid)
		if not it.is_empty():
			Profile.unequip(it.weapon)
			Profile.save_profile())
	inv_btns.add_child(un)
	var sell := Button.new()
	sell.text = "Продать"
	sell.name = "sell"
	sell.pressed.connect(func():
		if sel_uid != 0:
			Profile.sell_item(sel_uid)
			sel_uid = 0
			Profile.save_profile())
	inv_btns.add_child(sell)


func _on_inv_selected(i: int) -> void:
	sel_uid = int(inv_list.get_item_metadata(i))
	_show_selected()


func _show_selected() -> void:
	var it := Profile.find_item(sel_uid)
	if it.is_empty():
		inv_info.text = "Выберите предмет."
		return
	var rar: Dictionary = Data.RARITIES[Data.SKINS[it.skin].rarity]
	inv_preview.show_model(it.weapon, it.skin)
	inv_info.text = "[font_size=24][color=#%s]%s · %s[/color][/font_size]\n%s\nПродажа: %d серебра" % [
		rar.color.to_html(false), Data.WEAPONS[it.weapon].name, Data.SKINS[it.skin].name, rar.name, Profile.item_sell_price(it)]


func _refresh_inventory() -> void:
	inv_list.clear()
	var items := Profile.inventory.duplicate()
	items.sort_custom(func(a, b): return Data.item_value(a.skin) > Data.item_value(b.skin))
	for it in items:
		var eq := int(Profile.equipped.get(it.weapon, 0)) == int(it.uid)
		var idx := inv_list.add_item("%s%s · %s" % ["★ " if eq else "", Data.WEAPONS[it.weapon].name, Data.SKINS[it.skin].name])
		inv_list.set_item_metadata(idx, it.uid)
		inv_list.set_item_custom_fg_color(idx, Data.RARITIES[Data.SKINS[it.skin].rarity].color)
	var parts := []
	for w in Data.WEAPONS:
		parts.append("%s: %s" % [Data.WEAPONS[w].name, Data.SKINS[Profile.skin_for(w)].name])
	eq_label.text = "Экипировано — " + " | ".join(parts)
	if Profile.find_item(sel_uid).is_empty():
		sel_uid = 0
		inv_info.text = "Инвентарь пуст — откройте кейс или купите предмет на рынке." if items.is_empty() else "Выберите предмет."


# ------------------------------------------------------------------ market
func _build_market() -> void:
	var t := _tab("Рынок")
	var l := Label.new()
	l.text = "Локальный рынок: предложения обновляются каждый день, оплата только серебром/золотом из игры. Продажа — во вкладке «Инвентарь»."
	l.autowrap_mode = TextServer.AUTOWRAP_WORD
	t.add_child(l)
	market_grid = GridContainer.new()
	market_grid.columns = 4
	market_grid.size_flags_vertical = Control.SIZE_EXPAND_FILL
	t.add_child(market_grid)


func _refresh_market() -> void:
	for c in market_grid.get_children():
		c.queue_free()
	var offers := Profile.current_offers()
	for i in offers.size():
		var o: Dictionary = offers[i]
		var rar: Dictionary = Data.RARITIES[Data.SKINS[o.skin].rarity]
		var p := PanelContainer.new()
		p.custom_minimum_size = Vector2(300, 150)
		var v := VBoxContainer.new()
		p.add_child(v)
		var n := Label.new()
		n.text = "%s\n%s · %s" % [Data.WEAPONS[o.weapon].name, Data.SKINS[o.skin].name, rar.name]
		n.add_theme_color_override("font_color", rar.color)
		v.add_child(n)
		var b := Button.new()
		b.name = "buy_%d" % i
		var sold: bool = Profile.market_sold.has(i)
		b.text = "Продано" if sold else "Купить за %d %s" % [o.price, "серебра" if o.currency == "silver" else "золота"]
		b.disabled = sold or not Profile.can_afford(o.currency, o.price)
		b.pressed.connect(func(): Profile.buy_offer(i); Profile.save_profile())
		v.add_child(b)
		market_grid.add_child(p)


# ------------------------------------------------------------------ settings
func _build_settings() -> void:
	var t := _tab("Настройки")
	var s: Dictionary = Profile.settings
	for key in [["bodycam_fx", "Эффект bodycam (линза, зерно, аберрация)"], ["vignette", "Виньетка"], ["timestamp", "Индикатор REC и время"], ["head_bob", "Покачивание камеры при ходьбе"], ["screen_shake", "Тряска камеры при стрельбе"], ["invert_y", "Инвертировать мышь по Y"]]:
		var cb := CheckBox.new()
		cb.text = key[1]
		cb.button_pressed = s[key[0]]
		cb.toggled.connect(func(on: bool): Profile.settings[key[0]] = on; Profile.save_profile())
		t.add_child(cb)
	t.add_child(_slider("Чувствительность мыши", 0.0005, 0.008, "sens"))
	t.add_child(_slider("Поле зрения (FOV)", 60.0, 110.0, "fov"))
	t.add_child(_slider("Громкость", 0.0, 1.0, "volume"))
	var row := HBoxContainer.new()
	row.add_child(_lbl("Качество графики: "))
	var q := OptionButton.new()
	for n in ["Низкое (слабое железо)", "Среднее", "Высокое"]:
		q.add_item(n)
	q.selected = s.quality
	q.item_selected.connect(func(i): Profile.settings.quality = i; Profile.apply_settings(); Profile.save_profile())
	row.add_child(q)
	t.add_child(row)
	var reset := Button.new()
	reset.text = "Сбросить весь прогресс"
	var dlg := ConfirmationDialog.new()
	dlg.dialog_text = "Удалить сохранение, валюту и инвентарь?"
	dlg.confirmed.connect(func():
		var keep: Dictionary = Profile.settings.duplicate()
		Profile.from_dict({})
		Profile.silver = 1500
		Profile.gold = 60
		Profile.xp = 0
		Profile.inventory = []
		Profile.equipped = {}
		Profile.next_uid = 1
		Profile.stats = {"matches": 0, "wins": 0, "kills": 0, "deaths": 0, "cases": 0, "best_wave": 0}
		Profile.market_sold = []
		Profile.settings = keep
		Profile.save_profile()
		Profile.changed.emit())
	add_child(dlg)
	reset.pressed.connect(func(): dlg.popup_centered())
	t.add_child(reset)


func _slider(text: String, lo: float, hi: float, key: String) -> HBoxContainer:
	var row := HBoxContainer.new()
	var l := _lbl(text)
	l.custom_minimum_size = Vector2(260, 0)
	row.add_child(l)
	var sl := HSlider.new()
	sl.min_value = lo
	sl.max_value = hi
	sl.step = (hi - lo) / 200.0
	sl.value = Profile.settings[key]
	sl.custom_minimum_size = Vector2(300, 0)
	sl.value_changed.connect(func(v: float): Profile.settings[key] = v; Profile.apply_settings(); Profile.save_profile())
	row.add_child(sl)
	return row


func _build_controls() -> void:
	var t := _tab("Управление")
	var r := RichTextLabel.new()
	r.bbcode_enabled = true
	r.size_flags_vertical = Control.SIZE_EXPAND_FILL
	r.text = "[font_size=22]WASD[/font_size] — движение     [font_size=22]Shift[/font_size] — бег     [font_size=22]Пробел[/font_size] — прыжок\n" \
		+ "[font_size=22]ЛКМ[/font_size] — стрельба     [font_size=22]ПКМ[/font_size] — прицеливание (у снайперки — оптика)\n" \
		+ "[font_size=22]R[/font_size] — перезарядка     [font_size=22]1 / 2 / колесо[/font_size] — смена оружия\n" \
		+ "[font_size=22]E[/font_size] (удерживать) — закладка/обезвреживание бомбы     [font_size=22]Esc[/font_size] — пауза\n\n" \
		+ "Прогресс хранится локально (user://profile.json). Реальных платежей нет."
	t.add_child(r)


# ------------------------------------------------------------------ refresh
func _refresh() -> void:
	top_label.text = "Серебро: %d    Золото: %d    Ур. %d (опыт %d)    Бои: %d, побед: %d" % [
		Profile.silver, Profile.gold, Profile.level(), Profile.xp, Profile.stats.matches, Profile.stats.wins]
	_refresh_inventory()
	_refresh_market()
	for id in Data.CASES:
		var b := case_box.find_child("open_" + id, true, false) as Button
		if b:
			var c: Dictionary = Data.CASES[id]
			b.disabled = not Profile.can_afford(c.currency, c.price)
