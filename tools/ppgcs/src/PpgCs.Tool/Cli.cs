using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using PpgCs.Shared;

namespace PpgCs.Tool
{
    public sealed class Cli
    {
        private readonly PatchProfile profile;
        private readonly string loaderPath;
        private readonly TextReader input;
        private readonly TextWriter output, error;

        /// <summary>Overridable in tests (the real game provides its references from the Managed folder).</summary>
        public Func<string, IEnumerable<string>> References = ModCompiler.GameReferences;
        public Action<string> PatcherFault;

        public Cli(PatchProfile profile, string loaderPath, TextReader input, TextWriter output, TextWriter error)
        { this.profile = profile; this.loaderPath = loaderPath; this.input = input; this.output = output; this.error = error; }

        private const string Usage = @"ppgcs — экспериментальный локальный загрузчик C#-модов (см. README)

  ppgcs status   [--game <папка игры>]
  ppgcs verify   [--game <папка>]                 только проверить совместимость DLL, ничего не менять
  ppgcs install  [--game <папка>] [--yes]         резервная копия + установка загрузчика
  ppgcs rollback [--game <папка>]                 вернуть оригинальную Assembly-CSharp.dll
  ppgcs review   [--game <папка>] <папка мода>    проверка и компиляция БЕЗ разрешения на запуск
  ppgcs approve  [--game <папка>] <папка мода> [--confirm <id>]   явное разрешение запускать мод
  ppgcs revoke   [--game <папка>] <id мода>
  ppgcs list     [--game <папка>]
  ppgcs disable | enable [--game <папка>]         общий выключатель (файл CSharpMods\DISABLED)";

        public int Run(string[] args)
        {
            try
            {
                var rest = new List<string>(args);
                string game = Take(rest, "--game") ?? Directory.GetCurrentDirectory();
                bool yes = rest.Remove("--yes");
                string confirm = Take(rest, "--confirm");
                if (rest.Count == 0) { output.WriteLine(Usage); return 1; }
                string cmd = rest[0];
                game = Path.GetFullPath(game);
                switch (cmd)
                {
                    case "status": return Status(game);
                    case "verify": return Verify(game);
                    case "install": return Install(game, yes);
                    case "rollback": return Rollback(game);
                    case "review": return Review(game, Arg(rest, 1), approve: false, confirm: null);
                    case "approve": return Review(game, Arg(rest, 1), approve: true, confirm: confirm);
                    case "revoke": return Revoke(game, Arg(rest, 1));
                    case "list": return List(game);
                    case "disable": return Switch(game, disable: true);
                    case "enable": return Switch(game, disable: false);
                    default: output.WriteLine(Usage); return 1;
                }
            }
            catch (PatchException e) { error.WriteLine("ОШИБКА: " + e.Message); return 2; }
            catch (AssemblyResolutionException e) { error.WriteLine("ОШИБКА: не найдена зависимая сборка (" + e.AssemblyReference.Name + ") в Managed. Игра неполная или это не папка игры. Игровая DLL не изменена."); if (Environment.GetEnvironmentVariable("PPGCS_TRACE") == "1") error.WriteLine(e); return 2; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException || e is ArgumentException || e is FileNotFoundException)
            { error.WriteLine("ОШИБКА: " + e.Message); return 2; }
        }

        private static string Arg(List<string> a, int i) => a.Count > i ? a[i] : throw new ArgumentException("Не хватает аргумента. Запустите ppgcs без параметров для справки.");

        private static string Take(List<string> a, string key)
        {
            int i = a.IndexOf(key);
            if (i < 0) return null;
            if (i + 1 >= a.Count) throw new ArgumentException("У " + key + " нет значения");
            string v = a[i + 1]; a.RemoveRange(i, 2); return v;
        }

        // ------------------------------------------------------------------ paths
        private static string Managed(string game) => Path.Combine(game, "People Playground_Data", "Managed");
        private static string ModsRoot(string game) => Path.Combine(game, "CSharpMods");

        private Patcher NewPatcher(string game)
        {
            if (!Directory.Exists(Managed(game))) throw new PatchException("Не найдена папка " + Managed(game) + ". Укажите --game с папкой игры (например D:\\People Playground v1.28.61a).");
            return new Patcher(profile, Managed(game), loaderPath, s => output.WriteLine(s)) { Fault = PatcherFault ?? (_ => { }) };
        }

        // ------------------------------------------------------------------ patching commands
        private int Status(string game)
        {
            Patcher p = NewPatcher(game);
            string sha;
            InstallState s = p.GetState(out sha);
            output.WriteLine("Игровая DLL SHA256: " + sha);
            output.WriteLine("Состояние: " + (s == InstallState.Original ? "оригинал " + profile.Name + " (загрузчик НЕ установлен)" : s == InstallState.PatchedByUs ? "загрузчик установлен" : "НЕИЗВЕСТНАЯ версия — установка отклонится"));
            TamperInfo(game);
            output.WriteLine("Общий выключатель: " + (File.Exists(Path.Combine(ModsRoot(game), "DISABLED")) ? "ВЫКЛЮЧЕНО (DISABLED)" : "включено"));
            return List(game);
        }

