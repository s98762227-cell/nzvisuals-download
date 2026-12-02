// Поведенческий тест оружия со шприцом против НАШИХ заглушек. Проверяется логика: запас и смешивание, расход доз,
// правила попаданий, классификация каталога, ядовитость. Это не запуск в игре: физика, визуал, события игры
// (OnGunShot, BulletEntryEvent, Lodged) и крепление шприца проверены только компиляцией против настоящей DLL.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Mod;

public static class WeaponTests
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) { Console.WriteLine("FAIL: " + what); Environment.Exit(1); } }
    static bool Near(float a, float b, float e = 0.0005f) { return Math.Abs(a - b) <= e; }
    static float Sum(Dictionary<Liquid, float> d) { return d == null ? 0f : d.Values.Sum(); }

    class TestLiquid : Liquid
    {
        public TestLiquid(float r, float g, float b) { Color = new Color(r, g, b, 1f); }
        public override void OnEnterLimb(LimbBehaviour limb) { } public override void OnUpdate(BloodContainer c) { }
        public override void OnEnterContainer(BloodContainer c) { } public override void OnExitContainer(BloodContainer c) { }
    }

    static LimbBehaviour Limb(bool wounded)
    {
        PersonBehaviour p = PersonBehaviour.Make(2); LimbBehaviour l = p.Limbs[0];
        if (wounded) l.CirculationBehaviour.GunshotWoundCount = 1;
        return l;
    }

    static GameObject Prefab(params Component[] parts) { GameObject g = new GameObject(); foreach (Component c in parts) { c.gameObject = g; g.Components.Add(c); } return g; }
    static SpawnableAsset Asset(string name, GameObject prefab, string category = null)
    {
        SpawnableAsset a = new SpawnableAsset { name = name, Prefab = prefab };
        if (category != null) a.Category = new Category { name = category };
        return a;
    }
    static PhysicalBehaviour Sharp() { return new PhysicalBehaviour { Properties = new PhysicalProperties { Sharp = true, SharpAxes = new[] { new SharpAxis { Axis = new Vector2(0, 1) } } } }; }

    public static void Run()
    {
        Liquid red = new TestLiquid(1f, 0f, 0f), blue = new TestLiquid(0f, 0f, 1f);

        // --- запас: конечный, смешивание, цвет по доле ---
        WeaponTank t = new WeaponTank();
        Check(t.IsEmpty && Near(t.Space, 1.4f), "запас пуст, ёмкость как у шприца 1.4");
        Check(Near(t.Add(red, 0.7f), 0.7f) && Near(t.Add(blue, 0.7f), 0.7f), "две жидкости влиты");
        Check(Near(t.Add(red, 0.5f), 0f) && Near(t.Total, 1.4f), "сверх ёмкости не вмещается (конечный запас)");
        Color mix = t.Mix();
        Check(Near(mix.r, 0.5f) && Near(mix.b, 0.5f) && Near(mix.g, 0f), "цвет смеси 50/50");
        Dictionary<Liquid, float> d = t.Take(0.28f);
        Check(Near(Sum(d), 0.28f) && Near(d[red], 0.14f) && Near(d[blue], 0.14f), "доза забирается пропорционально составу");
        Check(Near(t.Total, 1.12f) && Near(t.Amount(red), 0.56f), "запас уменьшился на дозу");
        Check(Near(Sum(t.Take(10f)), 1.12f) && t.IsEmpty && t.Count == 0, "нельзя забрать больше, чем есть; пустой запас очищен");
        Check(t.Take(0.1f).Count == 0 && t.Mix().a == 0f, "из пустого запаса ничего не берётся, цвета нет");
        t.Add(red, 1f); t.Add(blue, 0.2f);
        Check(Near(t.Mix().r, 1f / 1.2f, 0.001f), "цвет смеси взвешен по количеству");

        // --- яды: список ID реестра + эффекты мода ---
        Liquid acid = new TestLiquid(0, 1, 0), plain = new TestLiquid(1, 1, 1);
        Liquid.Registry["ACID"] = acid; Liquid.Registry["WATERISH"] = plain;
        Check(Poisons.IsToxic(acid) && !Poisons.IsToxic(plain) && !Poisons.IsToxic(null), "кислота — яд по ID реестра, вода — нет");
        Liquid own = Liquid.GetLiquid("NEZERKO 017"), ownGood = Liquid.GetLiquid("NEZERKO 001");
        Check(own is NezerkoLiquid && ((NezerkoLiquid)own).Toxic, "эффект из секции «Яды и повреждения» ядовит: " + (own as NezerkoLiquid)?.GetType());
        Check(!((NezerkoLiquid)ownGood).Toxic, "лечебный эффект не ядовит");
        WeaponTank tx = new WeaponTank(); tx.Add(plain, 1f); Check(!tx.IsToxic(), "вода без дымка");
        tx.Add(acid, 0.2f); Check(tx.IsToxic(), "яд ≥15% смеси даёт дымок");
        WeaponTank ty = new WeaponTank(); ty.Add(plain, 1.3f); ty.Add(acid, 0.1f); Check(!ty.IsToxic(), "яд <15% смеси дымка не даёт");

        // --- доставка в рану ---
        LimbBehaviour wounded = Limb(true), healthy = Limb(false);
        Check(Delivery.HasOpenWound(wounded) && !Delivery.HasOpenWound(healthy), "открытая рана определяется по полям кровообращения");
        healthy.CirculationBehaviour.BleedingPointCount = 1; Check(Delivery.HasOpenWound(healthy), "точка кровотечения = открытая рана");
        healthy.CirculationBehaviour.BleedingPointCount = 0; healthy.CirculationBehaviour.BleedingRate = 1f; Check(Delivery.HasOpenWound(healthy), "кровотечение = открытая рана");
        Dictionary<Liquid, float> dose = new Dictionary<Liquid, float> { { red, 0.04f }, { blue, 0.03f } };
        Check(Near(Delivery.Inject(wounded, dose), 0.07f) && wounded.CirculationBehaviour.Injected.Count == 2, "доза ушла в кровоток конечности");
        LimbBehaviour immune = Limb(true); immune.ImmuneToDamage = true;
        Check(Delivery.Inject(immune, dose) == 0f && immune.CirculationBehaviour.Injected.Count == 0, "неуязвимая конечность не принимает");
        LimbBehaviour gone = Limb(true); gone.PhysicalBehaviour.isDisintegrated = true;
        Check(!Delivery.CanReceive(gone) && !Delivery.CanReceive(null), "уничтоженная конечность и null не принимают");

        // --- огнестрел: конечная доза на выстрел, доли пуль, срок жизни ---
        WeaponBrain gun = new WeaponBrain(WeaponKind.Firearm);
        gun.Tank.Add(red, 0.35f);
        Check(gun.OnBulletHit(wounded, 0f) == null, "без установленного шприца пули обычные");
        gun.Mounted = true;
        Check(Near(gun.OnShot(1, 0f), 0.07f) && Near(gun.Tank.Total, 0.28f), "выстрел списывает 0.07 сразу");
        Dictionary<Liquid, float> hit = gun.OnBulletHit(wounded, 0.1f);
        Check(hit != null && Near(Sum(hit), 0.07f), "попадание доставляет долю пули");
        Check(gun.OnBulletHit(wounded, 0.2f) == null, "вторая доля того же выстрела — пули нет (одна пуля)");
        Check(gun.OnBulletHit(immune, 0.3f) == null, "в неуязвимую конечность жидкость не уходит");
        Check(Near(gun.OnShot(8, 1f), 0.28f) && Near(gun.Tank.Total, 0f, 0.001f), "дробовик: потолок 0.28 на выстрел, запас исчерпан");
        int pellets = 0; for (int i = 0; i < 20; i++) if (gun.OnBulletHit(wounded, 1.1f) != null) pellets++;
        Check(pellets == 8, "8 дробинок — 8 долей, не больше: " + pellets);
        Check(gun.OnShot(1, 2f) == 0f && gun.OnBulletHit(wounded, 2.1f) == null, "запас пуст — обычные пули, ничего не доставляется");
        gun.Tank.Add(blue, 1f); gun.OnShot(1, 10f);
        Check(gun.OnBulletHit(wounded, 10f + WeaponRules.ChargeLifetime + 0.1f) == null, "мокрая пуля, не попавшая за 4 с, высыхает");
        // выстрел не размножает дозу: 20 попаданий подряд после одного выстрела доставляют ровно долю одного
        WeaponBrain g2 = new WeaponBrain(WeaponKind.Firearm) { Mounted = true }; g2.Tank.Add(red, 1.4f);
        g2.OnShot(1, 0f); float all = 0f; for (int i = 0; i < 20; i++) all += Sum(g2.OnBulletHit(wounded, 0.1f));
        Check(Near(all, 0.07f), "20 попаданий одного выстрела = одна доза");
        // смесь в пуле — состав запаса на момент выстрела
        WeaponBrain g3 = new WeaponBrain(WeaponKind.Firearm) { Mounted = true }; g3.Tank.Add(red, 0.7f); g3.Tank.Add(blue, 0.7f);
        g3.OnShot(1, 0f); Dictionary<Liquid, float> h3 = g3.OnBulletHit(wounded, 0f);
        Check(Near(h3[red], 0.035f) && Near(h3[blue], 0.035f), "пуля несёт смесь жидкостей");
        WeaponBrain nonFire = new WeaponBrain(WeaponKind.Melee) { Mounted = true }; nonFire.Tank.Add(red, 1f);
        Check(nonFire.OnShot(1, 0f) == 0f, "холодное оружие не стреляет");

        // --- пулемёт: расход на попадание ---
        WeaponBrain mg = new WeaponBrain(WeaponKind.MachineGun) { Mounted = true }; mg.Tank.Add(red, 0.1f);
        Check(Near(Sum(mg.OnBulletHit(wounded, 0f)), 0.05f) && Near(Sum(mg.OnBulletHit(wounded, 0f)), 0.05f) && mg.OnBulletHit(wounded, 0f) == null, "пулемёт: 0.05 на попадание, затем пусто");
        Check(mg.OnShot(1, 0f) == 0f, "у пулемёта нет расхода «на выстрел» (API не даёт события)");

        // --- холодное: укол, удар, резание; кулдаун; открытая рана ---
        WeaponBrain knife = new WeaponBrain(WeaponKind.Melee) { Mounted = true }; knife.Tank.Add(blue, 1.4f);
        Check(knife.OnStab(healthy2(), 0f) == null, "укол в здоровую конечность без раны: жидкость не идёт");
        LimbBehaviour w2 = Limb(true);
        Check(Near(Sum(knife.OnStab(w2, 0f)), 0.08f), "укол в рану: 0.08");
        Check(knife.OnStab(w2, 0.1f) == null && knife.OnStrike(w2, 9f, 0.2f) == null, "в течение 0.6 с на ту же конечность повторно не доставляется (не каждый кадр контакта)");
        Check(Near(Sum(knife.OnStab(w2, 0.7f)), 0.08f), "после паузы снова");
        LimbBehaviour w3 = Limb(true);
        Check(knife.OnStrike(w3, 3.9f, 1f) == null, "слишком медленный контакт — не удар");
        Check(Near(Sum(knife.OnStrike(w3, 10f, 1f)), 0.05f), "удар на скорости 10: 0.05");
        LimbBehaviour w4 = Limb(true);
        Check(Near(Sum(knife.OnStrike(w4, 20f, 1f)), 0.075f) , "сильный удар ×1.5");
        LimbBehaviour w5 = Limb(true);
        Check(Near(Sum(knife.OnStrike(w5, 4f, 1f)), 0.025f), "слабый удар ×0.5");
        // резание: доза только за пройденный путь
        LimbBehaviour w6 = Limb(true); int saws = 0; float sawn = 0f;
        for (int i = 0; i < 300; i++) { Dictionary<Liquid, float> s = knife.OnSaw(w6, 0.05f, 5f + i * 0.02f); if (s != null) { saws++; sawn += Sum(s); } }
        Check(saws >= 1 && saws <= 15, "резание: ограниченное число доз за 6 с (кулдаун и путь): " + saws);
        Check(Near(sawn, saws * 0.015f), "доза резания 0.015");
        LimbBehaviour w7 = Limb(true);
        Check(knife.OnSaw(w7, 0.0001f, 100f) == null, "почти нулевой путь — доз нет");
        // запас конечен: исчерпание
        WeaponBrain small = new WeaponBrain(WeaponKind.Melee) { Mounted = true }; small.Tank.Add(red, 0.2f);
        int stabs = 0; for (int i = 0; i < 20; i++) if (small.OnStab(Limb(true), i) != null) stabs++;
        Check(stabs == 3 && small.Tank.IsEmpty, "запас 0.2 хватает на 2.5→3 укола и заканчивается: " + stabs);
        Check(small.OnStab(Limb(true), 99f) == null, "без запаса — обычное оружие");
        small.Mounted = false; small.Tank.Add(red, 1f);
        Check(small.OnStab(Limb(true), 200f) == null && small.OnStrike(Limb(true), 9f, 200f) == null, "шприц не установлен — обычное оружие");

        // --- крепление без меню: зона поднесения, выдержка, снятие по F без выстрела ---
        // оружие: длина 2 (t −1…1), толщина 0.4 (p −0.2…0.2)
        Check(MountGeometry.InApproachZone(0f, 0.5f, -1f, 1f, -0.2f, 0.2f), "шприц над серединой оружия — в зоне");
        Check(MountGeometry.InApproachZone(0f, 0.2f, -1f, 1f, -0.2f, 0.2f) && MountGeometry.InApproachZone(1.2f, 0.4f, -1f, 1f, -0.2f, 0.2f), "у верхней грани и чуть за концом (±15%) — в зоне");
        Check(!MountGeometry.InApproachZone(0f, -0.6f, -1f, 1f, -0.2f, 0.2f), "шприц снизу не надевается");
        Check(!MountGeometry.InApproachZone(0f, 1.5f, -1f, 1f, -0.2f, 0.2f) && !MountGeometry.InApproachZone(1.6f, 0.4f, -1f, 1f, -0.2f, 0.2f), "слишком высоко или сбоку — вне зоны");
        Check(MountGeometry.InApproachZone(0f, 0.9f, -0.05f, 0.05f, -0.01f, 0.01f) == false && MountGeometry.InApproachZone(0f, 0.3f, -0.05f, 0.05f, -0.01f, 0.01f), "у крошечного оружия зона не меньше 0.5 ед.");
        Check(MountGeometry.InSyringeRect(0f, 0.3f, -0.4f, 0.4f, 0.2f, 0.4f) && MountGeometry.InSyringeRect(0.43f, 0.3f, -0.4f, 0.4f, 0.2f, 0.4f), "курсор на шприце и у его края (запас) — попал");
        Check(!MountGeometry.InSyringeRect(0f, -0.2f, -0.4f, 0.4f, 0.2f, 0.4f) && !MountGeometry.InSyringeRect(1f, 0.3f, -0.4f, 0.4f, 0.2f, 0.4f), "курсор рядом, но не на шприце — не попал");

        DwellTracker dw = new DwellTracker();
        float tt = 0f; bool got = false;
        for (int i = 0; i < 35; i++) { tt = i * 0.01f; dw.Begin(); got |= dw.Check(1, true, tt); dw.End(); }
        Check(!got, "за 0.34 с выдержки шприц ещё не надет (порог " + WeaponRules.MountDwell + ")");
        dw.Begin(); Check(dw.Check(1, true, WeaponRules.MountDwell + 0.001f), "после порога в зоне — надевается"); dw.End();
        DwellTracker dw2 = new DwellTracker(); bool any = false;
        for (int i = 0; i < 100; i++) { dw2.Begin(); bool inside = i % 15 != 14; any |= dw2.Check(7, inside, i * 0.02f); dw2.End(); }
        Check(!any, "шприц, выходящий из зоны каждые 0.3 с, не надевается: выдержка обнуляется");
        DwellTracker dw3 = new DwellTracker(); dw3.Begin(); dw3.Check(1, true, 0f); dw3.Check(2, true, 0f); dw3.End();
        dw3.Begin(); bool one = dw3.Check(1, true, 1f), two = dw3.Check(2, false, 1f); dw3.End();
        Check(one && !two, "два шприца отслеживаются независимо");
        dw3.Forget(1); dw3.Begin(); Check(!dw3.Check(1, true, 2f), "после Forget отсчёт начинается заново"); dw3.End();

        DetachGate gate = new DetachGate();
        Check(!gate.Update(true, false, true, true) && !gate.SuppressUse, "F не на шприце: ничего не снимается, F стреляет как обычно (запрета нет)");
        Check(!gate.Update(true, true, false, false) && gate.SuppressUse, "курсор на шприце без нажатия: снятия нет, но F уже не должна стрелять");
        Check(gate.Update(true, true, true, true) && gate.SuppressUse, "курсор на шприце + F: снять, выстрел запрещён");
        Check(!gate.Update(false, false, false, true) && gate.SuppressUse, "после снятия курсор «ушёл», но F ещё зажата: запрет держится (автоогонь не стартует)");
        Check(!gate.Update(false, false, false, false) && !gate.SuppressUse, "F отпущена — запрет снят");
        Check(!gate.Update(false, true, true, true) && !gate.SuppressUse, "шприца нет: F не снимает и не блокирует оружие");
        gate.Update(true, false, false, false); Check(!gate.SuppressUse, "курсор вне шприца — запрета нет");
        Check(!gate.Update(true, true, false, true), "F зажата до наведения: не считается нажатием, не снимает");

        // --- каталог: классификация и регистрация, исходные предметы не меняются ---
        Resources.All.Clear(); ModAPI.Registered.Clear(); NezerkoWeapon.Attached.Clear();
        GameObject pistol = Prefab(new FirearmBehaviour()), noAmmo = Prefab(new FirearmBehaviour { Cartridge = null }), mgun = Prefab(new MachineGunBehaviour());
        GameObject beam = Prefab(new CanShoot()), launcher = Prefab(new ProjectileLauncherBehaviour()), turret = Prefab(new FirearmBehaviour(), new TurretStub());
        GameObject sword = Prefab(Sharp(), new SpriteRenderer(), new Rigidbody2D()), nail = Prefab(Sharp(), new SpriteRenderer(), new Rigidbody2D());
        GameObject bat = Prefab(new PhysicalBehaviour { Properties = new PhysicalProperties { Sharp = false, SharpAxes = new SharpAxis[0] } }, new SpriteRenderer(), new Rigidbody2D());
        GameObject needle = Prefab(Sharp(), new SpriteRenderer(), new Rigidbody2D(), new SyringeBehaviour());
        GameObject saw2 = Prefab(Sharp(), new SpriteRenderer(), new Rigidbody2D(), new SharpOnAllSidesBehaviour());
        GameObject laserSword = Prefab(Sharp(), new SpriteRenderer(), new Rigidbody2D(), new EnergySwordBehaviour());
        GameObject noSprite = Prefab(Sharp(), new Rigidbody2D());
        Resources.All.AddRange(new SpawnableAsset[] {
            Asset("Pistol", pistol, "Firearms"), Asset("Ghost Gun", noAmmo, "Firearms"), Asset("Minigun-like", mgun, "Firearms"), Asset("Beam", beam), Asset("Launcher", launcher),
            Asset("Turret", turret), Asset("Sword", sword, "Melee"), Asset("Nail", nail, "Misc."), Asset("Bat", bat, "Melee"), Asset("Needle", needle, "Melee"),
            Asset("Chainsaw", saw2, "Melee"), Asset("Plasma", laserSword, "Melee"), Asset("Blade-no-sprite", noSprite, "Melee"),
            new SpawnableAsset { name = "Hidden gun", Prefab = pistol, VisibleInCatalog = false }, new SpawnableAsset { name = "Empty" } });
        Category wcat = new Category { name = WeaponCatalog.CategoryName };
        int n = WeaponCatalog.Register(wcat);
        Check(n == 3 && ModAPI.Registered.Count == 3, "зарегистрировано 3 варианта (пистолет, пулемёт, меч): " + n);
        Check(WeaponCatalog.Firearms.SequenceEqual(new[] { "Pistol" }) && WeaponCatalog.MachineGuns.SequenceEqual(new[] { "Minigun-like" }) && WeaponCatalog.Melee.SequenceEqual(new[] { "Sword" }),
            "огнестрел/пулемёт/холодное: " + string.Join("|", WeaponCatalog.Firearms) + "/" + string.Join("|", WeaponCatalog.MachineGuns) + "/" + string.Join("|", WeaponCatalog.Melee));
        string skipped = string.Join(" ; ", WeaponCatalog.Skipped);
        Check(skipped.Contains("Ghost Gun") && skipped.Contains("Beam") && skipped.Contains("Launcher") && skipped.Contains("Turret") && skipped.Contains("Bat")
            && skipped.Contains("Needle") && skipped.Contains("Chainsaw") && skipped.Contains("Plasma") && skipped.Contains("Nail"), "исключения названы с причиной: " + skipped);
        Check(!skipped.Contains("Hidden gun"), "скрытые в каталоге предметы пропускаются молча");
        Check(ModAPI.Registered.All(m => m.CategoryOverride == wcat && m.NameOverride.StartsWith(WeaponCatalog.NamePrefix) && m.NameOverride.EndsWith(WeaponCatalog.NameSuffix) && m.AfterSpawn != null && m.OriginalItem != null),
            "варианты имеют свою категорию, имя и AfterSpawn");
        Check(ModAPI.Registered.Select(m => m.NameOverride).Distinct().Count() == 3, "имена вариантов уникальны");
        Check(ModAPI.Registered.All(m => m.OriginalItem.Prefab != null && Resources.All.Contains(m.OriginalItem)), "исходные предметы остались прежними (вариант ссылается на оригинал)");
        GameObject spawned = new GameObject(); ModAPI.Registered[2].AfterSpawn(spawned);
        Check(NezerkoWeapon.Attached.Count == 1 && NezerkoWeapon.Attached[0].Value == WeaponKind.Melee && NezerkoWeapon.Attached[0].Key == spawned, "AfterSpawn прикрепляет компонент нужного типа");
        NezerkoWeapon.Attached.Clear();
        GameObject viaEvent = new GameObject(); ModAPI.RaiseItemSpawned(new UserSpawnEventArgs(viaEvent, new SpawnableAsset { name = ModAPI.Registered[2].NameOverride }));
        ModAPI.Registered[2].AfterSpawn(viaEvent);
        Check(NezerkoWeapon.Attached.Count == 1 && NezerkoWeapon.Attached[0].Key == viaEvent, "оружие прикрепляется по событию OnItemSpawned (игра не зовёт AfterSpawn) ровно один раз");
        // нет категории Melee: холодным считается любой острый предмет с компонентами
        Resources.All.Clear(); ModAPI.Registered.Clear();
        Resources.All.AddRange(new SpawnableAsset[] { Asset("Knife", sword, "Misc."), Asset("Spear", nail, "Misc.") });
        Check(WeaponCatalog.Register(wcat) == 2, "без категории Melee берутся все острые предметы по компонентам");
        // каталог не содержит оружия — ничего не регистрируется
        Resources.All.Clear(); ModAPI.Registered.Clear();
        Check(WeaponCatalog.Register(wcat) == 0 && ModAPI.Registered.Count == 0, "пустой каталог — нет вариантов");

        Console.WriteLine("OK: тест оружия против заглушек пройден: проверок " + checks);
    }

    static LimbBehaviour healthy2() { return Limb(false); }
}
