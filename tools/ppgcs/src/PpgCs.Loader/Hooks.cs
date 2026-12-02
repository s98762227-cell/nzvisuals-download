using System;

namespace PpgCs.Loader
{
    /// <summary>
    /// Entry point called from the single call the installer injects at the end of the game's catalog population.
    /// It must never throw into the game: every failure means "load nothing" (fail closed) and is logged.
    /// </summary>
    public static class Hooks
    {
        public static void AfterPopulate(object catalog)
        {
            try
            {
                ModRuntime.Instance.OnCatalogPopulated(catalog);
            }
            catch (Exception e)
            {
                Log.Error("Loader failed; no mods were loaded this time: " + e);
            }
        }
    }
}
