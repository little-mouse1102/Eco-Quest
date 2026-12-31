using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoQuest
{
    // 12 badges, saved per account in the player's profile:
    //   for each level 1-4:  Clear, Perfect Sort (every piece of trash in the right bin on the first try), No Respawn (never sent back to a checkpoint)
    // Level scripts only need three one-line calls:
    //   Achievements.WrongSort();       // when a piece of trash is put in the wrong bin
    //   Achievements.Respawned();       // when the player is sent back to a checkpoint
    //   Achievements.LevelCleared(n);   // when level n (1-4) is finished; this also unlocks the avatars (PlayerProfile.MarkLevelCleared)
    public static class Achievements
    {
        public const int Levels = 4;
        public const int Total = Levels * 3;
        public enum Kind { Clear, PerfectSort, NoRespawn }

        static bool wrongSort, respawned;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
        }

        // A new attempt starts when the player comes back from Home / Loading / Saving / Login,
        // or when the player explicitly chooses Restart. Restart is a fresh attempt, so its
        // caller must also call ResetAttempt(); a cached LoadingScreen does not reload "Loading".
        static void OnScene(Scene s, LoadSceneMode m)
        {
            if (s.name == "Home" || s.name == "Loading" || s.name == "Saving" || s.name == "Login") { wrongSort = false; respawned = false; }
        }

        public static void WrongSort() { wrongSort = true; }
        public static void Respawned() { respawned = true; }

        // Explicit Restart starts a clean attempt. Without this, the cached LoadingScreen
        // transition keeps the previous run's flags and a perfect restart cannot earn trophies.
        public static void ResetAttempt()
        {
            wrongSort = false;
            respawned = false;
        }

        // Snapshot/restore the current attempt's mistakes when the player saves mid-level.
        public static bool WrongSortHappened => wrongSort;
        public static bool RespawnedHappened => respawned;
        public static void RestoreAttempt(bool hadWrongSort, bool hadRespawned)
        {
            wrongSort = hadWrongSort;
            respawned = hadRespawned;
        }

        public static void LevelCleared(int level)
        {
            if (level < 1 || level > Levels) return;
            var p = PlayerProfile.Current;
            int bit = 1 << (level - 1);
            // The avatar pair for this level unlocks the first time that level is cleared.
            // A replay (or a clear after a higher level was already cleared) must show the
            // "already unlocked" wording instead of "New Avatars Unlocked!".
            VictoryState.AvatarsAlreadyUnlocked = p.levelsCleared >= level;
            // Remember only the trophies newly earned by this clear. A trophy earned earlier must
            // not show "New" again on a replay.
            bool newClear = (p.clearMask & bit) == 0;
            bool newPerfect = !wrongSort && (p.perfectMask & bit) == 0;
            bool newNoRespawn = !respawned && (p.noRespawnMask & bit) == 0;
            VictoryState.NewTrophyMask = (newClear ? 1 : 0) | (newPerfect ? 2 : 0) | (newNoRespawn ? 4 : 0);
            // What the player did in this run. The Victory page lights up only these trophies;
            // the Achievements book still keeps every trophy from the earlier runs.
            VictoryState.RunTrophyMask = 1 | (!wrongSort ? 2 : 0) | (!respawned ? 4 : 0);
            // Seeds: 10 for every clear, and 5 for each trophy only the first time it is earned in this level.
            int previousSeeds = Mathf.Max(0, p.seeds);
            int trophySeeds = (newClear ? 5 : 0) + (newPerfect ? 5 : 0) + (newNoRespawn ? 5 : 0);
            p.seeds = (int)System.Math.Min(int.MaxValue, (long)previousSeeds + 10 + trophySeeds);
            VictoryState.SeedRewardAccount = PlayerProfile.AccountName;
            VictoryState.SeedsBeforeReward = previousSeeds;
            VictoryState.SeedsAfterReward = p.seeds;
            VictoryState.SeedRewardsAvailable = true;
            // Only a first clear that actually unlocks a new next level should make the Map
            // replay the grey-next-level reveal. Replaying an old level must leave the Map intact.
            if (newClear && p.levelsCleared < level)
                VictoryState.RememberPendingMapReveal(level);
            p.clearMask |= bit;
            if (!wrongSort) p.perfectMask |= bit;
            if (!respawned) p.noRespawnMask |= bit;
            wrongSort = false; respawned = false;
            p.Save();
            PlayerProfile.MarkLevelCleared(level);
        }

        public static bool Has(Kind kind, int level)
        {
            var p = PlayerProfile.Current;
            int bit = 1 << (level - 1);
            switch (kind)
            {
                case Kind.Clear: return (p.clearMask & bit) != 0;
                case Kind.PerfectSort: return (p.perfectMask & bit) != 0;
                default: return (p.noRespawnMask & bit) != 0;
            }
        }

        public static int Count
        {
            get
            {
                int n = 0;
                for (int l = 1; l <= Levels; l++)
                    for (int k = 0; k < 3; k++) if (Has((Kind)k, l)) n++;
                return n;
            }
        }
    }
}
