using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest.EditorTools
{
    public static class UnlockCardSetup
    {
        const string FramePath = "Assets/_EcoQuest/Art/UI_Login_HUD/Cards/UnlockCardFrame.png";
        const string BadgePath = "Assets/_EcoQuest/Art/UI_Login_HUD/Cards/UnlockNewBadge.png";
        const string SfxPath = "Assets/_EcoQuest/Audio/KenneyInterface/confirmation_002.ogg";

        static readonly string[] Scenes =
        {
            "Assets/_EcoQuest/Scenes/Level1_AFreshBeginning.unity",
            "Assets/_EcoQuest/Scenes/Level2_WaterwayCleanup.unity",
            "Assets/_EcoQuest/Scenes/Level3_TidalCavern.unity",
            "Assets/_EcoQuest/Scenes/Level4_Stoneworks.unity",
        };


        [MenuItem("EcoQuest/Assign Unlock Card Sprites")]
        public static void Assign()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Stop Play mode first",
                    "The scenes cannot be opened while the game is running.\nStop Play mode, then run this again.",
                    "OK");
                return;
            }

            Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
            Sprite badge = AssetDatabase.LoadAssetAtPath<Sprite>(BadgePath);
            AudioClip sfx = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxPath);
            if (sfx == null)
                Debug.LogWarning("[UnlockCardSetup] Missing audio clip: " + SfxPath +
                                 ". The card will be silent until it is assigned.");

            if (frame == null || badge == null)
            {
                Debug.LogError("[UnlockCardSetup] Put the two PNGs under " +
                               "Assets/_EcoQuest/Art/UI_Login_HUD/Cards/ and set them to Sprite (2D and UI) first.");
                return;
            }

            if (!EditorUtility.DisplayDialog("Assign unlock card art",
                    "This opens and saves the four level scenes.", "Continue", "Cancel"))
                return;

            int scenesTouched = 0;

            foreach (string path in Scenes)
            {
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning("[UnlockCardSetup] Missing scene: " + path);
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                bool changed = false;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Level1Game game in root.GetComponentsInChildren<Level1Game>(true))
                    {
                        var so = new SerializedObject(game);
                        so.FindProperty("unlockCardFrame").objectReferenceValue = frame;
                        so.FindProperty("unlockNewBadge").objectReferenceValue = badge;
                        if (sfx != null) so.FindProperty("unlockSfx").objectReferenceValue = sfx;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        changed = true;
                    }
                }

                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    scenesTouched++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[UnlockCardSetup] Assigned art in {scenesTouched} scene(s).");
        }
    }
}
