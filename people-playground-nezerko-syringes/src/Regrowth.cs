// Nezerko Syringes - возвращение отделённых и «утраченных» конечностей.
// Свой код мода. Набор действий (какие поля и списки игра обновляет при отрыве и при присоединении) определён по
// метаданным и декомпилированному API присланной Assembly-CSharp.dll (версия в метаданных не указана), изученным локально; код игры сюда не копировался.
//
// Поддерживаются два случая (оба — только пока объект части тела существует в сцене):
//  1) отделённая часть: IsDismembered == true, сустав уничтожен, GameObject активен -> движется к культе и пришивается;
//  2) «уничтоженная» часть: PhysicalBehaviour.isDisintegrated == true (игра при этом лишь прячет объект:
//     SetActive(false), отключает коллайдеры, рендереры и симуляцию) -> объект включается обратно, затем как в случае 1.
// НЕ поддерживается: часть, чей GameObject удалён из сцены (Destroy / инструмент удаления). Пересоздавать его заново
// из префаба не берусь: игра хранит ссылки на конечность в позах, кровообращении и других списках.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mod
{
    // Как конечность крепится к родителю: из памяти (снято с живого сустава) либо из префаба человека.
    public class LimbLink
    {
        public LimbBehaviour Parent;
        public Vector2 Anchor;          // anchor сустава в системе дочерней части
        public Vector2 RelPos;          // положение части в системе родителя
        public Vector2 RelUp;           // направление «вверх» части в системе родителя
        // referenceAngle у HingeJoint2D только для чтения: Unity считает его сам по относительному повороту при создании сустава
        public bool UseLimits;
        public Vector2 Limits;
        public bool CollideConnected;
        public float Breaking;          // BreakingThreshold до потери
        public bool FromTemplate;
    }

    // Один на человека. Запоминает суставы, находит отделённые части и по одной возвращает их на место.
    public class NezerkoRegrowth : MonoBehaviour
    {
        public const float ApproachSpeed = 3f;      // ед./с
        public const float TurnSpeed = 180f;        // град./с
        public const float MaxApproachTime = 6f;    // после этого часть ставится на место сразу
        public const float ArriveDistance = 0.05f;

        public PersonBehaviour P;
        private readonly Dictionary<LimbBehaviour, LimbLink> memory = new Dictionary<LimbBehaviour, LimbLink>();
        private Dictionary<string, LimbLink> template;
        private bool templateTried;
        private float requested = -100f;
        private bool revive;
        private LimbBehaviour current;
        private float currentTime;
        private float nextCapture;

        // Что произошло (для диагностики и тестов).
        public int Reattached;
        public int Revived;
        private static readonly HashSet<LimbBehaviour> revivedSet = new HashSet<LimbBehaviour>();
        public static bool WasRevived(LimbBehaviour l) { return l != null && revivedSet.Contains(l); }

        public static NezerkoRegrowth For(PersonBehaviour person)
        {
            if (person == null) return null;
            NezerkoRegrowth r = person.GetComponent<NezerkoRegrowth>();
            if (r == null) { r = person.gameObject.AddComponent<NezerkoRegrowth>(); r.P = person; r.Capture(); }
            return r;
        }

        // Эффект просит возвращать части. Запрос живёт 1.5 с и обновляется на каждом тике эффекта.
        public void Request(bool reviveHidden)
        {
            requested = Time.time;
            if (reviveHidden) revive = true;
        }

        // Запомнить суставы всех присоединённых частей (случай «укол до потери»).
        public void Capture()
        {
            if (P == null) return;
            LimbBehaviour[] limbs = P.Limbs;
            for (int i = 0; i < limbs.Length; i++)
            {
                LimbBehaviour l = limbs[i];
                if (l == null || l.IsDismembered || !l.HasJoint || l.Joint == null) continue;
                Rigidbody2D body = l.Joint.connectedBody;
                LimbBehaviour parent = body == null ? null : body.GetComponent<LimbBehaviour>();
                if (parent == null) continue;
                memory[l] = Describe(l, parent, l.Joint, l.BreakingThreshold, false);
            }
        }

        private static LimbLink Describe(LimbBehaviour l, LimbBehaviour parent, HingeJoint2D j, float breaking, bool fromTemplate)
        {
            LimbLink k = new LimbLink();
            k.Parent = parent;
            k.Anchor = j.anchor;
            Transform pt = parent.transform;
            k.RelPos = pt.InverseTransformPoint(l.transform.position);
            k.RelUp = pt.InverseTransformDirection(l.transform.up);
            k.UseLimits = j.useLimits;
            k.Limits = new Vector2(j.limits.min, j.limits.max);
            k.CollideConnected = j.enableCollision;
            k.Breaking = breaking;
            k.FromTemplate = fromTemplate;
            return k;
        }

        // Образец крепления из префаба того же вида (SerialiseInstructions.OriginalSpawnableAsset), по именам частей.
        private LimbLink FromTemplate(LimbBehaviour l)
        {
            if (!templateTried)
            {
                templateTried = true;
                template = new Dictionary<string, LimbLink>();
                try
                {
                    SerialiseInstructions si = P.GetComponentInParent<SerialiseInstructions>();
                    GameObject prefab = (si == null || si.OriginalSpawnableAsset == null) ? null : si.OriginalSpawnableAsset.Prefab;
                    if (prefab != null)
                    {
                        LimbBehaviour[] tl = prefab.GetComponentsInChildren<LimbBehaviour>(true);
                        for (int i = 0; i < tl.Length; i++)
                        {
                            HingeJoint2D j = tl[i].GetComponent<HingeJoint2D>();
                            if (j == null || j.connectedBody == null) continue;
                            LimbBehaviour tp = j.connectedBody.GetComponent<LimbBehaviour>();
                            LimbBehaviour live = tp == null ? null : FindByName(tp.name);
                            if (live == null) continue;
                            LimbLink k = new LimbLink();
                            k.Parent = live;
                            k.Anchor = j.anchor;
                            k.RelPos = tp.transform.InverseTransformPoint(tl[i].transform.position);
                            k.RelUp = tp.transform.InverseTransformDirection(tl[i].transform.up);
                            k.UseLimits = j.useLimits;
                            k.Limits = new Vector2(j.limits.min, j.limits.max);
                            k.CollideConnected = j.enableCollision;
                            k.Breaking = tl[i].BreakingThreshold;
                            k.FromTemplate = true;
                            template[tl[i].name] = k;
                        }
                    }
                }
                catch (Exception e) { Debug.LogWarning("NezerkoRegrowth: образец из префаба не получен: " + e.Message); }
            }
            LimbLink found;
            return template != null && template.TryGetValue(l.name, out found) ? found : null;
        }

        private LimbBehaviour FindByName(string name)
        {
            LimbBehaviour[] limbs = P.Limbs;
            for (int i = 0; i < limbs.Length; i++) if (limbs[i] != null && limbs[i].name == name) return limbs[i];
            return null;
        }

        public LimbLink Resolve(LimbBehaviour l)
        {
            LimbLink k;
            if (memory.TryGetValue(l, out k) && k.Parent != null) return k;
            return FromTemplate(l);
        }

        // Часть, которую можно вернуть: отделена, сустава нет, и (если не разрешено «оживление») не спрятана игрой.
        public static bool IsSevered(LimbBehaviour l)
        {
            return l != null && l.IsDismembered && !l.HasJoint;
        }

        private bool ParentReady(LimbLink k)
        {
            LimbBehaviour p = k.Parent;
            if (p == null || !p.gameObject.activeInHierarchy || p.PhysicalBehaviour.isDisintegrated) return false;
            if (p.IsDismembered && !p.HasJoint) return false;   // родитель сам ещё не на месте
            return true;
        }

        private LimbBehaviour PickNext()
        {
            LimbBehaviour[] limbs = P.Limbs;
            for (int i = 0; i < limbs.Length; i++)
            {
                LimbBehaviour l = limbs[i];
                if (!IsSevered(l)) continue;
                if (l.PhysicalBehaviour.isDisintegrated && !revive) continue;
                LimbLink k = Resolve(l);
                if (k == null || !ParentReady(k)) continue;
                return l;
            }
            return null;
        }

        private void FixedUpdate()
        {
            if (P == null) { Destroy(this); return; }
            bool active = Time.time - requested < 1.5f;
            if (!active && current == null)
            {
                if (Time.time >= nextCapture) { Capture(); nextCapture = Time.time + 2f; }
                return;
            }
            if (current == null)
            {
                current = PickNext();
                currentTime = 0f;
                if (current == null) return;
                LimbLink k0 = Resolve(current);
                if (current.PhysicalBehaviour.isDisintegrated) { Revive(current, k0); Revived++; revivedSet.Add(current); }
            }
            LimbLink k = Resolve(current);
            if (k == null || !ParentReady(k) || !IsSevered(current)) { current = null; return; }
            currentTime += Time.fixedDeltaTime;
            if (Approach(current, k, currentTime >= MaxApproachTime))
            {
                Connect(current, k);
                Reattached++;
                current = null;
            }
        }

        // Включить спрятанную игрой часть обратно (обратное действие к PhysicalBehaviour.Disintegrate).
        public static void Revive(LimbBehaviour l, LimbLink k)
        {
            GameObject go = l.gameObject;
            go.SetActive(true);
            foreach (Collider2D c in go.GetComponentsInChildren<Collider2D>(true)) c.enabled = true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            foreach (Rigidbody2D b in go.GetComponentsInChildren<Rigidbody2D>(true)) b.simulated = true;
            l.PhysicalBehaviour.isDisintegrated = false;
            if (k != null) l.BreakingThreshold = k.Breaking;   // Disintegrate обнуляет порог — иначе сустав сразу порвётся
        }

        // Цель: положение и поворот части относительно родителя.
        private static void Target(LimbBehaviour l, LimbLink k, out Vector2 pos, out float angle)
        {
            Transform pt = k.Parent.transform;
            pos = pt.TransformPoint(k.RelPos);
            Vector2 up = pt.TransformDirection(k.RelUp);
            angle = Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg;
        }

        // Плавно сдвигает часть вместе с присоединёнными к ней (кисть на предплечье и т. п.). true — пришла.
        private static bool Approach(LimbBehaviour l, LimbLink k, bool snap)
        {
            Rigidbody2D rb = FxRunner.Rb(l);
            if (rb == null) return true;
            Vector2 pos; float angle;
            Target(l, k, out pos, out angle);
            Vector2 from = rb.position;
            float fromAngle = rb.rotation;
            Vector2 next = snap ? pos : Vector2.MoveTowards(from, pos, ApproachSpeed * Time.fixedDeltaTime);
            float nextAngle = snap ? angle : Mathf.MoveTowardsAngle(fromAngle, angle, TurnSpeed * Time.fixedDeltaTime);
            // Подошла достаточно близко — ставим точно в позу, из которой будет создан сустав.
            bool arrived = snap || ((pos - next).sqrMagnitude < ArriveDistance * ArriveDistance && Mathf.Abs(Mathf.DeltaAngle(nextAngle, angle)) < 2f);
            if (arrived) { next = pos; nextAngle = angle; }
            float turn = Mathf.DeltaAngle(fromAngle, nextAngle);
            Quaternion q = Quaternion.Euler(0f, 0f, turn);
            List<LimbBehaviour> group = Group(l);
            for (int i = 0; i < group.Count; i++)
            {
                Rigidbody2D b = FxRunner.Rb(group[i]);
                if (b == null) continue;
                Vector2 rel = b.position - from;
                b.position = next + (Vector2)(q * rel);
                b.rotation = b.rotation + turn;
                b.velocity = Vector2.zero;
                b.angularVelocity = 0f;
            }
            return arrived;
        }

        // В версии 1.28.54 связи — массивы (игра при отрыве обнуляет слот в Connections, остальные массивы не трогает).
        // Добавляет элемент, если его нет: сначала занимает пустой слот, иначе удлиняет массив.
        static T[] AddUnique<T>(T[] arr, T item) where T : class
        {
            if (arr == null) return new T[] { item };
            int empty = -1;
            for (int i = 0; i < arr.Length; i++)
            {
                if (ReferenceEquals(arr[i], item)) return arr;
                if (Dead(arr[i]) && empty < 0) empty = i;
            }
            if (empty >= 0) { arr[empty] = item; return arr; }
            T[] n = new T[arr.Length + 1];
            System.Array.Copy(arr, n, arr.Length);
            n[arr.Length] = item;
            return n;
        }

        static bool Dead(object o) { UnityEngine.Object u = o as UnityEngine.Object; return o == null || (u != null && !u); }

        // Часть и всё, что к ней присоединено (обход по ConnectedLimbs), часть первой.
        static List<LimbBehaviour> Group(LimbBehaviour root)
        {
            List<LimbBehaviour> res = new List<LimbBehaviour> { root };
            for (int i = 0; i < res.Count; i++)
                foreach (LimbBehaviour m in res[i].ConnectedLimbs)
                    if (m != null && !res.Contains(m)) res.Add(m);
            return res;
        }

        // Присоединение: те же связи, что игра рвёт при отрыве (сустав, списки соседей, узел, кровоток).
        public static void Connect(LimbBehaviour l, LimbLink k)
        {
            LimbBehaviour parent = k.Parent;
            PersonBehaviour person = l.Person;
            l.IsDismembered = false;
            GoreStringBehaviour gore = l.GetComponent<GoreStringBehaviour>();
            if (gore != null) { gore.DestroyJoint(); gore.Other = FxRunner.Rb(parent); }

            CirculationBehaviour c = l.CirculationBehaviour;
            c.Source = parent.CirculationBehaviour;
            parent.CirculationBehaviour.PushesTo = AddUnique(parent.CirculationBehaviour.PushesTo, c);
            l.NodeBehaviour.Connections = AddUnique(l.NodeBehaviour.Connections, parent.NodeBehaviour);
            parent.NodeBehaviour.Connections = AddUnique(parent.NodeBehaviour.Connections, l.NodeBehaviour);
            if (!l.ConnectedLimbs.Contains(parent)) l.ConnectedLimbs.Add(parent);
            if (!parent.ConnectedLimbs.Contains(l)) parent.ConnectedLimbs.Add(l);
            l.SkinMaterialHandler.adjacentLimbs = AddUnique(l.SkinMaterialHandler.adjacentLimbs, parent.SkinMaterialHandler);
            parent.SkinMaterialHandler.adjacentLimbs = AddUnique(parent.SkinMaterialHandler.adjacentLimbs, l.SkinMaterialHandler);
            c.IsDisconnected = false;
            if (!l.HasBrain && l.NearestLimbToBrain == null) l.NearestLimbToBrain = parent;

            HingeJoint2D j = l.gameObject.AddComponent<HingeJoint2D>();
            j.anchor = k.Anchor;
            j.connectedBody = FxRunner.Rb(parent);
            j.autoConfigureConnectedAnchor = true;
            j.enableCollision = k.CollideConnected;
            j.useLimits = k.UseLimits;
            if (k.UseLimits)
            {
                JointAngleLimits2D lim = new JointAngleLimits2D();
                lim.min = k.Limits.x; lim.max = k.Limits.y;
                j.limits = lim;
                l.OriginalJointLimits = k.Limits;
            }
            l.Joint = j;
            l.HasJoint = true;
            l.SetupJoint();
            l.HealBone();
            c.HealBleeding();
        }
    }
}
