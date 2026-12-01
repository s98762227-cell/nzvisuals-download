// Nezerko's 100 Syringes - ядро мода (ручной код). Каталог эффектов: Catalog.Generated.cs (генерируется tools/generate.py).
// Используются только API, встречающиеся в открытых примерах модов People Playground
// (ModAPI.Register / Modification / RegisterLiquid / LoadSprite / Liquid / SyringeBehaviour / LimbBehaviour / PersonBehaviour).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mod
{
    public class Mod
    {
        public static void Main()
        {
            List<Fx> all = Catalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                Fx fx = all[i];
                string number = (i + 1).ToString("000");
                string liquidId = fx.LiquidId;

                ModAPI.RegisterLiquid(liquidId, new NezerkoLiquid(fx));

                ModAPI.Register(new Modification()
                {
                    OriginalItem = ModAPI.FindSpawnable("Empty Syringe"),
                    NameOverride = "#" + number + " " + fx.Name,
                    NameToOrderByOverride = "nezerko" + number,
                    DescriptionOverride = fx.Description + " (автор: nezerko)",
                    CategoryOverride = ModAPI.FindCategory("Chemistry"),
                    ThumbnailOverride = ModAPI.LoadSprite("img/syringe_" + number + ".png"),
                    AfterSpawn = (Instance) =>
                    {
                        NezerkoFill fill = Instance.AddComponent<NezerkoFill>();
                        fill.LiquidId = liquidId;
                    }
                });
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
            Liquid liquid = Liquid.GetLiquid(LiquidId);
            if (liquid == null) return;
            syringe.AddLiquid(liquid, syringe.Limits.y);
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
        private float savedTimeScale = -1f;

        public static void Apply(PersonBehaviour person, Fx fx)
        {
            if (person == null) return;
            FxRunner[] existing = person.GetComponents<FxRunner>();
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].Fx == fx)
                {
                    if (fx.Duration > 0f) existing[i].T = 0f; // повторный укол продлевает эффект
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
            if (fx.Start != null) fx.Start(this);
            if (fx.Duration <= 0f) Finish();
        }

        private void FixedUpdate()
        {
            if (finished) return;
            if (P == null) { Finish(); return; }
            Dt = Time.fixedDeltaTime / Mathf.Max(Time.timeScale, 0.01f);
            T += Dt;
            if (Fx.Tick != null) Fx.Tick(this);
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
                l.BreakingThreshold = breaking[i];
                l.BaseStrength = motor[i];
                l.ShotDamageMultiplier = shot[i];
                l.RegenerationSpeed = regen[i];
                l.ImmuneToDamage = immune[i];
                SpriteRenderer sr = l.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = colors[i];
            }
            if (savedTimeScale > 0f) { Time.timeScale = savedTimeScale; savedTimeScale = -1f; }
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
            if (savedTimeScale < 0f) savedTimeScale = Time.timeScale;
            Time.timeScale = scale;
        }

        public void DampVelocity(float k)
        {
            foreach (LimbBehaviour l in Limbs) { Rigidbody2D rb = Rb(l); if (rb != null) { rb.velocity *= k; rb.angularVelocity *= k; } }
        }
    }
}
