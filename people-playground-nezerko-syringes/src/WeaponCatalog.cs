// Nezerko Syringes - варианты оружия из каталога игры со слотом для шприца.
// Исходные предметы НЕ меняются: для каждого подходящего оружия регистрируется отдельный вариант (Modification),
// в который при появлении добавляется компонент NezerkoWeapon. Список оружия берётся из каталога игры при запуске
// (Resources.LoadAll<SpawnableAsset>("SpawnableAssets") — как делает сама игра), поэтому названия заранее не зашиты.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mod
{
    public static class WeaponCatalog
    {
        public const string CategoryName = "Nezerko Weapons";
        public const string NamePrefix = "Nezerko: ";
        public const string NameSuffix = " + шприц";

        // Результат последней регистрации: что вошло и что пропущено (с причиной). Печатается в консоль игры.
        public static readonly List<string> Firearms = new List<string>();
        public static readonly List<string> MachineGuns = new List<string>();
        public static readonly List<string> Melee = new List<string>();
        public static readonly List<string> Skipped = new List<string>();

        public static bool IsMeleeCategory(SpawnableAsset a)
        {
            return a != null && a.Category != null && a.Category.name != null && a.Category.name.IndexOf("Melee", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Тип оружия по компонентам префаба; null — не поддерживается (причина в reason).
        public static WeaponKind? Classify(SpawnableAsset a, out string reason)
        {
            reason = null;
            if (a == null || a.Prefab == null) { reason = "нет префаба"; return null; }
            GameObject p = a.Prefab;
            if (p.GetComponentInChildren<SentryTurretControllable>(true) != null) { reason = "турель"; return null; }
            FirearmBehaviour gun = p.GetComponentInChildren<FirearmBehaviour>(true);
            if (gun != null)
            {
                if (gun.Cartridge == null) { reason = "у оружия нет патрона"; return null; }
                return WeaponKind.Firearm;
            }
            if (p.GetComponentInChildren<MachineGunBehaviour>(true) != null) return WeaponKind.MachineGun;
            if (p.GetComponentInChildren<CanShoot>(true) != null) { reason = "лучевое/энергетическое оружие (не пули)"; return null; }
            if (p.GetComponentInChildren<ProjectileLauncherBehaviour>(true) != null) { reason = "метатель снарядов (не пули)"; return null; }
            if (p.GetComponentInChildren<EnergySwordBehaviour>(true) != null) { reason = "энергетический клинок"; return null; }
            PhysicalBehaviour pb = p.GetComponent<PhysicalBehaviour>();
            if (pb == null || pb.Properties == null || !pb.Properties.Sharp || pb.Properties.SharpAxes == null || pb.Properties.SharpAxes.Length == 0)
            {
                if (IsMeleeCategory(a)) { reason = "тупое холодное оружие: нет оси острия для покрытия и укола"; }
                return null;
            }
            if (p.GetComponentInChildren<SyringeBehaviour>(true) != null || p.GetComponentInChildren<LimbBehaviour>(true) != null
                || p.GetComponentInChildren<PersonBehaviour>(true) != null || p.GetComponentInChildren<SharpOnAllSidesBehaviour>(true) != null)
            { reason = "не обычное холодное оружие (шприц/тело/пила)"; return null; }
            if (p.GetComponent<SpriteRenderer>() == null || p.GetComponent<Rigidbody2D>() == null) { reason = "нет спрайта или физического тела"; return null; }
            return WeaponKind.Melee;
        }

        public static string DescriptionFor(WeaponKind kind, string original)
        {
            string how = kind == WeaponKind.Melee
                ? "Шприц крепится ремешками у рукояти. Лезвие покрывается жидкостью от рукояти к кончику; при уколе, ударе и разрезании жидкость попадает в открытую рану, запас тратится."
                : "Шприц крепится ремешками сверху. Выстрел тратит дозу, пули смочены жидкостью, при попадании жидкость попадает в тело (цветная дырка).";
            return how + " Управление: поднесите шприц с жидкостью к верху оружия — он наденется сам; чтобы снять, наведите курсор на шприц сверху и нажмите F. Исходный предмет: " + original + ". (автор: nezerko)";
        }

        // Регистрирует варианты. Возвращает число зарегистрированных вариантов.
        public static int Register(Category category)
        {
            Firearms.Clear(); MachineGuns.Clear(); Melee.Clear(); Skipped.Clear();
            SpawnableAsset[] all = Resources.LoadAll<SpawnableAsset>("SpawnableAssets");
            List<KeyValuePair<SpawnableAsset, WeaponKind>> picked = new List<KeyValuePair<SpawnableAsset, WeaponKind>>();
            List<SpawnableAsset> sharp = new List<SpawnableAsset>();
            for (int i = 0; i < all.Length; i++)
            {
                SpawnableAsset a = all[i];
                if (a == null || !a.VisibleInCatalog) continue;
                string reason;
                WeaponKind? kind = Classify(a, out reason);
                if (kind == null) { if (reason != null) Skipped.Add(a.name + ": " + reason); continue; }
                if (kind.Value == WeaponKind.Melee) { sharp.Add(a); continue; }
                picked.Add(new KeyValuePair<SpawnableAsset, WeaponKind>(a, kind.Value));
            }
            // Холодное оружие: если в каталоге есть категория Melee — берём остриё только из неё (иначе под критерий попали бы гвозди и иглы).
            // Если такой категории нет — берутся все острые предметы по компонентам.
            bool anyInMelee = false;
            for (int i = 0; i < sharp.Count; i++) if (IsMeleeCategory(sharp[i])) { anyInMelee = true; break; }
            for (int i = 0; i < sharp.Count; i++)
            {
                if (anyInMelee && !IsMeleeCategory(sharp[i])) { Skipped.Add(sharp[i].name + ": острый предмет вне категории Melee"); continue; }
                picked.Add(new KeyValuePair<SpawnableAsset, WeaponKind>(sharp[i], WeaponKind.Melee));
            }

            int count = 0;
            for (int i = 0; i < picked.Count; i++)
            {
                SpawnableAsset a = picked[i].Key;
                WeaponKind kind = picked[i].Value;
                (kind == WeaponKind.Firearm ? Firearms : kind == WeaponKind.MachineGun ? MachineGuns : Melee).Add(a.name);
                ModAPI.Register(new SpawnableModification()
                {
                    OriginalItem = a,
                    NameOverride = NamePrefix + a.name + NameSuffix,
                    NameToOrderByOverride = "nezerkow" + a.name,
                    DescriptionOverride = DescriptionFor(kind, a.name),
                    CategoryOverride = category,
                    AfterSpawn = SpawnHooks.Hook(NamePrefix + a.name + NameSuffix, (Instance) => { NezerkoWeapon.Attach(Instance, kind); })
                });
                count++;
            }
            Debug.Log("[Nezerko] оружие со шприцом: огнестрел " + Firearms.Count + ", пулемёты " + MachineGuns.Count + ", холодное " + Melee.Count + "; пропущено " + Skipped.Count);
            Debug.Log("[Nezerko] огнестрел: " + string.Join(", ", Firearms.ToArray()));
            Debug.Log("[Nezerko] пулемёты: " + string.Join(", ", MachineGuns.ToArray()));
            Debug.Log("[Nezerko] холодное: " + string.Join(", ", Melee.ToArray()));
            Debug.Log("[Nezerko] пропущено: " + string.Join("; ", Skipped.ToArray()));
            return count;
        }
    }
}
