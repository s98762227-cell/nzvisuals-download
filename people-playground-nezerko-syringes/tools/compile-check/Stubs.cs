// ЗАГЛУШКИ для проверки синтаксиса/типов. Это НЕ настоящие Assembly-CSharp/UnityEngine.
// Сигнатуры взяты из использования в открытых модах (см. README), поэтому успешная сборка
// не доказывает совместимость с People Playground 1.28.2a.
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0); public static Vector2 up => new Vector2(0, 1);
        public float magnitude => (float)Math.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized => this;
        public static Vector2 MoveTowards(Vector2 a, Vector2 b, float d) { Vector2 v = b - a; float m = v.magnitude; return (m <= d || m == 0f) ? b : a + v * (d / m); }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float b) => new Vector2(a.x * b, a.y * b);
        public static Vector2 operator /(Vector2 a, float b) => new Vector2(a.x / b, a.y / b);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0); }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } }
    public struct Quaternion { public float z; public static Quaternion Euler(float x, float y, float z) { return new Quaternion { z = z }; }
        public static Vector3 operator *(Quaternion q, Vector3 v) { float r = q.z * Mathf.Deg2Rad, c = (float)Math.Cos(r), s = (float)Math.Sin(r); return new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, 0); } }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1); public static Color HSVToRGB(float h, float s, float v) => new Color(h, s, v);
        public static Color Lerp(Color a, Color b, float t) => a; }
    public static class Mathf { public static float Min(float a, float b) => Math.Min(a, b); public static float Max(float a, float b) => Math.Max(a, b);
        public static float Sin(float a) => (float)Math.Sin(a); public static float Floor(float a) => (float)Math.Floor(a);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x); public const float Rad2Deg = 57.29578f; public const float Deg2Rad = 0.01745329f;
        public static float DeltaAngle(float a, float b) { float d = (b - a) % 360f; if (d > 180f) d -= 360f; if (d < -180f) d += 360f; return d; }
        public static float MoveTowardsAngle(float a, float b, float m) { float d = DeltaAngle(a, b); return Math.Abs(d) <= m ? b : a + Math.Sign(d) * m; }
        public static float Repeat(float t, float l) => t % l; public static float Sign(float f) => Math.Sign(f); public static float Abs(float f) => Math.Abs(f); public static float Clamp(float f, float a, float b) => Math.Max(a, Math.Min(b, f)); public static float Clamp01(float f) => Math.Max(0f, Math.Min(1f, f));
        public static float Lerp(float a, float b, float t) => a + (b - a) * t; public const float PI = 3.14159265f; }
    public static class Random { public static float value => 0.5f; public static float Range(float a, float b) => a; public static int Range(int a, int b) => a;
        public static Vector2 insideUnitCircle => Vector2.zero; }
    public static class Time { public static float fixedDeltaTime => 0.02f; public static float unscaledTime { get; set; } public static float time { get; set; } public static float timeScale { get; set; } }
    public static class Input { public static Vector3 mousePosition => new Vector3(0, 0, 0); }
    public class Camera { public static Camera main => null; public Vector3 ScreenToWorldPoint(Vector3 v) => v; }
    public enum ForceMode2D { Force, Impulse }
    public static class Debug { public static void Log(object o) { } public static void LogWarning(object o) { } }
    // Как в Unity: уничтоженный объект сравнивается с null как null.
    public class Object { public string name; public bool destroyed;
        public static T FindObjectOfType<T>() where T : Object { return (typeof(T) == typeof(CatalogBehaviour)) ? (T)(object)CatalogBehaviour.Inst : default(T); }
        public static void Destroy(Object o) {
            if (o == null || o.destroyed) return; o.destroyed = true;
            Component c = o as Component; if (c != null && c.gameObject != null) c.gameObject.Components.Remove(c);
            var m = o.GetType().GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (m != null) m.Invoke(o, null); }
        public static bool operator ==(Object a, Object b) { bool an = ReferenceEquals(a, null) || a.destroyed, bn = ReferenceEquals(b, null) || b.destroyed; if (an || bn) return an && bn; return ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object o) { return ReferenceEquals(this, o); } public override int GetHashCode() { return base.GetHashCode(); }
        public static implicit operator bool(Object o) => !(o == null); }
    public class Component : Object { public GameObject gameObject; private Transform _t; public Transform transform { get { return gameObject != null ? gameObject.transform : (_t ?? (_t = new Transform())); } }
        public T GetComponent<T>() { return gameObject == null ? default(T) : gameObject.GetComponent<T>(); }
        public T[] GetComponents<T>() { return gameObject == null ? new T[0] : gameObject.GetComponents<T>(); }
        public T GetComponentInParent<T>() { for (GameObject g = gameObject; g != null; g = g.Parent) { T t = g.GetComponent<T>(); if (t != null) return t; } return default(T); }
        public T[] GetComponentsInChildren<T>(bool inactive = false) { return gameObject == null ? new T[0] : gameObject.GetComponentsInChildren<T>(inactive); } }
    // Плоская модель: положение и поворот вокруг Z, без масштаба.
    public class Transform : Component { public Vector3 position; public float rotZ;
        public Vector3 up { get { float r = rotZ * Mathf.Deg2Rad; return new Vector3(-(float)Math.Sin(r), (float)Math.Cos(r), 0); } }
        public Vector3 TransformDirection(Vector3 v) { float r = rotZ * Mathf.Deg2Rad, c = (float)Math.Cos(r), s = (float)Math.Sin(r); return new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, 0); }
        public Vector3 InverseTransformDirection(Vector3 v) { float r = -rotZ * Mathf.Deg2Rad, c = (float)Math.Cos(r), s = (float)Math.Sin(r); return new Vector3(v.x * c - v.y * s, v.x * s + v.y * c, 0); }
        public Vector3 TransformPoint(Vector3 v) { Vector3 d = TransformDirection(v); return new Vector3(position.x + d.x, position.y + d.y, 0); }
        public Vector3 InverseTransformPoint(Vector3 v) { return InverseTransformDirection(new Vector3(v.x - position.x, v.y - position.y, 0)); } }
    public class GameObject : Object { public List<Component> Components = new List<Component>(); public List<GameObject> Children = new List<GameObject>(); public GameObject Parent; public bool Active = true;
        public Transform transform; public GameObject() { transform = new Transform(); transform.gameObject = this; }
        public bool activeInHierarchy { get { for (GameObject g = this; g != null; g = g.Parent) if (!g.Active) return false; return true; } }
        public void SetActive(bool a) { Active = a; }
        public void AddChild(GameObject c) { c.Parent = this; Children.Add(c); }
        public T AddComponent<T>() where T : Component, new() { T t = new T(); t.gameObject = this; Components.Add(t); return t; }
        public T GetComponent<T>() { foreach (Component c in Components) if (c is T) return (T)(object)c; return default(T); }
        public T[] GetComponents<T>() { List<T> r = new List<T>(); foreach (Component c in Components) if (c is T) r.Add((T)(object)c); return r.ToArray(); }
        public T[] GetComponentsInChildren<T>(bool inactive = false) { List<T> r = new List<T>(); Collect(r, inactive); return r.ToArray(); }
        public T GetComponentInChildren<T>(bool inactive = false) { T[] a = GetComponentsInChildren<T>(inactive); return a.Length > 0 ? a[0] : default(T); }
        private void Collect<T>(List<T> r, bool inactive) { if (!inactive && !Active) return; foreach (Component c in Components) if (c is T) r.Add((T)(object)c); foreach (GameObject g in Children) g.Collect(r, inactive); } }
    public class MonoBehaviour : Component { }
    public static class Resources { public static List<Object> All = new List<Object>(); public static T[] LoadAll<T>(string path) where T : Object { List<T> r = new List<T>(); foreach (Object o in All) if (o is T) r.Add((T)o); return r.ToArray(); } }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject, new() => new T(); }
    public class SpriteRenderer : Renderer { public Color color; }
    public class Renderer : Component { public bool enabled = true; }
    public class Collider2D : Component { public bool enabled = true; }
    public class Sprite : Object { }
    public class Rigidbody2D : Component { public float gravityScale, mass, angularVelocity; public Vector2 velocity; public bool simulated = true;
        public Vector2 position { get { return transform.position; } set { transform.position = value; } }
        public float rotation { get { return transform.rotZ; } set { transform.rotZ = value; } }
        public void AddForce(Vector2 f, ForceMode2D m = ForceMode2D.Force) { } public void AddTorque(float t, ForceMode2D m = ForceMode2D.Force) { } }
    public struct JointAngleLimits2D { public float min, max; }
    public class HingeJoint2D : Component { public Vector2 anchor; public Rigidbody2D connectedBody; public bool autoConfigureConnectedAnchor, enableCollision, useLimits; public JointAngleLimits2D limits;
        public float referenceAngle { get; private set; } }   // в Unity только для чтения: присвоение даёт CS0200
}
public struct SharpAxis { public UnityEngine.Vector2 Axis; }
public class PhysicalProperties { public bool Sharp; public SharpAxis[] SharpAxes; }
public class PhysicalBehaviour : UnityEngine.MonoBehaviour { public PhysicalProperties Properties; public UnityEngine.Rigidbody2D rigidbody = new UnityEngine.Rigidbody2D { mass = 1f, gravityScale = 1f }; public float BurnProgress; public bool isDisintegrated; }
public class ConnectedNodeBehaviour : UnityEngine.MonoBehaviour { public ConnectedNodeBehaviour[] Connections = new ConnectedNodeBehaviour[0]; // как в игре: массив, при отрыве слот обнуляется
    public void TestLink(ConnectedNodeBehaviour o) { Connections = Connections.Concat(new[] { o }).ToArray(); o.Connections = o.Connections.Concat(new[] { this }).ToArray(); }
    public void TestUnlink(ConnectedNodeBehaviour o) { for (int i = 0; i < Connections.Length; i++) if (Connections[i] == o) Connections[i] = null; for (int i = 0; i < o.Connections.Length; i++) if (o.Connections[i] == this) o.Connections[i] = null; } }
