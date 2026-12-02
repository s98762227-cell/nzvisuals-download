extends Node
## Static game data: weapons, skins, cases, rarities and the ten game modes.

const RARITIES := {
	"common": {"name": "Обычный", "color": Color(0.7, 0.7, 0.7), "value": 40},
	"uncommon": {"name": "Необычный", "color": Color(0.35, 0.8, 0.4), "value": 120},
	"rare": {"name": "Редкий", "color": Color(0.3, 0.55, 1.0), "value": 400},
	"epic": {"name": "Эпический", "color": Color(0.7, 0.35, 0.95), "value": 1400},
	"legendary": {"name": "Легендарный", "color": Color(1.0, 0.7, 0.2), "value": 5000},
}
const RARITY_ORDER := ["common", "uncommon", "rare", "epic", "legendary"]

## damage per pellet/bullet, rate = shots/sec, auto = hold to fire, spread in degrees
const WEAPONS := {
	"pistol": {"name": "P-9 Пистолет", "dmg": 24, "rate": 5.0, "mag": 12, "reserve": 60, "reload": 1.3, "spread": 1.2, "pellets": 1, "auto": false, "range": 70.0, "slot": 2, "kick": 0.6, "bot_acc": 4.0},
	"smg": {"name": "VX SMG", "dmg": 14, "rate": 14.0, "mag": 30, "reserve": 150, "reload": 1.7, "spread": 2.6, "pellets": 1, "auto": true, "range": 55.0, "slot": 1, "kick": 0.4, "bot_acc": 5.0},
	"rifle": {"name": "AR-7 Винтовка", "dmg": 22, "rate": 10.0, "mag": 30, "reserve": 120, "reload": 2.0, "spread": 1.8, "pellets": 1, "auto": true, "range": 100.0, "slot": 1, "kick": 0.7, "bot_acc": 4.0},
	"shotgun": {"name": "PM-12 Дробовик", "dmg": 11, "rate": 1.3, "mag": 6, "reserve": 36, "reload": 2.4, "spread": 5.5, "pellets": 9, "auto": false, "range": 28.0, "slot": 1, "kick": 2.2, "bot_acc": 1.0},
	"sniper": {"name": "LR-50 Снайперка", "dmg": 95, "rate": 0.9, "mag": 5, "reserve": 25, "reload": 2.8, "spread": 0.1, "pellets": 1, "auto": false, "range": 250.0, "slot": 1, "kick": 3.0, "bot_acc": 2.5},
}
const PRIMARIES := ["smg", "rifle", "shotgun", "sniper"]

## id -> name, rarity, color, metallic
const SKINS := {
	"factory": {"name": "Заводской", "rarity": "common", "color": Color(0.5, 0.5, 0.52), "metal": 0.3},
	"sand": {"name": "Песок", "rarity": "common", "color": Color(0.76, 0.65, 0.42), "metal": 0.1},
	"olive": {"name": "Олива", "rarity": "common", "color": Color(0.33, 0.4, 0.22), "metal": 0.1},
	"urban": {"name": "Городской", "rarity": "uncommon", "color": Color(0.25, 0.3, 0.38), "metal": 0.2},
	"crimson": {"name": "Багровый", "rarity": "uncommon", "color": Color(0.7, 0.12, 0.12), "metal": 0.3},
	"arctic": {"name": "Арктика", "rarity": "uncommon", "color": Color(0.85, 0.9, 0.95), "metal": 0.2},
	"cobalt": {"name": "Кобальт", "rarity": "rare", "color": Color(0.1, 0.3, 0.9), "metal": 0.7},
	"toxic": {"name": "Токсик", "rarity": "rare", "color": Color(0.4, 1.0, 0.1), "metal": 0.5},
	"neon": {"name": "Неон", "rarity": "epic", "color": Color(1.0, 0.1, 0.8), "metal": 0.8},
	"void": {"name": "Бездна", "rarity": "epic", "color": Color(0.35, 0.05, 0.6), "metal": 0.9},
	"gold": {"name": "Золото", "rarity": "legendary", "color": Color(1.0, 0.78, 0.2), "metal": 1.0},
	"plasma": {"name": "Плазма", "rarity": "legendary", "color": Color(0.1, 1.0, 0.95), "metal": 1.0},
}

