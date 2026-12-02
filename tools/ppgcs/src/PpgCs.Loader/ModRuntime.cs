using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PpgCs.Shared;

namespace PpgCs.Loader
{
    internal sealed class LoadedMod
    {
        public ApprovalRecord Record;
        public ApprovalInfo Info;
        public Assembly Assembly;
        public Type Entry;
        public object MetaData;
        public object ModInfo;
        public bool OnLoadDone;
    }

    internal sealed class ModRuntime
    {
        public static readonly ModRuntime Instance = new ModRuntime();
        private readonly Dictionary<string, LoadedMod> cache = new Dictionary<string, LoadedMod>();

        private static string ModsRoot => Path.Combine(Directory.GetCurrentDirectory(), "CSharpMods");

        public void OnCatalogPopulated(object catalog)
        {
            string root = ModsRoot;
            string approvals = Path.Combine(root, "approvals");
            if (!Directory.Exists(approvals)) return; // nothing was ever approved: do nothing, silently
            if (File.Exists(Path.Combine(root, "DISABLED")))
            {
                Log.Warn("CSharpMods\\DISABLED exists: C# mod loading is switched off.");
                return;
            }

            GameApi api;
            try { api = GameApi.Resolve(catalog); }
            catch (Exception e)
            {
                Log.Error("The game assembly does not match the expected API; no mods loaded: " + e.Message);
                return;
            }

            api.ResetForReload();
            var active = new List<LoadedMod>();
            foreach (string file in Directory.GetFiles(approvals, "*.approval"))
            {
                try
                {
                    LoadedMod mod = Prepare(api, file, root);
                    if (mod != null) active.Add(mod);
                }
                catch (Exception e)
                {
                    Log.Error("Skipped '" + Path.GetFileName(file) + "': " + e.Message);
                }
            }

            foreach (LoadedMod mod in active)
            {
                if (!mod.OnLoadDone)
                {
                    mod.OnLoadDone = true;
                    Run(api, mod, "OnLoad", required: false);
                }
                Run(api, mod, "Main", required: true);
            }

            ApplyModifications(api, catalog, active);
            StartBackgroundScripts(api);
        }

        private LoadedMod Prepare(GameApi api, string approvalFile, string root)
        {
            ApprovalRecord rec = ApprovalRecord.Parse(File.ReadAllText(approvalFile));
            if (Path.GetFileNameWithoutExtension(approvalFile) != rec.Id) throw new InvalidDataException("approval file name does not match its id");

            string dllPath = Path.Combine(root, "approved", rec.Id + ".dll");
            byte[] bytes = File.ReadAllBytes(dllPath);
            string actual = Hashing.Sha256Hex(bytes);
            if (actual != rec.DllSha256) throw new InvalidDataException("compiled DLL does not match the approved hash (modified after approval); re-run 'ppgcs approve'");

            string sourceNow = Hashing.SourceHash(rec.SourceDir, rec.Scripts);
            if (sourceNow != rec.SourceSha256) throw new InvalidDataException("source files changed since approval; re-run 'ppgcs approve'");

            LoadedMod mod;
            if (!cache.TryGetValue(rec.Id, out mod) || mod.Record.DllSha256 != rec.DllSha256)
            {
                var info = new ApprovalInfo
                {
                    Id = rec.Id, Name = rec.Name, Author = rec.Author, ModVersion = rec.ModVersion, GameVersion = rec.GameVersion,
                    EntryPoint = rec.EntryPoint, SourceDir = rec.SourceDir, Scripts = rec.Scripts
                };
                Assembly asm = Assembly.Load(bytes);
                Type entry = asm.GetType(rec.EntryPoint, false) ?? throw new InvalidDataException("entry point type '" + rec.EntryPoint + "' not found");
                mod = new LoadedMod
                {
                    Record = rec, Info = info, Assembly = asm, Entry = entry,
                    MetaData = api.NewMetaData(info, Path.Combine(rec.SourceDir, "mod.json")),
                    ModInfo = api.NewModInfo(info)
                };
                cache[rec.Id] = mod;
                Log.Info("Loaded approved mod '" + rec.Name + "' (" + rec.Id + ") dll sha256 " + rec.DllSha256);
            }
            return mod;
        }

        private static void Run(GameApi api, LoadedMod mod, string method, bool required)
        {
            MethodInfo m = mod.Entry.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (m == null)
            {
                if (required) Log.Error("'" + mod.Info.Name + "': static " + method + "() not found on " + mod.Info.EntryPoint);
                return;
            }
            api.EnterMod(mod.MetaData);
            try { m.Invoke(null, null); Log.Info("'" + mod.Info.Name + "': " + method + " finished"); }
            catch (TargetInvocationException e) { Log.Error("'" + mod.Info.Name + "': " + method + " threw: " + e.InnerException); }
            catch (Exception e) { Log.Error("'" + mod.Info.Name + "': " + method + " failed: " + e); }
            finally { api.ExitMod(); }
        }

        private static void ApplyModifications(GameApi api, object catalog, List<LoadedMod> active)
        {
            var infoByMeta = new Dictionary<object, LoadedMod>(ReferenceEqualityComparer.Instance);
            foreach (LoadedMod m in active) infoByMeta[m.MetaData] = m;

            var pending = new List<DictionaryEntry>();
            foreach (DictionaryEntry e in (IDictionary)api.ModificationsField.GetValue(null)) pending.Add(e);
            foreach (DictionaryEntry e in pending)
            {
                LoadedMod owner;
                if (e.Value == null || !infoByMeta.TryGetValue(e.Value, out owner)) { Log.Warn("Modification without an approved owner was ignored"); continue; }
                try
                {
                    object original = api.OriginalItem.GetValue(e.Key);
                    if (original == null) { Log.Warn("'" + owner.Info.Name + "': modification without OriginalItem ignored"); continue; }
                    api.WrapSpawnDelegates(e.Key, owner.MetaData);
                    api.ApplyModification.Invoke(catalog, new[] { e.Key, owner.ModInfo, original });
                }
                catch (TargetInvocationException ex) { Log.Error("'" + owner.Info.Name + "': applying a modification failed: " + ex.InnerException); }
                catch (Exception ex) { Log.Error("'" + owner.Info.Name + "': applying a modification failed: " + ex); }
            }
        }

        private static void StartBackgroundScripts(GameApi api)
        {
            var scripts = (IList)api.BackgroundScriptsField.GetValue(null);
            if (scripts.Count == 0) return;
            try
            {
                MethodInfo add = api.GameObject.GetMethod("AddComponent", new[] { typeof(Type) });
                object go = Activator.CreateInstance(api.GameObject, new object[] { "PpgCs background mod scripts" });
                foreach (object t in scripts) add.Invoke(go, new[] { t });
            }
            catch (Exception e) { Log.Error("Starting background mod scripts failed: " + (e.InnerException ?? e)); }
        }
    }

    internal sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
        public new bool Equals(object x, object y) => ReferenceEquals(x, y);
        public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
    }
}
