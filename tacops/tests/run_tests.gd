extends Node
## Logic tests (economy, cases, market, rewards, saves, data integrity).
## Run: godot --headless --path . tests/tests.tscn

var failed := 0
var total := 0
const ProfileScript := preload("res://scripts/profile.gd")


func check(cond: bool, msg: String) -> void:
	total += 1
	if not cond:
		failed += 1
		printerr("FAIL: ", msg)


func _fresh() -> Node:
	var p: Node = ProfileScript.new()
	p.save_path = "user://test_profile.json"
	return p


func _ready() -> void:
	var data := Data
	# --- data integrity
	check(data.MODE_ORDER.size() == 10 and data.MODES.size() == 10, "ten modes defined")
	var kinds := {}
	for id in data.MODES:
		kinds[data.MODES[id].kind] = true
		check(data.MODES[id].has("desc") and data.MODES[id].has("name"), "mode %s has text" % id)
	check(kinds.size() == 7, "7 distinct rule engines (3 modes are loadout variants of tdm): %d" % kinds.size())
	for w in data.WEAPONS:
		check(ResourceLoader.exists("res://assets/models/%s.glb" % w), "model exists for %s" % w)
	for w in data.ARMS_LADDER:
		check(data.WEAPONS.has(w), "arms ladder weapon %s valid" % w)
	for c in data.CASES:
		var tot := 0.0
		for r in data.CASES[c].weights:
			tot += float(data.CASES[c].weights[r])
		check(absf(tot - 100.0) < 0.01, "case %s odds sum to 100 (%f)" % [c, tot])
	for r in data.RARITY_ORDER:
		check(data.skin_ids_by_rarity(r).size() > 0, "skins exist for %s" % r)

	# --- case rolls
	var rng := RandomNumberGenerator.new()
	rng.seed = 99
	var counts := {}
	var n := 100000
	for i in n:
		var r: String = ProfileScript.roll_rarity("basic", rng)
		counts[r] = int(counts.get(r, 0)) + 1
	check(absf(counts["common"] / float(n) - 0.70) < 0.01, "basic common ~70%%: %f" % (counts["common"] / float(n)))
	check(absf(counts["uncommon"] / float(n) - 0.22) < 0.01, "basic uncommon ~22%")
	for i in 20000:
		check(ProfileScript.roll_rarity("elite", rng) != "common", "elite never common") if i % 5000 == 0 else null
		if ProfileScript.roll_rarity("elite", rng) == "common":
			check(false, "elite produced common")
			break

	# --- open case / economy
	var p := _fresh()
	p.silver = 1000
	var it: Dictionary = p.open_case("basic", rng)
	check(not it.is_empty(), "open basic case")
	check(p.silver == 700, "basic case costs 300 silver")
	check(p.inventory.size() == 1 and p.stats.cases == 1, "item added")
	p.silver = 100
	var none: Dictionary = p.open_case("basic", rng)
	check(none.is_empty() and p.silver == 100 and p.inventory.size() == 1, "cannot open case when poor")
	p.gold = 59
	check(p.open_case("elite", rng).is_empty() and p.gold == 59, "elite needs 60 gold")
	p.gold = 60
	check(not p.open_case("elite", rng).is_empty() and p.gold == 0, "elite opens for 60 gold")

	# --- equip / sell
	p = _fresh()
	var item: Dictionary = p.add_item("rifle", "neon")
	check(p.skin_for("rifle") == "factory", "default skin")
	check(p.equip(item.uid) and p.skin_for("rifle") == "neon", "equip skin")
	var s0: int = p.silver
	var price: int = p.sell_item(item.uid)
	check(price == int(data.item_value("neon") * 0.6) and p.silver == s0 + price, "sell price credited")
	check(p.skin_for("rifle") == "factory" and p.inventory.is_empty(), "sold item unequipped")
	check(p.sell_item(12345) == -1, "sell unknown item")

	# --- market
	var o1: Array = ProfileScript.generate_offers(100)
	var o2: Array = ProfileScript.generate_offers(100)
	var o3: Array = ProfileScript.generate_offers(101)
	check(o1 == o2 and o1.size() == 8, "offers deterministic per day")
	check(o1 != o3, "offers change next day")
	p = _fresh()
	p.silver = 100000
	p.gold = 1000
	var got: Dictionary = p.buy_offer(0, 100)
	check(not got.is_empty() and p.inventory.size() == 1, "buy offer")
	check(p.buy_offer(0, 100).is_empty(), "cannot buy same offer twice")
	check(p.buy_offer(99, 100).is_empty(), "invalid offer index")
	check(not p.buy_offer(0, 101).is_empty(), "new day resets sold list")
	p.silver = 0
	p.gold = 0
	check(p.buy_offer(1, 101).is_empty(), "cannot buy when poor")

	# --- rewards
	var win: Dictionary = ProfileScript.compute_reward("tdm", true, 10, 3, 0, "normal")
	var lose: Dictionary = ProfileScript.compute_reward("tdm", false, 10, 3, 0, "normal")
	check(win.silver > lose.silver and win.gold > lose.gold and lose.gold == 0, "win rewards more")
	var hard: Dictionary = ProfileScript.compute_reward("tdm", true, 10, 3, 0, "hard")
	var easy: Dictionary = ProfileScript.compute_reward("tdm", true, 10, 3, 0, "easy")
	check(hard.silver > win.silver and win.silver > easy.silver, "difficulty scales reward")
	var sv: Dictionary = ProfileScript.compute_reward("survival", false, 12, 1, 6, "normal")
	check(sv.silver > 300 and sv.gold == 2, "survival reward by wave")
	check(ProfileScript.compute_reward("tdm", false, 0, 9, 0, "normal").silver >= 20, "min reward")

	# --- save / load
	p = _fresh()
	p.silver = 4321
	p.gold = 17
	p.xp = 950
	var a: Dictionary = p.add_item("sniper", "gold")
	p.add_item("pistol", "sand")
	p.equip(a.uid)
	p.primary = "shotgun"
	p.difficulty = "hard"
	p.market_day = 100
	p.market_sold = [2, 3]
	p.settings.fov = 95.0
	p.settings.bodycam_fx = false
	check(p.save_profile(), "save written")
	var q := _fresh()
	check(q.load_profile(), "save loaded")
	check(q.silver == 4321 and q.gold == 17 and q.xp == 950, "currency roundtrip")
	check(q.inventory.size() == 2 and q.skin_for("sniper") == "gold", "inventory/equipped roundtrip")
	check(q.primary == "shotgun" and q.difficulty == "hard", "choices roundtrip")
	check(q.market_sold == [2, 3] and q.market_day == 100, "market state roundtrip")
	check(q.settings.fov == 95.0 and q.settings.bodycam_fx == false, "settings roundtrip")
	check(q.level() == 4, "level from xp: %d" % q.level())
	var nxt: Dictionary = q.add_item("rifle", "olive")
	check(int(nxt.uid) > int(a.uid), "uids keep increasing after load")
	# corrupt / hostile data
	var f := FileAccess.open("user://test_profile.json", FileAccess.WRITE)
	f.store_string("{not json")
	f.close()
	var c := _fresh()
	check(not c.load_profile() and c.silver == 1500, "corrupt save ignored")
	f = FileAccess.open("user://test_profile.json", FileAccess.WRITE)
	f.store_string(JSON.stringify({"inventory": [{"uid": 1, "weapon": "bazooka", "skin": "gold"}, {"uid": 2, "weapon": "rifle", "skin": "olive"}], "primary": "nuke", "difficulty": "god"}))
	f.close()
	c = _fresh()
	c.load_profile()
	check(c.inventory.size() == 1 and c.primary == "rifle" and c.difficulty == "normal", "unknown ids sanitised")
	DirAccess.remove_absolute(ProjectSettings.globalize_path("user://test_profile.json"))

	print("LOGIC TESTS: %d checks, %d failed" % [total, failed])
	get_tree().quit(1 if failed > 0 else 0)
