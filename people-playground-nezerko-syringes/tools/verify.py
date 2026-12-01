#!/usr/bin/env python3
"""Проверка готового ZIP: структура, JSON, 100 регистраций эффектов, 100 уникальных иконок, ссылки в коде."""
import hashlib, json, re, struct, sys, zipfile, glob, os
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
zp = glob.glob(os.path.join(root, "dist", "*.zip"))[0]
z = zipfile.ZipFile(zp); assert z.testzip() is None
names = z.namelist(); F = "NezerkoSyringes100/"
assert all(n.startswith(F) for n in names)
mod = json.loads(z.read(F + "mod.json").decode("utf-8"))
assert mod["Author"] == "nezerko" and mod["EntryPoint"] == "Mod.Mod" and mod["GameVersion"].startswith("1.28.2")
for s in mod["Scripts"] + [mod["ThumbnailPath"]]: assert F + s in names, s
cat = z.read(F + "Catalog.Generated.cs").decode("utf-8")
n_fx = cat.count("list.Add(new Fx"); ids = re.findall(r'LiquidId = "(NEZERKO \d{3})"', cat)
assert n_fx == 100 and len(set(ids)) == 100, (n_fx, len(set(ids)))
core = z.read(F + "Core.cs").decode("utf-8")
assert core.count("ModAPI.Register(new Modification()") == 1 and "for (int i = 0; i < all.Count" in core  # цикл по Catalog.All (100)
assert core.count("ModAPI.RegisterLiquid(") == 1
assert not re.search(r"\.MotorStrength\s*[-+*/]?=[^=]", core + cat), "MotorStrength в игре read-only"
imgs = [n for n in names if re.match(F + r"img/syringe_\d{3}\.png$", n)]
assert len(imgs) == 100
hashes = set()
for n in imgs:
    d = z.read(n); assert d[:8] == b"\x89PNG\r\n\x1a\n"; w, h = struct.unpack(">II", d[16:24]); assert (w, h) == (128, 128)
    hashes.add(hashlib.sha256(d).hexdigest())
assert len(hashes) == 100, "иконки не уникальны"
t = z.read(F + "thumbnail.png"); assert struct.unpack(">II", t[16:24]) == (512, 512)
names_fx = re.findall(r'Name = "([^"]+)"', cat); assert len(set(names_fx)) == 100
print("OK: файлов %d, эффектов/регистраций 100 (цикл по Catalog.All), иконок 100 уникальных, обложка 512x512, ZIP %s" % (len(names), os.path.basename(zp)))
