extends Node
## Player profile: currencies, inventory, local market, settings, stats and persistence.
## Everything is local and uses in-game currency only - there are no real payments.

signal changed

const SAVE_VERSION := 1
const SELL_RATE := 0.6

var save_path := "user://profile.json"
var silver := 1500
var gold := 60
var xp := 0
var next_uid := 1
var inventory: Array = []            # [{uid, weapon, skin}]
var equipped: Dictionary = {}        # weapon -> uid ("" = factory skin)
var primary := "rifle"
var difficulty := "normal"
var stats := {"matches": 0, "wins": 0, "kills": 0, "deaths": 0, "cases": 0, "best_wave": 0}
var pending_mode := "tdm"  # not saved: mode chosen in the menu
var market_day := -1
var market_sold: Array = []          # indexes of bought offers for market_day
var settings := {
	"sens": 0.0025, "fov": 80.0, "bodycam_fx": true, "head_bob": true, "screen_shake": true,
	"vignette": true, "timestamp": true, "quality": 1, "volume": 0.7, "invert_y": false,
}


func _ready() -> void:
	if not OS.get_cmdline_user_args().has("--no-save"):
		load_profile()
	apply_settings()


func level() -> int:
	return 1 + int(sqrt(float(xp) / 100.0))


# ---------------------------------------------------------------- currency
func can_afford(currency: String, amount: int) -> bool:
	return (silver if currency == "silver" else gold) >= amount


func spend(currency: String, amount: int) -> bool:
	if not can_afford(currency, amount):
		return false
	if currency == "silver":
		silver -= amount
	else:
		gold -= amount
	return true


func add_currency(currency: String, amount: int) -> void:
	if currency == "silver":
		silver += amount
	else:
		gold += amount


# ---------------------------------------------------------------- inventory
func add_item(weapon: String, skin: String) -> Dictionary:
	var it := {"uid": next_uid, "weapon": weapon, "skin": skin}
	next_uid += 1
	inventory.append(it)
	return it


func find_item(uid: int) -> Dictionary:
	for it in inventory:
		if int(it.uid) == uid:
			return it
	return {}


func equip(uid: int) -> bool:
	var it := find_item(uid)
	if it.is_empty():
		return false
	equipped[it.weapon] = uid
	changed.emit()
	return true


func unequip(weapon: String) -> void:
	equipped[weapon] = 0
	changed.emit()


func skin_for(weapon: String) -> String:
	var uid := int(equipped.get(weapon, 0))
	if uid == 0:
		return "factory"
	var it := find_item(uid)
	return "factory" if it.is_empty() else String(it.skin)


func item_sell_price(it: Dictionary) -> int:
	return int(Data.item_value(it.skin) * SELL_RATE)


func sell_item(uid: int) -> int:
	var it := find_item(uid)
	if it.is_empty():
		return -1
	var price := item_sell_price(it)
	inventory.erase(it)
	for w in equipped.keys():
		if int(equipped[w]) == uid:
			equipped[w] = 0
	silver += price
	changed.emit()
	return price


# ---------------------------------------------------------------- cases
static func roll_rarity(case_id: String, rng: RandomNumberGenerator) -> String:
	var weights: Dictionary = Data.CASES[case_id].weights
	var total := 0.0
	for r in weights:
		total += float(weights[r])
	var x := rng.randf() * total
	for r in Data.RARITY_ORDER:
		x -= float(weights.get(r, 0))
		if x < 0.0:
			return r
	return "common"


func open_case(case_id: String, rng: RandomNumberGenerator = null) -> Dictionary:
	if not Data.CASES.has(case_id):
		return {}
	var c: Dictionary = Data.CASES[case_id]
	if not spend(c.currency, c.price):
		return {}
	if rng == null:
		rng = RandomNumberGenerator.new()
		rng.randomize()
	var rarity := roll_rarity(case_id, rng)
	var skins := Data.skin_ids_by_rarity(rarity)
	var skin: String = skins[rng.randi() % skins.size()]
	var weapon: String = Data.WEAPONS.keys()[rng.randi() % Data.WEAPONS.size()]
	stats.cases += 1
	var it := add_item(weapon, skin)
	changed.emit()
	return it


# ---------------------------------------------------------------- market
## Offers are generated deterministically from the day number, so they rotate daily.
static func generate_offers(day: int) -> Array:
	var rng := RandomNumberGenerator.new()
	rng.seed = hash("market-%d" % day)
	var offers := []
	for i in 8:
		var rarity: String = ["common", "uncommon", "uncommon", "rare", "rare", "rare", "epic", "legendary"][i]
		var skins := Data.skin_ids_by_rarity(rarity)
		var skin: String = skins[rng.randi() % skins.size()]
		var weapon: String = Data.WEAPONS.keys()[rng.randi() % Data.WEAPONS.size()]
		var value: int = Data.item_value(skin)
		var markup := rng.randf_range(1.2, 1.6)
		var price_silver := int(value * markup)
		var offer := {"weapon": weapon, "skin": skin}
		if rarity in ["epic", "legendary"]:
			offer["currency"] = "gold"
			offer["price"] = maxi(1, int(round(price_silver / 25.0)))
		else:
			offer["currency"] = "silver"
			offer["price"] = price_silver
		offers.append(offer)
	return offers


