using System;
using System.IO;
using System.Linq;
using PpgCs.Shared;
using PpgCs.Tool;
using Xunit;

namespace PpgCs.Tests
{
    public class PatcherTests
    {
        [Fact]
        public void Install_PatchesDll_CreatesImmutableBackup_AndRecord()
        {
            using var g = new GameFixture();
            Assert.Equal("installed", g.NewPatcher().Install());
            Assert.NotEqual(g.OriginalSha, Hashing.Sha256File(g.Dll));
            string backup = Directory.GetFiles(Path.Combine(g.Managed, "ppgcs-backup"), "*.bak").Single();
            Assert.Equal(g.OriginalSha, Hashing.Sha256File(backup));
            Assert.True(new FileInfo(backup).IsReadOnly);
            Assert.True(File.Exists(Path.Combine(g.Managed, "PpgCs.Loader.dll")));
            Assert.Equal(InstallState.PatchedByUs, g.NewPatcher().GetState(out _));
            Assert.Empty(Directory.GetFiles(g.Managed, "*.ppgcs-tmp"));
        }

        [Fact]
        public void Install_Twice_IsIdempotent()
        {
            using var g = new GameFixture();
            g.NewPatcher().Install();
            string sha = Hashing.Sha256File(g.Dll);
            Assert.Equal("already-installed", g.NewPatcher().Install());
            Assert.Equal(sha, Hashing.Sha256File(g.Dll));
        }

        [Fact]
        public void Rollback_RestoresByteIdentical_AndIsRepeatable()
        {
            using var g = new GameFixture();
            byte[] before = File.ReadAllBytes(g.Dll);
            g.NewPatcher().Install();
            Assert.Equal("rolled-back", g.NewPatcher().Rollback());
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
            Assert.False(File.Exists(Path.Combine(g.Managed, "PpgCs.Loader.dll")));
            Assert.False(File.Exists(Path.Combine(g.Managed, "ppgcs-install.txt")));
            Assert.Equal("already-original", g.NewPatcher().Rollback());
            // reinstall after rollback works
            Assert.Equal("installed", g.NewPatcher().Install());
            Assert.Equal("rolled-back", g.NewPatcher().Rollback());
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
        }

        [Fact]
        public void UnknownDll_IsRefused_WithoutAnyChange()
        {
            using var g = new GameFixture();
            byte[] other = File.ReadAllBytes(g.Dll).Concat(new byte[] { 0 }).ToArray();
            File.WriteAllBytes(g.Dll, other); // hash no longer matches the profile
            var ex = Assert.Throws<PatchException>(() => g.NewPatcher().Install());
            Assert.Contains("неизвестный SHA256", ex.Message);
            Assert.Equal(other, File.ReadAllBytes(g.Dll));
            Assert.False(Directory.Exists(Path.Combine(g.Managed, "ppgcs-backup")));
            Assert.False(File.Exists(Path.Combine(g.Managed, "PpgCs.Loader.dll")));
        }

        [Fact]
        public void StructureMismatch_IsRefused_BeforeBackup()
        {
            using var g = new GameFixture(tweak: p => p.HookIlFingerprint = "00");
            byte[] before = File.ReadAllBytes(g.Dll);
            var ex = Assert.Throws<PatchException>(() => g.NewPatcher().Install());
            Assert.Contains("IL хук-метода", ex.Message);
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
            Assert.False(Directory.Exists(Path.Combine(g.Managed, "ppgcs-backup")));
        }

        [Fact]
        public void MissingRequiredMember_IsRefused()
        {
            using var g = new GameFixture(tweak: p => p.Required.Add(new RequiredMember("ModAPI", "method", "DoesNotExist")));
            var ex = Assert.Throws<PatchException>(() => g.NewPatcher().Install());
            Assert.Contains("DoesNotExist", ex.Message);
        }

        [Fact]
        public void ConflictingBackup_IsNeverOverwritten()
        {
            using var g = new GameFixture();
            string dir = Path.Combine(g.Managed, "ppgcs-backup"); Directory.CreateDirectory(dir);
            string bak = Path.Combine(dir, "Assembly-CSharp.dll." + g.OriginalSha.Substring(0, 12) + ".bak");
            File.WriteAllText(bak, "not the original");
            byte[] before = File.ReadAllBytes(g.Dll);
            Assert.Throws<PatchException>(() => g.NewPatcher().Install());
            Assert.Equal("not the original", File.ReadAllText(bak));
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
        }

        [Fact]
        public void CorruptBackup_BlocksRollback_AndKeepsFilesUntouched()
        {
            using var g = new GameFixture();
            g.NewPatcher().Install();
            byte[] patched = File.ReadAllBytes(g.Dll);
            string bak = Directory.GetFiles(Path.Combine(g.Managed, "ppgcs-backup"), "*.bak").Single();
            File.SetAttributes(bak, FileAttributes.Normal);
            File.WriteAllText(bak, "corrupt");
            var ex = Assert.Throws<PatchException>(() => g.NewPatcher().Rollback());
            Assert.Contains("повреждена", ex.Message);
            Assert.Equal(patched, File.ReadAllBytes(g.Dll));
        }

        [Theory]
        [InlineData("after-backup")]
        [InlineData("after-loader-copy")]
        [InlineData("after-temp-write")]
        [InlineData("before-replace")]
        [InlineData("after-replace")]
        public void CrashDuringInstall_LeavesOriginalDll_AndNoTemps(string stage)
        {
            using var g = new GameFixture();
            byte[] before = File.ReadAllBytes(g.Dll);
            var p = g.NewPatcher();
            p.Fault = s => { if (s == stage) throw new IOException("simulated crash at " + s); };
            Assert.Throws<IOException>(() => p.Install());
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
            Assert.Empty(Directory.GetFiles(g.Managed, "*.ppgcs-tmp"));
            Assert.False(File.Exists(Path.Combine(g.Managed, "PpgCs.Loader.dll")));
            // a later clean install still succeeds
            Assert.Equal("installed", g.NewPatcher().Install());
        }

        [Fact]
        public void DllModifiedAfterInstall_IsNotTrusted_ButRollbackStillWorks()
        {
            using var g = new GameFixture();
            byte[] before = File.ReadAllBytes(g.Dll);
            g.NewPatcher().Install();
            File.WriteAllBytes(g.Dll, File.ReadAllBytes(g.Dll).Concat(new byte[] { 1 }).ToArray());
            Assert.Equal(InstallState.Unknown, g.NewPatcher().GetState(out _));
            Assert.Throws<PatchException>(() => g.NewPatcher().Install());
            Assert.Equal("rolled-back", g.NewPatcher().Rollback());
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
        }

        [Fact]
        public void LockedDll_FailsCleanly()
        {
            using var g = new GameFixture();
            byte[] before = File.ReadAllBytes(g.Dll);
            if (OperatingSystem.IsWindows())
            {
                using var fs = new FileStream(g.Dll, FileMode.Open, FileAccess.Read, FileShare.Read);
                Assert.Throws<IOException>(() => g.NewPatcher().Install());
            }
            else
            {
                // On Unix a read-only directory plays the role of "cannot replace the file".
                File.SetUnixFileMode(g.Managed, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                try { Assert.ThrowsAny<Exception>(() => g.NewPatcher().Install()); }
                finally { File.SetUnixFileMode(g.Managed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
            }
            Assert.Equal(before, File.ReadAllBytes(g.Dll));
        }
    }
}
