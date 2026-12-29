#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace EcoQuest
{
    // Makes sure the Story scene is in the Build Settings, so the game can open it.
    public static class StorySceneSetup
    {
        const string ScenePath = "Assets/_EcoQuest/Scenes/Story.unity";

        [InitializeOnLoadMethod]
        static void Check() { EditorApplication.delayCall += Add; }

        static void Add()
        {
            if (!File.Exists(ScenePath)) return;
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes) if (s.path == ScenePath) return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