func today() -> int:
	return int(Time.get_unix_time_from_system() / 86400.0)


func current_offers() -> Array:
	var day := today()
	if market_day != day:
		market_day = day
		market_sold = []
	return generate_offers(day)


func buy_offer(index: int, day: int = -1) -> Dictionary:
	if day < 0:
		day = today()
	if market_day != day:
		market_day = day
		market_sold = []
	var offers := generate_offers(day)
	if index < 0 or index >= offers.size() or market_sold.has(index):
		return {}
	var o: Dictionary = offers[index]
	if not spend(o.currency, o.price):
		return {}
	market_sold.append(index)
	var it := add_item(o.weapon, o.skin)
	changed.emit()
	return it


# ---------------------------------------------------------------- rewards
static func compute_reward(kind: String, won: bool, kills: int, deaths: int, extra: int, diff: String) -> Dictionary:
	var d: Dictionary = Data.DIFFICULTY[diff]
	var silver_r := 60 + kills * 18 - deaths * 2
	var xp_r := 40 + kills * 10
	var gold_r := 0
	if kind == "survival":
		silver_r = 40 + kills * 22 + extra * 40
		xp_r = 30 + kills * 8 + extra * 25
		gold_r = extra / 3
	elif won:
		silver_r += 150
		xp_r += 100
		gold_r = 3
	silver_r = maxi(20, int(silver_r * d.reward))
	xp_r = maxi(10, int(xp_r * d.reward))
	return {"silver": silver_r, "gold": gold_r, "xp": xp_r}


func apply_reward(r: Dictionary, won: bool, kills: int, deaths: int) -> void:
	silver += int(r.silver)
	gold += int(r.gold)
	xp += int(r.xp)
	stats.matches += 1
	stats.wins += 1 if won else 0
	stats.kills += kills
	stats.deaths += deaths
	changed.emit()
	save_profile()


# ---------------------------------------------------------------- persistence
func to_dict() -> Dictionary:
	return {"version": SAVE_VERSION, "silver": silver, "gold": gold, "xp": xp, "next_uid": next_uid,
		"inventory": inventory, "equipped": equipped, "primary": primary, "difficulty": difficulty,
		"stats": stats, "market_day": market_day, "market_sold": market_sold, "settings": settings}


func from_dict(d: Dictionary) -> void:
	silver = int(d.get("silver", silver))
	gold = int(d.get("gold", gold))
	xp = int(d.get("xp", xp))
	next_uid = int(d.get("next_uid", next_uid))
	inventory = []
	for it in d.get("inventory", []):
		if Data.WEAPONS.has(it.get("weapon", "")) and Data.SKINS.has(it.get("skin", "")):
			inventory.append({"uid": int(it.uid), "weapon": it.weapon, "skin": it.skin})
	equipped = {}
	for w in d.get("equipped", {}):
		equipped[w] = int(d.equipped[w])
	primary = d.get("primary", primary) if Data.PRIMARIES.has(d.get("primary", "")) else primary
	difficulty = d.get("difficulty", difficulty) if Data.DIFFICULTY.has(d.get("difficulty", "")) else difficulty
	for k in stats:
		stats[k] = int(d.get("stats", {}).get(k, stats[k]))
	market_day = int(d.get("market_day", -1))
	market_sold = []
	for i in d.get("market_sold", []):
		market_sold.append(int(i))
	var s: Dictionary = d.get("settings", {})
	for k in settings:
		if s.has(k):
			settings[k] = s[k]


func save_profile() -> bool:
	var f := FileAccess.open(save_path, FileAccess.WRITE)
	if f == null:
		return false
	f.store_string(JSON.stringify(to_dict()))
	return true


func load_profile() -> bool:
	if not FileAccess.file_exists(save_path):
		return false
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(save_path))
	if typeof(parsed) != TYPE_DICTIONARY:
		return false
	from_dict(parsed)
	return true


func apply_settings() -> void:
	if not is_inside_tree():
		return
	var q := int(settings.quality)
	var vp := get_viewport()
	vp.msaa_3d = [Viewport.MSAA_DISABLED, Viewport.MSAA_2X, Viewport.MSAA_4X][clampi(q, 0, 2)]
	vp.scaling_3d_scale = [0.7, 0.85, 1.0][clampi(q, 0, 2)]
	AudioServer.set_bus_volume_db(0, linear_to_db(maxf(0.001, float(settings.volume))))
