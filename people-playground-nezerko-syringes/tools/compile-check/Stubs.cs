// ЗАГЛУШКИ для проверки синтаксиса/типов. Это НЕ настоящие Assembly-CSharp/UnityEngine.
// Сигнатуры взяты из использования в открытых модах (см. README), поэтому успешная сборка
// не доказывает совместимость с People Playground 1.28.2a.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0); public static Vector2 up => new Vector2(0, 1);
        public float magnitude => (float)Math.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized => this;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float b) => new Vector2(a.x * b, a.y * b);
        public static Vector2 operator /(Vector2 a, float b) => new Vector2(a.x / b, a.y / b);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0); }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1); public static Color HSVToRGB(float h, float s, float v) => new Color(h, s, v);
        public static Color Lerp(Color a, Color b, float t) => a; }
    public static class Mathf { public static float Min(float a, float b) => Math.Min(a, b); public static float Max(float a, float b) => Math.Max(a, b);
        public static float Sin(float a) => (float)Math.Sin(a); public static float Floor(float a) => (float)Math.Floor(a);
        public static float Repeat(float t, float l) => t % l; public static float Sign(float f) => Math.Sign(f); public static float Abs(float f) => Math.Abs(f); public static float Clamp(float f, float a, float b) => Math.Max(a, Math.Min(b, f)); public static float Clamp01(float f) => Math.Max(0f, Math.Min(1f, f));
        public static float Lerp(float a, float b, float t) => a + (b - a) * t; public const float PI = 3.14159265f; }
    public static class Random { public static float value => 0.5f; public static float Range(float a, float b) => a; public static int Range(int a, int b) => a;
        public static Vector2 insideUnitCircle => Vector2.zero; }
    public static class Time { public static float fixedDeltaTime => 0.02f; public static float unscaledTime { get; set; } public static float timeScale { get; set; } }
    public static class Input { public static Vector3 mousePosition => new Vector3(0, 0, 0); }
    public class Camera { public static Camera main => null; public Vector3 ScreenToWorldPoint(Vector3 v) => v; }
    public enum ForceMode2D { Force, Impulse }
    public static class Debug { public static void Log(object o) { } }
    public class Object { public string name; public bool destroyed;
        public static T FindObjectOfType<T>() where T : Object { return (typeof(T) == typeof(CatalogBehaviour)) ? (T)(object)CatalogBehaviour.Inst : default(T); }
        public static void Destroy(Object o) {
            if (o == null || o.destroyed) return; o.destroyed = true;
            Component c = o as Component; if (c != null && c.gameObject != null) c.gameObject.Components.Remove(c);
            var m = o.GetType().GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (m != null) m.Invoke(o, null); }
        public static implicit operator bool(Object o) => o != null; }
    public class Component : Object { public GameObject gameObject; private Transform _t; public Transform transform { get { return _t ?? (_t = new Transform()); } }
        public T GetComponent<T>() { return gameObject == null ? default(T) : gameObject.GetComponent<T>(); }
        public T[] GetComponents<T>() { return gameObject == null ? new T[0] : gameObject.GetComponents<T>(); } }
    public class Transform : Component { public Vector3 position; }
    public class GameObject : Object { public List<Component> Components = new List<Component>();
        public T AddComponent<T>() where T : Component, new() { T t = new T(); t.gameObject = this; Components.Add(t); return t; }
        public T GetComponent<T>() { foreach (Component c in Components) if (c is T) return (T)(object)c; return default(T); }
        public T[] GetComponents<T>() { List<T> r = new List<T>(); foreach (Component c in Components) if (c is T) r.Add((T)(object)c); return r.ToArray(); } }
    public class MonoBehaviour : Component { }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject, new() => new T(); }
    public class SpriteRenderer : Component { public Color color; }
    public class Sprite : Object { }
    public class Rigidbody2D : Component { public float gravityScale, mass, angularVelocity; public Vector2 velocity, position;
        public void AddForce(Vector2 f, ForceMode2D m = ForceMode2D.Force) { } public void AddTorque(float t, ForceMode2D m = ForceMode2D.Force) { } }
}
public class PhysicalBehaviour { public UnityEngine.Rigidbody2D rigidbody = new UnityEngine.Rigidbody2D { mass = 1f, gravityScale = 1f }; public float BurnProgress; }
public class CirculationBehaviour { public int StabWoundCount, GunshotWoundCount; public void HealBleeding() { } }
public class SkinMaterialHandler { public float AcidProgress, RottenProgress; }
public class LimbBehaviour : UnityEngine.MonoBehaviour {
    // Только для чтения (в игре: MotorStrength — вычисляемое свойство; ошибка CS0200 при присваивании).
    public PersonBehaviour Person { get; private set; } public PhysicalBehaviour PhysicalBehaviour { get; private set; }
    public SkinMaterialHandler SkinMaterialHandler { get; private set; } public CirculationBehaviour CirculationBehaviour { get; private set; } public bool IsDismembered { get; private set; } public bool HasJoint { get; private set; } public float MotorStrength { get { return BaseStrength; } }
    // Записываемые (присваиваются в открытых модах).
    public float Health, InitialHealth, Numbness, BreakingThreshold, BaseStrength, ShotDamageMultiplier, RegenerationSpeed; public bool Broken, ImmuneToDamage; public int BruiseCount;
    public static LimbBehaviour Make(PersonBehaviour p, string nm, UnityEngine.GameObject go) { var l = new LimbBehaviour(); l.name = nm; l.gameObject = go; go.Components.Add(l); l.Person = p; l.PhysicalBehaviour = new PhysicalBehaviour(); l.SkinMaterialHandler = new SkinMaterialHandler(); l.CirculationBehaviour = new CirculationBehaviour(); l.InitialHealth = 100f; l.Health = 100f; l.BreakingThreshold = 1f; l.BaseStrength = 1f; l.ShotDamageMultiplier = 1f; return l; }
    public void HealBone() { Broken = false; } public void Crush() { } public void Slice() { } public void Wince(float f) { } }
