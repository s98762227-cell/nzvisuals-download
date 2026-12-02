using System;
using UnityEngine;

namespace Mod
{
    public class Mod
    {
        public static void OnLoad() { FakeGame.Probe.Events.Add("Mod.OnLoad"); }

        public static void Main()
        {
            FakeGame.Probe.Events.Add("Mod.Main:" + ModAPI.Metadata.Name);
            ModAPI.Register(new SpawnableModification
            {
                OriginalItem = new SpawnableAsset(),
                NameOverride = "Fake Item",
                AfterSpawn = go => FakeGame.Probe.Events.Add("Mod.AfterSpawn:" + ModAPI.Metadata.Name)
            });
            ModAPI.Register<Background>();
        }
    }

    public class Background { }
}
