using System.Collections.Generic;
using System.IO;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.Resources.Core;

namespace Nitrox.Server.Subnautica.Models.Resources.Parsers;

internal sealed class LootSpawnerResource(SubnauticaAssetsManager assetsManager, IOptions<ServerStartOptions> options, ILogger<LootSpawnerResource> logger) : IGameResource
{
    private readonly SubnauticaAssetsManager assetsManager = assetsManager;
    private readonly IOptions<ServerStartOptions> options = options;
    private readonly ILogger<LootSpawnerResource> logger = logger;
    private readonly TaskCompletionSource<List<NitroxTechType>> escapePodTechTypesTcs = new();

    public Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            escapePodTechTypesTcs.TrySetResult(LoadEscapePodTechTypes(cancellationToken));
        }
        catch (Exception ex)
        {
            escapePodTechTypesTcs.TrySetException(ex);
            throw;
        }
        return Task.CompletedTask;
    }

    public Task CleanupAsync()
    {
        assetsManager.Dispose();
        return Task.CompletedTask;
    }

    public Task<List<NitroxTechType>> GetEscapePodTechTypesAsync(CancellationToken cancellationToken = default) => escapePodTechTypesTcs.Task.WaitAsync(cancellationToken);

    private List<NitroxTechType> LoadEscapePodTechTypes(CancellationToken cancellationToken)
    {
        string bundlePath = Path.Combine(options.Value.GetSubnauticaStandaloneResourcePath(), "essentials.unity_0ee8dd89ed55f05bc38a09cc77137d4e.bundle");
        BundleFileInstance bundleFileInst = assetsManager.LoadBundleFile(bundlePath);
        AssetsFileInstance assetFileInst = assetsManager.LoadAssetsFileFromBundle(bundleFileInst, 0, true);
        cancellationToken.ThrowIfCancellationRequested();

        AssetFileInfo gameObjectInfo = assetFileInst.file.GetAssetInfo(assetsManager, "LootSpawner", AssetClassID.GameObject)
            ?? throw new InvalidOperationException("Could not find LootSpawner GameObject in essentials.unity bundle.");
        AssetTypeValueField? baseField = null;

        foreach (AssetTypeValueField component in assetsManager.GetBaseField(assetFileInst, gameObjectInfo)["m_Component"]["Array"])
        {
            AssetExternal componentExt = assetsManager.GetExtAsset(assetFileInst, component["component"], true);
            if (componentExt.info.GetTypeId(assetFileInst.file) != (int)AssetClassID.MonoBehaviour)
            {
                continue;
            }

            AssetTypeValueField componentBaseField = assetsManager.GetExtAsset(assetFileInst, component["component"]).baseField;
            AssetExternal monoScriptExt = assetsManager.GetExtAsset(componentExt.file, componentBaseField["m_Script"]);
            if (monoScriptExt.baseField["m_ClassName"].AsString == "LootSpawner")
            {
                baseField = componentBaseField;
                break;
            }
        }

        if (baseField == null)
        {
            throw new InvalidOperationException("Could not find LootSpawner MonoBehaviour on LootSpawner GameObject.");
        }

        List<NitroxTechType> result = [];
        foreach (AssetTypeValueField techTypeField in baseField["escapePodTechTypes"])
        {
            cancellationToken.ThrowIfCancellationRequested();
            result.Add(((TechType)techTypeField.AsInt).ToDto());
        }

        Validate.IsTrue(result.Count > 0);
        logger.ZLogDebug($"Loaded {result.Count:@Count} escape pod starting TechTypes: {string.Join(", ", result):@TechTypes}");
        assetsManager.UnloadAll();
        return result;
    }
}
