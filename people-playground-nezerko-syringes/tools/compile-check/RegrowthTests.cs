// Поведенческий тест возвращения конечностей против НАШИХ заглушек (Stubs.cs, формы членов сверены с метаданными
// присланной Assembly-CSharp.dll (версия в метаданных не указана)). Это не запуск в игре: физика, ссылки на частичные объекты Unity и визуальное состояние не проверяются.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Mod;

public static class RegrowthTests
{
    static int checks;
    static void Check(bool ok, string what) { checks++; if (!ok) { Console.WriteLine("FAIL: " + what); Environment.Exit(1); } }

    class Body { public PersonBehaviour P; public GameObject Root; public Dictionary<string, LimbBehaviour> L = new Dictionary<string, LimbBehaviour>(); }
    static readonly string[] Names = { "Torso", "UpperArm", "LowerArm", "Hand" };
    static readonly string[] Parent = { null, "Torso", "UpperArm", "LowerArm" };
    static readonly Vector2[] Pos = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(2.2f, 0.3f), new Vector2(3.1f, 0.4f) };
    static readonly float[] Rot = { 0f, 10f, 25f, 40f };

    static Body Build(Vector2 origin, SpawnableAsset template)
    {
        Body b = new Body(); b.Root = new GameObject(); b.P = b.Root.AddComponent<PersonBehaviour>();
        SerialiseInstructions si = b.Root.AddComponent<SerialiseInstructions>(); si.OriginalSpawnableAsset = template;
        for (int i = 0; i < Names.Length; i++)
        {
            GameObject go = new GameObject(); b.Root.AddChild(go);
            LimbBehaviour l = LimbBehaviour.Make(b.P, Names[i], go); b.P.LimbsList.Add(l); b.L[Names[i]] = l;
            go.transform.position = new Vector3(origin.x + Pos[i].x, origin.y + Pos[i].y, 0); go.transform.rotZ = Rot[i];
            go.AddComponent<Collider2D>(); go.AddComponent<SpriteRenderer>();
        }
        for (int i = 1; i < Names.Length; i++)
        {
            LimbBehaviour l = b.L[Names[i]], p = b.L[Parent[i]];
            HingeJoint2D j = l.gameObject.AddComponent<HingeJoint2D>(); j.anchor = new Vector2(0.1f * i, 0.2f); j.connectedBody = p.PhysicalBehaviour.rigidbody;
            j.useLimits = true; j.limits = new JointAngleLimits2D { min = -30f * i, max = 60f }; j.enableCollision = false;
            l.Joint = j; l.HasJoint = true; l.OriginalJointLimits = new Vector2(j.limits.min, j.limits.max); l.BreakingThreshold = 1f;
            l.ConnectedLimbs.Add(p); p.ConnectedLimbs.Add(l);
            l.NodeBehaviour.TestLink(p.NodeBehaviour);
            l.SkinMaterialHandler.adjacentLimbs = new[] { p.SkinMaterialHandler }; p.SkinMaterialHandler.adjacentLimbs = p.SkinMaterialHandler.adjacentLimbs.Concat(new[] { l.SkinMaterialHandler }).ToArray();
            l.CirculationBehaviour.Source = p.CirculationBehaviour; p.CirculationBehaviour.PushesTo = p.CirculationBehaviour.PushesTo.Concat(new[] { l.CirculationBehaviour }).ToArray();
        }
        return b;
    }

    // Отрыв так, как это делает игра (по декомпилированному LimbBehaviour.OnJointBreak2D / SynchroniseDismemberment).
    static void Sever(Body b, string name)
    {
        LimbBehaviour l = b.L[name]; LimbBehaviour p = b.L[Parent[Array.IndexOf(Names, name)]];
        l.IsDismembered = true; UnityEngine.Object.Destroy(l.Joint); l.Joint = null; l.HasJoint = false;
        l.ConnectedLimbs.Remove(p); p.ConnectedLimbs.Remove(l);
        l.NodeBehaviour.TestUnlink(p.NodeBehaviour); // как игра: обнуляется слот узла; PushesTo и adjacentLimbs не трогаются
    }
    // Разрушение так, как это делает PhysicalBehaviour.Disintegrate: объект прячется, он не уничтожается.
    static void Disintegrate(Body b, string name)
    {
        LimbBehaviour l = b.L[name]; Sever(b, name);
        l.PhysicalBehaviour.isDisintegrated = true; l.BreakingThreshold = 0f; l.CirculationBehaviour.IsDisconnected = true;
        foreach (Collider2D c in l.gameObject.GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
        foreach (Renderer r in l.gameObject.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        l.PhysicalBehaviour.rigidbody.simulated = false; l.gameObject.SetActive(false);
    }
    static List<LimbBehaviour> Sub(LimbBehaviour r) { var res = new List<LimbBehaviour> { r }; for (int i = 0; i < res.Count; i++) foreach (var c in res[i].ConnectedLimbs) if (!res.Contains(c)) res.Add(c); return res; }
    static void Drag(LimbBehaviour l, Vector2 shift, float turn)
    {
        Vector2 pivot = l.transform.position; Quaternion q = Quaternion.Euler(0, 0, turn);
        foreach (LimbBehaviour m in Sub(l))
        { Vector2 rel = (Vector2)m.transform.position - pivot; m.transform.position = pivot + shift + (Vector2)(q * rel); m.transform.rotZ += turn; }
    }

    static MethodInfo fuRun = typeof(FxRunner).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
    static MethodInfo fuReg = typeof(NezerkoRegrowth).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
    static void Tick(PersonBehaviour p, int n)
    {
        for (int i = 0; i < n; i++)
        {
            Time.time += Time.fixedDeltaTime; Time.unscaledTime += Time.fixedDeltaTime;
            foreach (FxRunner r in p.gameObject.GetComponents<FxRunner>()) if (!r.destroyed) fuRun.Invoke(r, null);
            foreach (NezerkoRegrowth g in p.gameObject.GetComponents<NezerkoRegrowth>()) if (!g.destroyed) fuReg.Invoke(g, null);
        }
    }
    static string Id(string name, bool perm) { return (perm ? "NEZERKO PERM " : "NEZERKO ") + (Mod.Catalog.All.FindIndex(x => x.Name == name) + 1).ToString("000"); }
    static void Inject(Body b, string name, bool perm = false) { Liquid.GetLiquid(Id(name, perm)).OnEnterLimb(b.L["Torso"]); }
    static bool Near(Vector2 a, Vector2 c, float e = 0.01f) { return (a - c).magnitude < e; }

    static void CheckAttached(Body b, string name, Dictionary<string, Vector2> pos, Dictionary<string, float> rot, string tag)
    {
        LimbBehaviour l = b.L[name], p = b.L[Parent[Array.IndexOf(Names, name)]]; int i = Array.IndexOf(Names, name);
        Check(l.HasJoint && l.Joint != null && !l.IsDismembered, tag + ": сустав создан, IsDismembered сброшен");
        Check(l.Joint.connectedBody == p.PhysicalBehaviour.rigidbody, tag + ": сустав соединён с родителем");
        Check(Near(l.Joint.anchor, new Vector2(0.1f * i, 0.2f), 1e-4f), tag + ": anchor как был");
        Check(l.Joint.useLimits && Near(new Vector2(l.Joint.limits.min, l.Joint.limits.max), new Vector2(-30f * i, 60f), 1e-4f) && Near(l.OriginalJointLimits, new Vector2(-30f * i, 60f), 1e-4f), tag + ": пределы сустава как были");
        Check(Near(l.transform.position, pos[name], 0.02f) && Mathf.Abs(Mathf.DeltaAngle(l.transform.rotZ, rot[name])) < 1f, tag + ": поза относительно родителя как была " + l.transform.position.x + "," + l.transform.position.y);
        Check(l.ConnectedLimbs.Contains(p) && p.ConnectedLimbs.Contains(l) && l.ConnectedLimbs.Count(x => x == p) == 1 && p.ConnectedLimbs.Count(x => x == l) == 1, tag + ": ConnectedLimbs без дублей");
        Check(l.SkinMaterialHandler.adjacentLimbs.Count(x => x == p.SkinMaterialHandler) == 1 && p.SkinMaterialHandler.adjacentLimbs.Count(x => x == l.SkinMaterialHandler) == 1, tag + ": соседи кожи");
        Check(l.NodeBehaviour.Connections.Count(x => x == p.NodeBehaviour) == 1 && p.NodeBehaviour.Connections.Count(x => x == l.NodeBehaviour) == 1, tag + ": узлы связаны");
        Check(l.CirculationBehaviour.Source == p.CirculationBehaviour && p.CirculationBehaviour.PushesTo.Count(x => x == l.CirculationBehaviour) == 1 && !l.CirculationBehaviour.IsDisconnected, tag + ": кровоток восстановлен");
        Check(l.SetupCalls == 1, tag + ": SetupJoint вызван один раз");
    }

    public static void Run(int sharedChecks)
    {
        checks = 0; Time.time = 1000f; Time.unscaledTime = 1000f; Time.timeScale = 1f;
        // образец (префаб) того же вида, расположенный в другом месте сцены
        Body tpl = Build(new Vector2(500, 500), null); SpawnableAsset asset = new SpawnableAsset { Prefab = tpl.Root };
        Dictionary<string, Vector2> pos = new Dictionary<string, Vector2>(); Dictionary<string, float> rot = new Dictionary<string, float>();

        // ---- 1. После потери, образец из префаба: отделённая (не разрушенная) часть, кисть приделана к ней ----
        Body a = Build(Vector2.zero, asset); foreach (var k in a.L) { pos[k.Key] = k.Value.transform.position; rot[k.Key] = k.Value.transform.rotZ; }
        Vector2 handRel = (Vector2)a.L["Hand"].transform.position - (Vector2)a.L["LowerArm"].transform.position;
        Sever(a, "LowerArm"); Drag(a.L["LowerArm"], new Vector2(20, 20), 90f);
        Vector2 start1 = a.L["LowerArm"].transform.position;
        Inject(a, "Регенерация конечностей");
        Tick(a.P, 10);
        Check(a.L["LowerArm"].IsDismembered && !a.L["LowerArm"].HasJoint, "1: за 10 тиков часть ещё не пришита (плавно, а не телепорт)");
        Check(!Near(a.L["LowerArm"].transform.position, start1, 0.01f) && !Near(a.L["LowerArm"].transform.position, pos["LowerArm"], 0.3f), "1: часть уже поехала, но ещё не на месте");
        Tick(a.P, 700);
        CheckAttached(a, "LowerArm", pos, rot, "1");
        Check(Near((Vector2)a.L["Hand"].transform.position - (Vector2)a.L["LowerArm"].transform.position, handRel, 0.02f), "1: кисть осталась на предплечье при перемещении");
        Check(a.L["UpperArm"].HasJoint && a.L["Hand"].HasJoint && a.L["Torso"].ConnectedLimbs.Count == 1, "1: остальные суставы не тронуты");
        Check(a.L["LowerArm"].gameObject.GetComponent<NezerkoRegrowth>() == null && a.P.gameObject.GetComponent<NezerkoRegrowth>().Reattached == 1, "1: ровно одно присоединение");

        // ---- 2. До потери: память вместо образца (у вида нет образца) ----
        Body c = Build(Vector2.zero, null);
        Inject(c, "Регенерация конечностей"); Tick(c.P, 2);
        Sever(c, "Hand"); Drag(c.L["Hand"], new Vector2(-8, 3), -70f);
        Tick(c.P, 700);
        pos.Clear(); rot.Clear(); Body ref2 = Build(Vector2.zero, null); foreach (var k in ref2.L) { pos[k.Key] = k.Value.transform.position; rot[k.Key] = k.Value.transform.rotZ; }
        CheckAttached(c, "Hand", pos, rot, "2 (до потери, без образца)");

        // ---- 2б. После потери и без образца памяти нет: честно НЕ присоединяется ----
        Body d = Build(Vector2.zero, null); Sever(d, "Hand"); Drag(d.L["Hand"], new Vector2(5, 5), 30f);
        Inject(d, "Регенерация конечностей"); Tick(d.P, 700);
        Check(d.L["Hand"].IsDismembered && !d.L["Hand"].HasJoint && d.L["Hand"].SetupCalls == 0, "2б: без памяти и образца часть не присоединяется и ничего не ломается");

        // ---- 3. Разрушенная (спрятанная) часть: обычный шприц не оживляет, «Ростки» оживляют; родитель раньше потомка ----
        pos.Clear(); rot.Clear(); Body a3 = Build(Vector2.zero, asset); foreach (var k in a3.L) { pos[k.Key] = k.Value.transform.position; rot[k.Key] = k.Value.transform.rotZ; }
        Sever(a3, "Hand"); Disintegrate(a3, "LowerArm");
        Inject(a3, "Регенерация конечностей"); Tick(a3.P, 800);
        LimbBehaviour low = a3.L["LowerArm"];
        Check(low.PhysicalBehaviour.isDisintegrated && !low.gameObject.Active && low.IsDismembered, "3: «Регенерация конечностей» спрятанную часть не возвращает");
        Check(a3.L["Hand"].IsDismembered, "3: кисть не пришита к отсутствующему предплечью");
        Inject(a3, "Ростки"); Tick(a3.P, 100);
        Check(low.gameObject.Active && !low.PhysicalBehaviour.isDisintegrated && low.PhysicalBehaviour.rigidbody.simulated, "3: «Ростки» вернули объект в сцену");
        Check(low.gameObject.GetComponentsInChildren<Collider2D>().All(x => x.enabled) && low.gameObject.GetComponentsInChildren<Renderer>().All(x => x.enabled), "3: коллайдеры и рендереры включены");
        Check(low.BreakingThreshold == 1f, "3: порог разрыва возвращён из образца (Disintegrate его обнуляет)");
        Tick(a3.P, 1200);
        CheckAttached(a3, "LowerArm", pos, rot, "3 предплечье"); CheckAttached(a3, "Hand", pos, rot, "3 кисть");
        Tick(a3.P, 3500);   // эффект «Ростки» (45 с) закончился
        Check(a3.P.gameObject.GetComponents<FxRunner>().Length == 0 || a3.P.gameObject.GetComponents<FxRunner>().All(r => r.destroyed || r.Fx.Name != "Ростки"), "3: эффект закончился");
        Check(low.BreakingThreshold == 1f && low.HasJoint, "3: после окончания эффекта порог не обнулился снова");

        // ---- 4. Постоянный вариант: уколот ДО потери, часть теряется позже и возвращается сама; временный после окончания — нет ----
        pos.Clear(); rot.Clear(); Body a4 = Build(Vector2.zero, asset); foreach (var k in a4.L) { pos[k.Key] = k.Value.transform.position; rot[k.Key] = k.Value.transform.rotZ; }
        Inject(a4, "Отращивание-плюс", true); Tick(a4.P, 3000);   // 60 с без потерь
        Disintegrate(a4, "Hand"); Tick(a4.P, 1200);
        CheckAttached(a4, "Hand", pos, rot, "4 постоянный");
        Body t4 = Build(Vector2.zero, asset); Inject(t4, "Отращивание-плюс"); Tick(t4.P, 3200);   // временный закончился (60 с)
        Check(t4.P.gameObject.GetComponents<FxRunner>().All(r => r.destroyed), "4: временный закончился");
        Sever(t4, "Hand"); Tick(t4.P, 1500);
        Check(t4.L["Hand"].IsDismembered && !t4.L["Hand"].HasJoint, "4: после окончания временного эффекта новые потери не возвращаются");

        // ---- 5. Часть, объект которой уничтожен: не пересоздаётся, ошибок нет ----
        Body e = Build(Vector2.zero, asset); UnityEngine.Object.Destroy(e.L["Hand"]); e.L["Hand"].gameObject.destroyed = true;
        Inject(e, "Ростки"); Tick(e.P, 600);
        Check(e.L["Hand"].destroyed && e.L["Hand"].SetupCalls == 0, "5: уничтоженный объект не пересоздаётся и не вызывает исключений");
        Check(e.L["LowerArm"].HasJoint, "5: остальное тело цело");

        // ---- 6. Идемпотентность: повторные запросы не плодят суставы/дубли ----
        Body f = Build(Vector2.zero, asset); Inject(f, "Ростки"); Inject(f, "Регенерация конечностей"); Inject(f, "Отращивание-плюс"); Tick(f.P, 500);
        Check(f.P.gameObject.GetComponents<NezerkoRegrowth>().Length == 1, "6: один NezerkoRegrowth на человека");
        Check(f.L.Values.All(l => l.gameObject.GetComponents<HingeJoint2D>().Length <= 1), "6: не больше одного сустава на часть");
        Console.WriteLine("OK: тест возвращения конечностей против заглушек пройден: проверок " + checks);
    }
}
