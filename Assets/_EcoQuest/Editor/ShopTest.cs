using UnityEditor;
using UnityEngine;

namespace EcoQuest.EditorTools
{
    // EcoQuest > Shop Test: quick help for testing the Garden Shop. Only inside the Unity editor, so it
    // is not in the final game. It changes and SAVES the player who is logged in, so use a test account.
    public static class ShopTest
    {
        const string KeepAccount = "555";        // kept clean for the trailer

        [MenuItem("EcoQuest/Shop Test/Give 200 seeds")]
        static void Seeds()
        {
            if (!Ready()) return;
            PlayerProfile.Current.seeds += 200;
            GardenDecor.SaveUsed(PlayerProfile.Current.decorUsed);
            Debug.Log("[ShopTest] " + PlayerProfile.AccountName + " has " + PlayerProfile.Current.seeds + " seeds now.");
        }

        [MenuItem("EcoQuest/Shop Test/Unlock all decorations")]
        static void Unlock()
        {
            if (!Ready()) return;
            PlayerProfile.Current.decorMask |= (1 << GardenDecor.Count) - 1;
            GardenDecor.SaveUsed(PlayerProfile.Current.decorUsed);
            Debug.Log("[ShopTest] " + PlayerProfile.AccountName + " owns every decoration. Close the shop and open it again.");
        }

        // opens the lock of the fireworks as long as the ranking level is not finished yet
        [MenuItem("EcoQuest/Shop Test/Ranking level cleared (fireworks lock)")]
        static void RankingLevel()
        {
            if (!Ready()) return;
            PlayerProfile.MarkRankingLevelCleared();
            Debug.Log("[ShopTest] " + PlayerProfile.AccountName + " cleared the ranking level. Click the lock of the fireworks in the shop.");
        }

        [MenuItem("EcoQuest/Shop Test/Start again (no decorations, 0 seeds)")]
        static void Clear()
        {
            if (!Ready()) return;
            PlayerProfile.Current.decorMask = 0;
            PlayerProfile.Current.decorLockOpen = 0;       // all the locks are back
            PlayerProfile.Current.newLevelCleared = 0;
            PlayerProfile.Current.newLevelGift = 0;         // the gift on the notice board too
            PlayerProfile.Current.seeds = 0;
            GardenDecor.SaveUsed(0);
            Debug.Log("[ShopTest] " + PlayerProfile.AccountName + " has no decorations, 0 seeds, and every lock is closed again. Close the shop and open it again.");
        }

        static bool Ready()
        {
            string problem = !EditorApplication.isPlaying ? "Press Play, log in and go to Home first."
                : PlayerProfile.AccountName == KeepAccount ? "Account 555 is kept for the trailer. Use another account." : null;
            if (problem == null) return true;
            EditorUtility.DisplayDialog("Shop Test", problem, "OK");
            return false;
        }
    }
}
