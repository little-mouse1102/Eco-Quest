using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EcoQuest.EditorTools
{
    [InitializeOnLoad]
    public static class StoryAudioLibrarySetup
    {
        const string LibraryPath = "Assets/_EcoQuest/Resources/StoryAudioLibrary.asset";
        static bool scheduled;

        static StoryAudioLibrarySetup() { Schedule(); }

        public static void Schedule()
        {
            if (scheduled) return;
            scheduled = true;
            EditorApplication.delayCall += SyncIfNeeded;
        }

        static void SyncIfNeeded()
        {
            scheduled = false;
            Sync();
        }

        [MenuItem("EcoQuest/Rebuild Story Audio Library")]
        public static void Sync()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var clips = new List<AudioClip>();
            foreach (var folder in StoryAudioLibrary.SourceFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!IsSource(path)) continue;
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip != null) clips.Add(clip);
                }
            }
            clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var library = AssetDatabase.LoadAssetAtPath<StoryAudioLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<StoryAudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            if (SameClips(library.clips, clips)) return;

            library.clips = clips.ToArray();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            Debug.Log("Story audio library: " + library.clips.Length + " clips");
        }

        static bool SameClips(AudioClip[] current, List<AudioClip> clips)
        {
            if (current == null || current.Length != clips.Count) return false;
            for (int i = 0; i < clips.Count; i++)
                if (current[i] != clips[i]) return false;
            return true;
        }

        public static bool Affects(string[] paths)
        {
            if (paths == null) return false;
            for (int i = 0; i < paths.Length; i++)
                if (IsSource(paths[i])) return true;
            return false;
        }

        static bool IsSource(string path)
        {
            if (path == null) return false;
            foreach (var folder in StoryAudioLibrary.SourceFolders)
                if (path.StartsWith(folder + "/")) return true;
            return false;
        }
    }

    public class StoryAudioAssetWatcher : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (StoryAudioLibrarySetup.Affects(importedAssets) || StoryAudioLibrarySetup.Affects(deletedAssets)
                || StoryAudioLibrarySetup.Affects(movedAssets) || StoryAudioLibrarySetup.Affects(movedFromAssetPaths))
                StoryAudioLibrarySetup.Schedule();
        }
    }

    public class StoryAudioBuildSetup : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return 0; } }
        public void OnPreprocessBuild(BuildReport report) { StoryAudioLibrarySetup.Sync(); }
    }
}
