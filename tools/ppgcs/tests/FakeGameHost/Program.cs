// Stand-in "game process": loads the (possibly patched) fake Assembly-CSharp.dll from <root>\People Playground_Data\Managed,
// resolves PpgCs.Loader from the same folder (like Unity does), and runs the catalog population twice (scene reloads).
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

string root = args[0];
string managed = Path.Combine(root, "People Playground_Data", "Managed");
Directory.SetCurrentDirectory(root);
AssemblyLoadContext.Default.Resolving += (ctx, name) =>
{
    string p = Path.Combine(managed, name.Name + ".dll");
    return File.Exists(p) ? ctx.LoadFromAssemblyPath(p) : null;
};
Assembly game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managed, "Assembly-CSharp.dll"));
Type catalogType = game.GetType("CatalogBehaviour");
object catalog = Activator.CreateInstance(catalogType);
MethodInfo populate = catalogType.GetMethod("Populate", BindingFlags.NonPublic | BindingFlags.Instance);
Type probe = game.GetType("FakeGame.Probe");
var events = (System.Collections.Generic.List<string>)probe.GetField("Events").GetValue(null);
for (int i = 0; i < 2; i++)
{
    populate.Invoke(catalog, null);
    catalogType.GetMethod("SimulateSpawn").Invoke(catalog, null);
}
foreach (string e in events) Console.WriteLine("EVENT " + e);
foreach (string a in (System.Collections.Generic.List<string>)catalogType.GetField("Applied").GetValue(catalog)) Console.WriteLine("APPLIED " + a);
