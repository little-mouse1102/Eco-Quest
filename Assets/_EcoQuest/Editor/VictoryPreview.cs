using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoQuest.EditorTools
{
    // EcoQuest > Preview Victory: opens the Victory page and the seed page without playing a level.
    // It is only for the Unity editor, so it is not in the final game. It never saves anything:
    // the rewards are made up, and Home / Next Level only stop Play mode.
    [InitializeOnLoad]
    public static class VictoryPreview
    {
        const string ScenePath = "Assets/_EcoQuest/Scenes/Victory.unity";
        const string Key = "EcoQuest.VictoryPreview";   // 0 = normal play, 1..4 = the menu choices below

        [MenuItem("EcoQuest/Preview Victory/First clear (25 seeds)")] static void First() { Play(1); }
        [MenuItem("EcoQuest/Preview Victory/First clear, no No Respawn (20 seeds)")] static void TwoNew() { Play(2); }
        [MenuItem("EcoQuest/Preview Victory/Replay, new No Respawn, no Perfect Sort (15 seeds)")] static void OneNew() { Play(3); }
        [MenuItem("EcoQuest/Preview Victory/Replay, nothing new (10 seeds)")] static void NothingNew() { Play(4); }

        static VictoryPreview()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        static void Play(int choice)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Stop Play mode first", "Stop Play mode, then choose this again.", "OK");
                return;
            }
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (scene == null) { Debug.LogError("[VictoryPreview] Missing scene: " + ScenePath); return; }
            SessionState.SetInt(Key, choice);
            StartFrom(scene);
            EditorApplication.isPlaying = true;
        }

        // Play mode starts from this scene; the scene that is open now stays open and unchanged.
        static void StartFrom(SceneAsset scene)
        {
            UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene = scene;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            int choice = SessionState.GetInt(Key, 0);
            if (choice == 0) return;
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                MakeRewards(choice);
                EditorApplication.update += TakeButtons;
                SceneManager.LoadScene("Victory");   // open it again, now with the rewards above
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= TakeButtons;
                SessionState.SetInt(Key, 0);
                StartFrom(null);
                PlayerProfile.Unload();
            }
        }

        static void MakeRewards(int choice)
        {
            // trophy bits: 1 = Level Clear, 2 = Perfect Sort, 4 = No Respawn
            int[] run = { 0, 7, 3, 5, 7 };           // reached in this run
            int[] isNew = { 0, 7, 3, 4, 0 };         // reached for the first time
            int[] before = { 0, 0, 0, 20, 35 };      // seeds before this run
            int seeds = 10;
            for (int bit = 1; bit <= 4; bit *= 2) if ((isNew[choice] & bit) != 0) seeds += 5;
            VictoryState.Level = 1;
            VictoryState.AvatarsAlreadyUnlocked = choice > 2;
            VictoryState.NewTrophyMask = isNew[choice];
            VictoryState.RunTrophyMask = run[choice];
            VictoryState.SeedRewardAccount = PlayerProfile.AccountName;
            VictoryState.SeedsBeforeReward = before[choice];
            VictoryState.SeedsAfterReward = before[choice] + seeds;
            VictoryState.SeedRewardsAvailable = true;
        }

        static void TakeButtons()
        {
            var page = Object.FindObjectOfType<VictoryScene>();
            if (page == null || !page.ButtonsReady) return;
            EditorApplication.update -= TakeButtons;
            foreach (var button in new[] { page.nextButton, page.homeButton })
            {
                if (button == null) continue;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => EditorApplication.isPlaying = false);
            }
        }
    }
}
