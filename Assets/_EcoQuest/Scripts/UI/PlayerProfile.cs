using System;
using System.IO;
using UnityEngine;

namespace EcoQuest
{
    // Everything that belongs to one account's profile, saved per account in its own small file
    // (profile_<name>.json next to accounts.json). Other scripts only need:
    //   PlayerProfile.Current.DisplayName / .avatar
    //   PlayerProfile.MarkLevelCleared(n)     <- call this when level n is finished (unlocks avatar set n)
    [Serializable]
    public class PlayerProfile
    {
        public string displayName = "";     // shown on Home; the login name never changes
        public const string DefaultDisplayName = "player";
        public string avatar = "Tayin_0";   // "<Tayin|Ashi>_<0-4>"
        public string gender = "";          // "", "Boy", "Girl", "Secret"
        public int age;                     // 0 = not set
        public int levelsCleared;           // 0-4: highest level finished
        public int avatarUnlockSeen;        // 0-4: highest avatar tier whose unlock effect has already been shown
        public int homeGardenSeen;          // not used any more: the garden now shows what the player chose in the shop
        public int noticeSeen;              // newest notice board update already opened (red dot, see HomeNotice.cs)
        public int achievementSeenMask;     // 12 bits: achievements whose unlock effect has already been shown
        public bool profileSaved;           // false for a new player (Home shows "Click to edit")
        public bool seenStory;              // the first story scene has been shown (see StoryDirector.cs)
        public bool seenTownStory;          // the grey town story before Level 1 has been shown (see TownStoryDirector.cs)
        public bool seenTownCleanStory;     // the clean town story after Level 1 has been shown (see TownCleanDirector.cs)
        public bool seenParkStartStory;     // the park story before Level 2 has been shown (see ParkStoryDirector.cs)
        public bool seenParkStory;          // the park story after Level 2 has been shown (see ParkCleanDirector.cs)
        public bool seenBeachStartStory;    // the beach story before Level 3 has been shown (see BeachStoryDirector.cs)
        public bool seenBeachStory;         // the beach story after Level 3 has been shown (see BeachCleanDirector.cs)
        public bool seenPortalStartStory;   // the broken portal story before Level 4 has been shown (see PortalStoryDirector.cs)
        public bool seenPortalStory;        // the last story, before the Ending, has been shown (see PortalCleanDirector.cs)
        public bool seenHomeTutorial;       // for the new-player tutorial later
        public int clearMask, perfectMask, noRespawnMask;   // achievements: bit n-1 = level n (see Achievements.cs)
        public int seeds;                   // shared by victory rewards and the Home wallet
        public int decorMask;               // garden decorations owned from the shop (see GardenDecor.cs)
        public int decorUsed;               // which of them the player put on Home (same bits)
        public int decorLockOpen;           // decorations whose lock was opened in the shop (same bits)
        public int newLevelCleared;         // 1 once the new extra level is cleared: unlocks the fireworks decoration
        public int newLevelGift;            // 1 once the seeds for the first win of that level were claimed on the notice board

        public const int MaxLevel = 4;

        static PlayerProfile current;
        static string currentFor;

        public static string AccountName
        {
            get { return string.IsNullOrEmpty(AccountManager.CurrentUser) ? "Guest" : AccountManager.CurrentUser; }
        }

        public static PlayerProfile Current
        {
            get
            {
                if (current == null || currentFor != AccountName) Load(AccountName);
                return current;
            }
        }

        public string DisplayName
        {
            // The in-game name is independent from the login name: new players start as "player"
            // until they edit and save their profile. After that, whatever they choose is kept,
            // including a name that happens to match their login name.
            get
            {
                if (string.IsNullOrWhiteSpace(displayName)) return DefaultDisplayName;
                return displayName.Trim();
            }
        }

        static string PathFor(string account)
        {
            string safe = account;
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
            return Path.Combine(Application.persistentDataPath, "profile_" + safe + ".json");
        }

        // A brand-new account always starts with a clean profile file, even if an old/orphan
        // profile_<name>.json was left behind from earlier test data.
        public static void CreateNew(string account)
        {
            current = new PlayerProfile();
            currentFor = account;
            current.Save();
        }

