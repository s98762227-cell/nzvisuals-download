// Nezerko Syringes - оружие со шприцом: поведение в сцене (крепление, перехват выстрелов и ударов, визуал).
// Свой код мода. Используются публичные точки игры, найденные в метаданных присланной Assembly-CSharp.dll:
//   ModAPI.OnGunShot (событие «перед выстрелом»), FirearmBehaviour.BallisticsEmitter.BulletEntryEvent (попадание пули),
//   сообщение Lodged(Stabbing) (остриё вошло в тело), OnCollisionEnter2D, PhysicalBehaviour.penetrations,
//   CirculationBehaviour.AddLiquid (жидкость в кровоток), DecalInstruction, ContextMenuButton, ModAPI.Notify.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Mod
{
    // Простые процедурные спрайты (без файлов): капля, дымок, отверстие, пиксель.
    public static class NezerkoSprites
    {
        private static Sprite pixel, drop, smoke, hole;

        private static Sprite Make(int n, Func<float, float, Color> f)
        {
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
            t.SetPixels(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 1 единица = весь спрайт
        }

        public static Sprite Pixel
        {
            get { if (pixel == null) pixel = Make(2, (u, v) => Color.white); return pixel; }
        }
        public static Sprite Drop
        {
            get { if (drop == null) drop = Make(16, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return new Color(1f, 1f, 1f, Mathf.Clamp01((0.95f - r) * 6f)); }); return drop; }
        }
        public static Sprite Smoke
        {
            get { if (smoke == null) smoke = Make(32, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); float a = Mathf.Clamp01(1f - r); return new Color(1f, 1f, 1f, a * a); }); return smoke; }
        }
        public static Sprite Hole
        {
            get
            {
                if (hole == null) hole = Make(16, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    if (r < 0.35f) return new Color(0.08f, 0.04f, 0.04f, 1f);
                    return new Color(1f, 1f, 1f, Mathf.Clamp01((0.95f - r) * 6f));
                });
                return hole;
            }
        }
    }

    // Общий пул эффектов: капли, дымок, цветные отверстия. Жёсткие потолки — эффекты не накапливаются.
    public class NezerkoFx : MonoBehaviour
    {
        public const int MaxDrops = 40, MaxSmoke = 14, MaxMarks = 60;
        private class Item
        {
            public Transform T; public SpriteRenderer R; public Vector2 Vel; public float Age, Life, S0, S1, Rise, Alpha; public Color Col; public bool Gravity;
        }
        private readonly List<Item> drops = new List<Item>();
        private readonly List<Item> smoke = new List<Item>();
        private readonly List<Item> marks = new List<Item>();
        private static NezerkoFx inst;

        public static NezerkoFx Get()
        {
            if (inst == null) inst = new GameObject("NezerkoFx").AddComponent<NezerkoFx>();
            return inst;
        }

        private static Item Spawn(List<Item> list, int max, Sprite sprite, Transform parent, Vector2 pos, int layer, int order)
        {
            for (int i = list.Count - 1; i >= 0; i--) if (list[i].T == null) list.RemoveAt(i);
            if (list.Count >= max)
            {
                // перерабатываем самый старый элемент
                Item old = list[0]; list.RemoveAt(0);
                if (old.T != null) UnityEngine.Object.Destroy(old.T.gameObject);
            }
            GameObject go = new GameObject("nz");
            Item it = new Item();
            it.T = go.transform; it.T.position = new Vector3(pos.x, pos.y, 0f);
            if (parent != null) it.T.SetParent(parent, true);
            it.R = go.AddComponent<SpriteRenderer>();
            it.R.sprite = sprite; it.R.sortingLayerID = layer; it.R.sortingOrder = order;
            list.Add(it);
            return it;
        }

        public void Drop(Vector2 pos, Vector2 vel, Color c, int layer, int order)
        {
            Item it = Spawn(drops, MaxDrops, NezerkoSprites.Drop, null, pos, layer, order);
            it.Vel = vel; it.Age = 0f; it.Life = 1.1f; it.S0 = 0.07f; it.S1 = 0.05f; it.Col = c; it.Alpha = 0.9f; it.Gravity = true;
            it.T.localScale = new Vector3(it.S0, it.S0, 1f); it.R.color = new Color(c.r, c.g, c.b, it.Alpha);
        }

        public void Puff(Vector2 pos, Color c, int layer, int order)
        {
            Item it = Spawn(smoke, MaxSmoke, NezerkoSprites.Smoke, null, pos, layer, order);
            it.Vel = new Vector2(UnityEngine.Random.Range(-0.15f, 0.15f), 0.35f); it.Age = 0f; it.Life = 1.6f; it.S0 = 0.12f; it.S1 = 0.4f; it.Col = c; it.Alpha = 0.35f;
            it.T.localScale = new Vector3(it.S0, it.S0, 1f); it.R.color = new Color(c.r, c.g, c.b, it.Alpha);
        }

        // Цветное отверстие на конечности, исчезает через 25 с.
        public void Mark(Transform limb, Vector2 pos, Color c, int layer, int order)
        {
            Item it = Spawn(marks, MaxMarks, NezerkoSprites.Hole, limb, pos, layer, order);
            it.Age = 0f; it.Life = 25f; it.S0 = 0.09f; it.S1 = 0.09f; it.Col = c; it.Alpha = 0.95f;
            it.T.localScale = new Vector3(it.S0, it.S0, 1f); it.R.color = new Color(c.r, c.g, c.b, it.Alpha);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Step(drops, dt); Step(smoke, dt); Step(marks, dt);
        }

        private static void Step(List<Item> list, float dt)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Item it = list[i];
                if (it.T == null) { list.RemoveAt(i); continue; }
                it.Age += dt;
                if (it.Age >= it.Life) { UnityEngine.Object.Destroy(it.T.gameObject); list.RemoveAt(i); continue; }
                float k = it.Age / it.Life;
                if (it.Gravity) it.Vel += new Vector2(0f, -6f * dt);
                if (it.Vel != Vector2.zero) it.T.position += new Vector3(it.Vel.x * dt, it.Vel.y * dt, 0f);
                float s = Mathf.Lerp(it.S0, it.S1, k);
                it.T.localScale = new Vector3(s, s, 1f);
                float fade = it.Life > 5f ? Mathf.Clamp01((1f - k) * 4f) : 1f - k;   // дырка держится почти всё время и гаснет в конце
                it.R.color = new Color(it.Col.r, it.Col.g, it.Col.b, it.Alpha * fade);
            }
        }
    }

    // Один компонент на оружие-вариант. Хранит запас (Tank), ставит и снимает шприц, перехватывает выстрелы и удары.
    public class NezerkoWeapon : MonoBehaviour, Messages.ILodged
    {
        public readonly WeaponBrain Brain = new WeaponBrain(WeaponKind.Firearm);
        public WeaponKind Kind { get { return Brain.Kind; } set { Brain.Kind = value; } }
        public bool Mounted { get { return Brain.Mounted; } set { Brain.Mounted = value; } }
        public WeaponTank Tank { get { return Brain.Tank; } }
        // Состояние для сохранения сцены (публичные поля; сохраняет ли их игра — не проверено).
        public string[] SavedIds = new string[0];
        public float[] SavedAmounts = new float[0];
        public bool SavedMounted;


        private PhysicalBehaviour phys;
        private SpriteRenderer baseRenderer;
        private FirearmBehaviour[] guns;
        private MachineGunBehaviour machineGun;
        private bool hooked;
        private bool buttonsAdded;
        private Vector2 axis = Vector2.right, top = Vector2.up, center;
        private float minT, maxT, minP, maxP;
        private bool geometryOk;
        private Transform mountRoot;
        private SpriteRenderer syringeRenderer;
        private SpriteRenderer coat;
        private SpriteMask coatMask;
        private float coatShown;
        private float nextDrop, nextPuff;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private static readonly int LiquidColour = Shader.PropertyToID("_LiquidColour");
        private static readonly int Direction = Shader.PropertyToID("_Direction");
        private static bool inited;

        // ---------- подключение ----------
        // Вызывается из Mod.Main: перехват события «перед выстрелом» для всех стволов.
        public static void Init()
        {
            ModAPI.OnGunShot -= HandleGunShot;
            ModAPI.OnGunShot += HandleGunShot;
            inited = true;
        }

        public static void Attach(GameObject instance, WeaponKind kind)
        {
            if (instance == null || instance.GetComponent<NezerkoWeapon>() != null) return;
            NezerkoWeapon w = instance.AddComponent<NezerkoWeapon>();
            w.Kind = kind;
        }

        private static void HandleGunShot(object sender, FirearmBehaviour gun)
        {
            try
            {
                NezerkoWeapon w = gun == null ? null : gun.GetComponentInParent<NezerkoWeapon>();
                if (w != null) w.OnShot(gun);
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] OnGunShot: " + e.Message); }
        }

        private void Start()
        {
            phys = GetComponent<PhysicalBehaviour>();
            baseRenderer = (phys != null && phys.spriteRenderer != null) ? phys.spriteRenderer : GetComponentInChildren<SpriteRenderer>();
            guns = GetComponentsInChildren<FirearmBehaviour>(true);
            machineGun = GetComponentInChildren<MachineGunBehaviour>(true);
            geometryOk = ComputeGeometry();
            AddButtons();
            Restore();
            if (!inited) Debug.LogWarning("[Nezerko] NezerkoWeapon.Init не вызывался: выстрелы не перехватываются");
        }

        // ---------- геометрия: ось острия/ствола, ручка и кончик по спрайту ----------
        private bool ComputeGeometry()
        {
            if (baseRenderer == null || baseRenderer.sprite == null) return false;
            Vector2 a = Vector2.right;
            if (Kind == WeaponKind.Melee)
            {
                if (phys != null && phys.Properties != null && phys.Properties.SharpAxes != null && phys.Properties.SharpAxes.Length > 0) a = phys.Properties.SharpAxes[0].Axis;
            }
            else if (guns != null && guns.Length > 0 && guns[0] != null)
            {
                a = transform.InverseTransformDirection(guns[0].transform.TransformDirection(guns[0].barrelDirection));
            }
            else if (machineGun != null)
            {
                a = transform.InverseTransformDirection(machineGun.transform.TransformDirection(machineGun.barrelDirection));
            }
            if (a.sqrMagnitude < 1e-6f) a = Vector2.right;
            axis = a.normalized;
            top = new Vector2(-axis.y, axis.x);
            if (top.y < -0.001f || (Mathf.Abs(top.y) <= 0.001f && top.x < 0f)) top = -top;

            Bounds b = baseRenderer.sprite.bounds;
            Vector3 c0 = b.center, e = b.extents;
            Vector2[] corners = new Vector2[4];
            Vector3[] pts = { new Vector3(c0.x - e.x, c0.y - e.y, 0f), new Vector3(c0.x + e.x, c0.y - e.y, 0f), new Vector3(c0.x + e.x, c0.y + e.y, 0f), new Vector3(c0.x - e.x, c0.y + e.y, 0f) };
            center = Vector2.zero;
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = transform.InverseTransformPoint(baseRenderer.transform.TransformPoint(pts[i]));
                corners[i] = new Vector2(local.x, local.y);
                center += corners[i] * 0.25f;
            }
            minT = minP = float.MaxValue; maxT = maxP = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                float t = Vector2.Dot(corners[i] - center, axis), p = Vector2.Dot(corners[i] - center, top);
                minT = Mathf.Min(minT, t); maxT = Mathf.Max(maxT, t); minP = Mathf.Min(minP, p); maxP = Mathf.Max(maxP, p);
            }
            return maxT - minT > 1e-3f;
        }

        private Vector2 LocalPoint(float t, float p) { return center + axis * t + top * p; }
        private Vector2 TipWorld() { Vector2 l = LocalPoint(maxT, 0f); return transform.TransformPoint(new Vector3(l.x, l.y, 0f)); }

        // ---------- управление: контекстное меню оружия ----------
        private void AddButtons()
        {
            if (buttonsAdded || phys == null || phys.ContextMenuOptions == null) return;
            buttonsAdded = true;
            List<ContextMenuButton> buttons = phys.ContextMenuOptions.Buttons;
            buttons.Add(new ContextMenuButton(() => true, "nezerkoMountReplace", "Шприц: установить ближайший (заменить)",
                "Налить в оружие жидкость ближайшего шприца (до " + WeaponRules.MountRadius + " ед.). Прежний шприц снимается, остаток возвращается в пустой шприц.",
                new UnityAction(delegate { MountNearest(false); })));
            buttons.Add(new ContextMenuButton(() => Mounted, "nezerkoMountMix", "Шприц: добавить ближайший (смешать)",
                "Долить жидкость ближайшего шприца в запас оружия: жидкости смешиваются, цвет смеси меняется.",
                new UnityAction(delegate { MountNearest(true); })));
            buttons.Add(new ContextMenuButton(() => Mounted, "nezerkoUnmount", () => "Шприц: снять (запас " + Mathf.RoundToInt(Tank.Level * 100f) + "%)",
                "Снять шприц: остаток жидкости переливается в новый пустой шприц рядом с оружием.",
                new UnityAction(delegate { Unmount(true); })));
        }

        private SyringeBehaviour NearestSyringe()
        {
            Vector2 here = baseRenderer != null ? (Vector2)baseRenderer.bounds.center : (Vector2)transform.position;
            SyringeBehaviour best = null; float bestD = WeaponRules.MountRadius * WeaponRules.MountRadius;
            SyringeBehaviour[] all = UnityEngine.Object.FindObjectsOfType<SyringeBehaviour>();
            for (int i = 0; i < all.Length; i++)
            {
                SyringeBehaviour s = all[i];
                if (s == null) continue;
                float d = ((Vector2)s.transform.position - here).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        // Налить из шприца в запас. mix=false: сначала снять прежний шприц.
        public bool MountNearest(bool mix)
        {
            try
            {
                SyringeBehaviour s = NearestSyringe();
                if (s == null) { ModAPI.Notify("Рядом нет шприца (радиус " + WeaponRules.MountRadius + ")"); return false; }
                if (s.TotalLiquidAmount <= 0.02f) { ModAPI.Notify("Ближайший шприц пуст"); return false; }
                if (!mix && Mounted) Unmount(false);
                float space = Tank.Space;
                if (space <= 0.001f) { ModAPI.Notify("Запас оружия полон"); return false; }
                float total = s.TotalLiquidAmount;
                float f = Mathf.Min(1f, space / total);
                List<KeyValuePair<Liquid, float>> items = new List<KeyValuePair<Liquid, float>>();
                foreach (KeyValuePair<Liquid, BloodContainer.RefFloat> kv in s.LiquidDistribution) items.Add(new KeyValuePair<Liquid, float>(kv.Key, kv.Value.Raw));
                float moved = 0f;
                for (int i = 0; i < items.Count; i++)
                {
                    float taken = Mathf.Abs(s.RemoveLiquid(items[i].Key, items[i].Value * f));   // жидкость реально уходит из шприца
                    moved += Tank.Add(items[i].Key, taken);
                }
                if (moved <= 0f) { ModAPI.Notify("Не удалось перелить жидкость"); return false; }
                bool infinite = !s.Finite && s.GetLiquidID() != null;     // такие шприцы игра сама доливает
                bool consumed = !infinite && s.TotalLiquidAmount <= 0.02f;
                SpriteRenderer srcRenderer = s.GetComponent<SpriteRenderer>();
                Sprite sprite = srcRenderer != null ? srcRenderer.sprite : null;
                Material material = srcRenderer != null ? srcRenderer.sharedMaterial : null;
                if (consumed) UnityEngine.Object.Destroy(s.gameObject);      // шприц целиком вставлен в крепление
                Mounted = true;
                BuildView(sprite, material);
                SaveState();
                ModAPI.Notify("Шприц установлен: запас " + Mathf.RoundToInt(Tank.Level * 100f) + "%"
                    + (infinite ? " (бесконечный источник остался на месте)" : consumed ? "" : " (в шприце осталось " + Mathf.RoundToInt(s.TotalLiquidAmount / s.Limits.y * 100f) + "%)"));
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] MountNearest: " + e); return false; }
        }

        // Снять шприц; остаток жидкости переливается в новый пустой шприц.
        public void Unmount(bool notify)
        {
            try
            {
                if (!Mounted) return;
                List<KeyValuePair<Liquid, float>> items = new List<KeyValuePair<Liquid, float>>(Tank.Items);
                float left = Tank.Total;
                bool spawned = false;
                SpawnableAsset a = ModAPI.FindSpawnable("Empty Syringe");
                if (a != null && a.Prefab != null)
                {
                    Vector2 pos = (Vector2)transform.position + top * ((maxP - minP) * 0.5f + 0.6f);
                    GameObject go = UnityEngine.Object.Instantiate(a.Prefab, new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
                    SyringeBehaviour s = go.GetComponent<SyringeBehaviour>();
                    if (s != null) { for (int i = 0; i < items.Count; i++) s.AddLiquid(items[i].Key, items[i].Value); spawned = true; }
                }
                Tank.Clear();
                Mounted = false;
                DestroyView();
                SaveState();
                if (notify) ModAPI.Notify(spawned ? "Шприц снят (остаток " + Mathf.RoundToInt(left / WeaponRules.TankCapacity * 100f) + "%)" : "Шприц снят, но пустой шприц создать не удалось: остаток потерян");
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] Unmount: " + e); }
        }

        // ---------- сохранение состояния ----------
        private void SaveState()
        {
            List<string> ids = new List<string>(); List<float> amounts = new List<float>();
            foreach (KeyValuePair<Liquid, float> kv in Tank.Items)
            {
                string id = Liquid.GetIdentity(kv.Key);
                if (id == null) continue;
                ids.Add(id); amounts.Add(kv.Value);
            }
            SavedIds = ids.ToArray(); SavedAmounts = amounts.ToArray(); SavedMounted = Mounted;
        }

        private void Restore()
        {
            if (!SavedMounted || Mounted) return;
            for (int i = 0; i < SavedIds.Length && i < SavedAmounts.Length; i++)
            {
                if (!Liquid.HasID(SavedIds[i])) continue;
                Tank.Add(Liquid.GetLiquid(SavedIds[i]), SavedAmounts[i]);
            }
            Mounted = true;
            SpawnableAsset a = ModAPI.FindSpawnable("Empty Syringe");
            SpriteRenderer sr = (a != null && a.Prefab != null) ? a.Prefab.GetComponent<SpriteRenderer>() : null;
            BuildView(sr != null ? sr.sprite : null, sr != null ? sr.sharedMaterial : null);
        }

        // ---------- выстрелы и попадания (огнестрел) ----------
        private void OnShot(FirearmBehaviour gun)
        {
            if (!Mounted || Kind != WeaponKind.Firearm) return;
            if (!hooked) TryHook();
            Brain.OnShot(gun.BulletsPerShot, Time.time);
            SaveState();
        }

        private void TryHook()
        {
            bool all = true;
            if (guns != null)
                for (int i = 0; i < guns.Length; i++)
                {
                    FirearmBehaviour g = guns[i];
                    if (g == null) continue;
                    if (g.BallisticsEmitter == null) { all = false; continue; }
                    if (hookedEmitters.Contains(g.BallisticsEmitter)) continue;
                    g.BallisticsEmitter.BulletEntryEvent.AddListener(new UnityAction<BallisticsEmitter.CallbackParams>(OnBulletEntry));
                    hookedEmitters.Add(g.BallisticsEmitter);
                }
            if (machineGun != null)
            {
                if (machineGun.BallisticsEmitter == null) all = false;
                else if (!hookedEmitters.Contains(machineGun.BallisticsEmitter))
                {
                    machineGun.BallisticsEmitter.BulletEntryEvent.AddListener(new UnityAction<BallisticsEmitter.CallbackParams>(OnBulletEntry));
                    hookedEmitters.Add(machineGun.BallisticsEmitter);
                }
            }
            hooked = all;
        }
        private readonly HashSet<BallisticsEmitter> hookedEmitters = new HashSet<BallisticsEmitter>();

        private static LimbBehaviour LimbOf(Collider2D c)
        {
            if (c == null) return null;
            LimbBehaviour l = c.GetComponent<LimbBehaviour>();
            return l != null ? l : c.GetComponentInParent<LimbBehaviour>();
        }

        private void OnBulletEntry(BallisticsEmitter.CallbackParams p)
        {
            try
            {
                LimbBehaviour limb = LimbOf(p.HitObject);
                Dictionary<Liquid, float> dose = Brain.OnBulletHit(limb, Time.time);
                if (dose == null) return;
                Deliver(limb, p.Position, dose);
                SaveState();
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] BulletEntry: " + e.Message); }
        }

        // ---------- холодное: укол, удар, резание ----------
        public void Lodged(Stabbing stabbing)
        {
            try
            {
                if (stabbing.victim == null) return;
                LimbBehaviour limb = stabbing.victim.GetComponent<LimbBehaviour>();
                Dictionary<Liquid, float> dose = Brain.OnStab(limb, Time.time);
                if (dose == null) return;
                Deliver(limb, stabbing.point, dose);
                SaveState();
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] Lodged: " + e.Message); }
        }

        private void OnCollisionEnter2D(Collision2D c)
        {
            try
            {
                if (Kind != WeaponKind.Melee || !Mounted) return;
                LimbBehaviour limb = LimbOf(c.collider);
                Dictionary<Liquid, float> dose = Brain.OnStrike(limb, c.relativeVelocity.magnitude, Time.time);
                if (dose == null) return;
                Vector2 point = c.contactCount > 0 ? c.GetContact(0).point : (Vector2)limb.transform.position;
                Deliver(limb, point, dose);
                SaveState();
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] Collision: " + e.Message); }
        }

        // «Резать»: пока остриё в ране и скользит относительно тела — малая доза за каждый пройденный отрезок пути.
        private void FixedUpdate()
        {
            if (Kind != WeaponKind.Melee || !Mounted || Tank.IsEmpty || phys == null || phys.penetrations.Count == 0) return;
            try
            {
                for (int i = 0; i < phys.penetrations.Count; i++)
                {
                    PhysicalBehaviour.Penetration pen = phys.penetrations[i];
                    if (pen == null || !pen.Active || pen.Victim == null) continue;
                    LimbBehaviour limb = pen.Victim.GetComponent<LimbBehaviour>();
                    Vector2 rel = phys.rigidbody.velocity - pen.Victim.rigidbody.velocity;
                    Dictionary<Liquid, float> dose = Brain.OnSaw(limb, rel.magnitude * Time.fixedDeltaTime, Time.time);
                    if (dose == null) continue;
                    Deliver(limb, TipWorld(), dose);
                    SaveState();
                    break;
                }
            }
            catch (Exception e) { Debug.LogWarning("[Nezerko] Saw: " + e.Message); }
        }

        // ---------- доставка в тело ----------
        private void Deliver(LimbBehaviour limb, Vector2 point, Dictionary<Liquid, float> dose)
        {
            if (dose == null || dose.Count == 0 || !Delivery.CanReceive(limb)) return;
            Color mix = WeaponTank.MixOf(dose);
            mix.a = 1f;
            Delivery.Inject(limb, dose);    // CirculationBehaviour.AddLiquid -> игра сама вызывает Liquid.OnEnterLimb
            SpriteRenderer lr = limb.GetComponent<SpriteRenderer>();
            int layer = lr != null ? lr.sortingLayerID : 0, order = lr != null ? lr.sortingOrder + 1 : 1;
            NezerkoFx.Get().Mark(limb.transform, point, mix, layer, order);
            limb.PhysicalBehaviour.SendMessage("Decal", new DecalInstruction(limb.BloodDecal, point, mix, 0.7f), SendMessageOptions.DontRequireReceiver);
        }

        // ---------- визуал: шприц на ремешках, покрытие лезвия, капли, дымок ----------
        private void BuildView(Sprite syringeSprite, Material syringeMaterial)
        {
            DestroyView();
            if (!geometryOk) return;
            int layer = baseRenderer.sortingLayerID, order = baseRenderer.sortingOrder;
            mountRoot = new GameObject("NezerkoMount").transform;
            mountRoot.SetParent(transform, false);

            float length = maxT - minT, thick = maxP - minP;
            // Шприц: вдоль оси оружия, сверху (огнестрел) либо у рукояти (холодное).
            float syrLen = Mathf.Clamp(length * (Kind == WeaponKind.Melee ? 0.3f : 0.42f), 0.15f, 3f);
            float syrThick = syrLen * 0.22f;
            float tCenter = Kind == WeaponKind.Melee ? minT + length * 0.16f + syrLen * 0.5f : minT + length * 0.5f;
            float pCenter = maxP + syrThick * 0.45f;
            if (syringeSprite != null)
            {
                Vector3 size = syringeSprite.bounds.size;
                bool vertical = size.y >= size.x;
                float longSide = Mathf.Max(size.x, size.y), shortSide = Mathf.Max(0.0001f, Mathf.Min(size.x, size.y));
                float scale = syrLen / Mathf.Max(0.0001f, longSide);
                syrThick = shortSide * scale;
                pCenter = maxP + syrThick * 0.45f;
                GameObject sg = new GameObject("syringe");
                sg.transform.SetParent(mountRoot, false);
                Vector2 pos = LocalPoint(tCenter, pCenter);
                sg.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
                float ang = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg - (vertical ? 90f : 0f);
                sg.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                sg.transform.localScale = new Vector3(scale, scale, 1f);
                syringeRenderer = sg.AddComponent<SpriteRenderer>();
                syringeRenderer.sprite = syringeSprite;
                if (syringeMaterial != null) syringeRenderer.sharedMaterial = syringeMaterial;
                syringeRenderer.sortingLayerID = layer; syringeRenderer.sortingOrder = order + 1;
            }
            // Ремешки: два тёмных ремня поперёк шприца и оружия + светлые пряжки.
            float strapW = Mathf.Max(0.02f, syrLen * 0.07f);
            float strapH = syrThick + thick * 0.3f;
            float[] offs = { -0.3f, 0.3f };
            for (int i = 0; i < offs.Length; i++)
            {
                float t = tCenter + offs[i] * syrLen;
                MakeRect("strap" + i, LocalPoint(t, maxP + syrThick * 0.5f - thick * 0.15f), strapW, strapH, new Color(0.17f, 0.11f, 0.07f, 1f), layer, order + 2);
                MakeRect("buckle" + i, LocalPoint(t, maxP + syrThick * 0.95f), strapW * 1.4f, strapW * 1.4f, new Color(0.75f, 0.65f, 0.3f, 1f), layer, order + 3);
            }
            if (Kind == WeaponKind.Melee) BuildCoat(layer, order, length, thick);
        }

        private void MakeRect(string name, Vector2 localPos, float along, float across, Color col, int layer, int order)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(mountRoot, false);
            g.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
            g.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg);
            g.transform.localScale = new Vector3(along, across, 1f);
            SpriteRenderer r = g.AddComponent<SpriteRenderer>();
            r.sprite = NezerkoSprites.Pixel; r.color = col; r.sortingLayerID = layer; r.sortingOrder = order;
        }

        // Покрытие лезвия: полупрозрачная полоса, обрезанная по силуэту оружия маской; растёт от рукояти к кончику.
        private void BuildCoat(int layer, int order, float length, float thick)
        {
            GameObject m = new GameObject("coatMask");
            m.transform.SetParent(baseRenderer.transform, false);
            m.transform.localScale = new Vector3(baseRenderer.flipX ? -1f : 1f, baseRenderer.flipY ? -1f : 1f, 1f);
            coatMask = m.AddComponent<SpriteMask>();
            coatMask.sprite = baseRenderer.sprite;
            coatMask.alphaCutoff = 0.2f;
            coatMask.isCustomRangeActive = true;
            coatMask.frontSortingLayerID = layer; coatMask.backSortingLayerID = layer;
            coatMask.frontSortingOrder = order + 4; coatMask.backSortingOrder = order + 4;
            GameObject g = new GameObject("coat");
            g.transform.SetParent(mountRoot, false);
            coat = g.AddComponent<SpriteRenderer>();
            coat.sprite = NezerkoSprites.Pixel;
            coat.sortingLayerID = layer; coat.sortingOrder = order + 4;
            coat.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            coatShown = 0f;
            UpdateCoat();
        }

        private void UpdateCoat()
        {
            if (coat == null) return;
            float length = maxT - minT, thick = maxP - minP;
            float len = Mathf.Max(0.0001f, coatShown * length);
            Vector2 pos = LocalPoint(minT + len * 0.5f, 0f);
            coat.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
            coat.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg);
            coat.transform.localScale = new Vector3(len, thick * 3f, 1f);
            Color c = Tank.Mix(); c.a = coatShown > 0.001f ? 0.6f : 0f;
            coat.color = c;
        }

        private void DestroyView()
        {
            if (mountRoot != null) UnityEngine.Object.Destroy(mountRoot.gameObject);
            if (coatMask != null) UnityEngine.Object.Destroy(coatMask.gameObject);
            mountRoot = null; syringeRenderer = null; coat = null; coatMask = null; coatShown = 0f;
        }

        private void OnDestroy() { DestroyView(); }

        private void Update()
        {
            if (!Mounted) return;
            if (!hooked && Kind != WeaponKind.Melee) TryHook();
            float dt = Time.deltaTime;
            float level = Tank.Level;
            if (syringeRenderer != null)
            {
                Color c = Tank.Mix(); c.a = Mathf.Clamp01(level);
                syringeRenderer.GetPropertyBlock(block);
                block.SetColor(LiquidColour, c);
                block.SetFloat(Direction, 0f);
                syringeRenderer.SetPropertyBlock(block);
            }
            if (coat != null)
            {
                float target = Mathf.Clamp01(level / 0.25f);       // полное покрытие при запасе ≥25%, дальше сползает к рукояти
                coatShown = Mathf.MoveTowards(coatShown, target, dt * 0.7f);
                UpdateCoat();
            }
            EmitFx(dt, level);
        }

        // Капание с кончика (огнестрел — с дула) и дымок для ядов. Только пока запас есть и оружие в кадре; общие потолки в NezerkoFx.
        private void EmitFx(float dt, float level)
        {
            if (!geometryOk || Tank.IsEmpty || baseRenderer == null || !baseRenderer.isVisible) return;
            if (Kind == WeaponKind.Melee && coatShown < 0.9f) return;       // капает, когда лезвие уже покрыто
            int layer = baseRenderer.sortingLayerID, order = baseRenderer.sortingOrder + 5;
            Vector2 tip = TipWorld();
            Color mix = Tank.Mix(); mix.a = 1f;
            nextDrop -= dt; nextPuff -= dt;
            if (nextDrop <= 0f)
            {
                nextDrop = UnityEngine.Random.Range(0.35f, 0.8f) / (0.5f + level);
                Vector2 v = phys != null ? phys.rigidbody.velocity * 0.4f : Vector2.zero;
                NezerkoFx.Get().Drop(tip, v + new Vector2(UnityEngine.Random.Range(-0.1f, 0.1f), 0f), mix, layer, order);
            }
            if (nextPuff <= 0f)
            {
                nextPuff = UnityEngine.Random.Range(0.5f, 1f);
                if (Tank.IsToxic())
                {
                    Color grey = Color.Lerp(mix, new Color(0.7f, 0.75f, 0.7f, 1f), 0.55f);
                    NezerkoFx.Get().Puff(tip, grey, layer, order);
                }
            }
        }
    }
}
