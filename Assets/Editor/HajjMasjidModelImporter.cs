using System;
using UnityEditor;
using UnityEngine;

namespace Hajj.Editor
{
    /// <summary>
    /// Configure automatiquement le modele masjid/source/kabah.fbx (suppression
    /// des cameras/lumieres Blender embarquees) ainsi que les normal maps
    /// et textures situees dans Assets/Resources/masjid/textures/.
    /// </summary>
    public sealed class HajjMasjidModelImporter : AssetPostprocessor
    {
        private const string MasjidModelPath = "Assets/Resources/masjid/source/kabah.fbx";
        private const string MasjidTexturesFolder = "Assets/Resources/masjid/textures/";
        private const string WuduModelPath = "Assets/Resources/wudu/source/Wuduk/wudu.fbx";
        private const string WuduFolder = "Assets/Resources/wudu/";
        private const string GarbageCanModelPath = "Assets/Resources/garbage-can/source/LP.fbx";
        private const string GarbageCanTexturesFolder = "Assets/Resources/garbage-can/textures/";
        private const string GarbageBagModelPath = "Assets/Resources/garbage-bag/source/Extracted/Garbage_Bag.Fbx";
        private const string GarbageBagTexturesFolder = "Assets/Resources/garbage-bag/textures/";

        [InitializeOnLoadMethod]
        private static void EnsureMasjidAssetsConfigured()
        {
            EditorApplication.delayCall += () =>
            {
                ConfigureTexturesInFolder("Assets/Resources/masjid/textures");
                ConfigureTexturesInFolder("Assets/Resources/wudu");
                ConfigureTexturesInFolder("Assets/Resources/garbage-can/textures");
                ConfigureTexturesInFolder("Assets/Resources/garbage-bag/textures");
                ConfigureModelAtPath(MasjidModelPath);
                ConfigureModelAtPath(WuduModelPath);
                ConfigureModelAtPath(GarbageCanModelPath);
                ConfigureModelAtPath(GarbageBagModelPath);
            };
        }

        private static void ConfigureModelAtPath(string modelPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            if (NeedsModelUpdate(importer))
            {
                ApplyModelSettings(importer);
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureTexturesInFolder(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Texture", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                if (ApplyTextureSettingsIfNeeded(path, importer))
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private void OnPreprocessModel()
        {
            if (!string.Equals(assetPath, MasjidModelPath, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(assetPath, WuduModelPath, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(assetPath, GarbageCanModelPath, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(assetPath, GarbageBagModelPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (assetImporter is ModelImporter importer)
            {
                ApplyModelSettings(importer);
            }
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(MasjidTexturesFolder, StringComparison.OrdinalIgnoreCase) &&
                !assetPath.StartsWith(WuduFolder, StringComparison.OrdinalIgnoreCase) &&
                !assetPath.StartsWith(GarbageCanTexturesFolder, StringComparison.OrdinalIgnoreCase) &&
                !assetPath.StartsWith(GarbageBagTexturesFolder, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (assetImporter is TextureImporter importer)
            {
                ApplyTextureSettingsIfNeeded(assetPath, importer);
            }
        }

        private static bool NeedsModelUpdate(ModelImporter importer)
        {
            return importer.importCameras ||
                   importer.importLights ||
                   importer.addCollider ||
                   !importer.isReadable ||
                   importer.importAnimation;
        }

        private static void ApplyModelSettings(ModelImporter importer)
        {
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.isReadable = true;
            importer.importAnimation = false;
            importer.meshOptimizationFlags = MeshOptimizationFlags.Everything;
        }

        private static bool ApplyTextureSettingsIfNeeded(string path, TextureImporter importer)
        {
            bool changed = false;
            bool isNormal = path.IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isNormal)
            {
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    changed = true;
                }

                if (importer.sRGBTexture)
                {
                    importer.sRGBTexture = false;
                    changed = true;
                }
            }
            else
            {
                if (importer.textureType != TextureImporterType.Default)
                {
                    importer.textureType = TextureImporterType.Default;
                    changed = true;
                }

                if (!importer.sRGBTexture)
                {
                    importer.sRGBTexture = true;
                    changed = true;
                }
            }

            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                changed = true;
            }

            if (importer.anisoLevel < 4)
            {
                importer.anisoLevel = 4;
                changed = true;
            }

            return changed;
        }
    }
}
