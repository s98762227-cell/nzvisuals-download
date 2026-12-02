using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PpgCs.Tool
{
    public sealed class Finding
    {
        public string Rule, Detail;
        public Finding(string rule, string detail) { Rule = rule; Detail = detail; }
        public override string ToString() => "[" + Rule + "] " + Detail;
    }

    /// <summary>
    /// Static deny-list check of a compiled mod. This is a safety net against accidents and naive abuse.
    /// It is NOT a sandbox and is NOT equivalent to the game's original scanner: code that passes still runs with the game's full rights.
    /// </summary>
    public static class Scanner
    {
        public const string Version = "ppgcs-scan-1";

        public static readonly string[] AllowedAssemblyRefs =
        {
            "mscorlib", "System", "System.Core", "System.Numerics", "Assembly-CSharp", "Assembly-CSharp-firstpass",
            "Unity.TextMeshPro", "Unity.Postprocessing.Runtime",
        };
        private const string AllowedAssemblyPrefix = "UnityEngine";

        public static readonly string[] DeniedNamespaces =
        {
            "System.IO", "System.Diagnostics", "System.Net", "System.Reflection", "System.Runtime", "System.Security", "System.Threading",
            "System.Management", "System.Linq.Expressions", "System.CodeDom", "System.Data", "System.Xml", "System.Web", "System.Configuration",
            "System.ServiceModel", "System.Messaging", "System.Transactions", "System.Windows", "System.DirectoryServices", "System.Deployment",
            "Microsoft", "Mono", "Steamworks", "Facepunch", "Newtonsoft", "Ceras", "WatsonTcp", "ModModels", "NAudio",
            "UnityEngine.Networking", "UnityEngine.Windows", "UnityEngine.Analytics", "UnityEngine.CrashReportHandler", "UnityEngine.Scripting.APIUpdating",
        };

        public static readonly HashSet<string> DeniedTypes = new HashSet<string>
        {
            "System.Environment", "System.Activator", "System.AppDomain", "System.AppContext", "System.Console",
            "UnityEngine.WWW", "UnityEngine.AssetBundle", "UnityEngine.AssetBundleCreateRequest", "UnityEngine.SystemInfo",
            "UnityEngine.Microphone", "UnityEngine.WebCamTexture", "UnityEngine.WebCamDevice",
            // legacy/mod-management and Steam related classes of the game itself
            "TrustCache", "ModLoader", "ModLoaderRegistry", "ModificationManager", "CompilerClient", "ModCompilerSockets", "ModCompilerPipes",
            "ModWorkshopManager", "SteamWorkshopDownloader", "UserPreferenceManager", "WorkshopUploaderDialog", "ModHasher", "ModScript",
            "NonSteamStatManager", "StatLoader", "PersistentData",
        };

        // Type -> denied member names.
        public static readonly Dictionary<string, string[]> DeniedMembers = new Dictionary<string, string[]>
        {
            ["System.Type"] = new[] { "GetType", "GetMethod", "GetMethods", "GetField", "GetFields", "GetProperty", "GetProperties", "GetMember", "GetMembers", "GetConstructor", "GetConstructors", "GetEvent", "GetEvents", "InvokeMember", "GetNestedType", "GetNestedTypes", "GetInterface" },
            ["System.Delegate"] = new[] { "CreateDelegate", "DynamicInvoke" },
            ["UnityEngine.Application"] = new[] { "OpenURL", "Quit", "ExternalCall", "ExternalEval", "RequestUserAuthorization", "CaptureScreenshot", "get_dataPath", "get_streamingAssetsPath", "get_temporaryCachePath" },
            ["ModAPI"] = new[] { "DeleteJSON", "SerialiseJSON", "DeserialiseJSON" },
            ["UnityEngine.ScreenCapture"] = new[] { "CaptureScreenshot" },
            ["UnityEngine.JsonUtility"] = new[] { "FromJsonOverwrite" },
        };

        // Types the C# compiler itself emits into every assembly.
        private static readonly HashSet<string> CompilerEmitted = new HashSet<string>
        {
            "System.Runtime.CompilerServices.CompilationRelaxationsAttribute", "System.Runtime.CompilerServices.RuntimeCompatibilityAttribute",
            "System.Runtime.CompilerServices.CompilerGeneratedAttribute", "System.Runtime.CompilerServices.ExtensionAttribute",
            "System.Runtime.CompilerServices.IteratorStateMachineAttribute", "System.Runtime.CompilerServices.RuntimeHelpers",
            "System.Runtime.CompilerServices.IsReadOnlyAttribute", "System.Runtime.CompilerServices.IsByRefLikeAttribute",
            "System.Runtime.CompilerServices.IsExternalInit", "System.Runtime.CompilerServices.NullableAttribute",
            "System.Runtime.CompilerServices.NullableContextAttribute", "System.Runtime.CompilerServices.StateMachineAttribute",
            "System.Runtime.CompilerServices.InternalsVisibleToAttribute", "System.Runtime.CompilerServices.TupleElementNamesAttribute",
            "System.Runtime.CompilerServices.ITuple",
            "System.Diagnostics.DebuggableAttribute", "System.Diagnostics.DebuggableAttribute+DebuggingModes", "System.Diagnostics.DebuggerBrowsableAttribute", "System.Diagnostics.DebuggerBrowsableState",
            "System.Diagnostics.DebuggerHiddenAttribute", "System.Diagnostics.DebuggerNonUserCodeAttribute",
            "System.Runtime.Versioning.TargetFrameworkAttribute", "System.Runtime.InteropServices.StructLayoutAttribute",
            "System.Runtime.InteropServices.OutAttribute",
        };

        public static bool NamespaceDenied(string ns)
            => DeniedNamespaces.Any(d => ns == d || ns.StartsWith(d + ".", StringComparison.Ordinal));

        public static List<Finding> ScanSyntax(IEnumerable<SyntaxTree> trees)
        {
            var f = new List<Finding>();
            foreach (SyntaxTree tree in trees)
            {
                SyntaxNode root = tree.GetRoot();
                string file = System.IO.Path.GetFileName(tree.FilePath);
                foreach (SyntaxToken t in root.DescendantTokens())
                {
                    if (t.IsKind(SyntaxKind.UnsafeKeyword)) f.Add(new Finding("unsafe", file + ":" + Line(t) + " 'unsafe' запрещён"));
                    else if (t.IsKind(SyntaxKind.ExternKeyword)) f.Add(new Finding("extern", file + ":" + Line(t) + " 'extern' запрещён"));
                    else if (t.IsKind(SyntaxKind.StackAllocKeyword)) f.Add(new Finding("unsafe", file + ":" + Line(t) + " 'stackalloc' запрещён"));
                }
                foreach (UsingDirectiveSyntax u in root.DescendantNodes().OfType<UsingDirectiveSyntax>())
                {
                    string ns = u.Name?.ToString().Replace("global::", "") ?? "";
                    if (NamespaceDenied(ns)) f.Add(new Finding("namespace", file + ":" + Line(u.GetFirstToken()) + " using " + ns + " запрещён"));
                }
                foreach (AttributeSyntax a in root.DescendantNodes().OfType<AttributeSyntax>())
                {
                    string n = a.Name.ToString();
                    if (n.Contains("DllImport") || n.Contains("UnmanagedCallersOnly") || n.Contains("MethodImpl"))
                        f.Add(new Finding("native", file + ":" + Line(a.GetFirstToken()) + " атрибут " + n + " запрещён"));
                }
            }
            return f;
        }

        private static int Line(SyntaxToken t) => t.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

        public static List<Finding> ScanAssembly(byte[] dll)
        {
            var f = new List<Finding>();
            using var pe = new PEReader(dll.ToImmutableArray());
            MetadataReader md = pe.GetMetadataReader();

            foreach (AssemblyReferenceHandle h in md.AssemblyReferences)
            {
                string n = md.GetString(md.GetAssemblyReference(h).Name);
                if (!AllowedAssemblyRefs.Contains(n) && !n.StartsWith(AllowedAssemblyPrefix, StringComparison.Ordinal))
                    f.Add(new Finding("assembly", "ссылка на сборку '" + n + "' не разрешена"));
            }
            if (md.GetTableRowCount(TableIndex.ModuleRef) > 0) f.Add(new Finding("native", "в сборке есть ссылки на нативные модули (P/Invoke)"));
            foreach (MethodDefinitionHandle h in md.MethodDefinitions)
                if (!md.GetMethodDefinition(h).GetImport().Module.IsNil) f.Add(new Finding("native", "P/Invoke метод " + md.GetString(md.GetMethodDefinition(h).Name)));

            var seen = new HashSet<string>();
            foreach (TypeReferenceHandle h in md.TypeReferences)
            {
                string full = TypeRefName(md, h);
                if (!seen.Add(full)) continue;
                string outer = full.Split('+')[0];
                string ns = outer.Contains('.') ? outer.Substring(0, outer.LastIndexOf('.')) : "";
                if (CompilerEmitted.Contains(full)) continue;
                if (DeniedTypes.Contains(full)) f.Add(new Finding("type", "тип " + full + " запрещён"));
                else if (ns.Length > 0 && NamespaceDenied(ns)) f.Add(new Finding("namespace", "тип " + full + " из запрещённого пространства имён"));
            }
            foreach (MemberReferenceHandle h in md.MemberReferences)
            {
                MemberReference mr = md.GetMemberReference(h);
                if (mr.Parent.Kind != HandleKind.TypeReference) continue;
                string type = TypeRefName(md, (TypeReferenceHandle)mr.Parent);
                string name = md.GetString(mr.Name);
                if (DeniedMembers.TryGetValue(type, out string[] banned) && banned.Contains(name))
                    f.Add(new Finding("member", "вызов " + type + "." + name + " запрещён"));
            }
            return f.GroupBy(x => x.ToString()).Select(g => g.First()).ToList();
        }

        private static string TypeRefName(MetadataReader md, TypeReferenceHandle h)
        {
            TypeReference tr = md.GetTypeReference(h);
            string name = md.GetString(tr.Name);
            if (tr.ResolutionScope.Kind == HandleKind.TypeReference) return TypeRefName(md, (TypeReferenceHandle)tr.ResolutionScope) + "+" + name;
            string ns = md.GetString(tr.Namespace);
            return ns.Length == 0 ? name : ns + "." + name;
        }
    }
}
