using System;
using HarmonyLib;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Console;
using Mafi.Core.Game;
using Mafi.Core.Mods;
using Mafi.Core.Prototypes;
using Mafi.Unity.InputControl;

namespace TruckTrek;

public sealed class TruckTrek : IMod
{
    public const string HARMONY_PATCH_CATEGORY = "TruckTrek";
    private readonly Harmony harm = new("TruckTrek");
    public static IGameConsole console;
    
    // Mod constructor will be called on mod loading.
    public TruckTrek(ModManifest manifest) : base()
    {
        Manifest = manifest;
        JsonConfig = new ModJsonConfig(this);
    }


    public void RegisterPrototypes(ProtoRegistrator registrator)
    {
        Log.Info("TruckTrek: applying patches");
        try
        {
            harm.UnpatchCategory(HARMONY_PATCH_CATEGORY);
            harm.PatchCategory(HARMONY_PATCH_CATEGORY);
            Log.Info("TruckTrek: patching complete");
        }
        catch (Exception e)
        {
            Log.Exception(e, "TruckTrek: failed to patch");
        }
    }

    public void RegisterDependencies(DependencyResolverBuilder depBuilder, ProtosDb protosDb, bool gameWasLoaded)
    {
    }

    public void EarlyInit(DependencyResolver resolver)
    {
        Log.Info($"TruckTrek: v1");
    }

    public void Initialize(DependencyResolver resolver, bool gameWasLoaded)
    {
        console = resolver.Resolve<IGameConsole>();
    }

    public void MigrateJsonConfig(VersionSlim savedVersion, Dict<string, object> savedValues)
    {
    }

    public ModManifest Manifest { get; }
    public bool IsUiOnly { get; }
    public Option<IConfig> ModConfig { get; }
    public ModJsonConfig JsonConfig { get; }

    public void Dispose()
    {
    }
}