        public static bool Exists(string account)
        {
            try { return File.Exists(PathFor(account)); }
            catch (Exception) { return false; }
        }

        // Drop the in-memory profile when logging out; the next account loads its own file.
        public static void Unload()
        {
            current = null;
            currentFor = null;
        }

        public static void Load(string account)
        {
            PlayerProfile p = null;
            try
            {
                string f = PathFor(account);
                if (File.Exists(f)) p = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(f));
            }
            catch (Exception e) { Debug.LogWarning("Could not read profile: " + e.Message); }
            if (p == null) p = new PlayerProfile();
            if (string.IsNullOrEmpty(p.avatar)) p.avatar = "Tayin_0";
            p.levelsCleared = Mathf.Clamp(p.levelsCleared, 0, MaxLevel);
            p.avatarUnlockSeen = Mathf.Clamp(p.avatarUnlockSeen, 0, p.levelsCleared);
            current = p;
            currentFor = account;
        }

        public void Save()
        {
            WriteFile();
            CloudSave.MarkDirty();
        }

        void WriteFile()
        {
            try { File.WriteAllText(PathFor(currentFor ?? AccountName), JsonUtility.ToJson(this, true)); }
            catch (Exception e) { Debug.LogWarning("Could not save profile: " + e.Message); }
        }

        // Cloud save: adopt a profile downloaded from the server, without scheduling another push.
        public static void Import(PlayerProfile p)
        {
            if (p == null) return;
            current = p;
            currentFor = AccountName;
            if (string.IsNullOrEmpty(p.avatar)) p.avatar = "Tayin_0";
            p.levelsCleared = Mathf.Clamp(p.levelsCleared, 0, MaxLevel);
            p.avatarUnlockSeen = Mathf.Clamp(p.avatarUnlockSeen, 0, p.levelsCleared);
            p.WriteFile();
        }

        // true if another account already uses this custom in-game name (case ignored).
        // Accounts still showing the default "player" do not reserve any name, and the default
        // itself may be shared by any number of players.
        public static bool IsNameTaken(string name)
        {
            name = (name ?? "").Trim();
            if (string.Equals(name, DefaultDisplayName, StringComparison.OrdinalIgnoreCase)) return false;
            foreach (string acc in AccountManager.AllNames())
            {
                if (string.Equals(acc, AccountName, StringComparison.OrdinalIgnoreCase)) continue;
                string shown = null;
                try
                {
                    string f = PathFor(acc);
                    if (File.Exists(f))
                    {
                        var o = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(f));
                        if (o != null && !string.IsNullOrWhiteSpace(o.displayName))
                            shown = o.displayName.Trim();
                    }
                }
                catch (Exception) { }
                if (shown != null && string.Equals(shown, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ---- avatars: tier 0 is free, tier n opens when level n is cleared ----
        public static void ParseAvatar(string id, out string species, out int tier)
        {
            species = "Tayin"; tier = 0;
            if (string.IsNullOrEmpty(id)) return;
            int u = id.IndexOf('_');
            if (u <= 0) return;
            species = id.Substring(0, u);
            int.TryParse(id.Substring(u + 1), out tier);
            tier = Mathf.Clamp(tier, 0, MaxLevel);
        }

        public bool IsUnlocked(int tier) { return tier <= 0 || levelsCleared >= tier; }

        public bool IsUnlocked(string avatarId)
        {
            string sp; int tier; ParseAvatar(avatarId, out sp, out tier);
            return IsUnlocked(tier);
        }

        // Call when the player finishes a level (1-4).
        public static void MarkLevelCleared(int level)
        {
            var p = Current;
            level = Mathf.Clamp(level, 0, MaxLevel);
            if (level <= p.levelsCleared) return;
            p.levelsCleared = level;
            p.Save();
        }

        // Call when the player finishes the new ranking level: the lock of the fireworks in the shop can be opened.
        public static void MarkRankingLevelCleared()
        {
            var p = Current;
            if (p.newLevelCleared > 0) return;
            p.newLevelCleared = 1;
            p.Save();
        }
    }
}
