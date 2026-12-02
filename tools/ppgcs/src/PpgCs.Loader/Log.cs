using System;
using System.IO;
using System.Reflection;

namespace PpgCs.Loader
{
    internal static class Log
    {
        private static MethodInfo unityLog;
        private static bool unityLookedUp;

        public static string LogPath => Path.Combine(Directory.GetCurrentDirectory(), "CSharpMods", "loader.log");

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message) => Write("ERROR", message);

        private static void Write(string level, string message)
        {
            string line = DateTime.UtcNow.ToString("o") + " [" + level + "] " + message;
            try
            {
                string path = LogPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 1024 * 1024) fi.Delete();
                File.AppendAllText(path, line + Environment.NewLine);
            }
            catch { /* logging must never break the game */ }
            try
            {
                if (!unityLookedUp)
                {
                    unityLookedUp = true;
                    Type t = TypeFinder.Find("UnityEngine.Debug");
                    unityLog = t?.GetMethod("Log", new[] { typeof(object) });
                }
                unityLog?.Invoke(null, new object[] { "[PpgCs] " + level + ": " + message });
            }
            catch { }
        }
    }

    internal static class TypeFinder
    {
        public static Type Find(string fullName)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type t = a.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }
    }
}