public class PersonBehaviour : UnityEngine.MonoBehaviour { public LimbBehaviour[] Limbs { get; private set; }
    public static PersonBehaviour Make(int n) { var go = new UnityEngine.GameObject(); var p = go.AddComponent<PersonBehaviour>(); p.Limbs = new LimbBehaviour[n]; for (int i = 0; i < n; i++) p.Limbs[i] = LimbBehaviour.Make(p, i % 2 == 0 ? "UpperArm" : "UpperLeg", new UnityEngine.GameObject()); return p; } public float ShockLevel, PainLevel, AdrenalineLevel; }
public class BloodContainer { }
public abstract class Liquid { public UnityEngine.Color Color; public static Dictionary<string, Liquid> Registry = new Dictionary<string, Liquid>(); public static Liquid GetLiquid(string id) { Liquid l; return Registry.TryGetValue(id, out l) ? l : null; }
    public abstract void OnEnterLimb(LimbBehaviour limb); public abstract void OnUpdate(BloodContainer c); public abstract void OnEnterContainer(BloodContainer c); public abstract void OnExitContainer(BloodContainer c); }
public class SyringeBehaviour : UnityEngine.MonoBehaviour { public UnityEngine.Vector2 Limits = new UnityEngine.Vector2(0, 5); public List<Liquid> Added = new List<Liquid>(); public void AddLiquid(Liquid l, float a) { Added.Add(l); } }
public class Spawnable { }
public class Category : UnityEngine.ScriptableObject { public string Description; public UnityEngine.Sprite Icon; }
public class Catalog { public Category[] Categories; }
public class CatalogBehaviour : UnityEngine.MonoBehaviour { public Catalog Catalog = new Catalog { Categories = new Category[] { new Category { name = "Chemistry" } } }; public static CatalogBehaviour Inst = new CatalogBehaviour(); }
public class Modification { public Spawnable OriginalItem; public string NameOverride, NameToOrderByOverride, DescriptionOverride; public Category CategoryOverride;
    public UnityEngine.Sprite ThumbnailOverride; public Action<UnityEngine.GameObject> AfterSpawn; }
public static class ModAPI {
    public static List<Modification> Registered = new List<Modification>(); public static List<string> LiquidIds = new List<string>();
    public static Spawnable FindSpawnable(string s) => new Spawnable();
    public static Category FindCategory(string s) { foreach (Category c in CatalogBehaviour.Inst.Catalog.Categories) if (c.name == s) return c; return null; }
    public static UnityEngine.Sprite LoadSprite(string p) { LoadedSprites.Add(p); return new UnityEngine.Sprite(); } public static List<string> LoadedSprites = new List<string>();
    public static void Register(Modification m) { Registered.Add(m); }
    public static void RegisterLiquid(string id, Liquid l) { LiquidIds.Add(id); Liquid.Registry[id] = l; } }
