using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using PpgCs.Shared;
using PpgCs.Tool;
using Xunit;

namespace PpgCs.Tests
{
    /// <summary>
    /// Runs the patcher against a PRIVATE copy of the real game DLL, only if PPGCS_REAL_DLL points at it. The DLL is never part of the repository.
    /// Unity assemblies are absent here, so the lenient resolver is used (test-only); this proves structure + patch + rollback, not game behaviour.
    /// </summary>
    public class RealDllTests
    {
        [Fact]
        public void RealDll_Verify_Patch_Rollback_OnPrivateCopy()
        {
            string real = Environment.GetEnvironmentVariable("PPGCS_REAL_DLL");
            if (string.IsNullOrEmpty(real) || !File.Exists(real)) return; // not available in CI

            string root = Path.Combine(Path.GetTempPath(), "ppgcs-real-" + Guid.NewGuid().ToString("N"));
            string managed = Path.Combine(root, "People Playground_Data", "Managed");
            Directory.CreateDirectory(managed);
            string dll = Path.Combine(managed, "Assembly-CSharp.dll");
            File.Copy(real, dll);
            try
            {
                byte[] before = File.ReadAllBytes(dll);
                var profile = PatchProfile.PeoplePlayground_1_28_61();
                var p = new Patcher(profile, managed, Path.Combine(AppContext.BaseDirectory, "PpgCs.Loader.dll"), _ => { }) { LenientResolveForTests = true };
                using (var m = ModuleDefinition.ReadModule(dll)) p.VerifyStructure(m);
                Assert.Equal("installed", p.Install());
                string patched = Hashing.Sha256File(dll);
                Assert.NotEqual(profile.OriginalSha256, patched);
                Assert.Equal(InstallState.PatchedByUs, p.GetState(out _));
                Assert.Equal("already-installed", p.Install());
                AssertOnlyHookChanged(real, dll);
                if (Environment.GetEnvironmentVariable("PPGCS_KEEP_PATCHED") is string keep && keep.Length > 0) File.Copy(dll, keep, true);
                Assert.Equal("rolled-back", p.Rollback());
                Assert.Equal(before, File.ReadAllBytes(dll));
            }
            finally { try { Directory.Delete(root, true); } catch { } }
        }
    
        private static System.Collections.Generic.Dictionary<string, string> Fingerprints(string path)
        {
            var d = new System.Collections.Generic.Dictionary<string, string>();
            using var m = ModuleDefinition.ReadModule(path);
            foreach (TypeDefinition t in m.GetTypes())
                foreach (MethodDefinition meth in t.Methods)
                    d[meth.FullName] = meth.HasBody ? Patcher.IlFingerprint(meth) : "nobody";
            return d;
        }

        private static void AssertOnlyHookChanged(string original, string patched)
        {
            var a = Fingerprints(original); var b = Fingerprints(patched);
            Assert.Equal(a.Keys.OrderBy(x => x), b.Keys.OrderBy(x => x));
            var changed = a.Keys.Where(k => a[k] != b[k]).ToList();
            Assert.Equal(new[] { "System.Void CatalogBehaviour::Populate()" }, changed);
        }
    }
}
