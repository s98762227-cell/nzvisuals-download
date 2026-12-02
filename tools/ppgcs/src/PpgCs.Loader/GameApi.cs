using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace PpgCs.Loader
{
    /// <summary>Reflection bindings to the (internal) legacy mod API of the game assembly. Resolved by name; any mismatch disables loading.</summary>
    internal sealed class GameApi
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        public Assembly Game;
        public Type ModMetaData, LuaModInfo, ModAPI, ModificationManager, GameObject;
        public FieldInfo MetaDataIsValid;
        public PropertyInfo Metadata;
        public MethodInfo ClearEvents, ApplyModification;
        public FieldInfo ModificationsField, BackgroundScriptsField;
        public FieldInfo OriginalItem, BeforeSpawn, AfterSpawn;

        public static GameApi Resolve(object catalog)
        {
            var api = new GameApi { Game = catalog.GetType().Assembly };
            Assembly g = api.Game;
            api.ModMetaData = Need(g, "ModMetaData");
            api.LuaModInfo = Need(g, "LuaModInfo");
            api.ModAPI = Need(g, "ModAPI");
            api.ModificationManager = Need(g, "ModificationManager");
            Type spawnableMod = Need(g, "SpawnableModification");
            api.GameObject = TypeFinder.Find("UnityEngine.GameObject") ?? throw new MissingMemberException("UnityEngine.GameObject");
            api.MetaDataIsValid = api.ModAPI.GetField("metaDataIsValid", All) ?? throw new MissingMemberException("ModAPI.metaDataIsValid");
            api.Metadata = api.ModAPI.GetProperty("Metadata", All) ?? throw new MissingMemberException("ModAPI.Metadata");
            if (api.Metadata.GetSetMethod(true) == null) throw new MissingMemberException("ModAPI.Metadata setter");
            api.ClearEvents = api.ModAPI.GetMethod("ClearEvents", All) ?? throw new MissingMemberException("ModAPI.ClearEvents");
            api.ModificationsField = api.ModificationManager.GetField("Modifications", All) ?? throw new MissingMemberException("ModificationManager.Modifications");
            api.BackgroundScriptsField = api.ModificationManager.GetField("BackgroundScripts", All) ?? throw new MissingMemberException("ModificationManager.BackgroundScripts");
            api.ApplyModification = catalog.GetType().GetMethod("ApplyModification", All) ?? throw new MissingMemberException("CatalogBehaviour.ApplyModification");
            if (api.ApplyModification.GetParameters().Length != 3) throw new MissingMemberException("CatalogBehaviour.ApplyModification(3 parameters)");
            api.OriginalItem = spawnableMod.GetField("OriginalItem") ?? throw new MissingMemberException("SpawnableModification.OriginalItem");
            api.BeforeSpawn = spawnableMod.GetField("BeforeSpawn") ?? throw new MissingMemberException("SpawnableModification.BeforeSpawn");
            api.AfterSpawn = spawnableMod.GetField("AfterSpawn") ?? throw new MissingMemberException("SpawnableModification.AfterSpawn");
            return api;
        }

        private static Type Need(Assembly a, string name) => a.GetType(name, false) ?? throw new MissingMemberException(name);

        /// <summary>Same per-load reset the legacy loader did before running every mod's Main.</summary>
        public void ResetForReload()
        {
            ClearEvents.Invoke(null, null);
            ((IDictionary)ModificationsField.GetValue(null)).Clear();
            ((IList)BackgroundScriptsField.GetValue(null)).Clear();
        }

        public void EnterMod(object metaData)
        {
            Metadata.GetSetMethod(true).Invoke(null, new[] { metaData });
            MetaDataIsValid.SetValue(null, true);
        }

        public void ExitMod() => MetaDataIsValid.SetValue(null, false);

        public object NewMetaData(ApprovalInfo a, string metaPath)
        {
            object m = Activator.CreateInstance(ModMetaData);
            Set(m, "Name", a.Name); Set(m, "Author", a.Author); Set(m, "EntryPoint", a.EntryPoint);
            Set(m, "ModVersion", a.ModVersion); Set(m, "GameVersion", a.GameVersion);
            Set(m, "MetaLocation", a.SourceDir); Set(m, "MetaPath", metaPath);
            Set(m, "Scripts", a.Scripts); Set(m, "Active", true); Set(m, "AssemblyName", "ppgcs_" + a.Id);
            return m;
        }

        public object NewModInfo(ApprovalInfo a)
        {
            object m = Activator.CreateInstance(LuaModInfo);
            SetProp(m, "Name", a.Name); SetProp(m, "Identifier", "ppgcs." + a.Id);
            SetProp(m, "Version", a.ModVersion); SetProp(m, "GameVersion", a.GameVersion);
            SetProp(m, "Authors", new[] { a.Author });
            SetProp(m, "Summary", "Local C# mod loaded by PpgCs (experimental, not sandboxed)");
            SetProp(m, "Dependencies", new string[0]); SetProp(m, "LoadBefore", new string[0]); SetProp(m, "LoadAfter", new string[0]);
            return m;
        }

        private static void Set(object o, string field, object v)
        {
            FieldInfo f = o.GetType().GetField(field, All) ?? throw new MissingMemberException(o.GetType().Name + "." + field);
            f.SetValue(o, v);
        }

        private static void SetProp(object o, string prop, object v)
        {
            PropertyInfo p = o.GetType().GetProperty(prop, All) ?? throw new MissingMemberException(o.GetType().Name + "." + prop);
            p.GetSetMethod(true).Invoke(o, new[] { v });
        }

        /// <summary>Wraps BeforeSpawn/AfterSpawn so ModAPI.Metadata is valid while mod code runs inside them (as the legacy loader did).</summary>
        public void WrapSpawnDelegates(object itemMod, object metaData)
        {
            foreach (FieldInfo f in new[] { BeforeSpawn, AfterSpawn })
            {
                object inner = f.GetValue(itemMod);
                if (inner == null) continue;
                MethodInfo wrap = typeof(GameApi).GetMethod(nameof(Wrap), BindingFlags.NonPublic | BindingFlags.Instance).MakeGenericMethod(GameObject);
                f.SetValue(itemMod, wrap.Invoke(this, new[] { inner, metaData }));
            }
        }

        private Action<T> Wrap<T>(Action<T> inner, object metaData)
        {
            return arg =>
            {
                EnterMod(metaData);
                try { inner(arg); } finally { ExitMod(); }
            };
        }
    }

    internal sealed class ApprovalInfo
    {
        public string Id, Name, Author, ModVersion, GameVersion, EntryPoint, SourceDir;
        public string[] Scripts;
    }
}
