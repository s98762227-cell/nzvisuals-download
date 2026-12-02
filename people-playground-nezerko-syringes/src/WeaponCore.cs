// Nezerko Syringes - оружие со шприцем: чистая логика (запас жидкости, расход доз, доставка в рану).
// Свой код мода. Здесь нет визуала и физики Unity, поэтому эту часть можно проверить поведенческими тестами.
// Реальные вызовы игры: Liquid, BloodContainer.AddLiquid (CirculationBehaviour), поля ран CirculationBehaviour.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mod
{
    public enum WeaponKind { Firearm = 0, MachineGun = 1, Melee = 2 }

    // Все числа расхода в одном месте. Единицы жидкости — игровые: у шприца предел 1.4 (SyringeBehaviour.Limits.y).
    public static class WeaponRules
    {
        public const float TankCapacity = 1.4f;       // как у шприца
        public const float DosePerBullet = 0.07f;     // огнестрел: на одну пулю (дробь делит дозу выстрела)
        public const float MaxDosePerShot = 0.28f;    // потолок на выстрел (дробовик)
        public const float DosePerAutoHit = 0.05f;    // пулемёт без события «перед выстрелом»: на попадание в живую часть тела
        public const float DosePerStab = 0.08f;       // удар остриём (укол) в живую часть тела
        public const float DosePerStrike = 0.05f;     // удар/рубящий контакт в открытую рану (умножается на скорость 0.5–1.5)
        public const float DosePerSaw = 0.015f;       // «резать»: за каждый SawDistance пути лезвия в ране
        public const float SawDistance = 1f;
        public const float StrikeMinSpeed = 4f;       // относительная скорость контакта, ниже — не удар
        public const float LimbCooldown = 0.6f;       // не чаще одной дозы на конечность за это время (не каждый физический кадр)
        public const float SawCooldown = 0.3f;
        public const float ChargeLifetime = 4f;       // пуля «мокрая» столько секунд после выстрела
        public const int MaxCharges = 12;
        public const float MountDwell = 0.35f;        // шприц надевается, если продержан в зоне над оружием не меньше этого времени (реальных секунд)
        public const float ToxicShare = 0.15f;        // доля яда в смеси, при которой идёт дымок
    }

    // Геометрия крепления в осях оружия: t — вдоль ствола/лезвия, p — поперёк, в сторону «верха» (там рисуется шприц).
    public static class MountGeometry
    {
        // Зона поднесения: полоса над верхней стороной оружия. Шприц, поднесённый снизу или сбоку, не надевается.
        public static bool InApproachZone(float t, float p, float minT, float maxT, float minP, float maxP)
        {
            float len = maxT - minT, thick = maxP - minP;
            float reach = Math.Max(0.5f, len * 0.5f);
            return t >= minT - len * 0.15f && t <= maxT + len * 0.15f && p >= maxP - thick * 0.5f && p <= maxP + reach;
        }

        // Прямоугольник уже установленного шприца с небольшим запасом: на него наводят курсор перед снятием.
        public static bool InSyringeRect(float t, float p, float tMin, float tMax, float pMin, float pMax)
        {
            float pad = Math.Max(0.05f, (pMax - pMin) * 0.25f);
            return t >= tMin - pad && t <= tMax + pad && p >= pMin - pad && p <= pMax + pad;
        }
    }

    // Выдержка в зоне: шприц надевается только если пробыл там WeaponRules.MountDwell подряд (пролёт мимо не считается).
    public class DwellTracker
    {
        private readonly Dictionary<int, float> since = new Dictionary<int, float>();
        private readonly HashSet<int> touched = new HashSet<int>();
        private readonly List<int> drop = new List<int>();

        public void Begin() { touched.Clear(); }

        public bool Check(int key, bool inside, float now)
        {
            if (!inside) return false;
            touched.Add(key);
            float t;
            if (!since.TryGetValue(key, out t)) { since[key] = now; return false; }
            return now - t >= WeaponRules.MountDwell;
        }

        public void Forget(int key) { since.Remove(key); }

        // Всё, что не было в зоне в этом проходе, обнуляется.
        public void End()
        {
            drop.Clear();
            foreach (KeyValuePair<int, float> kv in since) if (!touched.Contains(kv.Key)) drop.Add(kv.Key);
            for (int i = 0; i < drop.Count; i++) since.Remove(drop[i]);
        }
    }

    // Снятие по F без конфликта со стандартной активацией. Игра по F («activateDirect») «использует» оружие под курсором/в руке
    // (FirearmBehaviour.Use), поэтому пока курсор на шприце, оружию запрещаем реагировать на F (SuppressUse), а после снятия
    // держим запрет, пока клавиша не отпущена — иначе автоматическое оружие начало бы стрелять от зажатой F.
    public class DetachGate
    {
        private bool afterDetach;
        public bool SuppressUse { get; private set; }

        // Возвращает true в кадре, когда шприц нужно снять.
        public bool Update(bool mounted, bool cursorOnSyringe, bool pressed, bool held)
        {
            bool detach = mounted && cursorOnSyringe && pressed;
            if (detach) afterDetach = true;
            if (!held) afterDetach = false;
            SuppressUse = (mounted && cursorOnSyringe) || afterDetach;
            return detach;
        }
    }

    // Запас жидкости оружия: настоящие объекты Liquid игры и их количества. Смешивание — сумма количеств.
    public class WeaponTank
    {
        public const float Eps = 0.0005f;
        public float Capacity = WeaponRules.TankCapacity;
        private readonly Dictionary<Liquid, float> amounts = new Dictionary<Liquid, float>();

        public IEnumerable<KeyValuePair<Liquid, float>> Items { get { return amounts; } }
        public int Count { get { return amounts.Count; } }
        public float Total { get { float t = 0f; foreach (KeyValuePair<Liquid, float> kv in amounts) t += kv.Value; return t; } }
        public float Space { get { return Math.Max(0f, Capacity - Total); } }
        public float Level { get { return Capacity <= 0f ? 0f : Math.Min(1f, Total / Capacity); } }
        public bool IsEmpty { get { return Total <= Eps; } }

        public float Amount(Liquid l) { float a; return l != null && amounts.TryGetValue(l, out a) ? a : 0f; }

        // Добавляет не больше свободного места; возвращает фактически добавленное.
        public float Add(Liquid l, float amount)
        {
            if (l == null || amount <= 0f) return 0f;
            float a = Math.Min(amount, Space);
            if (a <= 0f) return 0f;
            amounts[l] = Amount(l) + a;
            return a;
        }

        // Забирает дозу пропорционально составу смеси; возвращает забранное по жидкостям.
        public Dictionary<Liquid, float> Take(float dose)
        {
            Dictionary<Liquid, float> taken = new Dictionary<Liquid, float>();
            float total = Total;
            if (dose <= 0f || total <= Eps) return taken;
            float f = Math.Min(dose, total) / total;
            List<Liquid> keys = new List<Liquid>(amounts.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                float part = amounts[keys[i]] * f;
                amounts[keys[i]] -= part;
                taken[keys[i]] = part;
            }
            for (int i = 0; i < keys.Count; i++) if (amounts[keys[i]] <= Eps) amounts.Remove(keys[i]);
            if (Total <= Eps) amounts.Clear();
            return taken;
        }

        public void Clear() { amounts.Clear(); }

        public Color Mix() { return MixOf(amounts); }

        // Цвет смеси — как BloodContainer.GetComputedColor: сумма цветов жидкостей, взвешенная долей. Пусто — прозрачный белый.
        public static Color MixOf(IEnumerable<KeyValuePair<Liquid, float>> items)
        {
            float total = 0f;
            foreach (KeyValuePair<Liquid, float> kv in items) total += kv.Value;
            if (total <= Eps) return new Color(1f, 1f, 1f, 0f);
            float r = 0f, g = 0f, b = 0f, a = 0f;
            foreach (KeyValuePair<Liquid, float> kv in items)
            {
                float w = kv.Value / total;
                r += kv.Key.Color.r * w; g += kv.Key.Color.g * w; b += kv.Key.Color.b * w; a += kv.Key.Color.a * w;
            }
            return new Color(r, g, b, a);
        }

        public bool IsToxic() { return Poisons.ShareToxic(amounts) >= WeaponRules.ToxicShare; }
    }

    // Идентифицированные яды: фиксированный список ID из реестра игры + эффекты мода из секции «Яды и повреждения».
    // В игре нет свойства «ядовитая жидкость», поэтому всё, чего нет в списке (в том числе чужие моды), дымка не даёт.
    public static class Poisons
    {
        public static readonly string[] VanillaIds = {
            "ACID", "SULFURIC ACID", "BONE EATING POISON", "INSTANT DEATH POISON", "FREEZE POISON", "KNOCKOUT POISON", "REANIMATION AGENT" };
        private static readonly Dictionary<Liquid, bool> cache = new Dictionary<Liquid, bool>();

        public static bool IsToxic(Liquid l)
        {
            if (l == null) return false;
            bool known;
            if (cache.TryGetValue(l, out known)) return known;
            bool toxic;
            NezerkoLiquid own = l as NezerkoLiquid;
            if (own != null) toxic = own.Toxic;
            else
            {
                string id = Liquid.GetIdentity(l);
                toxic = id != null && Array.IndexOf(VanillaIds, id) >= 0;
            }
            cache[l] = toxic;
            return toxic;
        }

        public static float ShareToxic(IEnumerable<KeyValuePair<Liquid, float>> items)
        {
            float total = 0f, bad = 0f;
            foreach (KeyValuePair<Liquid, float> kv in items) { total += kv.Value; if (IsToxic(kv.Key)) bad += kv.Value; }
            return total <= WeaponTank.Eps ? 0f : bad / total;
        }
    }

    // Огнестрел: выстрел забирает дозу из запаса СРАЗУ (конечная доза на выстрел) и создаёт «заряд» мокрых пуль.
    // Каждое попадание в живую часть тела тратит долю одной пули из самого старого заряда; промахнувшиеся доли сгорают.
    public class ShotLedger
    {
        private class Charge { public Dictionary<Liquid, float> Comp; public int Bullets; public int Left; public float Expires; }
        private readonly List<Charge> charges = new List<Charge>();
        public int Shots;       // выстрелов с жидкостью
        public int Delivered;   // доставленных долей
        public float Spent;     // списано из запаса

        public int Active(float now) { Prune(now); return charges.Count; }

        private void Prune(float now) { charges.RemoveAll(c => c.Left <= 0 || c.Expires < now); }

        // Возвращает списанное количество; 0 — запас пуст, пули обычные.
        public float Fire(WeaponTank tank, int bullets, float now)
        {
            Prune(now);
            if (bullets < 1) bullets = 1;
            float dose = Math.Min(WeaponRules.DosePerBullet * bullets, WeaponRules.MaxDosePerShot);
            Dictionary<Liquid, float> comp = tank.Take(dose);
            float got = 0f;
            foreach (KeyValuePair<Liquid, float> kv in comp) got += kv.Value;
            if (got <= WeaponTank.Eps) return 0f;
            if (charges.Count >= WeaponRules.MaxCharges) charges.RemoveAt(0);
            charges.Add(new Charge { Comp = comp, Bullets = bullets, Left = bullets, Expires = now + WeaponRules.ChargeLifetime });
            Shots++; Spent += got;
            return got;
        }

        // Попадание в живую часть тела: состав одной пули или null (пуля обычная).
        public Dictionary<Liquid, float> Hit(float now)
        {
            Prune(now);
            for (int i = 0; i < charges.Count; i++)
            {
                Charge c = charges[i];
                if (c.Left <= 0) continue;
                c.Left--;
                Dictionary<Liquid, float> share = new Dictionary<Liquid, float>();
                foreach (KeyValuePair<Liquid, float> kv in c.Comp) share[kv.Key] = kv.Value / c.Bullets;
                Delivered++;
                return share;
            }
            return null;
        }
    }

    // Не чаще одной дозы на ключ (конечность) за промежуток времени.
    public class Cooldowns
    {
        private readonly Dictionary<object, float> next = new Dictionary<object, float>();
        public bool Ready(object key, float now, float cooldown)
        {
            float t;
            if (next.TryGetValue(key, out t) && now < t) return false;
            next[key] = now + cooldown;
            if (next.Count > 64) Prune(now);
            return true;
        }
        private void Prune(float now)
        {
            List<object> dead = new List<object>();
            foreach (KeyValuePair<object, float> kv in next) if (kv.Value < now) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++) next.Remove(dead[i]);
        }
    }

    // «Резать»: доза пропорциональна пути лезвия в ране, но не чаще SawCooldown.
    public class SawTracker
    {
        private float acc;
        private float nextAllowed;
        public float Add(float distance, float now)
        {
            acc += Math.Max(0f, distance);
            if (acc < WeaponRules.SawDistance || now < nextAllowed) return 0f;
            acc = 0f;
            nextAllowed = now + WeaponRules.SawCooldown;
            return WeaponRules.DosePerSaw;
        }
        public void Reset() { acc = 0f; }
    }

    // Доставка в конечность: настоящий путь игры — CirculationBehaviour.AddLiquid; при появлении новой жидкости в кровотоке
    // игра сама вызывает Liquid.OnEnterLimb (тот же путь, что у шприца).
    public static class Delivery
    {
        public static bool HasOpenWound(LimbBehaviour l)
        {
            if (l == null || l.CirculationBehaviour == null) return false;
            CirculationBehaviour c = l.CirculationBehaviour;
            return c.StabWoundCount > 0 || c.GunshotWoundCount > 0 || c.BleedingPointCount > 0 || c.BleedingRate > 0.05f;
        }

        public static bool CanReceive(LimbBehaviour l)
        {
            return l != null && l.CirculationBehaviour != null && !l.ImmuneToDamage && !l.PhysicalBehaviour.isDisintegrated;
        }

        // Возвращает фактически принятое кровотоком количество.
        public static float Inject(LimbBehaviour limb, Dictionary<Liquid, float> dose)
        {
            if (!CanReceive(limb) || dose == null) return 0f;
            float added = 0f;
            foreach (KeyValuePair<Liquid, float> kv in dose) added += limb.CirculationBehaviour.AddLiquid(kv.Key, kv.Value);
            return added;
        }
    }

    // Решения одного оружия без Unity: когда и сколько жидкости уходит в тело. Компонент NezerkoWeapon только подаёт сюда события игры.
    public class WeaponBrain
    {
        public WeaponKind Kind;
        public bool Mounted;
        public readonly WeaponTank Tank = new WeaponTank();
        public readonly ShotLedger Ledger = new ShotLedger();
        private readonly Cooldowns limbCooldowns = new Cooldowns();
        private readonly Cooldowns sawCooldowns = new Cooldowns();
        private readonly SawTracker saw = new SawTracker();

        public WeaponBrain(WeaponKind kind) { Kind = kind; }

        private Dictionary<Liquid, float> TakeDose(float dose)
        {
            Dictionary<Liquid, float> d = Tank.Take(dose);
            return d.Count == 0 ? null : d;
        }

        // Выстрел (событие игры «перед выстрелом»): доза списывается сразу.
        public float OnShot(int bullets, float now)
        {
            if (!Mounted || Kind != WeaponKind.Firearm) return 0f;
            return Ledger.Fire(Tank, bullets, now);
        }

        // Пуля вошла в коллайдер конечности. null — пуля обычная.
        public Dictionary<Liquid, float> OnBulletHit(LimbBehaviour limb, float now)
        {
            if (!Mounted || !Delivery.CanReceive(limb)) return null;
            if (Kind == WeaponKind.Firearm) return Ledger.Hit(now);
            if (Kind == WeaponKind.MachineGun) return TakeDose(WeaponRules.DosePerAutoHit);   // у пулемёта нет события «перед выстрелом»
            return null;
        }

        // Остриё вошло в тело (сообщение игры Lodged): доза только в открытую рану и не чаще LimbCooldown на конечность.
        public Dictionary<Liquid, float> OnStab(LimbBehaviour limb, float now)
        {
            if (Kind != WeaponKind.Melee || !Mounted || Tank.IsEmpty || !Delivery.CanReceive(limb) || !Delivery.HasOpenWound(limb)) return null;
            if (!limbCooldowns.Ready(limb, now, WeaponRules.LimbCooldown)) return null;
            return TakeDose(WeaponRules.DosePerStab);
        }

        // Удар/рубящий контакт: быстрее StrikeMinSpeed, по конечности с открытой раной, не чаще LimbCooldown.
        public Dictionary<Liquid, float> OnStrike(LimbBehaviour limb, float speed, float now)
        {
            if (Kind != WeaponKind.Melee || !Mounted || Tank.IsEmpty || speed < WeaponRules.StrikeMinSpeed) return null;
            if (!Delivery.CanReceive(limb) || !Delivery.HasOpenWound(limb)) return null;
            if (!limbCooldowns.Ready(limb, now, WeaponRules.LimbCooldown)) return null;
            return TakeDose(WeaponRules.DosePerStrike * Mathf.Clamp(speed / 10f, 0.5f, 1.5f));
        }

        // Резание: путь лезвия в ране накапливается; доза не чаще SawCooldown на конечность.
        public Dictionary<Liquid, float> OnSaw(LimbBehaviour limb, float distance, float now)
        {
            if (Kind != WeaponKind.Melee || !Mounted || Tank.IsEmpty || !Delivery.CanReceive(limb) || !Delivery.HasOpenWound(limb)) return null;
            float dose = saw.Add(distance, now);
            if (dose <= 0f) return null;
            if (!sawCooldowns.Ready(limb, now, WeaponRules.SawCooldown)) return null;
            return TakeDose(dose);
        }
    }
}
