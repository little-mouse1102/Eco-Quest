#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace EcoQuest
{
    // EcoQuest > Setup Settings Art: makes the pictures in Resources/Settings load at their real size (no power-of-two resize).
    public static class SettingsArtSetup
    {
        [MenuItem("EcoQuest/Setup Settings Art")]
        static void Run()
        {
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_EcoQuest/Resources/Settings" }))
            {
                var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.isReadable = false;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            Debug.Log("Settings art ready.");
        }
    }
}
#endif
