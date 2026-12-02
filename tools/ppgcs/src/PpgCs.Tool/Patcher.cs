using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using PpgCs.Shared;

namespace PpgCs.Tool
{
    public sealed class RequiredMember
    {
        public string Type, Kind, Name, Signature;
        public RequiredMember(string type, string kind, string name, string signature = null) { Type = type; Kind = kind; Name = name; Signature = signature; }
    }

    /// <summary>Everything the patcher insists on before touching a game DLL. Anything else is refused.</summary>
    public sealed class PatchProfile
    {
        public string Name;
        public string OriginalSha256;
        public string HookType = "CatalogBehaviour";
        public string HookMethod = "Populate";
        public string HookIlFingerprint;
        public List<RequiredMember> Required = new List<RequiredMember>();

        /// <summary>People Playground 1.28.61 (user-supplied Assembly-CSharp.dll, 1193472 bytes).</summary>
        public static PatchProfile PeoplePlayground_1_28_61()
        {
            var p = new PatchProfile
            {
                Name = "People Playground 1.28.61",
                OriginalSha256 = "b8483ba2824a98cebc348d4515ab3b43e0773503df9bdb3c3c03133f184951eb",
                HookIlFingerprint = "fc3b5b9e9b8c46758382a5f9704713b553240fe20bd7771a4f94cbd8a26b44e9",
            };
            p.AddCommonRequirements();
            return p;
        }

        public void AddCommonRequirements()
        {
            Required.AddRange(new[]
            {
                new RequiredMember("CatalogBehaviour", "method", "Populate", "System.Void CatalogBehaviour::Populate()"),
                new RequiredMember("CatalogBehaviour", "method", "ApplyModification", "System.Void CatalogBehaviour::ApplyModification(SpawnableModification,IModInfo,SpawnableAsset)"),
                new RequiredMember("ModAPI", "field", "metaDataIsValid", "System.Boolean"),
                new RequiredMember("ModAPI", "property", "Metadata", "ModMetaData"),
                new RequiredMember("ModAPI", "method", "ClearEvents", "System.Void ModAPI::ClearEvents()"),
                new RequiredMember("ModificationManager", "field", "Modifications", "System.Collections.Generic.Dictionary`2<SpawnableModification,ModMetaData>"),
                new RequiredMember("ModificationManager", "field", "BackgroundScripts", "System.Collections.Generic.List`1<System.Type>"),
                new RequiredMember("SpawnableModification", "field", "OriginalItem", "SpawnableAsset"),
                new RequiredMember("SpawnableModification", "field", "BeforeSpawn", "System.Action`1<UnityEngine.GameObject>"),
                new RequiredMember("SpawnableModification", "field", "AfterSpawn", "System.Action`1<UnityEngine.GameObject>"),
                new RequiredMember("ModMetaData", "field", "Name", "System.String"),
                new RequiredMember("ModMetaData", "field", "Author", "System.String"),
                new RequiredMember("ModMetaData", "field", "EntryPoint", "System.String"),
                new RequiredMember("ModMetaData", "field", "ModVersion", "System.String"),
                new RequiredMember("ModMetaData", "field", "GameVersion", "System.String"),
                new RequiredMember("ModMetaData", "field", "MetaLocation", "System.String"),
                new RequiredMember("ModMetaData", "field", "MetaPath", "System.String"),
                new RequiredMember("ModMetaData", "field", "Scripts", "System.String[]"),
                new RequiredMember("ModMetaData", "field", "Active", "System.Boolean"),
                new RequiredMember("ModMetaData", "field", "AssemblyName", "System.String"),
                new RequiredMember("LuaModInfo", "property", "Name", "System.String"),
                new RequiredMember("LuaModInfo", "property", "Identifier", "System.String"),
                new RequiredMember("LuaModInfo", "property", "Version", "System.String"),
                new RequiredMember("LuaModInfo", "property", "GameVersion", "System.String"),
                new RequiredMember("LuaModInfo", "property", "Authors", "System.String[]"),
                new RequiredMember("LuaModInfo", "property", "Summary", "System.String"),
                new RequiredMember("LuaModInfo", "property", "Dependencies", "System.String[]"),
                new RequiredMember("LuaModInfo", "property", "LoadBefore", "System.String[]"),
                new RequiredMember("LuaModInfo", "property", "LoadAfter", "System.String[]"),
            });
        }
    }

    public enum InstallState { Original, PatchedByUs, Unknown }

    public sealed class PatchException : Exception { public PatchException(string m) : base(m) { } }

    public sealed class Patcher
    {
        public const string LoaderFile = "PpgCs.Loader.dll";
        public const string TargetFile = "Assembly-CSharp.dll";
        public const string BackupDirName = "ppgcs-backup";
        public const string RecordFile = "ppgcs-install.txt";
        private const string TempSuffix = ".ppgcs-tmp";