        private void TamperInfo(string game)
        {
            string t = Path.Combine(Managed(game), "tcmdh");
            string dll = Path.Combine(Managed(game), Patcher.TargetFile);
            if (!File.Exists(t)) { output.WriteLine("Файл проверки целостности Managed\\tcmdh: не найден (игра сверяет MD5 Assembly-CSharp.dll с ним; инструмент его НЕ трогает)."); return; }
            string md5;
            using (var m = MD5.Create()) using (var fs = File.OpenRead(dll)) md5 = BitConverter.ToString(m.ComputeHash(fs));
            bool match = File.ReadAllText(t).Trim() == md5;
            output.WriteLine("Файл проверки целостности Managed\\tcmdh: " + (match ? "MD5 DLL совпадает" : "MD5 DLL НЕ совпадает") + " (инструмент его не изменяет и не подделывает).");
        }

        private int Verify(string game)
        {
            Patcher p = NewPatcher(game);
            string sha;
            InstallState s = p.GetState(out sha);
            output.WriteLine("SHA256: " + sha);
            if (s == InstallState.Unknown) throw new PatchException("Неизвестная версия Assembly-CSharp.dll: установка невозможна.");
            string source = s == InstallState.Original ? Path.Combine(Managed(game), Patcher.TargetFile) : Path.Combine(Managed(game), Patcher.BackupDirName);
            if (s == InstallState.PatchedByUs) { output.WriteLine("Загрузчик уже установлен; структура проверялась при установке."); return 0; }
            using (ModuleDefinition m = ModuleDefinition.ReadModule(source)) p.VerifyStructure(m);
            output.WriteLine("OK: хеш и структура соответствуют " + profile.Name + ". Игра НЕ запускалась; это статическая проверка.");
            return 0;
        }

        private int Install(string game, bool yes)
        {
            Patcher p = NewPatcher(game);
            output.WriteLine(Warnings.InstallText);
            TamperInfo(game);
            if (!yes)
            {
                output.Write("Для продолжения введите INSTALL: ");
                if ((input.ReadLine() ?? "").Trim() != "INSTALL") { output.WriteLine("Отменено, ничего не изменено."); return 1; }
            }
            string r = p.Install();
            output.WriteLine("Готово: " + r + ". Следующий шаг: ppgcs review / approve для вашего мода.");
            TamperInfo(game);
            return 0;
        }

        private int Rollback(string game)
        {
            string r = NewPatcher(game).Rollback();
            output.WriteLine("Готово: " + r);
            TamperInfo(game);
            return 0;
        }

        // ------------------------------------------------------------------ mods
        private int Review(string game, string modDir, bool approve, string confirm)
        {
            ReviewResult r = ModCompiler.Review(modDir, References(game));
            output.WriteLine("Мод: " + r.Manifest.Name + " (id " + r.Manifest.Id + "), EntryPoint " + r.Manifest.EntryPoint + ", скриптов: " + r.Manifest.Scripts.Length);
            output.WriteLine("SHA256 исходников: " + r.SourceSha256);
            foreach (string w in r.Warnings.Take(5)) output.WriteLine("  предупреждение компилятора: " + w);
            if (r.CompileErrors.Count > 0)
            {
                output.WriteLine("КОМПИЛЯЦИЯ НЕ УДАЛАСЬ:");
                foreach (string e in r.CompileErrors.Take(30)) output.WriteLine("  " + e);
                return 2;
            }
            output.WriteLine("SHA256 DLL: " + r.DllSha256);
            if (r.Findings.Count > 0)
            {
                output.WriteLine("СКАНЕР ЗАПРЕТИЛ МОД (одобрить нельзя, обхода нет):");
                foreach (Finding f in r.Findings.Take(60)) output.WriteLine("  " + f);
                return 2;
            }
            output.WriteLine("Сканер (" + Scanner.Version + "): запрещённых обращений не найдено. Это НЕ гарантия безопасности (см. ниже).");
            if (!approve) { output.WriteLine("Режим review: мод НЕ разрешён и НЕ будет загружен. Для разрешения: ppgcs approve."); return 0; }

            output.WriteLine(Warnings.ApproveText);
            if (confirm == null)
            {
                output.Write("Чтобы разрешить запуск этого мода, введите его id (" + r.Manifest.Id + "): ");
                confirm = (input.ReadLine() ?? "").Trim();
            }
            if (confirm != r.Manifest.Id) { output.WriteLine("Подтверждение не совпало. Мод НЕ разрешён."); return 1; }

            string mods = ModsRoot(game);
            Directory.CreateDirectory(Path.Combine(mods, "approved"));
            Directory.CreateDirectory(Path.Combine(mods, "approvals"));
            var rec = new ApprovalRecord
            {
                Id = r.Manifest.Id, Name = r.Manifest.Name, Author = r.Manifest.Author, ModVersion = r.Manifest.ModVersion,
                GameVersion = r.Manifest.GameVersion, EntryPoint = r.Manifest.EntryPoint, SourceDir = r.ModDir, Scripts = r.Manifest.Scripts,
                DllSha256 = r.DllSha256, SourceSha256 = r.SourceSha256, ScannerVersion = Scanner.Version, ApprovedUtc = DateTime.UtcNow.ToString("o"),
            };
            rec.Validate();
            string dllTarget = Path.Combine(mods, "approved", rec.Id + ".dll");
            AtomicWrite(dllTarget, r.Dll);
            AtomicWrite(Path.Combine(mods, "approvals", rec.Id + ".approval"), System.Text.Encoding.UTF8.GetBytes(rec.Serialize()));
            output.WriteLine("Разрешено: " + rec.Id + ". Загрузчик запустит мод при следующем старте песочницы, если установлен (ppgcs status).");
            return 0;
        }

