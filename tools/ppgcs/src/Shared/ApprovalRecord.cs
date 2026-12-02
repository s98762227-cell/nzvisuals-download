using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PpgCs.Shared
{
    /// <summary>
    /// Local, explicit user approval of one compiled mod. Plain key=value text so the in-game loader needs no JSON library.
    /// This file is NOT a signature: anything that can write to the game folder can forge it (see docs).
    /// </summary>
    public sealed class ApprovalRecord
    {
        public const int CurrentSchema = 1;
        public static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9._-]{0,63}$");

        public int Schema = CurrentSchema;
        public string Id = "";
        public string Name = "";
        public string Author = "";
        public string ModVersion = "1.0";
        public string GameVersion = "";
        public string EntryPoint = "Mod.Mod";
        public string SourceDir = "";
        public string[] Scripts = new string[0];
        public string DllSha256 = "";
        public string SourceSha256 = "";
        public string ScannerVersion = "";
        public string ApprovedUtc = "";

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("# PpgCs approval. Created by 'ppgcs approve' after an explicit user confirmation.\n");
            Add(sb, "schema", Schema.ToString());
            Add(sb, "id", Id);
            Add(sb, "name", Name);
            Add(sb, "author", Author);
            Add(sb, "modVersion", ModVersion);
            Add(sb, "gameVersion", GameVersion);
            Add(sb, "entryPoint", EntryPoint);
            Add(sb, "sourceDir", SourceDir);
            Add(sb, "scripts", string.Join("|", Scripts));
            Add(sb, "dllSha256", DllSha256);
            Add(sb, "sourceSha256", SourceSha256);
            Add(sb, "scannerVersion", ScannerVersion);
            Add(sb, "approvedUtc", ApprovedUtc);
            return sb.ToString();
        }

        private static void Add(StringBuilder sb, string key, string value)
        {
            if (value.IndexOfAny(new[] { '\r', '\n' }) >= 0) throw new InvalidDataException("Value of '" + key + "' contains a line break");
            sb.Append(key).Append('=').Append(value).Append('\n');
        }

        public static ApprovalRecord Parse(string text)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) throw new InvalidDataException("Malformed line: " + line);
                map[line.Substring(0, eq)] = line.Substring(eq + 1);
            }
            string Get(string k) { string v; if (!map.TryGetValue(k, out v)) throw new InvalidDataException("Missing key: " + k); return v; }
            var r = new ApprovalRecord();
            int schema;
            if (!int.TryParse(Get("schema"), out schema) || schema != CurrentSchema) throw new InvalidDataException("Unsupported schema");
            r.Schema = schema;
            r.Id = Get("id");
            r.Name = Get("name");
            r.Author = Get("author");
            r.ModVersion = Get("modVersion");
            r.GameVersion = Get("gameVersion");
            r.EntryPoint = Get("entryPoint");
            r.SourceDir = Get("sourceDir");
            string scripts = Get("scripts");
            r.Scripts = scripts.Length == 0 ? new string[0] : scripts.Split('|');
            r.DllSha256 = Get("dllSha256").ToLowerInvariant();
            r.SourceSha256 = Get("sourceSha256").ToLowerInvariant();
            r.ScannerVersion = Get("scannerVersion");
            r.ApprovedUtc = Get("approvedUtc");
            r.Validate();
            return r;
        }

        public void Validate()
        {
            if (!IdPattern.IsMatch(Id)) throw new InvalidDataException("Invalid id");
            if (!Regex.IsMatch(DllSha256, "^[0-9a-f]{64}$")) throw new InvalidDataException("Invalid dllSha256");
            if (!Regex.IsMatch(SourceSha256, "^[0-9a-f]{64}$")) throw new InvalidDataException("Invalid sourceSha256");
            if (string.IsNullOrWhiteSpace(EntryPoint)) throw new InvalidDataException("Empty entryPoint");
            if (string.IsNullOrWhiteSpace(SourceDir) || !Path.IsPathRooted(SourceDir)) throw new InvalidDataException("sourceDir must be absolute");
            if (Scripts.Length == 0) throw new InvalidDataException("No scripts");
        }
    }
}