## Drop weights per rarity. Odds are shown in the UI.
const CASES := {
	"basic": {"name": "Базовый кейс", "currency": "silver", "price": 300,
		"weights": {"common": 70, "uncommon": 22, "rare": 7, "epic": 0.9, "legendary": 0.1}},
	"tactical": {"name": "Тактический кейс", "currency": "silver", "price": 900,
		"weights": {"common": 40, "uncommon": 38, "rare": 17, "epic": 4.5, "legendary": 0.5}},
	"elite": {"name": "Элитный кейс", "currency": "gold", "price": 60,
		"weights": {"common": 0, "uncommon": 45, "rare": 38, "epic": 14, "legendary": 3}},
}

## Ten modes. "kind" selects the rule engine in match.gd.
const MODES := {
	"tdm": {"name": "Командный бой", "kind": "tdm", "desc": "5 на 5, респаун. До 30 убийств или по времени.", "target": 30, "time": 420},
	"ffa": {"name": "Каждый сам за себя", "kind": "ffa", "desc": "Вы и 7 ботов, у всех свои очки. До 20 убийств.", "target": 20, "time": 420},
	"bomb": {"name": "Установка бомбы", "kind": "bomb", "desc": "Вы атакуете: донесите бомбу до точки A или B (E) и защитите её. Раунды до 3 побед.", "target": 3, "time": 100},
	"defuse": {"name": "Обезвреживание", "kind": "defuse", "desc": "Вы защитник: бомба уже заложена, обезвредьте её (E) за 40 сек. Раунды до 2 побед.", "target": 2, "time": 40},
	"arms": {"name": "Гонка вооружений", "kind": "arms", "desc": "Каждое убийство меняет оружие. Последний уровень — победа.", "target": 8, "time": 480},
	"snipers": {"name": "Снайперы", "kind": "tdm", "desc": "Только снайперские винтовки, 4 на 4. До 20 убийств.", "target": 20, "time": 420, "only": "sniper", "team_size": 4},
	"pistols": {"name": "Пистолеты", "kind": "tdm", "desc": "Только пистолеты, 5 на 5. До 25 убийств.", "target": 25, "time": 420, "only": "pistol"},
	"shotguns": {"name": "Дробовики", "kind": "tdm", "desc": "Только дробовики, 5 на 5. До 25 убийств.", "target": 25, "time": 420, "only": "shotgun"},
	"survival": {"name": "Выживание", "kind": "survival", "desc": "Вы один против волн ботов. Между волнами лечение. Бой до смерти.", "target": 0, "time": 0},
	"capture": {"name": "Захват точки", "kind": "capture", "desc": "Удерживайте центральную точку: команда одна набирает очки. До 100.", "target": 100, "time": 420},
}
const MODE_ORDER := ["tdm", "ffa", "bomb", "defuse", "arms", "snipers", "pistols", "shotguns", "survival", "capture"]

const ARMS_LADDER := ["smg", "rifle", "shotgun", "sniper", "smg", "rifle", "pistol", "pistol"]

const DIFFICULTY := {
	"easy": {"name": "Лёгкая", "react": 0.9, "acc": 2.2, "hp": 70, "dmg": 0.6, "reward": 0.8},
	"normal": {"name": "Нормальная", "react": 0.55, "acc": 1.5, "hp": 100, "dmg": 0.85, "reward": 1.0},
	"hard": {"name": "Сложная", "react": 0.3, "acc": 1.0, "hp": 110, "dmg": 1.0, "reward": 1.4},
}


static func skin_ids_by_rarity(r: String) -> Array:
	var out := []
	for id in SKINS:
		if SKINS[id].rarity == r:
			out.append(id)
	out.sort()
	return out


static func item_value(skin_id: String) -> int:
	return int(RARITIES[SKINS[skin_id].rarity].value)
