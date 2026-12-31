#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;

namespace EcoQuest
{
    // Makes sure the story scenes are in the Build Settings, so the game can open them.
    public static class StorySceneSetup
    {
        static readonly string[] ScenePaths =
        {
            "Assets/_EcoQuest/Scenes/Opening_Story.unity",
            "Assets/_EcoQuest/Scenes/Before_Level1_Story.unity",
            "Assets/_EcoQuest/Scenes/After_Level1_Story.unity",
            "Assets/_EcoQuest/Scenes/Before_Level2_Story.unity",
            "Assets/_EcoQuest/Scenes/After_Level2_Story.unity",
            "Assets/_EcoQuest/Scenes/Before_Level3_Story.unity",
            "Assets/_EcoQuest/Scenes/After_Level3_Story.unity",
            "Assets/_EcoQuest/Scenes/Before_Level4_Story.unity",
            "Assets/_EcoQuest/Scenes/After_Level4_Story.unity",
            "Assets/_EcoQuest/Scenes/New_Year_Story.unity"
        };

        [InitializeOnLoadMethod]
        static void Check() { EditorApplication.delayCall += Add; }

        static void Add()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int before = scenes.Count;
            int old = scenes.RemoveAll(s => s.path.Contains("/Scenes/Story") && !File.Exists(s.path));     // the names before the scenes were renamed
            foreach (var path in ScenePaths)
                if (File.Exists(path) && !scenes.Exists(s => s.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            if (old == 0 && scenes.Count == before) return;
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
