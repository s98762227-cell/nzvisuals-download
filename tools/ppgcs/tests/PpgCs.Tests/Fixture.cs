using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Mono.Cecil;
using PpgCs.Shared;
using PpgCs.Tool;

namespace PpgCs.Tests
{
    public sealed class GameFixture : IDisposable
    {
        public readonly string Root;
        public readonly string Managed;
        public readonly string Dll;
        public readonly PatchProfile Profile;
        public readonly string LoaderPath = Path.Combine(AppContext.BaseDirectory, "PpgCs.Loader.dll");
        public readonly string OriginalSha;

        public GameFixture(byte[] customDll = null, Action<PatchProfile> tweak = null)
        {
            Root = Path.Combine(Path.GetTempPath(), "ppgcs-test-" + Guid.NewGuid().ToString("N"));
            Managed = Path.Combine(Root, "People Playground_Data", "Managed");
            Directory.CreateDirectory(Managed);
            Dll = Path.Combine(Managed, "Assembly-CSharp.dll");
            File.WriteAllBytes(Dll, customDll ?? File.ReadAllBytes(FindFake()));
            OriginalSha = Hashing.Sha256File(Dll);
            using (var m = ModuleDefinition.ReadModule(Dll))
            {
                var populate = m.GetType("CatalogBehaviour").Methods.First(x => x.Name == "Populate");
                Profile = new PatchProfile { Name = "fake", OriginalSha256 = OriginalSha, HookIlFingerprint = Patcher.IlFingerprint(populate) };
                Profile.AddCommonRequirements();
            }
            tweak?.Invoke(Profile);
        }

        public static string FindFake() => FindBuilt("FakeGame", "Assembly-CSharp.dll", "net472");

        public static string FindBuilt(string project, string file, string tfm)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !Directory.Exists(Path.Combine(dir, "FakeGame"))) dir = Path.GetDirectoryName(dir);
            if (dir == null) throw new FileNotFoundException("tests dir not found");
            string bin = Path.Combine(dir, project, "bin");
            return Directory.GetFiles(bin, file, SearchOption.AllDirectories).First(f => f.Contains(tfm));
        }

        public static string NetFxRefs()
        {
            string nuget = Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
            return Directory.GetDirectories(Path.Combine(nuget, "microsoft.netframework.referenceassemblies.net472"), "v4.7.2", SearchOption.AllDirectories).First();
        }

        public Cli NewCli(string stdin, out StringWriter outw, out StringWriter errw, Action<string> fault = null)
        {
            outw = new StringWriter(); errw = new StringWriter();
            string refs = NetFxRefs();
            var cli = new Cli(Profile, LoaderPath, new StringReader(stdin), outw, errw)
            {
                References = _ => new[] { Path.Combine(refs, "mscorlib.dll"), Path.Combine(refs, "System.dll"), Path.Combine(refs, "System.Core.dll"), Dll }
            };
            cli.PatcherFault = fault;
            return cli;
        }

        public Patcher NewPatcher() => new Patcher(Profile, Managed, LoaderPath, _ => { });

        public int Run(string stdin, params string[] args)
        {
            var cli = NewCli(stdin, out var o, out var e);
            int rc = cli.Run(new[] { "--game", Root }.Concat(args).ToArray());
            LastOut = o.ToString() + e.ToString();
            return rc;
        }
        public string LastOut = "";

        public string CopyMod(string name, Action<string> edit = null)
        {
            string src = Path.Combine(Path.GetDirectoryName(FindFake()), "..", "..", "..", "..", "FakeMod");
            string dst = Path.Combine(Root, "mods-src", name);
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(Path.GetFullPath(src))) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
            edit?.Invoke(dst);
            return dst;
        }

        public (int code, List<string> events, List<string> applied, string log) RunHost()
        {
            string host = FindBuilt("FakeGameHost", "FakeGameHost.dll", "net8.0");
            var psi = new ProcessStartInfo(Environment.ProcessPath, "\"" + host + "\" \"" + Root + "\"") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            using var p = Process.Start(psi);
            string o = p.StandardOutput.ReadToEnd(); string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            var lines = o.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            string logPath = Path.Combine(Root, "CSharpMods", "loader.log");
            string log = File.Exists(logPath) ? File.ReadAllText(logPath) : "";
            if (p.ExitCode != 0) throw new Exception("host failed: " + err + o);
            return (p.ExitCode, lines.Where(l => l.StartsWith("EVENT ")).Select(l => l.Substring(6)).ToList(), lines.Where(l => l.StartsWith("APPLIED ")).Select(l => l.Substring(8)).ToList(), log);
        }

        public void Dispose() { try { Directory.Delete(Root, true); } catch { } }
    }
}
