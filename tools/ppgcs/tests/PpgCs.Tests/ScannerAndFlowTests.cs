using System;
using System.IO;
using System.Linq;
using PpgCs.Shared;
using PpgCs.Tool;
using Xunit;

namespace PpgCs.Tests
{
    public class ScannerTests
    {
        private static ReviewResult ReviewSnippet(GameFixture g, string body, string usings = "")
        {
            string dir = g.CopyMod("snip" + Guid.NewGuid().ToString("N").Substring(0, 6), d =>
                File.WriteAllText(Path.Combine(d, "Core.cs"), usings + "\nnamespace Mod { public class Mod { public static void Main() { " + body + " } } }"));
            string refs = GameFixture.NetFxRefs();
            return ModCompiler.Review(dir, new[] { Path.Combine(refs, "mscorlib.dll"), Path.Combine(refs, "System.dll"), Path.Combine(refs, "System.Core.dll"), g.Dll });
        }

        [Fact]
        public void BenignMod_Passes()
        {
            using var g = new GameFixture();
            var r = ReviewSnippet(g, "var l = new System.Collections.Generic.List<int>(); l.Add(1); string s = string.Join(\",\", l); System.Console_.ToString();".Replace("System.Console_.ToString();", "int x = l.Count; x++;"));
            Assert.True(r.Ok, string.Join("\n", r.CompileErrors.Concat(r.Findings.Select(f => f.ToString()))));
        }

        [Fact]
        public void FakeMod_Passes()
        {
            using var g = new GameFixture();
            string refs = GameFixture.NetFxRefs();
            var r = ModCompiler.Review(g.CopyMod("fm"), new[] { Path.Combine(refs, "mscorlib.dll"), Path.Combine(refs, "System.dll"), Path.Combine(refs, "System.Core.dll"), g.Dll });
            Assert.True(r.Ok, string.Join("\n", r.CompileErrors.Concat(r.Findings.Select(f => f.ToString()))));
        }

        [Theory]
        [InlineData("System.IO.File.ReadAllText(\"x\");")]
        [InlineData("System.Diagnostics.Process.Start(\"cmd\");")]
        [InlineData("new System.Net.WebClient();")]
        [InlineData("typeof(string).GetMethod(\"Trim\");")]
        [InlineData("System.Type.GetType(\"System.IO.File\");")]
        [InlineData("System.Environment.GetEnvironmentVariable(\"PATH\");")]
        [InlineData("System.Activator.CreateInstance(typeof(object));")]
        [InlineData("new System.Threading.Thread(() => { });")]
        [InlineData("System.Reflection.Assembly.Load(new byte[0]);")]
        [InlineData("System.AppDomain.CurrentDomain.GetAssemblies();")]
        public void DeniedApis_AreRejected(string body)
        {
            using var g = new GameFixture();
            var r = ReviewSnippet(g, body);
            Assert.False(r.Ok);
            Assert.True(r.Findings.Count > 0, "expected findings; compile errors: " + string.Join(";", r.CompileErrors));
        }

        [Fact]
        public void UnsafeAndNative_AreRejected()
        {
            using var g = new GameFixture();
            string dir = g.CopyMod("unsafe1", d => File.WriteAllText(Path.Combine(d, "Core.cs"), "namespace Mod { public class Mod { [System.Runtime.InteropServices.DllImport(\"kernel32\")] static extern int GetTickCount(); public static void Main() { } } }"));
            string refs = GameFixture.NetFxRefs();
            var r = ModCompiler.Review(dir, new[] { Path.Combine(refs, "mscorlib.dll"), Path.Combine(refs, "System.dll"), Path.Combine(refs, "System.Core.dll"), g.Dll });
            Assert.False(r.Ok);
            Assert.Contains(r.Findings, f => f.Rule == "native" || f.Rule == "extern");
        }

        [Fact]
        public void UsingDeniedNamespace_IsRejected_EvenIfUnused()
        {
            using var g = new GameFixture();
            var r = ReviewSnippet(g, "", "using System.IO;");
            Assert.Contains(r.Findings, f => f.Rule == "namespace");
        }

        [Fact]
        public void CompileError_IsReported_AndNoDll()
        {
            using var g = new GameFixture();
            var r = ReviewSnippet(g, "this is not C#");
            Assert.NotEmpty(r.CompileErrors);
            Assert.Null(r.Dll);
        }

