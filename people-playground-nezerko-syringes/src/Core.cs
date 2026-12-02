// Nezerko's 360 Syringes - ядро мода (ручной код). Каталог эффектов: Catalog.Generated.cs (генерируется tools/generate.py).
// Используются только API, встречающиеся в открытых примерах модов People Playground
// (ModAPI.Register / Modification / RegisterLiquid / LoadSprite / Liquid / SyringeBehaviour / LimbBehaviour / PersonBehaviour).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mod
{
    public class Mod
    {
        public const string CategoryName = "Nezerko Syringes";
        public const string PermanentCategoryName = "Nezerko Permanent";

        public static void Main()
        {
            // Собственные категории мода (приём из генератора PPG-Mod-Creator, см. README).
            // Если создать категорию не удалось — шприцы остаются в стандартной категории Chemistry, мод продолжает работать.
            Category timed = MakeCategory(CategoryName, "180 шприцов nezerko: временные эффекты — лечение, регенерация, баффы силы и не только.");
            Category permanent = MakeCategory(PermanentCategoryName, "180 постоянных вариантов шприцов nezerko: эффект без таймера. Повторный укол позже 5 секунд снимает эффект.");

            RegisterAll(Catalog.All, timed, "", "syringe_");
            RegisterAll(Fx.MakePermanentCatalog(Catalog.All), permanent, "P", "perm_");

            // Оружие из каталога игры со слотом для шприца (варианты; исходные предметы не меняются).
            Category weapons = MakeCategory(WeaponCatalog.CategoryName, "Оружие игры с креплением для любого шприца: огнестрел стреляет смоченными пулями, холодное покрывается жидкостью. Шприц надевается при поднесении к верху оружия, снимается наведением и F.");
            WeaponCatalog.Register(weapons);
            NezerkoWeapon.Init();
        }

        private static Category MakeCategory(string name, string description)
        {
            Category category = null;
            try
            {
                CategoryBuilder.Create(name, description, ModAPI.LoadSprite("thumbnail.png"));
                category = ModAPI.FindCategory(name);
            }
            catch (Exception e)
            {
                Debug.Log("[Nezerko] не удалось создать категорию " + name + ": " + e.Message);
            }
            if (category == null) category = ModAPI.FindCategory("Chemistry");
            return category;
        }

        // Регистрирует жидкость и шприц для каждого эффекта списка. Вызывается дважды: временные и постоянные варианты.
        private static void RegisterAll(List<Fx> all, Category category, string prefix, string iconPrefix)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Fx fx = all[i];
                string number = (i + 1).ToString("000");
                string liquidId = fx.LiquidId;

                ModAPI.RegisterLiquid(liquidId, new NezerkoLiquid(fx));

                ModAPI.Register(new SpawnableModification()
                {
                    OriginalItem = ModAPI.FindSpawnable("Empty Syringe"),
                    NameOverride = "#" + prefix + number + " " + fx.Name,
                    NameToOrderByOverride = "nezerko" + prefix + number,
                    DescriptionOverride = fx.Description + " (автор: nezerko)",
                    CategoryOverride = category,
                    ThumbnailOverride = ModAPI.LoadSprite("img/" + iconPrefix + number + ".png"),
                    AfterSpawn = SpawnHooks.Hook("#" + prefix + number + " " + fx.Name, (Instance) =>
                    {
                        NezerkoFill fill = Instance.AddComponent<NezerkoFill>();
                        fill.LiquidId = liquidId;
                    })
                });
            }
        }
    }

    // В сборке игры 1.28.61 делегат SpawnableModification.AfterSpawn сохраняется в каталоге, но нигде не вызывается
    // (проверено по присланной DLL), поэтому шприцы появлялись пустыми. Хук работает по обоим путям: если игра
    // вызывает AfterSpawn - действие выполняется там; иначе - по событию ModAPI.OnItemSpawned, которое игра вызывает
    // при каждом создании предмета пользователем. Метка SpawnMark не даёт выполнить действие дважды на одном предмете.
    public class SpawnMark : MonoBehaviour { }

    public static class SpawnHooks
    {
        private static readonly Dictionary<string, Action<GameObject>> byName = new Dictionary<string, Action<GameObject>>();

        public static Action<GameObject> Hook(string spawnableName, Action<GameObject> action)
        {
            byName[spawnableName] = action;
            ModAPI.OnItemSpawned -= OnItemSpawned;   // повторный Main не плодит подписки
            ModAPI.OnItemSpawned += OnItemSpawned;
            return (go) => RunOnce(go, action);
        }

        private static void RunOnce(GameObject go, Action<GameObject> action)
        {
            if (go == null || go.GetComponent<SpawnMark>() != null) return;
            go.AddComponent<SpawnMark>();
            action(go);
        }

        private static void OnItemSpawned(object sender, UserSpawnEventArgs e)
        {
            if (e == null || e.Instance == null || e.SpawnableAsset == null) return;
            Action<GameObject> action;
            if (byName.TryGetValue(e.SpawnableAsset.name, out action)) RunOnce(e.Instance, action);
        }
    }

    public static class CategoryBuilder
    {
        public static void Create(string name, string description, Sprite icon)
        {
            CatalogBehaviour manager = UnityEngine.Object.FindObjectOfType<CatalogBehaviour>();
            if (manager.Catalog.Categories.FirstOrDefault((Category c) => c.name == name) == null)
            {
                Category category = ScriptableObject.CreateInstance<Category>();
                category.name = name;
                category.Description = description;
                category.Icon = icon;
                Category[] old = manager.Catalog.Categories;
                Category[] fresh = new Category[old.Length + 1];
                for (int i = 0; i < old.Length; i++) fresh[i] = old[i];
                fresh[fresh.Length - 1] = category;
                manager.Catalog.Categories = fresh;
            }
        }
    }

    // Описание одного эффекта.
    public class Fx
    {
        public string LiquidId;
        public string Name;
        public string Description;
        public Color Color;
        public float Duration;            // секунды реального времени; 0 = мгновенный эффект
        public Action<FxRunner> Start;
        public Action<FxRunner> Tick;     // каждый FixedUpdate
        public Action<FxRunner> End;

        // ---- постоянные варианты ----
        public bool Toxic;                // идентифицированный яд: оружие с такой жидкостью даёт дымок
        public bool Permanent;
        public Action<FxRunner> PermStart;  // если задано — заменяет Start в постоянном варианте
        public Action<FxRunner> PermTick;   // если задано — заменяет Tick в постоянном варианте
        public const float PulsePeriod = 20f; // период повтора для мгновенных эффектов, с

        // Длина цикла постоянного варианта: исходная длительность либо период импульса.
        public float Cycle { get { return Duration > 0f ? Duration : PulsePeriod; } }

        // Постоянные копии эффектов: свои стабильные id жидкостей «NEZERKO PERM NNN», без таймера.
        public static List<Fx> MakePermanentCatalog(List<Fx> source)
        {
            List<Fx> result = new List<Fx>();
            for (int i = 0; i < source.Count; i++)
            {
                Fx b = source[i];
                Fx p = new Fx();
                p.LiquidId = "NEZERKO PERM " + (i + 1).ToString("000");
                p.Name = b.Name + " [ПОСТОЯННО]";
                p.Color = b.Color;
                p.Duration = b.Duration;
                p.Permanent = true;
                p.Toxic = b.Toxic;
                p.Start = b.PermStart != null ? b.PermStart : b.Start;
                p.Tick = b.PermTick != null ? b.PermTick : b.Tick;
                p.End = null;
                p.Description = "ПОСТОЯННЫЙ ВАРИАНТ: без таймера, цикл эффекта повторяется бесконечно (" + p.Cycle.ToString("0.#") + " с). "
                    + "Повторный укол позже чем через 5 секунд снимает эффект. Исходное описание: " + b.Description;
                result.Add(p);
            }
            return result;
        }
    }

    // Жидкость шприца. Эффект запускается, когда жидкость попадает в конечность.
    public class NezerkoLiquid : Liquid
    {
        private readonly Fx fx;

        public NezerkoLiquid(Fx fx)
        {
            this.fx = fx;
            Color = fx.Color;
        }

        public bool Toxic { get { return fx.Toxic; } }

        public override void OnEnterLimb(LimbBehaviour limb)
        {
            if (limb == null || limb.Person == null) return;
            FxRunner.Apply(limb.Person, fx);
        }

        public override void OnUpdate(BloodContainer container) { }
        public override void OnEnterContainer(BloodContainer container) { }
        public override void OnExitContainer(BloodContainer container) { }
    }

    // Наполняет пустой шприц нужной жидкостью после появления (как в примере Infinite Empty Syringe).
    public class NezerkoFill : MonoBehaviour
    {
        public string LiquidId;
        private SyringeBehaviour syringe;
        private bool filled;

        private void Start()
        {
            syringe = GetComponent<SyringeBehaviour>();
        }

        private void FixedUpdate()
        {
            if (filled || syringe == null) return;
            if (!Liquid.HasID(LiquidId)) return;   // жидкость ещё не зарегистрирована: повторим в следующем кадре, без спама в лог
            Liquid liquid = Liquid.GetLiquid(LiquidId);
            if (liquid == null) return;
            float added = syringe.AddLiquid(liquid, syringe.Limits.y);
            if (added <= 0f && syringe.TotalLiquidAmount <= 0f) return;   // ничего не добавилось: не считаем шприц заполненным
            filled = true;
            Destroy(this);
        }
    }

    // Исполнитель эффекта на человеке: снимок исходных параметров, тик, восстановление.
    public class FxRunner : MonoBehaviour
    {
        public Fx Fx;
        public PersonBehaviour P;
        public LimbBehaviour[] Limbs;
        public float T;     // прошедшее время, с
        public float Dt;    // шаг, с (реальное время)

        private float[] gravity, mass, breaking, motor, shot, regen;
        private bool[] immune;
        private Color[] colors;
        private bool finished;
        private bool usedTime;
        private float born;
        private static float baseTimeScale = 1f;
        private static int timeUsers;
        public const float MaxPermanentSpeed = 40f;   // предел скорости конечности в постоянных эффектах
        public const float MinPermanentTime = 0.25f;  // нижний предел скорости игры в постоянных эффектах
        public const float MaxPermanentTime = 2f;

        public static void Apply(PersonBehaviour person, Fx fx)
        {
            if (person == null) return;
            FxRunner[] existing = person.GetComponents<FxRunner>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].Fx == fx)
                {
                    if (fx.Permanent)
                    {
                        // Повтор через 5 с снимает постоянный эффект; более частые срабатывания (поток жидкости) игнорируются.
                        if (Time.unscaledTime - existing[i].born > 5f) Destroy(existing[i]);
                    }
                    else if (fx.Duration > 0f) existing[i].T = 0f; // повторный укол продлевает эффект
                    return;
                }
            }
            FxRunner run = person.gameObject.AddComponent<FxRunner>();
            run.Init(person, fx);
        }

        private void Init(PersonBehaviour person, Fx fx)
        {
            P = person;
            Fx = fx;
            Limbs = person.Limbs;
            int n = Limbs.Length;
            gravity = new float[n]; mass = new float[n]; breaking = new float[n];
            motor = new float[n]; shot = new float[n]; regen = new float[n];
            immune = new bool[n]; colors = new Color[n];
            for (int i = 0; i < n; i++)
            {
                LimbBehaviour l = Limbs[i];
                if (l == null) continue;
                Rigidbody2D rb = Rb(l);
                if (rb != null) { gravity[i] = rb.gravityScale; mass[i] = rb.mass; }
                breaking[i] = l.BreakingThreshold;
                motor[i] = l.BaseStrength;
                shot[i] = l.ShotDamageMultiplier;
                regen[i] = l.RegenerationSpeed;
                immune[i] = l.ImmuneToDamage;
                SpriteRenderer sr = l.GetComponent<SpriteRenderer>();
                if (sr != null) colors[i] = sr.color;
            }
            Dt = Time.fixedDeltaTime;
            born = Time.unscaledTime;
            if (fx.Start != null) fx.Start(this);
            if (fx.Duration <= 0f && !fx.Permanent) Finish();
        }

        private void FixedUpdate()
        {
            if (finished) return;
            if (P == null) { Finish(); return; }
            Dt = Time.fixedDeltaTime / Mathf.Max(Time.timeScale, 0.01f);
            T += Dt;
            if (Fx.Tick != null) Fx.Tick(this);
            if (Fx.Permanent)
            {
                // Без таймера: цикл повторяется; Start (идемпотентный, считает от снимка) вызывается заново в начале каждого цикла.
                if (T >= Fx.Cycle) { T = 0f; if (Fx.Start != null) Fx.Start(this); }
                LimitSpeed(MaxPermanentSpeed);
                return;
            }
            if (T >= Fx.Duration) Finish();
        }

        private void OnDestroy() { Restore(); }

        private void Finish()
        {
            if (finished) return;
            if (Fx.End != null && P != null) Fx.End(this);
            Restore();
            finished = true;
            Destroy(this);
        }

        private void Restore()
        {
            if (Limbs == null || colors == null) return;
            for (int i = 0; i < Limbs.Length; i++)
            {
                LimbBehaviour l = Limbs[i];
                if (l == null) continue;
                Rigidbody2D rb = Rb(l);
                if (rb != null) { rb.gravityScale = gravity[i]; rb.mass = mass[i]; }
                if (!NezerkoRegrowth.WasRevived(l)) l.BreakingThreshold = breaking[i]; // у «оживлённой» части снимок (0) устарел
                l.BaseStrength = motor[i];
                l.ShotDamageMultiplier = shot[i];
                l.RegenerationSpeed = regen[i];
                l.ImmuneToDamage = immune[i];
                SpriteRenderer sr = l.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = colors[i];
            }
            if (usedTime)
            {
                usedTime = false;
                timeUsers--;
                if (timeUsers <= 0) { timeUsers = 0; Time.timeScale = baseTimeScale; }
            }
        }

        // ---------- помощники для эффектов ----------
        public static Rigidbody2D Rb(LimbBehaviour l)
        {
            return (l == null || l.PhysicalBehaviour == null) ? null : l.PhysicalBehaviour.rigidbody;
        }

        public bool Every(float interval)
        {
            return Mathf.Floor(T / interval) != Mathf.Floor((T - Dt) / interval);
        }

        public Vector2 Center()
        {
            Vector2 sum = Vector2.zero; int k = 0;
            foreach (LimbBehaviour l in Limbs) { if (l == null) continue; sum += (Vector2)l.transform.position; k++; }
            return k == 0 ? Vector2.zero : sum / k;
        }

        public LimbBehaviour RandomLimb()
        {
            if (Limbs.Length == 0) return null;
            return Limbs[UnityEngine.Random.Range(0, Limbs.Length)];
        }

        public void Heal(float amount)
        {
            foreach (LimbBehaviour l in Limbs) if (l != null) l.Health = Mathf.Min(l.InitialHealth, l.Health + amount);
        }

        // ---- лечение/регенерация (члены из открытых модов: HealBone, CirculationBehaviour.HealBleeding, BruiseCount, *WoundCount, *Progress) ----
        // Не трогает отделённые части (IsDismembered): API для их повторного присоединения в примерах не найден.
        public static bool Attached(LimbBehaviour l) { return l != null && !l.IsDismembered; }

        // Возвращение отделённых частей (см. Regrowth.cs): просит NezerkoRegrowth подтянуть и пришить части по одной.
        // reviveHidden — разрешить «оживлять» части, которые игра спрятала при разрушении (isDisintegrated).
        public void Reattach(bool reviveHidden)
        {
            NezerkoRegrowth r = NezerkoRegrowth.For(P);
            if (r != null) r.Request(reviveHidden);
        }

        // Плавное лечение: прибавка здоровья всем присоединённым конечностям.
        public void Mend(float amount)
        {
            foreach (LimbBehaviour l in Limbs) if (Attached(l)) l.Health = Mathf.Min(l.InitialHealth, l.Health + amount);
        }

        // Чем сильнее повреждена конечность (вплоть до нуля здоровья), тем быстрее она восстанавливается.
        public void Regrow(float amount)
        {
            foreach (LimbBehaviour l in Limbs)
            {
                if (!Attached(l) || l.InitialHealth <= 0f) continue;
                float missing = 1f - Mathf.Clamp01(l.Health / l.InitialHealth);
                l.Health = Mathf.Min(l.InitialHealth, l.Health + amount * (1f + 3f * missing));
            }
        }

        // Срастить сломанные кости.
        public void Bones()
        {
            foreach (LimbBehaviour l in Limbs) if (Attached(l) && l.Broken) l.HealBone();
        }

        // Остановить кровотечение и уменьшить на единицу раны и синяки.
        public void Wounds()
        {
            foreach (LimbBehaviour l in Limbs)
            {
                if (!Attached(l)) continue;
                l.CirculationBehaviour.HealBleeding();
                if (l.CirculationBehaviour.StabWoundCount > 0) l.CirculationBehaviour.StabWoundCount--;
                if (l.CirculationBehaviour.GunshotWoundCount > 0) l.CirculationBehaviour.GunshotWoundCount--;
                if (l.BruiseCount > 0) l.BruiseCount--;
            }
        }

        // Смыть ожоги, кислоту и гниение кожи.
        public void Clean(float amount)
        {
            foreach (LimbBehaviour l in Limbs)
            {
                if (!Attached(l)) continue;
                l.PhysicalBehaviour.BurnProgress = Mathf.Max(0f, l.PhysicalBehaviour.BurnProgress - amount);
                l.SkinMaterialHandler.AcidProgress = Mathf.Max(0f, l.SkinMaterialHandler.AcidProgress - amount);
                l.SkinMaterialHandler.RottenProgress = Mathf.Max(0f, l.SkinMaterialHandler.RottenProgress - amount);
            }
        }

        // Конечности, упавшие ниже порога, поднять до заданной доли здоровья.
        public void Rescue(float below, float to)
        {
            foreach (LimbBehaviour l in Limbs)
                if (Attached(l) && l.Health < l.InitialHealth * below) l.Health = l.InitialHealth * to;
        }

        public void FullRecover()
        {
            foreach (LimbBehaviour l in Limbs)
            {
                if (!Attached(l)) continue;
                l.HealBone();
                l.CirculationBehaviour.HealBleeding();
                l.Health = l.InitialHealth;
                l.Numbness = 0f;
                l.BruiseCount = 0;
                l.CirculationBehaviour.StabWoundCount = 0;
                l.CirculationBehaviour.GunshotWoundCount = 0;
            }
            Clean(1f);
        }

        // Прибавка к RegenerationSpeed (единицы в игре не документированы; эффекты дополнительно лечат через Mend/Regrow).
        public void RegenAdd(float a)
        {
            for (int i = 0; i < Limbs.Length; i++) if (Limbs[i] != null) Limbs[i].RegenerationSpeed = regen[i] + a;
        }

        // Усиление моторов только у частей тела, чьё имя содержит подстроку (Arm, Leg, Head, Body, Foot ...).
        public void MotorPart(string part, float m)
        {
            for (int i = 0; i < Limbs.Length; i++)
                if (Limbs[i] != null && Limbs[i].name.Contains(part)) Limbs[i].BaseStrength = motor[i] * m;
        }

        public void Hurt(float amount)
        {
            foreach (LimbBehaviour l in Limbs) if (l != null) l.Health -= amount;
        }

        public void Gravity(float g)
        {
            foreach (LimbBehaviour l in Limbs) { Rigidbody2D rb = Rb(l); if (rb != null) rb.gravityScale = g; }
        }

        public void MassMul(float m)
        {
            for (int i = 0; i < Limbs.Length; i++) { Rigidbody2D rb = Rb(Limbs[i]); if (rb != null) rb.mass = mass[i] * m; }
        }

        // MotorStrength в игре только для чтения (производное от BaseStrength) — меняем BaseStrength.
        public void MotorMul(float m)
        {
            for (int i = 0; i < Limbs.Length; i++) if (Limbs[i] != null) Limbs[i].BaseStrength = motor[i] * m;
        }

        public void BreakMul(float m)
        {
            for (int i = 0; i < Limbs.Length; i++) if (Limbs[i] != null) Limbs[i].BreakingThreshold = breaking[i] * m;
        }

        public void ShotMul(float m)
        {
            for (int i = 0; i < Limbs.Length; i++) if (Limbs[i] != null) Limbs[i].ShotDamageMultiplier = shot[i] * m;
        }

        public void RegenMul(float m)
        {
            for (int i = 0; i < Limbs.Length; i++) if (Limbs[i] != null) Limbs[i].RegenerationSpeed = regen[i] * m;
        }

        public void Immune(bool on)
        {
            foreach (LimbBehaviour l in Limbs) if (l != null) l.ImmuneToDamage = on;
        }

        public void Tint(Color col)
        {
            foreach (LimbBehaviour l in Limbs)
            {
                if (l == null) continue;
                SpriteRenderer sr = l.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = col;
            }
        }

        public void TintEach(Func<int, Color> pick)
        {
            for (int i = 0; i < Limbs.Length; i++)
            {
                if (Limbs[i] == null) continue;
                SpriteRenderer sr = Limbs[i].GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = pick(i);
            }
        }

        // Импульс всем конечностям (пропорционально массе).
        public void Push(Vector2 accel)
        {
            foreach (LimbBehaviour l in Limbs) { Rigidbody2D rb = Rb(l); if (rb != null) rb.AddForce(accel * rb.mass, ForceMode2D.Impulse); }
        }

        // Непрерывная сила (ускорение) всем конечностям.
        public void Force(Vector2 accel)
        {
            foreach (LimbBehaviour l in Limbs) { Rigidbody2D rb = Rb(l); if (rb != null) rb.AddForce(accel * rb.mass); }
        }

        public void Spin(float torque)
        {
            foreach (LimbBehaviour l in Limbs) { Rigidbody2D rb = Rb(l); if (rb != null) rb.AddTorque(torque); }
        }

        // Радиальная сила от/к центру тела (accel > 0 — наружу).
        public void Radial(float accel, bool impulse)
        {
            Vector2 c = Center();
            foreach (LimbBehaviour l in Limbs)
            {
                Rigidbody2D rb = Rb(l);
                if (rb == null) continue;
                Vector2 dir = ((Vector2)l.transform.position - c);
                if (dir.sqrMagnitude < 0.0001f) dir = UnityEngine.Random.insideUnitCircle;
                dir = dir.normalized;
                rb.AddForce(dir * accel * rb.mass, impulse ? ForceMode2D.Impulse : ForceMode2D.Force);
            }
        }

        public Vector2 Cursor()
        {
            Camera cam = Camera.main;
            if (cam == null) return Center();
            return (Vector2)cam.ScreenToWorldPoint(Input.mousePosition);
        }

        public void SlowTime(float scale)
        {
            // Постоянные эффекты не могут остановить игру: скорость ограничена диапазоном 0.25–2.
            if (Fx != null && Fx.Permanent) scale = Mathf.Clamp(scale, MinPermanentTime, MaxPermanentTime);
            if (!usedTime)
            {
                usedTime = true;
                if (timeUsers == 0) baseTimeScale = Time.timeScale;
                timeUsers++;
            }
            Time.timeScale = scale;
        }

        // Защита от бесконечного разгона при постоянных силах.
        public void LimitSpeed(float max)
        {
            foreach (LimbBehaviour l in Limbs)
            {
                Rigidbody2D rb = Rb(l);
                if (rb != null && rb.velocity.magnitude > max) rb.velocity = rb.velocity.normalized * max;
            }
        }

        public void DampVelocity(float k)
        {
            foreach (LimbBehaviour l in Limbs) { Rigidbody2D rb = Rb(l); if (rb != null) { rb.velocity *= k; rb.angularVelocity *= k; } }
        }
    }
}