public class GoreStringBehaviour : UnityEngine.MonoBehaviour { public UnityEngine.Rigidbody2D Other; public bool JointDestroyed; public void DestroyJoint() { JointDestroyed = true; } }
public class CirculationBehaviour { public int StabWoundCount, GunshotWoundCount, BleedingPointCount; public float BleedingRate; public List<KeyValuePair<Liquid, float>> Injected = new List<KeyValuePair<Liquid, float>>(); public float AddLiquid(Liquid l, float a) { Injected.Add(new KeyValuePair<Liquid, float>(l, a)); return a; } public CirculationBehaviour Source; public CirculationBehaviour[] PushesTo = new CirculationBehaviour[0]; public bool IsDisconnected; public int Healed; public void HealBleeding() { Healed++; } }
public class SkinMaterialHandler { public float AcidProgress, RottenProgress; public SkinMaterialHandler[] adjacentLimbs = new SkinMaterialHandler[0]; }
public class SpawnableAsset : UnityEngine.ScriptableObject { public UnityEngine.GameObject Prefab; public Category Category; public bool VisibleInCatalog = true; }
public class Cartridge { }
public class CanShoot : UnityEngine.MonoBehaviour { }
public class FirearmBehaviour : CanShoot { public Cartridge Cartridge = new Cartridge(); }
public class MachineGunBehaviour : UnityEngine.MonoBehaviour { }
public class ProjectileLauncherBehaviour : UnityEngine.MonoBehaviour { }
public class EnergySwordBehaviour : UnityEngine.MonoBehaviour { }
public class SharpOnAllSidesBehaviour : UnityEngine.MonoBehaviour { }
public abstract class SentryTurretControllable : UnityEngine.MonoBehaviour { }
public class TurretStub : SentryTurretControllable { }
public class SerialiseInstructions : UnityEngine.MonoBehaviour { public SpawnableAsset OriginalSpawnableAsset; }
public class LimbBehaviour : UnityEngine.MonoBehaviour {
    // Только для чтения (в игре: MotorStrength — вычисляемое свойство без set; ошибка CS0200 при присваивании).
    public PersonBehaviour Person { get; private set; } public PhysicalBehaviour PhysicalBehaviour { get; private set; }
    public SkinMaterialHandler SkinMaterialHandler { get; private set; } public CirculationBehaviour CirculationBehaviour { get; private set; } public float MotorStrength { get { return BaseStrength; } }
    // Публичные поля в игре (проверено по метаданным присланной Assembly-CSharp.dll).
    public bool IsDismembered, HasJoint, HasBrain; public UnityEngine.HingeJoint2D Joint; public List<LimbBehaviour> ConnectedLimbs = new List<LimbBehaviour>(); public ConnectedNodeBehaviour NodeBehaviour; public LimbBehaviour NearestLimbToBrain;
    public UnityEngine.Vector2 OriginalJointLimits { get; set; } public int SetupCalls;
    public float Health, InitialHealth, Numbness, BreakingThreshold, BaseStrength, ShotDamageMultiplier, RegenerationSpeed; public bool Broken, ImmuneToDamage; public int BruiseCount;
    public static LimbBehaviour Make(PersonBehaviour p, string nm, UnityEngine.GameObject go) { var l = new LimbBehaviour(); l.name = nm; l.gameObject = go; go.name = nm; go.Components.Add(l); l.Person = p; l.PhysicalBehaviour = new PhysicalBehaviour(); l.PhysicalBehaviour.rigidbody.gameObject = go; go.Components.Add(l.PhysicalBehaviour.rigidbody); l.SkinMaterialHandler = new SkinMaterialHandler(); l.CirculationBehaviour = new CirculationBehaviour(); l.NodeBehaviour = go.AddComponent<ConnectedNodeBehaviour>(); l.InitialHealth = 100f; l.Health = 100f; l.BreakingThreshold = 1f; l.BaseStrength = 1f; l.ShotDamageMultiplier = 1f; return l; }
    public void HealBone() { Broken = false; } public void Crush() { } public void Slice() { } public void Wince(float f) { } public void SetupJoint() { SetupCalls++; if (Joint != null && Joint.useLimits) { } }
}
public class PersonBehaviour : UnityEngine.MonoBehaviour { public List<LimbBehaviour> LimbsList = new List<LimbBehaviour>(); public LimbBehaviour[] Limbs { get { return LimbsList.ToArray(); } }
    public static PersonBehaviour Make(int n) { var go = new UnityEngine.GameObject(); var p = go.AddComponent<PersonBehaviour>(); for (int i = 0; i < n; i++) { var lg = new UnityEngine.GameObject(); go.AddChild(lg); p.LimbsList.Add(LimbBehaviour.Make(p, i % 2 == 0 ? "UpperArm" : "UpperLeg", lg)); } return p; } public float ShockLevel, PainLevel, AdrenalineLevel; }
