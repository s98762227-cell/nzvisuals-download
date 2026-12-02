using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PpgCs.Shared
{
    /// <summary>Hashing helpers shared by the installer tool and the in-game loader. Both sides MUST compute the same values.</summary>
    public static class Hashing
    {
        public static string Sha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create()) return ToHex(sha.ComputeHash(data));
        }

        public static string Sha256File(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                return ToHex(sha.ComputeHash(fs));
        }

        public static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>
        /// Resolves a script path relative to the mod directory. Returns null if the path escapes the directory.
        /// </summary>
        public static string ResolveInside(string baseDir, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || relative.IndexOf('\0') >= 0) return null;
            string root = Path.GetFullPath(baseDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(root, relative.Replace('\\', Path.DirectorySeparatorChar)));
            var cmp = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return full.StartsWith(root, cmp) ? full : null;
        }

        /// <summary>SHA-256 over (normalised relative path, 0x00, file bytes, 0x00) for every script, in the given order.</summary>
        public static string SourceHash(string baseDir, IList<string> relativeScripts)
        {
            using (var sha = SHA256.Create())
            {
                foreach (string rel in relativeScripts)
                {
                    string full = ResolveInside(baseDir, rel);
                    if (full == null) throw new InvalidDataException("Script path escapes the mod directory: " + rel);
                    byte[] name = Encoding.UTF8.GetBytes(rel.Replace('\\', '/'));
                    byte[] data = File.ReadAllBytes(full);
                    sha.TransformBlock(name, 0, name.Length, null, 0);
                    sha.TransformBlock(new byte[1], 0, 1, null, 0);
                    sha.TransformBlock(data, 0, data.Length, null, 0);
                    sha.TransformBlock(new byte[1], 0, 1, null, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return ToHex(sha.Hash);
            }
        }
    }
}