        private readonly PatchProfile profile;
        private readonly string managedDir;
        private readonly string loaderSource;
        private readonly Action<string> log;

        /// <summary>Test-only fault injection: called with a stage name; may throw to simulate a crash.</summary>
        public Action<string> Fault = _ => { };

        /// <summary>TEST ONLY: when Unity assemblies are absent, treat unresolvable types as int enums so the patch can be written to a private copy. Never used by the CLI.</summary>
        public bool LenientResolveForTests;

        private sealed class LenientResolver : MetadataResolver
        {
            public ModuleDefinition module;
            public LenientResolver(IAssemblyResolver r) : base(r) { }
            public override TypeDefinition Resolve(TypeReference type)
            {
                try { return base.Resolve(type); }
                catch (AssemblyResolutionException)
                {
                    var td = new TypeDefinition(type.Namespace, type.Name, TypeAttributes.Public | TypeAttributes.Sealed,
                        new TypeReference("System", "Enum", module, module.TypeSystem.CoreLibrary));
                    td.Fields.Add(new FieldDefinition("value__", FieldAttributes.Public | FieldAttributes.SpecialName | FieldAttributes.RTSpecialName, module.TypeSystem.Int32));
                    return td;
                }
            }
        }

        public Patcher(PatchProfile profile, string managedDir, string loaderSource, Action<string> log)
        {
            this.profile = profile; this.managedDir = managedDir; this.loaderSource = loaderSource; this.log = log ?? (_ => { });
        }

        private string Target => Path.Combine(managedDir, TargetFile);
        private string BackupDir => Path.Combine(managedDir, BackupDirName);
        private string BackupFile => Path.Combine(BackupDir, TargetFile + "." + profile.OriginalSha256.Substring(0, 12) + ".bak");
        private string Record => Path.Combine(managedDir, RecordFile);
        private string LoaderTarget => Path.Combine(managedDir, LoaderFile);

        // ---------------------------------------------------------------- inspection

        public InstallState GetState(out string currentSha)
        {
            if (!File.Exists(Target)) throw new PatchException("Не найден " + Target);
            currentSha = Hashing.Sha256File(Target);
            if (currentSha == profile.OriginalSha256) return InstallState.Original;
            string recorded = ReadRecordedPatchedSha();
            if (recorded != null && recorded == currentSha && HasOurHook(Target)) return InstallState.PatchedByUs;
            return InstallState.Unknown;
        }

        private string ReadRecordedPatchedSha()
        {
            if (!File.Exists(Record)) return null;
            foreach (string line in File.ReadAllLines(Record))
                if (line.StartsWith("patchedSha256=")) return line.Substring("patchedSha256=".Length).Trim();
            return null;
        }

        /// <summary>Structural check of the original assembly: required members exist with the expected signatures and the hook method matches the fingerprint.</summary>
        public void VerifyStructure(ModuleDefinition module)
        {
            var problems = new List<string>();
            foreach (RequiredMember r in profile.Required)
            {
                TypeDefinition t = module.GetType(r.Type);
                if (t == null) { problems.Add("нет типа " + r.Type); continue; }
                string actual = null;
                switch (r.Kind)
                {
                    case "method": actual = t.Methods.FirstOrDefault(m => m.Name == r.Name)?.FullName; break;
                    case "field": actual = t.Fields.FirstOrDefault(f => f.Name == r.Name)?.FieldType.FullName; break;
                    case "property": actual = t.Properties.FirstOrDefault(p => p.Name == r.Name)?.PropertyType.FullName; break;
                }
                if (actual == null) problems.Add("нет члена " + r.Type + "." + r.Name);
                else if (r.Signature != null && Normalize(actual) != Normalize(r.Signature)) problems.Add(r.Type + "." + r.Name + ": ожидалось " + r.Signature + ", найдено " + actual);
            }
            MethodDefinition hook = FindHookMethod(module);
            if (hook == null) problems.Add("нет метода " + profile.HookType + "." + profile.HookMethod);
            else
            {
                if (!hook.HasBody) problems.Add("у хук-метода нет тела");
                else
                {
                    string fp = IlFingerprint(hook);
                    if (fp != profile.HookIlFingerprint) problems.Add("IL хук-метода не совпадает с ожидаемым (" + fp + ")");
                    int rets = hook.Body.Instructions.Count(i => i.OpCode == OpCodes.Ret);
                    if (rets != 1 || hook.Body.Instructions.Last().OpCode != OpCodes.Ret) problems.Add("хук-метод должен иметь ровно один ret в конце");
                }
            }
            if (problems.Count > 0) throw new PatchException("Структура Assembly-CSharp.dll не совпадает с проверенной:\n  - " + string.Join("\n  - ", problems));
        }

