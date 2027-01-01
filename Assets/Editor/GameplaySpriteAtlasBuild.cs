using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

public sealed class GameplaySpriteAtlasBuild : IPreprocessBuildWithReport {
    private const string SpriteRoot = "Assets/Sprites";
    private const string AtlasFolder = "Assets/GeneratedSpriteAtlases";
    private const string PressureGaugeTexture = SpriteRoot + "/Weapons/Harpoon/PressureGauge.png";

    private static readonly (string Name, string[] Folders)[] Groups = {
        ("Player", new[] { "Players", "Weapons", "FX" }),
        ("Enemies", new[] { "Enemies" }),
        ("NPC", new[] { "NPC" }),
        ("LushCaves", new[] { "Tiles/LushCaves" }),
        ("NewLutum", new[] { "Tiles/New Lutum" }),
        ("BossFight", new[] { "Tiles/BossFight" }),
        ("UI", new[] { "UI" }),
    };

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) {
        Generate();
    }

    public static void Generate() {
        if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2
            && EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2Build) {
            throw new BuildFailedException("Enable Sprite Atlas V2 in Project Settings > Editor.");
        }

        if (!AssetDatabase.IsValidFolder(AtlasFolder)) {
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(AtlasFolder));
        }

        foreach (var group in Groups) {
            var folders = group.Folders.Select(folder => $"{SpriteRoot}/{folder}").ToArray();
            var paths = AssetDatabase.FindAssets("t:Sprite", folders)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct()
                .Where(CanPack)
                .OrderBy(path => path, System.StringComparer.Ordinal)
                .ToArray();
            UpdateAtlas($"{AtlasFolder}/{group.Name}.spriteatlasv2", paths);
        }
    }

    private static bool CanPack(string path) {
        // The pressure gauge shader uses the entire source texture as its dial coordinate system.
        if (path == PressureGaugeTexture) return false;

        // Only group art that already shares the atlas's filtering and compression.
        return AssetImporter.GetAtPath(path) is TextureImporter importer
            && importer.textureType == TextureImporterType.Sprite
            && importer.filterMode == FilterMode.Point
            && !importer.mipmapEnabled
            && importer.GetDefaultPlatformTextureSettings().textureCompression == TextureImporterCompression.Uncompressed
            && !importer.GetPlatformTextureSettings("WebGL").overridden
            && !importer.GetPlatformTextureSettings("Standalone").overridden;
    }

    private static void UpdateAtlas(string atlasPath, string[] texturePaths) {
        var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if (texturePaths.Length == 0) {
            if (atlas != null) AssetDatabase.DeleteAsset(atlasPath);
            return;
        }

        var packables = atlas != null ? atlas.GetPackables() : System.Array.Empty<Object>();
        if (atlas == null || !packables.Select(AssetDatabase.GetAssetPath).SequenceEqual(texturePaths)) {
            var asset = atlas == null ? new SpriteAtlasAsset() : SpriteAtlasAsset.Load(atlasPath);
            asset.Remove(packables);
            // Assign textures so every slice is packed, including slices added later.
            asset.Add(texturePaths.Select(AssetDatabase.LoadAssetAtPath<Texture2D>).ToArray());
            SpriteAtlasAsset.Save(asset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);
        }

        if (AssetImporter.GetAtPath(atlasPath) is not SpriteAtlasImporter importer) {
            throw new BuildFailedException($"Could not import the generated Sprite Atlas at {atlasPath}.");
        }

        var packing = importer.packingSettings;
        var texture = importer.textureSettings;
        var platform = importer.GetPlatformSettings("DefaultTexturePlatform");
        if (importer.includeInBuild && !packing.enableRotation && !packing.enableTightPacking
            && packing.padding == 4 && texture.filterMode == FilterMode.Point
            && !texture.generateMipMaps && platform.textureCompression == TextureImporterCompression.Uncompressed) return;

        importer.includeInBuild = true;
        packing.enableRotation = false;
        packing.enableTightPacking = false;
        packing.padding = 4;
        importer.packingSettings = packing;
        texture.filterMode = FilterMode.Point;
        texture.generateMipMaps = false;
        importer.textureSettings = texture;
        platform.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformSettings(platform);
        importer.SaveAndReimport();
    }
}
