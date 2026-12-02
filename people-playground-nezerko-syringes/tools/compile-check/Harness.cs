// Поведенческий тест мода против НАШИХ заглушек (Stubs.cs). Это не запуск в игре: проверяется логика регистрации,
// заполнения и жизненного цикла эффектов, а не совместимость с People Playground.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Mod;

public static class Harness
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) { Console.WriteLine("FAIL: " + what); Environment.Exit(1); } }

    static void Tick(FxRunner r, int n)
    {
        MethodInfo m = typeof(FxRunner).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < n && !r.destroyed; i++) m.Invoke(r, null);
    }
    static FxRunner Runner(PersonBehaviour p, string id) { return p.gameObject.GetComponents<FxRunner>().FirstOrDefault(r => r.Fx.LiquidId == id); }
    static void Inject(PersonBehaviour p, string id) { Liquid.GetLiquid(id).OnEnterLimb(p.Limbs[0]); }

    public static int Main(string[] args)
    {
        string modDir = args[0];
        Time.timeScale = 1f; Time.unscaledTime = 100f;
        Mod.Mod.Main();

        // --- регистрации, категории, id ---
        Check(ModAPI.Registered.Count == 360, "360 регистраций шприцов: " + ModAPI.Registered.Count);
        Check(ModAPI.LiquidIds.Count == 360 && ModAPI.LiquidIds.Distinct().Count() == 360, "360 уникальных id жидкостей");
        Check(ModAPI.Registered.Select(m => m.NameOverride).Distinct().Count() == 360, "360 уникальных имён");
        Check(ModAPI.Registered.Select(m => m.NameToOrderByOverride).Distinct().Count() == 360, "360 уникальных ключей сортировки");
        var cats = ModAPI.Registered.GroupBy(m => m.CategoryOverride.name).ToDictionary(g => g.Key, g => g.Count());
        Check(cats.Count == 2 && cats["Nezerko Syringes"] == 180 && cats["Nezerko Permanent"] == 180, "две категории по 180: " + string.Join(",", cats.Select(k => k.Key + "=" + k.Value)));
        Check(CatalogBehaviour.Inst.Catalog.Categories.Length == 4, "категории созданы ровно по одному разу (две шприцев, одна оружия)");
        Check(ModAPI.LiquidIds.Take(180).All(i => System.Text.RegularExpressions.Regex.IsMatch(i, @"^NEZERKO \d{3}$")), "id временных: NEZERKO NNN");
        Check(ModAPI.LiquidIds.Skip(180).All(i => System.Text.RegularExpressions.Regex.IsMatch(i, @"^NEZERKO PERM \d{3}$")), "id постоянных: NEZERKO PERM NNN");
        Check(ModAPI.Registered.Skip(180).All(m => m.NameOverride.Contains("[ПОСТОЯННО]") && m.NameOverride.StartsWith("#P")), "постоянные помечены");
        Check(ModAPI.Registered.Take(180).All(m => !m.NameOverride.Contains("ПОСТОЯННО")), "временные не помечены");
        foreach (string sp in ModAPI.LoadedSprites.Where(x => x.StartsWith("img/"))) Check(File.Exists(Path.Combine(modDir, sp)), "нет файла иконки " + sp);
        Check(ModAPI.LoadedSprites.Count(x => x.StartsWith("img/")) == 360, "360 иконок подключено");

        // --- заполнение: каждый шприц после появления получает СВОЮ жидкость ---
        MethodInfo start = typeof(NezerkoFill).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo fixedUpdate = typeof(NezerkoFill).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < ModAPI.Registered.Count; i++)
        {
            GameObject go = new GameObject(); SyringeBehaviour sy = go.AddComponent<SyringeBehaviour>();
            ModAPI.Registered[i].AfterSpawn(go);
            NezerkoFill f = go.GetComponent<NezerkoFill>(); Check(f != null, "AfterSpawn добавляет NezerkoFill #" + i);
            start.Invoke(f, null); fixedUpdate.Invoke(f, null);
            Check(sy.Added.Count == 1 && ReferenceEquals(sy.Added[0], Liquid.GetLiquid(ModAPI.LiquidIds[i])), "шприц #" + i + " заполнен своей жидкостью");
            Check(f.destroyed, "NezerkoFill удаляется после заполнения (нет утечки)");
        }

        // --- РЕГРЕССИЯ «шприцы пусты»: в сборке 1.28.61 игра НЕ вызывает AfterSpawn, а только событие OnItemSpawned ---
        Check(ModAPI.ItemSpawnedSubscribers == 1, "ровно одна подписка на OnItemSpawned: " + ModAPI.ItemSpawnedSubscribers);
        Mod.SpawnHooks.Hook("x", g => { }); Check(ModAPI.ItemSpawnedSubscribers == 1, "повторный Hook не плодит подписки");
        for (int i = 0; i < ModAPI.Registered.Count; i++)
        {
            GameObject go = new GameObject(); SyringeBehaviour sy = go.AddComponent<SyringeBehaviour>();
            ModAPI.RaiseItemSpawned(new UserSpawnEventArgs(go, new SpawnableAsset { name = ModAPI.Registered[i].NameOverride }));   // AfterSpawn НЕ вызываем
            NezerkoFill f = go.GetComponent<NezerkoFill>(); Check(f != null, "по событию добавлен NezerkoFill #" + i);
            start.Invoke(f, null); fixedUpdate.Invoke(f, null);
            Check(sy.TotalLiquidAmount > 0f && sy.TotalLiquidAmount == sy.Limits.y, "шприц #" + i + " создан с НЕНУЛЕВОЙ жидкостью: " + sy.TotalLiquidAmount);
            Check(sy.Added.Count == 1 && ReferenceEquals(sy.Added[0], Liquid.GetLiquid(ModAPI.LiquidIds[i])), "шприц #" + i + " (событие) содержит свою жидкость");
            // обе ветки в одной сборке игры: действие не выполняется дважды
            ModAPI.Registered[i].AfterSpawn(go); ModAPI.RaiseItemSpawned(new UserSpawnEventArgs(go, new SpawnableAsset { name = ModAPI.Registered[i].NameOverride }));
            Check(go.Components.OfType<NezerkoFill>().Count() == 1, "действие хука на одном предмете выполняется один раз #" + i);
        }
        {   // порядок: жидкость ещё не зарегистрирована в момент FixedUpdate -> шприц не считается заполненным, заполняется позже
            GameObject go = new GameObject(); SyringeBehaviour sy = go.AddComponent<SyringeBehaviour>();
            NezerkoFill f = go.AddComponent<NezerkoFill>(); f.LiquidId = "NEZERKO LATE"; start.Invoke(f, null); fixedUpdate.Invoke(f, null);
            Check(sy.TotalLiquidAmount == 0f && !f.destroyed, "без зарегистрированной жидкости шприц остаётся пустым, но компонент ждёт");
            Liquid.Registry["NEZERKO LATE"] = Liquid.GetLiquid(ModAPI.LiquidIds[0]); fixedUpdate.Invoke(f, null);
            Check(sy.TotalLiquidAmount == sy.Limits.y && f.destroyed, "после регистрации жидкости шприц заполнен");
        }
        {   // имя, не принадлежащее моду, игнорируется
            GameObject go = new GameObject(); go.AddComponent<SyringeBehaviour>();
            ModAPI.RaiseItemSpawned(new UserSpawnEventArgs(go, new SpawnableAsset { name = "Чужой предмет" }));
            Check(go.GetComponent<NezerkoFill>() == null && go.GetComponent<SpawnMark>() == null, "чужие предметы не затрагиваются");
        }

        // --- постоянные эффекты ---
        Fx strong = Mod.Catalog.All.First(x => x.Name == "Сила V"); string pid = "NEZERKO PERM " + (Mod.Catalog.All.IndexOf(strong) + 1).ToString("000");
        string tid = strong.LiquidId;
        PersonBehaviour p = PersonBehaviour.Make(4);
        Inject(p, tid); Tick(Runner(p, tid), 100);
        Check(p.Limbs[0].BaseStrength == 4f, "временная Сила V: x4");
        Tick(Runner(p, tid), 2000); Check(Runner(p, tid) == null && p.Limbs[0].BaseStrength == 1f, "временный эффект истёк и откатился");
        Inject(p, pid); Tick(Runner(p, pid), 30000);   // 600 с
        Check(Runner(p, pid) != null, "постоянный эффект не истёк за 600 с");
        Check(p.Limbs[0].BaseStrength == 4f && p.Limbs[3].BaseStrength == 4f, "постоянная сила не нарастает: ровно x4");
        Check(p.Limbs.All(l => l.BaseStrength <= 4f), "множитель не копится каждый кадр");
        Time.unscaledTime = 101f; Inject(p, pid); Check(Runner(p, pid) != null, "укол в течение 5 с не снимает эффект");
        Time.unscaledTime = 110f; Inject(p, pid); Check(Runner(p, pid) == null && p.Limbs[0].BaseStrength == 1f, "повторный укол позже 5 с снимает и откатывает");

        // плавное лечение вместо скачка
        Fx heal = Mod.Catalog.All.First(x => x.Name == "Целебный бальзам"); string hid = "NEZERKO PERM " + (Mod.Catalog.All.IndexOf(heal) + 1).ToString("000");
        PersonBehaviour h = PersonBehaviour.Make(2); foreach (LimbBehaviour l in h.Limbs) l.Health = 10f;
        Time.unscaledTime = 200f; Inject(h, hid); FxRunner hr = Runner(h, hid);
        Check(h.Limbs[0].Health == 10f, "постоянное лечение не скачком при уколе");
        Tick(hr, 5); Check(h.Limbs[0].Health > 10f && h.Limbs[0].Health < 11f, "лечение идёт постепенно: " + h.Limbs[0].Health);
        Tick(hr, 5000); Check(h.Limbs[0].Health == 100f && hr != null && !hr.destroyed, "дольше лечит до максимума, но не превышает");
        // временное мгновенное остаётся мгновенным
        PersonBehaviour h2 = PersonBehaviour.Make(2); foreach (LimbBehaviour l in h2.Limbs) l.Health = 10f; Inject(h2, heal.LiquidId);
        Check(h2.Limbs[0].Health == 50f && Runner(h2, heal.LiquidId) == null, "временный бальзам по-прежнему мгновенный");

        // глобальное время: стоп-кадр в постоянном варианте не блокирует игру
        Fx stop = Mod.Catalog.All.First(x => x.Name == "Стоп-кадр"); string sid = "NEZERKO PERM " + (Mod.Catalog.All.IndexOf(stop) + 1).ToString("000");
        PersonBehaviour s1 = PersonBehaviour.Make(2); PersonBehaviour s2 = PersonBehaviour.Make(2);
        Time.timeScale = 1f; Time.unscaledTime = 300f;
        Inject(s1, stop.LiquidId); Check(Time.timeScale == 0.05f, "временный стоп-кадр: 0.05 (как и раньше)");
        Tick(Runner(s1, stop.LiquidId), 1000); Check(Time.timeScale == 1f, "временный стоп-кадр заканчивается и возвращает скорость");
        Inject(s1, sid); Check(Time.timeScale == 0.25f, "постоянный стоп-кадр ограничен 0.25: " + Time.timeScale);
        Tick(Runner(s1, sid), 2000); Check(Time.timeScale >= 0.25f && Runner(s1, sid) != null, "игра идёт, эффект держится");
        Fx slow = Mod.Catalog.All.First(x => x.Name == "Ускорение"); string uid = "NEZERKO PERM " + (Mod.Catalog.All.IndexOf(slow) + 1).ToString("000");
        Inject(s2, uid); Time.unscaledTime = 310f; Inject(s1, sid);
        Check(Runner(s1, sid) == null, "снятие стоп-кадра"); Time.unscaledTime = 320f; Inject(s2, uid);
        Check(Time.timeScale == 1f, "после снятия всех глобальных эффектов скорость игры = исходной: " + Time.timeScale);

        // все 180 постоянных живут 120 с, ничего не падает и не нарастает без предела
        int ok = 0;
        for (int i = 0; i < Mod.Catalog.All.Count; i++)
        {
            Time.timeScale = 1f; PersonBehaviour t = PersonBehaviour.Make(4); string id = "NEZERKO PERM " + (i + 1).ToString("000");
            Inject(t, id); FxRunner r = Runner(t, id); Check(r != null, "постоянный #" + (i + 1) + " запущен");
            Tick(r, 6000);
            Check(!r.destroyed, "постоянный #" + (i + 1) + " не истёк");
            Check(t.Limbs.All(l => l.BaseStrength <= 5.01f && l.BaseStrength >= 0f), "сила в пределах #" + (i + 1) + ": " + t.Limbs[0].BaseStrength);
            Check(Time.timeScale >= 0.25f && Time.timeScale <= 2f, "время в пределах #" + (i + 1) + ": " + Time.timeScale);
            Time.unscaledTime += 10f; Inject(t, id); Check(Runner(t, id) == null, "постоянный #" + (i + 1) + " снимается");
            Check(t.Limbs.All(l => l.BaseStrength == 1f && l.BreakingThreshold == 1f && l.ShotDamageMultiplier == 1f), "параметры откатились #" + (i + 1));
            Check(Time.timeScale == 1f, "время восстановлено #" + (i + 1));
            ok++;
        }
        RegrowthTests.Run(checks);
        WeaponTests.Run();
        Console.WriteLine("OK: поведенческий тест против заглушек пройден: проверок " + checks + ", постоянных эффектов прогнано " + ok);
        return 0;
    }
}