        [Fact]
        public void ScriptPathTraversal_IsRejected()
        {
            using var g = new GameFixture();
            string dir = g.CopyMod("trav", d => File.WriteAllText(Path.Combine(d, "mod.json"), "{\"Name\":\"T\",\"Scripts\":[\"../../../etc/passwd\"]}"));
            Assert.Throws<InvalidDataException>(() => ModCompiler.Review(dir, new string[0]));
        }

        [Fact]
        public void MissingMain_IsReported()
        {
            using var g = new GameFixture();
            string dir = g.CopyMod("nomain", d => File.WriteAllText(Path.Combine(d, "Core.cs"), "namespace Mod { public class Mod { } }"));
            string refs = GameFixture.NetFxRefs();
            var r = ModCompiler.Review(dir, new[] { Path.Combine(refs, "mscorlib.dll"), Path.Combine(refs, "System.dll"), Path.Combine(refs, "System.Core.dll"), g.Dll });
            Assert.Contains(r.CompileErrors, e => e.Contains("Main"));
        }
    }

    public class ApprovalAndChainTests
    {
        [Fact]
        public void ApprovalRecord_RoundTrips_AndRejectsGarbage()
        {
            var r = new ApprovalRecord { Id = "a", Name = "n", Author = "x", GameVersion = "1", SourceDir = Path.GetTempPath(), Scripts = new[] { "a.cs" }, DllSha256 = new string('a', 64), SourceSha256 = new string('b', 64), ScannerVersion = "s", ApprovedUtc = "t" };
            var back = ApprovalRecord.Parse(r.Serialize());
            Assert.Equal(r.Id, back.Id); Assert.Equal(r.Scripts, back.Scripts);
            Assert.Throws<InvalidDataException>(() => ApprovalRecord.Parse("garbage"));
            Assert.Throws<InvalidDataException>(() => ApprovalRecord.Parse(r.Serialize().Replace("id=a", "id=../evil")));
        }

        [Fact]
        public void Approve_RequiresExactConfirmation()
        {
            using var g = new GameFixture();
            string mod = g.CopyMod("m1");
            Assert.Equal(1, g.Run("wrong\n", "approve", mod));
            Assert.False(Directory.Exists(Path.Combine(g.Root, "CSharpMods", "approvals")) && Directory.GetFiles(Path.Combine(g.Root, "CSharpMods", "approvals")).Any());
            Assert.Equal(0, g.Run("fake-mod-tester\n", "approve", mod));
            Assert.True(File.Exists(Path.Combine(g.Root, "CSharpMods", "approvals", "fake-mod-tester.approval")));
            Assert.Equal(0, g.Run("", "revoke", "fake-mod-tester"));
            Assert.False(File.Exists(Path.Combine(g.Root, "CSharpMods", "approvals", "fake-mod-tester.approval")));
        }

        [Fact]
        public void Review_NeverApproves()
        {
            using var g = new GameFixture();
            Assert.Equal(0, g.Run("", "review", g.CopyMod("m2")));
            Assert.False(Directory.Exists(Path.Combine(g.Root, "CSharpMods")));
        }

        [Fact]
        public void Approve_RefusesDeniedMod_WithoutOverride()
        {
            using var g = new GameFixture();
            string mod = g.CopyMod("bad", d => File.WriteAllText(Path.Combine(d, "Core.cs"), "namespace Mod { public class Mod { public static void Main() { System.IO.File.Delete(\"x\"); } } }"));
            Assert.Equal(2, g.Run("fake-mod-tester\n", "approve", mod, "--confirm", "fake-mod-tester"));
            Assert.False(Directory.Exists(Path.Combine(g.Root, "CSharpMods", "approvals")));
        }

        private static GameFixture Ready(out string modDir)
        {
            var g = new GameFixture();
            modDir = g.CopyMod("m");
            Assert.Equal(0, g.Run("", "install", "--yes"));
            return g;
        }

        [Fact]
        public void FullChain_Discover_Compile_Scan_Approve_Load_OnLoad_Main_Spawn()
        {
            using var g = Ready(out string mod);
            Assert.Equal(0, g.Run("", "approve", mod, "--confirm", "fake-mod-tester"));
            var r = g.RunHost();
            Assert.Equal(1, r.events.Count(e => e == "Mod.OnLoad"));            // OnLoad once per session
            Assert.Equal(2, r.events.Count(e => e == "Mod.Main:Fake Mod"));     // Main on each catalog population
            Assert.Contains("Mod.AfterSpawn:Fake Mod", r.events);               // metadata valid inside AfterSpawn
            Assert.Contains("AddComponent:Background", r.events);               // background behaviour started
            Assert.Contains("ClearEvents", r.events);
            Assert.Contains("Fake Item@ppgcs.fake-mod-tester", r.applied);
            Assert.Single(r.applied);
        }

