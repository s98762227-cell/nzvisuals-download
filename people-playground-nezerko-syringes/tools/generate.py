#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Генератор мода: Catalog.Generated.cs, иконки/обложка (PNG), mod.json, EFFECTS.md, ZIP.
Запуск: python3 -I tools/generate.py   (только стандартная библиотека)"""
import glob, colorsys, json, math, os, struct, sys, zlib, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, HERE)
import effects_spec as spec

MOD_NAME = "Nezerko's 360 Syringes"
FOLDER = "NezerkoSyringes360"
VERSION = "1.5.2"
N = 180
MOD_DIR = os.path.join(ROOT, "build", FOLDER)

# ---------------- данные ----------------
effects, sections, cur = [], [], None
for item in spec.S:
    if item[0] == "#":
        cur = item[1]; sections.append(cur); continue
    name, desc, dur, start, tick, end = item
    effects.append(dict(name=name, desc=desc, dur=dur, start=start, tick=tick, end=end, section=cur))
assert len(effects) == N, len(effects)
assert len({e["name"] for e in effects}) == N, "имена не уникальны"
assert len({(e["start"], e["tick"], e["end"], e["dur"]) for e in effects}) == N, "эффекты дублируются"

def hue_color(i):
    h = (i * 0.61803398875) % 1.0
    s = 0.55 + 0.35 * ((i * 7) % 5) / 4
    v = 0.75 + 0.25 * ((i * 3) % 4) / 3
    return tuple(int(round(x * 255)) for x in colorsys.hsv_to_rgb(h, s, v))

for i, e in enumerate(effects):
    e["rgb"] = hue_color(i)
    e["num"] = "%03d" % (i + 1)
    e["section_idx"] = sections.index(e["section"])
assert len({e["rgb"] for e in effects}) == N

def cs(s): return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'
def lam(body): return "null" if not body.strip() else "c => { %s }" % body

def perm_fields(e):
    o = spec.PERM.get(e["name"])
    if not o: return ""
    return ",\n                PermStart = c => { %s },\n                PermTick = c => { %s }" % (o[1], o[2])

def kind_perm(e):
    o = spec.PERM.get(e["name"])
    if o: return "постепенно: " + o[0]
    b = e["start"] + e["tick"]
    if "SlowTime" in b: return "глобальное время, ограничено 0.25–2× (игра не остановится); цикл %g с" % e["dur"]
    if e["dur"] == 0: return "импульс повторяется каждые 20 с"
    if "Hurt(" in b: return "урон продолжается бесконечно (см. риски); цикл %g с" % e["dur"]
    return "цикл эффекта (%g с) повторяется бесконечно" % e["dur"]

def write_catalog(path):
    L = ["// ФАЙЛ СГЕНЕРИРОВАН tools/generate.py — не редактировать вручную.",
         "using System.Collections.Generic;", "using UnityEngine;", "",
         "namespace Mod", "{", "    public static class Catalog", "    {",
         "        public static readonly List<Fx> All = Build();", "",
         "        private static List<Fx> Build()", "        {", "            List<Fx> list = new List<Fx>();"]
    for e in effects:
        r, g, b = e["rgb"]
        L.append("            // %s %s [%s]" % (e["num"], e["name"], e["section"]))
        L.append("            list.Add(new Fx {")
        L.append("                LiquidId = %s, Name = %s," % (cs("NEZERKO " + e["num"]), cs(e["name"])))
        L.append("                Description = %s," % cs(e["desc"]))
        L.append("                Color = new Color(%.4ff, %.4ff, %.4ff, 1f), Duration = %sf,%s" % (r / 255, g / 255, b / 255, repr(float(e["dur"])), " Toxic = true," if e["section_idx"] == 1 else ""))
        L.append("                Start = %s," % lam(e["start"]))
        L.append("                Tick = %s," % lam(e["tick"]))
        L.append("                End = %s%s });" % (lam(e["end"]), perm_fields(e)))
    L += ["            return list;", "        }", "    }", "}", ""]
    with open(path, "w", encoding="utf-8") as f: f.write("\n".join(L))

# ---------------- PNG ----------------
def png_bytes(w, h, px):
    raw = bytearray()
    for y in range(h):
        raw.append(0); raw += bytes(px[y * w * 4:(y + 1) * w * 4])
    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xffffffff)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(raw), 9)) + chunk(b"IEND", b""))

FONT = {  # 3x5
 "0":"111101101101111","1":"010110010010111","2":"111001111100111","3":"111001111001111","4":"101101111001001",
 "5":"111100111001111","6":"111100111101111","7":"111001001001001","8":"111101111101111","9":"111101111001111",
 "N":"101111111101101","E":"111100111100111","Z":"111001010100111","R":"110101110101101","K":"101101110101101","O":"111101101101111"}
def glyph_hit(ch, x, y, ox, oy, sc):
    gx, gy = (x - ox) // sc, (y - oy) // sc
    if 0 <= gx < 3 and 0 <= gy < 5 and (x - ox) >= 0 and (y - oy) >= 0:
        return FONT[ch][int(gy) * 3 + int(gx)] == "1"
    return False
def text_hit(t, x, y, ox, oy, sc):
    for k, ch in enumerate(t):
        if glyph_hit(ch, x, y, ox + k * 4 * sc, oy, sc): return True
    return False

def over(dst, src):
    sa = src[3]
    if sa <= 0: return dst
    da = dst[3]; oa = sa + da * (1 - sa)
    return tuple((src[i] * sa + dst[i] * da * (1 - sa)) / oa for i in range(3)) + (oa,)

def render(size, scene, ss=2):
    px = bytearray(size * size * 4)
    for y in range(size):
        for x in range(size):
            acc = [0.0, 0.0, 0.0, 0.0]
            for sy in range(ss):
                for sx in range(ss):
                    c = scene((x + (sx + .5) / ss) / size, (y + (sy + .5) / ss) / size)
                    a = c[3]
                    acc[0] += c[0] * a; acc[1] += c[1] * a; acc[2] += c[2] * a; acc[3] += a
            n = ss * ss; o = (y * size + x) * 4
            if acc[3] > 0:
                px[o] = int(acc[0] / acc[3]); px[o + 1] = int(acc[1] / acc[3]); px[o + 2] = int(acc[2] / acc[3])
                px[o + 3] = int(255 * acc[3] / n)
    return px

CLEAR = (0, 0, 0, 0.0)
def rrect(x, y, x0, y0, x1, y1, r):
    cx = min(max(x, x0 + r), x1 - r); cy = min(max(y, y0 + r), y1 - r)
    return (x - cx) ** 2 + (y - cy) ** 2 <= r * r

def syringe_layers(x, y, cx, cy, scale, angle, fill, liquid):
    """Шприц в координатах единичного квадрата; возвращает (r,g,b,a) или None."""
    dx, dy = (x - cx) / scale, (y - cy) / scale
    ca, sa_ = math.cos(angle), math.sin(angle)
    u, v = dx * ca + dy * sa_, -dx * sa_ + dy * ca   # ось шприца вдоль u
    # игла
    if 0.26 <= u <= 0.62 and abs(v) <= 0.012 + (0.62 - u) * 0.02: return (215, 220, 228, 1.0)
    if 0.21 <= u < 0.27 and abs(v) <= 0.045: return (170, 176, 190, 1.0)
    # цилиндр
    if -0.30 <= u <= 0.21 and abs(v) <= 0.095:
        if abs(v) >= 0.082 or u >= 0.205 or u <= -0.285: return (245, 248, 252, 1.0)
        if u <= -0.30 + fill * 0.51: return liquid + (1.0,)
        return (200, 220, 235, 0.55)
    # фланец
    if -0.325 <= u <= -0.295 and abs(v) <= 0.17: return (235, 240, 248, 1.0)
    # шток и упор
    if -0.50 <= u < -0.30 and abs(v) <= 0.022: return (150, 156, 170, 1.0)
    if -0.53 <= u < -0.49 and abs(v) <= 0.12: return (235, 240, 248, 1.0)
    return None

def section_badge(sec, x, y, bx, by, r):
    dx, dy = (x - bx) / r, (y - by) / r
    d = math.hypot(dx, dy)
    if d > 1.0: return False
    if sec == 0: return abs(dx) < 0.28 or abs(dy) < 0.28                      # плюс
    if sec == 1: return dy > -0.8 and abs(dx) < (dy + 0.8) * 0.6              # треугольник
    if sec == 2: return d > 0.55 or d < 0.25                                   # кольцо с точкой
    if sec == 3: return abs(abs(dx) + dy * 0.0 - (0.9 - abs(dy)) * 0.0) >= 0 and (dy < 0.3 and abs(dx) < (0.3 - dy) * 0.55 or abs(dx) < 0.2 and dy >= 0.3 and dy < 0.9)  # стрелка вверх
    if sec == 4: return abs(dx) + abs(dy) <= 0.9                               # ромб
    if sec == 5: return (dx < 0) != (dy < -0.0) or d < 0.2                     # половинки
    if sec == 6: return d > 0.7 or (abs(dx) < 0.1 and -0.6 < dy < 0.1) or (abs(dy) < 0.1 and 0 < dx < 0.5)  # часы
    if sec == 7: return abs(abs(dx) - abs(dy)) < 0.25                          # X
    if sec == 8: return d > 0.6 or (abs(dx) < 0.2 and abs(dy) < 0.6) or (abs(dy) < 0.2 and abs(dx) < 0.6)  # плюс в кольце
    if sec == 9: return (abs(dx) < 0.85 and (0.0 < dy + abs(dx) * 0.9 - 0.1 < 0.45 or 0.5 < dy + abs(dx) * 0.9 - 0.1 < 0.95)) and dy > -0.9  # двойная стрелка
    if sec == 10: return d < 0.85 and (dx < -0.1 or d < 0.35)                  # щит-полукруг
    return abs(dx) < 0.18 or abs(dy) < 0.18 or abs(abs(dx) - abs(dy)) < 0.12   # звезда

def inf_hit(x, y):
    """Знак бесконечности (две кольцевые петли) в правом верхнем углу."""
    for cx in (0.76, 0.88):
        d = math.hypot(x - cx, y - 0.2)
        if 0.045 <= d <= 0.075: return True
    return False

def icon_scene(e, perm=False):
    rgb = e["rgb"]; idx = int(e["num"]); sec = e["section_idx"]
    dark = tuple(int(c * 0.28) for c in rgb); mid = tuple(int(c * 0.55) for c in rgb)
    fill = 0.35 + ((idx * 37) % 55) / 100.0
    def scene(x, y):
        if not rrect(x, y, 0.03, 0.03, 0.97, 0.97, 0.16): return CLEAR
        edge = not rrect(x, y, 0.06, 0.06, 0.94, 0.94, 0.13)
        base = (255, 214, 90, 1.0) if (edge and perm) else rgb + (1.0,) if edge else (dark + (1.0,) if (x + y) < 1.0 else mid + (1.0,))
        out = base
        s = syringe_layers(x, y, 0.5, 0.52, 1.0, math.radians(-40 - (idx % 4) * 4), fill, rgb)
        if s: out = over(out, s)
        if section_badge(sec, x, y, 0.2, 0.2, 0.11): out = over(out, (255, 255, 255, 0.92))
        if perm and inf_hit(x, y): out = over(out, (255, 214, 90, 1.0))
        if text_hit(e["num"], int(x * 128), int(y * 128), 128 - 3 * 4 * 3 - 5, 128 - 5 * 3 - 5, 3): out = over(out, (255, 255, 255, 1.0))
        return out
    return scene

def cover_scene(x, y):
    if not rrect(x, y, 0.0, 0.0, 1.0, 1.0, 0.08): return CLEAR
    top, bot = (28, 20, 58), (10, 12, 26)
    t = y; out = tuple(top[i] * (1 - t) + bot[i] * t for i in range(3)) + (1.0,)
    s = syringe_layers(x, y, 0.5, 0.30, 1.3, math.radians(-35), 0.7, (60, 220, 160))
    if s: out = over(out, s)
    X, Y = int(x * 512), int(y * 512)
    if text_hit("360", X, Y, 150, 262, 24): out = over(out, (255, 255, 255, 1.0))
    if text_hit("NEZERKO", X, Y, 100, 378, 8): out = over(out, (255, 214, 90, 1.0))
    return out

def cover_with_grid():
    base = cover_scene
    def scene(x, y):
        out = base(x, y)
        if out[3] <= 0: return out
        X, Y = int(x * 512), int(y * 512)
        # 360 точек: 36 колонок x 10 рядов (нижние 5 рядов — постоянные варианты, золотая рамка не нужна: цвета те же)
        col, row = (X - 56) // 11, (Y - 426) // 8
        if 0 <= col < 36 and 0 <= row < 10 and (X - 56) % 11 < 8 and (Y - 426) % 8 < 6:
            k = (row % 5) * 36 + col
            out = over(out, effects[k]["rgb"] + (1.0,))
        return out
    return scene

# ---------------- сборка ----------------
def write(path, data, mode="wb"):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, mode) as f: f.write(data)

def main():
    import shutil
    if os.path.isdir(os.path.join(ROOT, "build")): shutil.rmtree(os.path.join(ROOT, "build"))
    os.makedirs(MOD_DIR)
    shutil.copy(os.path.join(ROOT, "src", "Core.cs"), os.path.join(MOD_DIR, "Core.cs"))
    for fn in ("Regrowth.cs", "WeaponCore.cs", "WeaponCatalog.cs", "WeaponRuntime.cs"):
        shutil.copy(os.path.join(ROOT, "src", fn), os.path.join(MOD_DIR, fn))
    write_catalog(os.path.join(MOD_DIR, "Catalog.Generated.cs"))
    for e in effects:
        write(os.path.join(MOD_DIR, "img", "syringe_%s.png" % e["num"]), png_bytes(128, 128, render(128, icon_scene(e))))
    for e in effects:
        write(os.path.join(MOD_DIR, "img", "perm_%s.png" % e["num"]), png_bytes(128, 128, render(128, icon_scene(e, True))))
    write(os.path.join(MOD_DIR, "thumbnail.png"), png_bytes(512, 512, render(512, cover_with_grid(), ss=1)))
    mod = {"Name": MOD_NAME, "Author": "nezerko",
           "Description": "360 шприцов: 180 временных (категория Nezerko Syringes) и 180 постоянных вариантов без таймера (категория Nezerko Permanent): лечение, регенерация, баффы силы и стойкости.",
           "ModVersion": VERSION, "GameVersion": "1.28.61", "ThumbnailPath": "thumbnail.png",
           "EntryPoint": "Mod.Mod", "Tags": [], "Scripts": ["Core.cs", "Regrowth.cs", "WeaponCore.cs", "WeaponCatalog.cs", "WeaponRuntime.cs", "Catalog.Generated.cs"],
           "Active": True, "UGCIdentity": None, "CreatorUGCIdentity": None, "AssemblyName": None}
    write(os.path.join(MOD_DIR, "mod.json"), (json.dumps(mod, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
    write_effects_md(os.path.join(ROOT, "EFFECTS.md"))
    shutil.copy(os.path.join(ROOT, "README.ru.md"), os.path.join(MOD_DIR, "README.ru.md"))
    shutil.copy(os.path.join(ROOT, "EFFECTS.md"), os.path.join(MOD_DIR, "EFFECTS.md"))
    shutil.copy(os.path.join(ROOT, "WEAPONS.md"), os.path.join(MOD_DIR, "WEAPONS.md"))
    for old in glob.glob(os.path.join(ROOT, "dist", "*.zip")): os.remove(old)
    os.makedirs(os.path.join(ROOT, "dist"), exist_ok=True)
    zpath = os.path.join(ROOT, "dist", "%s-v%s.zip" % (FOLDER, VERSION))
    if os.path.exists(zpath): os.remove(zpath)
    with zipfile.ZipFile(zpath, "w", zipfile.ZIP_DEFLATED) as z:
        for d, _, files in sorted(os.walk(MOD_DIR)):
            for fn in sorted(files):
                full = os.path.join(d, fn)
                info = zipfile.ZipInfo(os.path.join(FOLDER, os.path.relpath(full, MOD_DIR)).replace(os.sep, "/"), (2026, 1, 1, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                z.writestr(info, open(full, "rb").read())
    print("OK", zpath, os.path.getsize(zpath))

def write_effects_md(path):
    L = ["# Каталог эффектов — Nezerko's 360 Syringes", "",
         "Временные шприцы лежат в собственной категории **Nezerko Syringes** (если игра не даст её создать — запасной вариант **Chemistry**), называются `#001 …` — `#180 …`, спавнятся уже заполненными своей жидкостью и сортируются по номеру. "
         "Эффект срабатывает, когда жидкость шприца попадает в тело человека; повторный укол продлевает уже идущий эффект. "
         "Длительность — в секундах реального времени, 0 — мгновенный эффект. После окончания параметры тела возвращаются к исходным.", ""]
    for si, s in enumerate(sections):
        L += ["## %s" % s, "", "| № | Шприц | Эффект | Время, с |", "|---|---|---|---|"]
        for e in effects:
            if e["section_idx"] == si:
                d = "мгновенно" if e["dur"] == 0 else ("%g" % e["dur"])
                L.append("| %s | %s | %s | %s |" % (e["num"], e["name"], e["desc"], d))
        L.append("")
    L += ["# Постоянные варианты (категория Nezerko Permanent)", "",
          "Те же 180 эффектов в отдельной категории **Nezerko Permanent**: шприцы называются `#P001 … [ПОСТОЯННО]` — `#P180 …`, "
          "имеют свои id жидкостей `NEZERKO PERM NNN`, золотую рамку и знак бесконечности на иконке, спавнятся заполненными. "
          "Таймера нет: эффект не заканчивается сам.", "",
          "**Как это устроено**",
          "- Временные эффекты с длительностью — цикл (Start → Tick …) повторяется бесконечно; Start вызывается заново в начале цикла. "
          "Множители (сила, масса, прочность, регенерация) всегда считаются от снимка исходных значений, поэтому не нарастают каждый кадр.",
          "- Мгновенные физические и разрушающие эффекты повторяются импульсом каждые 20 с.",
          "- Мгновенное лечение в постоянном варианте плавное: конечности лечатся понемногу каждый тик, а не скачком.",
          "- Глобальное время (`SlowTime`): скорость игры ограничена диапазоном 0.25–2×, поэтому «Стоп-кадр» в постоянном варианте даёт лишь 0.25× и не блокирует игру. При снятии эффекта или удалении человека исходная скорость возвращается.",
          "- Скорость конечностей в постоянных эффектах ограничена (40 ед.), чтобы постоянные силы не разгоняли тело бесконечно.",
          "- Повторный укол тем же постоянным шприцом **позже чем через 5 секунд** снимает эффект (более частые срабатывания игнорируются как продолжение одной инъекции).",
          "- Эффект живёт, пока жив объект человека: после перезагрузки сцены или удаления человека он пропадает.",
          "- Отделённые части пришивают только три шприца: «Регенерация конечностей», «Ростки», «Отращивание-плюс» (подробности и ограничения — в README, раздел «Возвращение конечностей»); остальные шприцы лечат лишь присоединённые конечности.", "",
          "**Риски:** постоянный урон (`Яд-мини`, `Тонкая кожа` и т. п.) убивает бесконечно; `Неуязвимость` и подобные делают человека неуязвимым навсегда; "
          "несколько постоянных шприцов на одном человеке перезаписывают одни и те же параметры (побеждает последний применённый), для предсказуемости используйте один. "
          "Импульсы `Раздавитель`/`Гильотина`/`Перелом всего` повторяются каждые 20 с.", "",
          "| № | Шприц | Как работает постоянный вариант |", "|---|---|---|"]
    for e in effects:
        L.append("| P%s | %s [ПОСТОЯННО] | %s |" % (e["num"], e["name"], kind_perm(e)))
    L.append("")
    write(path, "\n".join(L).encode("utf-8"))

if __name__ == "__main__":
    main()
