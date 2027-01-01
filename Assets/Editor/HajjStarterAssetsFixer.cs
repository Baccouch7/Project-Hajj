using UnityEditor;
using UnityEngine;

namespace Hajj.Editor
{
    /// <summary>
    /// Convertit automatiquement les materiaux Built-in (Standard / Unlit/Color) des Starter Assets XRI
    /// vers Universal Render Pipeline (URP) afin que DemoScene ne s'affiche plus en rose/magenta.
    /// </summary>
    public static class HajjStarterAssetsFixer
    {
        private const string StarterAssetsFolder = "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets";

        [InitializeOnLoadMethod]
        private static void AutoFixOnLoad()
        {
            EditorApplication.delayCall += () => FixStarterAssetsMaterials(silent: true);
        }

        [MenuItem("Tools/Hajj Tawaf/Fix DemoScene Pink Materials (URP)", false, 50)]
        public static void FixStarterAssetsMaterialsMenu()
        {
            FixStarterAssetsMaterials(silent: false);
        }

        public static void FixStarterAssetsMaterials(bool silent)
        {
            if (!AssetDatabase.IsValidFolder(StarterAssetsFolder))
            {
                return;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (urpLit == null)
            {
                if (!silent)
                {
                    Debug.LogWarning("[Hajj XR] Shader 'Universal Render Pipeline/Lit' introuvable.");
                }

                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { StarterAssetsFolder });
            int upgraded = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null)
                {
                    continue;
                }

                string shaderName = mat.shader.name;
                bool isStandard = shaderName == "Standard" || shaderName == "Legacy Shaders/Diffuse";
                bool isUnlitColor = shaderName == "Unlit/Color" || shaderName == "Unlit/Texture";
                if (!isStandard && !isUnlitColor)
                {
                    continue;
                }

                Color color = mat.HasProperty("_BaseColor")
                    ? mat.GetColor("_BaseColor")
                    : mat.HasProperty("_Color")
                        ? mat.GetColor("_Color")
                        : Color.white;
                Texture mainTex = mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null
                    ? mat.GetTexture("_BaseMap")
                    : mat.HasProperty("_MainTex")
                        ? mat.GetTexture("_MainTex")
                        : null;
                Vector2 tiling = mat.HasProperty("_BaseMap")
                    ? mat.GetTextureScale("_BaseMap")
                    : mat.HasProperty("_MainTex")
                        ? mat.GetTextureScale("_MainTex")
                        : Vector2.one;
                float smoothness = mat.HasProperty("_Smoothness")
                    ? mat.GetFloat("_Smoothness")
                    : mat.HasProperty("_Glossiness")
                        ? mat.GetFloat("_Glossiness")
                        : 0.25f;

                mat.shader = isUnlitColor && urpUnlit != null ? urpUnlit : urpLit;

                if (mat.HasProperty("_BaseColor"))
                {
                    mat.SetColor("_BaseColor", color);
                }

                if (mainTex != null && mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }

                if (mat.HasProperty("_Smoothness"))
                {
                    mat.SetFloat("_Smoothness", smoothness);
                }

                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            if (upgraded > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log($"[Hajj XR] {upgraded} materiau(x) Starter Assets convertis vers URP (DemoScene corrige).");
            }
            else if (!silent)
            {
                Debug.Log("[Hajj XR] Tous les materiaux Starter Assets sont deja compatibles URP.");
            }
        }
    }
}