public class BloodContainer { }
public abstract class Liquid { public UnityEngine.Color Color; public static Dictionary<string, Liquid> Registry = new Dictionary<string, Liquid>(); public static string GetIdentity(Liquid l) { foreach (var kv in Registry) if (kv.Value == l) return kv.Key; return null; } public static bool HasID(string id) { return id != null && Registry.ContainsKey(id); } public static Liquid GetLiquid(string id) { Liquid l; return Registry.TryGetValue(id, out l) ? l : null; }
    public abstract void OnEnterLimb(LimbBehaviour limb); public abstract void OnUpdate(BloodContainer c); public abstract void OnEnterContainer(BloodContainer c); public abstract void OnExitContainer(BloodContainer c); }
public class SyringeBehaviour : UnityEngine.MonoBehaviour { public UnityEngine.Vector2 Limits = new UnityEngine.Vector2(0, 5); public List<Liquid> Added = new List<Liquid>(); public float TotalLiquidAmount;
    // как в игре: количество зажимается пределом Limits.y, возвращается реально добавленное
    public float AddLiquid(Liquid l, float a) { float add = Math.Min(Limits.y, TotalLiquidAmount + a) - TotalLiquidAmount; if (add <= 0f) return 0f; TotalLiquidAmount += add; Added.Add(l); return add; } }