        [Fact]
        public void NotInstalled_NothingLoads_EvenWithApproval()
        {
            using var g = new GameFixture();
            string mod = g.CopyMod("m");
            Assert.Equal(0, g.Run("", "approve", mod, "--confirm", "fake-mod-tester"));
            var r = g.RunHost();
            Assert.DoesNotContain(r.events, e => e.StartsWith("Mod."));
        }

        [Fact]
        public void Installed_ButNoApproval_LoadsNothing()
        {
            using var g = Ready(out _);
            var r = g.RunHost();
            Assert.DoesNotContain(r.events, e => e.StartsWith("Mod."));
            Assert.Contains("Populate", r.events);
        }

        [Fact]
        public void TamperedCompiledDll_IsNotLoaded()
        {
            using var g = Ready(out string mod);
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            string dll = Path.Combine(g.Root, "CSharpMods", "approved", "fake-mod-tester.dll");
            File.WriteAllBytes(dll, File.ReadAllBytes(dll).Concat(new byte[] { 0 }).ToArray());
            var r = g.RunHost();
            Assert.DoesNotContain(r.events, e => e.StartsWith("Mod."));
            Assert.Contains("modified after approval", r.log);
        }

        [Fact]
        public void SourceChangedAfterApproval_IsNotLoaded()
        {
            using var g = Ready(out string mod);
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            File.AppendAllText(Path.Combine(mod, "Core.cs"), "\n// edited\n");
            var r = g.RunHost();
            Assert.DoesNotContain(r.events, e => e.StartsWith("Mod."));
            Assert.Contains("source files changed", r.log);
        }

        [Fact]
        public void DisabledSwitch_AndRevoke_StopLoading()
        {
            using var g = Ready(out string mod);
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            g.Run("", "disable");
            Assert.DoesNotContain(g.RunHost().events, e => e.StartsWith("Mod."));
            g.Run("", "enable");
            Assert.Contains("Mod.OnLoad", g.RunHost().events);
            g.Run("", "revoke", "fake-mod-tester");
            Assert.DoesNotContain(g.RunHost().events, e => e.StartsWith("Mod."));
        }

        [Fact]
        public void CorruptApproval_FailsClosed_GameStillRuns()
        {
            using var g = Ready(out string mod);
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            File.WriteAllText(Path.Combine(g.Root, "CSharpMods", "approvals", "fake-mod-tester.approval"), "garbage");
            var r = g.RunHost();
            Assert.Equal(0, r.code);
            Assert.DoesNotContain(r.events, e => e.StartsWith("Mod."));
        }

        [Fact]
        public void ModThatThrows_DoesNotBreakGame()
        {
            using var g = Ready(out string mod);
            File.WriteAllText(Path.Combine(mod, "Core.cs"), "namespace Mod { public class Mod { public static void Main() { throw new System.Exception(\"boom\"); } } }");
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            var r = g.RunHost();
            Assert.Equal(0, r.code);
            Assert.Contains("boom", r.log);
        }

        [Fact]
        public void Rollback_StopsLoading_AndRestoresDll()
        {
            using var g = new GameFixture();
            byte[] before = File.ReadAllBytes(g.Dll);
            string mod = g.CopyMod("m");
            g.Run("", "install", "--yes");
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            Assert.Equal(0, g.Run("", "rollback"));
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
            Assert.DoesNotContain(g.RunHost().events, e => e.StartsWith("Mod."));
        }

        [Fact]
        public void GameApiMismatch_LoadsNothing()
        {
            // Loader is installed into a game whose ApplyModification has a different shape: loader must refuse, not crash.
            using var g = Ready(out string mod);
            g.Run("", "approve", mod, "--confirm", "fake-mod-tester");
            // Simulate by pointing the approval at a missing entry point: the type lookup fails -> skipped.
            string a = Path.Combine(g.Root, "CSharpMods", "approvals", "fake-mod-tester.approval");
            File.WriteAllText(a, File.ReadAllText(a).Replace("entryPoint=Mod.Mod", "entryPoint=Nope.Missing"));
            var r = g.RunHost();
            Assert.DoesNotContain(r.events, e => e.StartsWith("Mod."));
            Assert.Contains("entry point type", r.log);
        }
    }
}
