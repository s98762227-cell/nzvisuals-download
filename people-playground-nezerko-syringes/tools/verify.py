#!/usr/bin/env python3
"""Проверка готового ZIP: структура, JSON, 180 регистраций эффектов, 180 уникальных иконок, ссылки в коде."""
import hashlib, json, re, struct, sys, zipfile, glob, os
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
zips = glob.glob(os.path.join(root, "dist", "*.zip")); assert len(zips) == 1, zips
zp = zips[0]
z = zipfile.ZipFile(zp); assert z.testzip() is None
names = z.namelist(); F = "NezerkoSyringes360/"
assert all(n.startswith(F) for n in names)
mod = json.loads(z.read(F + "mod.json").decode("utf-8"))
assert mod["Author"] == "nezerko" and mod["EntryPoint"] == "Mod.Mod" and mod["GameVersion"].startswith("1.28.61")
for s in mod["Scripts"] + [mod["ThumbnailPath"]]: assert F + s in names, s
cat = z.read(F + "Catalog.Generated.cs").decode("utf-8")
n_fx = cat.count("list.Add(new Fx"); ids = re.findall(r'LiquidId = "(NEZERKO \d{3})"', cat)
assert n_fx == 180 and len(set(ids)) == 180, (n_fx, len(set(ids)))
core = z.read(F + "Core.cs").decode("utf-8")
assert core.count("ModAPI.Register(new SpawnableModification()") == 1 and "for (int i = 0; i < all.Count" in core  # общий цикл RegisterAll
assert core.count("RegisterAll(") == 3 and "RegisterAll(Catalog.All, timed" in core and "MakePermanentCatalog(Catalog.All), permanent" in core  # 180 + 180
assert core.count("ModAPI.RegisterLiquid(") == 1
assert not re.search(r"\.MotorStrength\s*[-+*/]?=[^=]", core + cat), "MotorStrength в игре read-only"
assert "CategoryBuilder.Create(name, description" in core and "CategoryOverride = category" in core and core.count("MakeCategory(") == 4, "три собственные категории (две шприцев, одна оружия)"
assert '"NEZERKO PERM "' in core and "p.Permanent = true" in core and "p.End = null" in core, "постоянные варианты"
assert len(re.findall(r"if \(fx.Permanent\)|Fx.Permanent", core)) >= 3, "ветки постоянного режима"
assert "NezerkoFill" in core and "syringe.AddLiquid(liquid, syringe.Limits.y)" in core, "заполнение"
assert core.count("IsDismembered") >= 1
reg = z.read(F + "Regrowth.cs").decode("utf-8")
modjson = json.loads(z.read(F + "mod.json").decode("utf-8"))
assert modjson["Scripts"] == ["Core.cs", "Regrowth.cs", "WeaponCore.cs", "WeaponCatalog.cs", "WeaponRuntime.cs", "Catalog.Generated.cs"], "Scripts"
assert "class NezerkoRegrowth" in reg and "isDisintegrated" in reg and "AddComponent<HingeJoint2D>" in reg and "referenceAngle =" not in reg
assert cat.count("c.Reattach(") == 3 and "void Reattach(" in core, "три шприца возвращают части"
wc = z.read(F + "WeaponCore.cs").decode("utf-8"); wcat = z.read(F + "WeaponCatalog.cs").decode("utf-8"); wr = z.read(F + "WeaponRuntime.cs").decode("utf-8")
assert "class WeaponTank" in wc and "class ShotLedger" in wc and "class WeaponBrain" in wc and "CirculationBehaviour.AddLiquid" in wc.replace("limb.CirculationBehaviour.AddLiquid", "CirculationBehaviour.AddLiquid")
assert 'Resources.LoadAll<SpawnableAsset>("SpawnableAssets")' in wcat and "ModAPI.Register(new SpawnableModification()" in wcat and "OriginalItem = a" in wcat, "варианты оружия строятся по каталогу игры"
assert "ModAPI.OnGunShot" in wr and "BulletEntryEvent" in wr and "void Lodged(Stabbing" in wr and "OnCollisionEnter2D" in wr and "SpriteMask" in wr and "ContextMenuButton" not in wr and "activateDirect" in wr and "IgnoreUse" in wr and "ContextMenuButton" not in wcat, "точки API игры"
assert "WeaponCatalog.Register(" in core and "NezerkoWeapon.Init()" in core and cat.count("Toxic = true") == 12, "оружие подключено, 12 ядовитых эффектов"
assert "WEAPONS.md" in " ".join(names) and "Nezerko Weapons" in z.read(F + "WEAPONS.md").decode("utf-8")
# в ZIP не должно быть чужих бинарников и декомпилированного кода игры
assert not [n for n in names if n.lower().endswith((".dll", ".exe", ".so", ".pdb"))], "в ZIP попали бинарники"
imgs = [n for n in names if re.match(F + r"img/syringe_\d{3}\.png$", n)]
assert len(imgs) == 180
hashes = set()
for n in imgs:
    d = z.read(n); assert d[:8] == b"\x89PNG\r\n\x1a\n"; w, h = struct.unpack(">II", d[16:24]); assert (w, h) == (128, 128)
    hashes.add(hashlib.sha256(d).hexdigest())
assert len(hashes) == 180, "иконки не уникальны"
perm = [n for n in names if re.match(F + r"img/perm_\d{3}\.png$", n)]; assert len(perm) == 180
ph = {hashlib.sha256(z.read(n)).hexdigest() for n in perm}; assert len(ph) == 180 and not (ph & hashes), "иконки постоянных уникальны и отличаются от временных"
assert "Постоянные варианты" in z.read(F + "EFFECTS.md").decode("utf-8")
t = z.read(F + "thumbnail.png"); assert struct.unpack(">II", t[16:24]) == (512, 512)
names_fx = re.findall(r'Name = "([^"]+)"', cat); assert len(set(names_fx)) == 180
print("OK: файлов %d, эффектов 180 + постоянных вариантов 180 (2 категории), иконок 180+180 уникальных, обложка 512x512, ZIP %s" % (len(names), os.path.basename(zp)))