        private static string Normalize(string s) => s.Replace(" ", "");

        private MethodDefinition FindHookMethod(ModuleDefinition module)
            => module.GetType(profile.HookType)?.Methods.FirstOrDefault(m => m.Name == profile.HookMethod && !m.HasParameters);

        public static string IlFingerprint(MethodDefinition m)
        {
            var sb = new StringBuilder();
            foreach (Instruction i in m.Body.Instructions)
            {
                sb.Append(i.OpCode.Name).Append(' ');
                switch (i.Operand)
                {
                    case null: break;
                    case Instruction t: sb.Append("->").Append(t.Offset); break;
                    case Instruction[] ts: sb.Append(string.Join(",", ts.Select(t => t.Offset))); break;
                    case MemberReference mr: sb.Append(mr.FullName); break;
                    case string s: sb.Append('"').Append(s).Append('"'); break;
                    default: sb.Append(Convert.ToString(i.Operand, System.Globalization.CultureInfo.InvariantCulture)); break;
                }
                sb.Append('\n');
            }
            using (var sha = SHA256.Create()) return Hashing.ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        private bool HasOurHook(string path)
        {
            using (ModuleDefinition mod = ModuleDefinition.ReadModule(path))
            {
                MethodDefinition hook = FindHookMethod(mod);
                if (hook == null || !hook.HasBody) return false;
                var ins = hook.Body.Instructions;
                if (ins.Count < 3) return false;
                Instruction call = ins[ins.Count - 2];
                return call.OpCode == OpCodes.Call && call.Operand is MethodReference mr
                    && mr.DeclaringType.FullName == "PpgCs.Loader.Hooks" && mr.Name == "AfterPopulate";
            }
        }

        // ---------------------------------------------------------------- install

        public string Install()
        {
            if (!File.Exists(loaderSource)) throw new PatchException("Не найден " + loaderSource);
            string cur;
            InstallState state = GetState(out cur);
            if (state == InstallState.Unknown)
                throw new PatchException("Assembly-CSharp.dll имеет неизвестный SHA256 (" + cur + "), это не " + profile.Name + " и не наш патч. Ничего не изменено.");

            if (state == InstallState.PatchedByUs)
            {
                CopyLoader();
                log("Уже установлено (SHA256 патча совпадает с записью). Загрузчик обновлён/проверен, игровая DLL не менялась.");
                return "already-installed";
            }

            // Original: verify structure on a read-only open before anything is written.
            using (ModuleDefinition probe = ModuleDefinition.ReadModule(Target)) VerifyStructure(probe);

            EnsureBackup();
            Fault("after-backup");

            string tmp = Target + TempSuffix;
            try
            {
                CopyLoader();
                Fault("after-loader-copy");
                WritePatched(tmp);
                Fault("after-temp-write");
                string patchedSha = Hashing.Sha256File(tmp);
                using (ModuleDefinition check = ModuleDefinition.ReadModule(tmp)) { if (!HasOurHookIn(check)) throw new PatchException("Самопроверка патча не прошла"); }
                if (patchedSha == profile.OriginalSha256) throw new PatchException("Патч не изменил файл (неожиданно)");
                Fault("before-replace");
                File.Move(tmp, Target, overwrite: true);
                Fault("after-replace");
                WriteRecord(patchedSha);
                log("Установлено. SHA256 патча: " + patchedSha);
                return "installed";
            }
            catch
            {
                TryDelete(tmp);
                // If the replace happened but the record failed, put the original back.
                try
                {
                    if (File.Exists(Target) && Hashing.Sha256File(Target) != profile.OriginalSha256 && ReadRecordedPatchedSha() == null)
                        RestoreFromBackup();
                }
                catch { }
                TryDelete(LoaderTarget);
                throw;
            }
        }

        private bool HasOurHookIn(ModuleDefinition m)
        {
            MethodDefinition hook = FindHookMethod(m);
            if (hook == null) return false;
            var ins = hook.Body.Instructions;
            return ins.Count >= 3 && ins[ins.Count - 2].OpCode == OpCodes.Call && ins[ins.Count - 2].Operand is MethodReference mr && mr.Name == "AfterPopulate" && ins[ins.Count - 1].OpCode == OpCodes.Ret;
        }

        private void WritePatched(string tmp)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managedDir);
            var lenient = LenientResolveForTests ? new LenientResolver(resolver) : null;
            var rp = new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Deferred };
            if (lenient != null) rp.MetadataResolver = lenient;
            using (ModuleDefinition module = ModuleDefinition.ReadModule(Target, rp))
            {
                if (lenient != null) lenient.module = module;
                MethodDefinition hook = FindHookMethod(module);
                var loaderRef = new AssemblyNameReference("PpgCs.Loader", new Version(1, 0, 0, 0));
                module.AssemblyReferences.Add(loaderRef);
                var hooksType = new TypeReference("PpgCs.Loader", "Hooks", module, loaderRef);
                var after = new MethodReference("AfterPopulate", module.TypeSystem.Void, hooksType);
                after.Parameters.Add(new ParameterDefinition(module.TypeSystem.Object));
                ILProcessor il = hook.Body.GetILProcessor();
                Instruction ret = hook.Body.Instructions.Last();
                Instruction ldarg = il.Create(OpCodes.Ldarg_0);
                il.InsertBefore(ret, ldarg);
                il.InsertBefore(ret, il.Create(OpCodes.Call, after));
                // Any branch that targeted the old final 'ret' must now run the hook too.
                foreach (Instruction i in hook.Body.Instructions)
                {
                    if (i.Operand == ret) i.Operand = ldarg;
                    else if (i.Operand is Instruction[] ts) for (int k = 0; k < ts.Length; k++) if (ts[k] == ret) ts[k] = ldarg;
                }
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    module.Write(fs);
                    fs.Flush(true);
                }
            }
        }

        private void EnsureBackup()
        {
            Directory.CreateDirectory(BackupDir);
            if (File.Exists(BackupFile))
            {
                if (Hashing.Sha256File(BackupFile) != profile.OriginalSha256)
                    throw new PatchException("Резервная копия " + BackupFile + " существует, но её SHA256 не совпадает с оригиналом. Не перезаписываю; разберитесь вручную.");
                log("Резервная копия уже есть и проверена: " + BackupFile);
                return;
            }
            string tmp = BackupFile + TempSuffix;
            File.Copy(Target, tmp, overwrite: true);
            if (Hashing.Sha256File(tmp) != profile.OriginalSha256) { TryDelete(tmp); throw new PatchException("Копия для бэкапа не совпала по SHA256"); }
            File.Move(tmp, BackupFile);
            File.SetAttributes(BackupFile, File.GetAttributes(BackupFile) | FileAttributes.ReadOnly);
            File.WriteAllText(BackupFile + ".sha256", profile.OriginalSha256 + "\n");
            log("Резервная копия: " + BackupFile);
        }

        private void CopyLoader()
        {
            if (File.Exists(LoaderTarget) && Hashing.Sha256File(LoaderTarget) == Hashing.Sha256File(loaderSource)) return;
            string tmp = LoaderTarget + TempSuffix;
            File.Copy(loaderSource, tmp, overwrite: true);
            File.Move(tmp, LoaderTarget, overwrite: true);
        }

        private void WriteRecord(string patchedSha)
        {
            string tmp = Record + TempSuffix;
            File.WriteAllText(tmp, "profile=" + profile.Name + "\noriginalSha256=" + profile.OriginalSha256 + "\npatchedSha256=" + patchedSha + "\nloaderSha256=" + Hashing.Sha256File(LoaderTarget) + "\ninstalledUtc=" + DateTime.UtcNow.ToString("o") + "\n");
            File.Move(tmp, Record, overwrite: true);
        }

        // ---------------------------------------------------------------- rollback

        public string Rollback()
        {
            string cur;
            InstallState state = GetState(out cur);
            if (state == InstallState.Original)
            {
                TryDelete(LoaderTarget); TryDelete(Record);
                log("Игровая DLL уже оригинальная; откатывать нечего.");
                return "already-original";
            }
            if (state == InstallState.Unknown && !File.Exists(BackupFile))
                throw new PatchException("DLL не оригинальная и не наш патч, резервной копии нет. Ничего не изменено. Используйте проверку файлов Steam.");
            RestoreFromBackup();
            TryDelete(LoaderTarget); TryDelete(Record);
            log("Откат выполнен. SHA256 = " + Hashing.Sha256File(Target));
            return "rolled-back";
        }

        private void RestoreFromBackup()
        {
            if (!File.Exists(BackupFile)) throw new PatchException("Нет резервной копии: " + BackupFile);
            if (Hashing.Sha256File(BackupFile) != profile.OriginalSha256)
                throw new PatchException("Резервная копия повреждена (SHA256 не совпадает с оригиналом). Откат отменён, файлы не тронуты. Используйте проверку файлов Steam.");
            string tmp = Target + TempSuffix;
            File.Copy(BackupFile, tmp, overwrite: true);
            File.SetAttributes(tmp, FileAttributes.Normal);
            if (Hashing.Sha256File(tmp) != profile.OriginalSha256) { TryDelete(tmp); throw new PatchException("Копия при откате не совпала по SHA256"); }
            File.Move(tmp, Target, overwrite: true);
        }

        private static void TryDelete(string p) { try { if (File.Exists(p)) File.Delete(p); } catch { } }
    }
}
