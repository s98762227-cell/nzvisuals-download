// A tiny stand-in for the parts of the game assembly that the loader touches. Original test code; contains nothing from the game.
// Names and signatures mirror what the patcher/loader verify, so the whole chain can be exercised without the game.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class GameObject
    {
        public string Name;
        public List<Type> Components = new List<Type>();
        public GameObject(string name) { Name = name; }
        public object AddComponent(Type t) { Components.Add(t); FakeGame.Probe.Events.Add("AddComponent:" + t.Name); return null; }
    }
    public static class Debug { public static void Log(object message) { FakeGame.Probe.Events.Add("Unity.Log:" + message); } }
}

namespace FakeGame
{
    public static class Probe { public static List<string> Events = new List<string>(); }
}

public interface IModInfo { string Name { get; } string Identifier { get; } }
public class SpawnableAsset { public string Name = "asset"; }

public class SpawnableModification
{
    public SpawnableAsset OriginalItem;
    public string NameOverride;
    public Action<UnityEngine.GameObject> BeforeSpawn;
    public Action<UnityEngine.GameObject> AfterSpawn;
}

public class ModMetaData
{
    public string Name = "Mod"; public string Author = ""; public string EntryPoint = "Mod.Mod"; public string ModVersion = "1.0";
    public string GameVersion = ""; public string MetaLocation; public string MetaPath; public string[] Scripts = new string[0];
    public bool Active = true; public string AssemblyName;
}

public class LuaModInfo : IModInfo
{
    public string Name { get; set; } public string Identifier { get; set; } public string Version { get; set; } public string GameVersion { get; set; }
    public string[] Authors { get; set; } public string Summary { get; set; } public string[] Dependencies { get; set; }
    public string[] LoadBefore { get; set; } public string[] LoadAfter { get; set; }
}

internal static class ModificationManager
{
    internal static Dictionary<SpawnableModification, ModMetaData> Modifications = new Dictionary<SpawnableModification, ModMetaData>();
    internal static List<Type> BackgroundScripts = new List<Type>();
}

public static class ModAPI
{
    internal static bool metaDataIsValid = false;
    private static ModMetaData metadata;
    public static ModMetaData Metadata
    {
        get { if (!metaDataIsValid) throw new InvalidOperationException("Metadata can only be retrieved in the AfterSpawn, Main, or OnLoad function."); return metadata; }
        internal set { metadata = value; }
    }
    internal static void ClearEvents() { FakeGame.Probe.Events.Add("ClearEvents"); }
    public static void Register(SpawnableModification m)
    {
        if (!metaDataIsValid) throw new InvalidOperationException("Item modifications can only be registered in the AfterSpawn, Main, or OnLoad function.");
        ModificationManager.Modifications.Add(m, Metadata);
    }
    public static void Register<T>() { ModificationManager.BackgroundScripts.Add(typeof(T)); }
}

public class CatalogBehaviour
{
    public List<string> Applied = new List<string>();
    public List<SpawnableModification> AppliedMods = new List<SpawnableModification>();
    private void Populate()
    {
        Applied.Clear(); AppliedMods.Clear();
        FakeGame.Probe.Events.Add("Populate");
    }
    private void ApplyModification(SpawnableModification itemMod, IModInfo mod, SpawnableAsset spawnable)
    {
        Applied.Add(itemMod.NameOverride + "@" + mod.Identifier);
        AppliedMods.Add(itemMod);
    }
    public void SimulateSpawn()
    {
        foreach (var m in AppliedMods) { m.BeforeSpawn?.Invoke(new UnityEngine.GameObject("spawned")); m.AfterSpawn?.Invoke(new UnityEngine.GameObject("spawned")); }
    }
}