        private static void AtomicWrite(string path, byte[] data)
        {
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { fs.Write(data, 0, data.Length); fs.Flush(true); }
            File.Move(tmp, path, overwrite: true);
        }

        private int Revoke(string game, string id)
        {
            if (!ApprovalRecord.IdPattern.IsMatch(id)) throw new ArgumentException("Недопустимый id");
            string a = Path.Combine(ModsRoot(game), "approvals", id + ".approval");
            if (!File.Exists(a)) { output.WriteLine("Разрешения с id " + id + " нет."); return 1; }
            File.Delete(a);
            string d = Path.Combine(ModsRoot(game), "approved", id + ".dll");
            if (File.Exists(d)) File.Delete(d);
            output.WriteLine("Разрешение отозвано: " + id);
            return 0;
        }

        private int List(string game)
        {
            string dir = Path.Combine(ModsRoot(game), "approvals");
            if (!Directory.Exists(dir)) { output.WriteLine("Разрешённых модов нет."); return 0; }
            foreach (string f in Directory.GetFiles(dir, "*.approval"))
            {
                try { ApprovalRecord r = ApprovalRecord.Parse(File.ReadAllText(f)); output.WriteLine("  " + r.Id + "  (" + r.Name + ", разрешён " + r.ApprovedUtc + ", DLL " + r.DllSha256.Substring(0, 12) + "…)"); }
                catch (Exception e) { output.WriteLine("  " + Path.GetFileName(f) + ": повреждён (" + e.Message + ") — загрузчик его пропустит"); }
            }
            return 0;
        }

        private int Switch(string game, bool disable)
        {
            string f = Path.Combine(ModsRoot(game), "DISABLED");
            Directory.CreateDirectory(ModsRoot(game));
            if (disable) File.WriteAllText(f, "C# mod loading disabled by user\n"); else if (File.Exists(f)) File.Delete(f);
            output.WriteLine(disable ? "Загрузка C#-модов выключена." : "Загрузка C#-модов включена.");
            return 0;
        }
    }

    internal static class Warnings
    {
        public const string InstallText = @"
=== ВНИМАНИЕ (экспериментально) ===
• Разработчик игры сознательно отключил загрузку C#-модов в 1.28 после инцидента с вредоносными модами. Этот инструмент возвращает её ЛОКАЛЬНО и ТОЛЬКО для модов, которые вы разрешили вручную.
• Будет изменена Assembly-CSharp.dll (добавлен один вызов в загрузчик). Резервная копия: Managed\ppgcs-backup. Откат: ppgcs rollback.
• Игра содержит проверку MD5 этой DLL (Managed\tcmdh). Инструмент её НЕ обходит и файл tcmdh не меняет — игра может считать файлы изменёнными. Результат в игре НЕ проверен.
• Обновление игры или «Проверка целостности файлов» Steam вернёт оригинальную DLL; установку надо повторить.
• Мод в процессе игры получает ВСЕ права игры и вашего пользователя Windows.";

        public const string ApproveText = @"
=== РАЗРЕШЕНИЕ ЗАПУСКА МОДА ===
• Мод будет выполняться внутри процесса игры с правами вашего пользователя. Это НЕ песочница.
• Проверка запрещённых API — лишь защита от очевидных ошибок. Её можно обойти через API самой игры/Unity, и она НЕ равна оригинальной проверке игры.
• Разрешайте только код, который вы прочитали или которому доверяете. Мод привязан к SHA256 исходников и DLL: любое изменение требует нового разрешения.
• Отозвать: ppgcs revoke <id>. Выключить всё: ppgcs disable.";
    }
}