public class Category : UnityEngine.ScriptableObject { public string Description; public UnityEngine.Sprite Icon; }
public class Catalog { public Category[] Categories; }
public class CatalogBehaviour : UnityEngine.MonoBehaviour { public Catalog Catalog = new Catalog { Categories = new Category[] { new Category { name = "Chemistry" } } }; public static CatalogBehaviour Inst = new CatalogBehaviour(); }
public class SpawnableModification { public SpawnableAsset OriginalItem; public string NameOverride, NameToOrderByOverride, DescriptionOverride; public Category CategoryOverride;
    public UnityEngine.Sprite ThumbnailOverride; public Action<UnityEngine.GameObject> AfterSpawn; }
public class UserSpawnEventArgs : EventArgs { public readonly UnityEngine.GameObject Instance; public readonly SpawnableAsset SpawnableAsset; public UserSpawnEventArgs(UnityEngine.GameObject i, SpawnableAsset a) { Instance = i; SpawnableAsset = a; } }
public static class ModAPI {
    public static event EventHandler<UserSpawnEventArgs> OnItemSpawned;
    public static void RaiseItemSpawned(UserSpawnEventArgs e) { if (OnItemSpawned != null) OnItemSpawned(null, e); }
    public static int ItemSpawnedSubscribers { get { return OnItemSpawned == null ? 0 : OnItemSpawned.GetInvocationList().Length; } }
    public static List<SpawnableModification> Registered = new List<SpawnableModification>(); public static List<string> LiquidIds = new List<string>();
    public static SpawnableAsset FindSpawnable(string s) => new SpawnableAsset();
    public static Category FindCategory(string s) { foreach (Category c in CatalogBehaviour.Inst.Catalog.Categories) if (c.name == s) return c; return null; }
    public static UnityEngine.Sprite LoadSprite(string p) { LoadedSprites.Add(p); return new UnityEngine.Sprite(); } public static List<string> LoadedSprites = new List<string>();
    public static void Register(SpawnableModification m) { Registered.Add(m); }
    public static void RegisterLiquid(string id, Liquid l) { LiquidIds.Add(id); Liquid.Registry[id] = l; } }
