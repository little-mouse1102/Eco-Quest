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
            "Assets/_EcoQuest/Scenes/Story.unity",
            "Assets/_EcoQuest/Scenes/Story_Town.unity",
            "Assets/_EcoQuest/Scenes/Story_Town_Clean.unity",
            "Assets/_EcoQuest/Scenes/Story_Park.unity",
            "Assets/_EcoQuest/Scenes/Story_Park_Clean.unity",
            "Assets/_EcoQuest/Scenes/Story_Beach.unity",
            "Assets/_EcoQuest/Scenes/Story_Beach_Clean.unity",
            "Assets/_EcoQuest/Scenes/Story_Portal.unity",
            "Assets/_EcoQuest/Scenes/Story_Portal_Clean.unity"
        };

        [InitializeOnLoadMethod]
        static void Check() { EditorApplication.delayCall += Add; }

        static void Add()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int before = scenes.Count;
            foreach (var path in ScenePaths)
                if (File.Exists(path) && !scenes.Exists(s => s.path == path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            if (scenes.Count == before) return;
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
