#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEngine;

namespace EcoQuest
{
    /// <summary>One-time importer setup for the newly added EcoQuest sprite assets.</summary>
    public static class ImportedArtSetup
    {
        private const string KenneySheetFolder = "Assets/_EcoQuest/Art/SpriteSheets/KenneyPlatformer";

        [MenuItem("EcoQuest/Configure Imported Sprite Assets")]
        public static void Configure()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] folders =
            {
                "Assets/_EcoQuest/Art/Characters/Tayin",
                "Assets/_EcoQuest/Art/Characters/Ashi",
                "Assets/_EcoQuest/Art/Characters/KenneyPlatformer",
                "Assets/_EcoQuest/Art/Trash",
                "Assets/_EcoQuest/Art/Props",
                "Assets/_EcoQuest/Art/UI_Login_HUD",
                "Assets/_EcoQuest/Art/Environment/KenneyPlatformer",
                "Assets/_EcoQuest/Art/SpriteSheets/KenneyPlatformer",
                "Assets/_EcoQuest/Art/Reference",
                "Assets/_EcoQuest/Art/Vector/KenneyPlatformer"
            };

            List<string> texturePaths = new List<string>();
            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                string[] guids = AssetDatabase.FindAssets("", new[] { folder });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string extension = Path.GetExtension(path).ToLowerInvariant();
                    if (extension == ".png" || extension == ".jpg" || extension == ".jpeg")
                        texturePaths.Add(path);
                }
            }

            int configured = 0;
            int sliced = 0;
            foreach (string path in texturePaths)
            {
                string fileName = Path.GetFileName(path);
                if (path.StartsWith("Assets/_EcoQuest/Art/Characters/Tayin/", StringComparison.Ordinal)
                    && fileName != "Tayin_Push.png" && fileName != "Tayin_Sort.png" && fileName != "Tayin_Celebrate.png")
                    continue;
                if (path == "Assets/_EcoQuest/Art/Characters/Ashi/Ashi_Fall.png") continue;
                if (path.StartsWith("Assets/_EcoQuest/Art/Trash/", StringComparison.Ordinal)
                    && (fileName == "fish_skeleton.png" || fileName == "newspaper.png" || fileName == "soda_can.png" || fileName == "water_bottle.png"))
                    continue;

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                if (path.StartsWith(KenneySheetFolder + "/", StringComparison.Ordinal))
                {
                    string xmlPath = Path.ChangeExtension(path, ".xml");
                    if (File.Exists(xmlPath))
                    {
                        importer.spriteImportMode = SpriteImportMode.Multiple;
                        importer.GetSourceTextureWidthAndHeight(out int textureWidth, out int textureHeight);
                        importer.spritesheet = ReadAtlasMetadata(xmlPath, textureHeight);
                        sliced++;
                    }
                    else
                    {
                        importer.spriteImportMode = SpriteImportMode.Single;
                    }
                }
                else
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                }

                importer.SaveAndReimport();
                configured++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log("EcoQuest imported art configured: " + configured + " textures; " + sliced + " Kenney sprite sheets sliced from XML.");
        }

        private static SpriteMetaData[] ReadAtlasMetadata(string xmlPath, int textureHeight)
        {
            XmlDocument document = new XmlDocument();
            document.Load(xmlPath);
            XmlNodeList subTextures = document.SelectNodes("/TextureAtlas/SubTexture");
            List<SpriteMetaData> sprites = new List<SpriteMetaData>(subTextures.Count);
            foreach (XmlNode node in subTextures)
            {
                XmlAttributeCollection attributes = node.Attributes;
                float x = float.Parse(attributes["x"].Value, System.Globalization.CultureInfo.InvariantCulture);
                float y = float.Parse(attributes["y"].Value, System.Globalization.CultureInfo.InvariantCulture);
                float width = float.Parse(attributes["width"].Value, System.Globalization.CultureInfo.InvariantCulture);
                float height = float.Parse(attributes["height"].Value, System.Globalization.CultureInfo.InvariantCulture);
                sprites.Add(new SpriteMetaData
                {
                    name = attributes["name"].Value,
                    rect = new Rect(x, textureHeight - y - height, width, height),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                });
            }
            return sprites.ToArray();
        }
    }
}
#endif


