using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest.EditorTools
{
    public static class MusicSetup
    {
        const string LoginScene = "Assets/_EcoQuest/Scenes/Login.unity";
        const string EndingScene = "Assets/_EcoQuest/Scenes/Ending.unity";
        const string Level1Scene = "Assets/_EcoQuest/Scenes/Level1_AFreshBeginning.unity";
        const string Level2Scene = "Assets/_EcoQuest/Scenes/Level2_WaterwayCleanup.unity";
        const string Level3Scene = "Assets/_EcoQuest/Scenes/Level3_TidalCavern.unity";
        const string Level4Scene = "Assets/_EcoQuest/Scenes/Level4_Stoneworks.unity";

        const string IntroBgmPath = "Assets/_EcoQuest/Audio/BGM/feel_good_island_loop.ogg";
        const string Level1BgmPath = "Assets/_EcoQuest/Audio/BGM/menumusicloop-tiggo.ogg";
        const string Level2BgmPath = "Assets/_EcoQuest/Audio/BGM/lost in the meadows_0.flac";
        const string Level3BgmPath = "Assets/_EcoQuest/Audio/BGM/sunset_plains.wav";
        const string Level4BgmPath = "Assets/_EcoQuest/Audio/BGM/chill_jungle_ambient.ogg";
        const string EndingBgmPath = "Assets/_EcoQuest/Audio/BGM/Glizzy Elf Forest LOOP.wav";

        [MenuItem("EcoQuest/Assign Music")]
        public static void Assign()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Stop Play mode first",
                    "The scenes cannot be opened while the game is running.\nStop Play mode, then run this again.",
                    "OK");
                return;
            }

            string[] paths =
            {
                IntroBgmPath, Level1BgmPath, Level2BgmPath,
                Level3BgmPath, Level4BgmPath, EndingBgmPath,
            };
            var clips = new AudioClip[paths.Length];
            bool missing = false;
            for (int i = 0; i < paths.Length; i++)
            {
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
                if (clips[i] == null)
                {
                    Debug.LogError("[MusicSetup] Missing BGM: " + paths[i]);
                    missing = true;
                }
            }
            if (missing) return;

            if (!EditorUtility.DisplayDialog("Assign music",
                    "This opens and saves six scenes.", "Continue", "Cancel"))
                return;

            SetLevelMusic(Level1Scene, clips[1], .35f);
            SetLevelMusic(Level2Scene, clips[2], .35f);
            SetLevelMusic(Level3Scene, clips[3], .28f);
            SetLevelMusic(Level4Scene, clips[4], .32f);
            SetLoginMusic(clips[0]);
            SetEndingMusic(clips[5], .35f);
            AssetDatabase.SaveAssets();
            Debug.Log("[MusicSetup] Assigned music in 6 scene(s).");
        }

        static void SetLevelMusic(string scenePath, AudioClip clip, float volume)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Level1Game game in root.GetComponentsInChildren<Level1Game>(true))
                {
                    MusicPlayer player = game.GetComponent<MusicPlayer>();
                    if (player == null) player = game.gameObject.AddComponent<MusicPlayer>();
                    SetClip(player, clip, volume);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void SetLoginMusic(AudioClip clip)
        {
            var scene = EditorSceneManager.OpenScene(LoginScene, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (IntroCutscene intro in root.GetComponentsInChildren<IntroCutscene>(true))
                {
                    MusicPlayer player = intro.GetComponent<MusicPlayer>();
                    if (player == null) player = intro.gameObject.AddComponent<MusicPlayer>();
                    SetClip(player, clip, .4f);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void SetEndingMusic(AudioClip clip, float volume)
        {
            var scene = EditorSceneManager.OpenScene(EndingScene, OpenSceneMode.Single);
            MusicPlayer player = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                player = root.GetComponentInChildren<MusicPlayer>(true);
                if (player != null) break;
            }
            if (player == null)
            {
                var go = new GameObject("BGM");
                player = go.AddComponent<MusicPlayer>();
            }
            SetClip(player, clip, volume);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void SetClip(MusicPlayer player, AudioClip clip, float volume)
        {
            var so = new SerializedObject(player);
            so.FindProperty("clip").objectReferenceValue = clip;
            so.FindProperty("volume").floatValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
