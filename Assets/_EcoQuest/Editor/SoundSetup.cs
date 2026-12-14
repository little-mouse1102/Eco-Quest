using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest.EditorTools
{
    public static class SoundSetup
    {
        const string BarkPath = "Assets/_EcoQuest/Audio/Ashi/dog_barking_mono.wav";
        const string TidePath = "Assets/_EcoQuest/Audio/Water/wave_02_cc0-11505__transitking__wavesound.flac";
        const string SplashPath = "Assets/_EcoQuest/Audio/Water/splash_01.ogg";

        static readonly string[] Scenes =
        {
            "Assets/_EcoQuest/Scenes/Level1_AFreshBeginning.unity",
            "Assets/_EcoQuest/Scenes/Level2_WaterwayCleanup.unity",
            "Assets/_EcoQuest/Scenes/Level3_TidalCavern.unity",
            "Assets/_EcoQuest/Scenes/Level4_Stoneworks.unity",
        };

        [MenuItem("EcoQuest/Assign Sound Effects")]
        public static void Assign()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Stop Play mode first",
                    "The scenes cannot be opened while the game is running.\nStop Play mode, then run this again.",
                    "OK");
                return;
            }

            AudioClip bark = AssetDatabase.LoadAssetAtPath<AudioClip>(BarkPath);
            AudioClip tide = AssetDatabase.LoadAssetAtPath<AudioClip>(TidePath);
            AudioClip splash = AssetDatabase.LoadAssetAtPath<AudioClip>(SplashPath);

            if (bark == null || tide == null || splash == null)
            {
                Debug.LogWarning("[SoundSetup] Missing clips. Check the three audio files are imported.");
            }

            if (!EditorUtility.DisplayDialog("Assign sound effects",
                    "This opens and saves the four level scenes.", "Continue", "Cancel"))
                return;

            int touched = 0;

            foreach (string path in Scenes)
            {
                if (!System.IO.File.Exists(path)) continue;

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                bool changed = false;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (AshiCompanion ashi in root.GetComponentsInChildren<AshiCompanion>(true))
                    {
                        if (bark == null) continue;
                        var so = new SerializedObject(ashi);
                        so.FindProperty("barkSfx").objectReferenceValue = bark;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        changed = true;
                    }

                    foreach (TidalCavern cavern in root.GetComponentsInChildren<TidalCavern>(true))
                    {
                        if (tide == null) continue;
                        var so = new SerializedObject(cavern);
                        so.FindProperty("tideLoop").objectReferenceValue = tide;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        changed = true;
                    }

                    foreach (Level1Game game in root.GetComponentsInChildren<Level1Game>(true))
                    {
                        if (splash == null) continue;
                        var so = new SerializedObject(game);
                        so.FindProperty("splashSfx").objectReferenceValue = splash;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        changed = true;
                    }
                }

                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    touched++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[SoundSetup] Assigned sound clips in {touched} scene(s).");
        }
    }
}
