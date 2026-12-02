using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using PpgCs.Shared;

namespace PpgCs.Tool
{
    public sealed class ModManifest
    {
        public string Name = "Mod", Author = "", ModVersion = "1.0", GameVersion = "", EntryPoint = "Mod.Mod";
        public string[] Scripts = new string[0];

        public static ModManifest Load(string modDir)
        {
            string path = Path.Combine(modDir, "mod.json");
            if (!File.Exists(path)) throw new InvalidDataException("Нет mod.json в " + modDir);
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path), new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var r = new ModManifest();
            string S(string k, string d) => doc.RootElement.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : d;
            r.Name = S("Name", r.Name); r.Author = S("Author", r.Author); r.ModVersion = S("ModVersion", r.ModVersion);
            r.GameVersion = S("GameVersion", r.GameVersion); r.EntryPoint = S("EntryPoint", r.EntryPoint);
            if (doc.RootElement.TryGetProperty("Scripts", out var sc) && sc.ValueKind == System.Text.Json.JsonValueKind.Array)
                r.Scripts = sc.EnumerateArray().Select(e => e.GetString()).Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();
            if (r.Scripts.Length == 0) throw new InvalidDataException("В mod.json пустой список Scripts");
            if (r.Scripts.Any(s => s.Contains('|'))) throw new InvalidDataException("Недопустимый символ '|' в путях Scripts");
            return r;
        }

        public string Id
        {
            get
            {
                string s = new string((Name + (string.IsNullOrEmpty(Author) ? "" : "-" + Author)).ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) || c == '.' || c == '-' ? c : '-').ToArray()).Trim('-', '.');
                if (s.Length == 0) s = "mod";
                return s.Length > 64 ? s.Substring(0, 64) : s;
            }
        }
    }

    public sealed class ReviewResult
    {
        public ModManifest Manifest;
        public string ModDir;
        public byte[] Dll;
        public string DllSha256, SourceSha256;
        public List<string> CompileErrors = new List<string>();
        public List<Finding> Findings = new List<Finding>();
        public List<string> Warnings = new List<string>();
        public bool Ok => Dll != null && CompileErrors.Count == 0 && Findings.Count == 0;
    }

    public static class ModCompiler
    {
        public static ReviewResult Review(string modDir, IEnumerable<string> referencePaths)
        {
            modDir = Path.GetFullPath(modDir);
            var r = new ReviewResult { ModDir = modDir };
            r.Manifest = ModManifest.Load(modDir);
            string id = r.Manifest.Id;
            if (!ApprovalRecord.IdPattern.IsMatch(id)) throw new InvalidDataException("Не удалось получить допустимый id мода");

            var trees = new List<SyntaxTree>();
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            foreach (string rel in r.Manifest.Scripts)
            {
                string full = Hashing.ResolveInside(modDir, rel) ?? throw new InvalidDataException("Путь скрипта выходит за каталог мода: " + rel);
                if (!File.Exists(full)) throw new FileNotFoundException("Скрипт не найден: " + rel);
                trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(full), parse, full));
            }
            r.SourceSha256 = Hashing.SourceHash(modDir, r.Manifest.Scripts);

            r.Findings.AddRange(Scanner.ScanSyntax(trees));

            var refs = referencePaths.Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToList();
            var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: false, deterministic: true, platform: Platform.AnyCpu, nullableContextOptions: NullableContextOptions.Disable);
            CSharpCompilation compilation = CSharpCompilation.Create("ppgcs_" + id.Replace('-', '_').Replace('.', '_'), trees, refs, options);

            using var ms = new MemoryStream();
            EmitResult emit = compilation.Emit(ms);
            foreach (Diagnostic d in emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning).Take(20)) r.Warnings.Add(d.ToString());
            if (!emit.Success)
            {
                foreach (Diagnostic d in emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)) r.CompileErrors.Add(d.ToString());
                return r;
            }
            r.Dll = ms.ToArray();
            r.DllSha256 = Hashing.Sha256Hex(r.Dll);
            r.Findings.AddRange(Scanner.ScanAssembly(r.Dll));

            var entry = compilation.GetTypeByMetadataName(r.Manifest.EntryPoint);
            if (entry == null) r.CompileErrors.Add("Класс EntryPoint '" + r.Manifest.EntryPoint + "' не найден");
            else if (!entry.GetMembers("Main").OfType<IMethodSymbol>().Any(m => m.IsStatic && m.Parameters.Length == 0))
                r.CompileErrors.Add("В " + r.Manifest.EntryPoint + " нет статического метода Main() без параметров");
            return r;
        }

        /// <summary>Reference set for real games: everything managed in Managed/, plus the Mono API folder as a fallback for the framework.</summary>
        public static List<string> GameReferences(string gameRoot)
        {
            string managed = Path.Combine(gameRoot, "People Playground_Data", "Managed");
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            void Scan(string dir)
            {
                if (!Directory.Exists(dir)) return;
                foreach (string f in Directory.GetFiles(dir, "*.dll"))
                {
                    string n = Path.GetFileName(f);
                    if (n.Equals("PpgCs.Loader.dll", StringComparison.OrdinalIgnoreCase) || found.ContainsKey(n)) continue;
                    try { using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(f)); if (!pe.HasMetadata) continue; }
                    catch { continue; }
                    found[n] = f;
                }
            }
            Scan(managed);
            foreach (string api in new[] { "4.7.1-api", "4.5-api" })
            {
                string dir = Path.Combine(gameRoot, "MonoBleedingEdge", "lib", "mono", api);
                if (!found.ContainsKey("mscorlib.dll")) { Scan(dir); Scan(Path.Combine(dir, "Facades")); }
            }
            return found.Values.ToList();
        }
    }
}
