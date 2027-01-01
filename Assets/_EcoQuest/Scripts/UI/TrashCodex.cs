using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    public static class TrashCodex
    {
        const bool Persist = true;
        const string LegacyPrefsKey = "EcoQuest.TrashCodex.v1";
        const string LegacyNotifiedKey = "EcoQuest.TrashCodex.Notified.v1";

        static readonly HashSet<string> seen = new HashSet<string>();
        static readonly HashSet<string> notified = new HashSet<string>();
        static bool loaded;
        static string account;
        static string attemptSeen, attemptNotified, attemptAccount;
        static bool hasAttempt;

        // the Garbage Book belongs to one account, not to the whole computer
        static string Who => string.IsNullOrEmpty(AccountManager.CurrentUser) ? "Guest" : AccountManager.CurrentUser;
        static string PrefsKey => "EcoQuest.TrashCodex.v1." + Who;
        static string NotifiedKey => "EcoQuest.TrashCodex.Notified.v1." + Who;

        public static int Count { get { EnsureLoaded(); return seen.Count; } }
        public static IEnumerable<string> All { get { EnsureLoaded(); return seen; } }

        // Older test data used Chinese display names. Map those saved keys to the current (English) item keys
        // so garbage collected in the old test level still counts as found in the Garbage Book.
        static readonly Dictionary<string, string> aliases = new Dictionary<string, string>
        {
            { "\u9c7c\u9aa8", "fish skeleton" },      // fish skeleton
            { "\u62a5\u7eb8", "newspaper" },          // newspaper
            { "\u94dd\u7f50", "aluminium can" },      // soda can
            { "\u5851\u6599\u74f6", "plastic bottle" } // water bottle
        };

        static string Key(TrashData data)
        {
            if (data == null || string.IsNullOrEmpty(data.displayName)) return string.Empty;
            return data.displayName.Trim().ToLowerInvariant();
        }

        static void EnsureLoaded()
        {
            string who = Who;
            if (loaded && account == who) return;

            loaded = true;
            account = who;
            seen.Clear();
            notified.Clear();
            if (!Persist) return;

            string saved = PlayerPrefs.GetString(PrefsKey, string.Empty);
            string savedNotified = PlayerPrefs.GetString(NotifiedKey, string.Empty);

            // Old versions stored one global Garbage Book. Delete those keys rather than copying them
            // into whoever happens to log in first, so every account starts with its own locked book.
            if (PlayerPrefs.HasKey(LegacyPrefsKey) || PlayerPrefs.HasKey(LegacyNotifiedKey))
            {
                PlayerPrefs.DeleteKey(LegacyPrefsKey);
                PlayerPrefs.DeleteKey(LegacyNotifiedKey);
                PlayerPrefs.Save();
            }

            LoadSet(saved, seen);
            LoadSet(savedNotified, notified);
        }

        static void LoadSet(string saved, HashSet<string> target)
        {
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string key in saved.Split('|'))
            {
                if (string.IsNullOrEmpty(key)) continue;
                target.Add(key);
                string current;
                if (aliases.TryGetValue(key, out current)) target.Add(current);
            }
        }

        public static void BeginAttempt()
        {
            EnsureLoaded();
            attemptSeen = string.Join("|", seen);
            attemptNotified = string.Join("|", notified);
            attemptAccount = Who;
            hasAttempt = true;
        }

        public static void CommitAttempt()
        {
            hasAttempt = false;
            attemptSeen = null;
            attemptNotified = null;
            attemptAccount = null;
        }

        public static void RollbackAttempt()
        {
            if (!hasAttempt) return;
            if (attemptAccount != Who)
            {
                CommitAttempt();
                return;
            }
            EnsureLoaded();
            seen.Clear();
            notified.Clear();
            LoadSet(attemptSeen, seen);
            LoadSet(attemptNotified, notified);
            Save();
            SaveNotified();
            CommitAttempt();
        }

        static void Save()
        {
            if (!Persist) return;
            PlayerPrefs.SetString(PrefsKey, string.Join("|", seen));
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        static void SaveNotified()
        {
            if (!Persist) return;
            PlayerPrefs.SetString(NotifiedKey, string.Join("|", notified));
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        // true while a found item has not yet shown its "new entry" unlock effect in the Garbage Book
        public static bool IsNew(TrashData data)
        {
            EnsureLoaded();
            string key = Key(data);
            return key.Length > 0 && seen.Contains(key) && !notified.Contains(key);
        }

        // call after the "new entry" effect for this item has been shown
        public static void MarkNotified(TrashData data)
        {
            EnsureLoaded();
            string key = Key(data);
            if (key.Length == 0 || !notified.Add(key)) return;
            SaveNotified();
        }

        public static bool IsUnlocked(TrashData data)
        {
            EnsureLoaded();
            string key = Key(data);
            return key.Length > 0 && seen.Contains(key);
        }

        public static bool Unlock(TrashData data)
        {
            EnsureLoaded();
            string key = Key(data);
            if (key.Length == 0 || !seen.Add(key)) return false;
            Save();
            return true;
        }

        public static void Reset()
        {
            seen.Clear();
            notified.Clear();
            CommitAttempt();
            loaded = true;
            account = Who;
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.DeleteKey(NotifiedKey);
            // also remove any old global keys, so they can never be migrated into another account
            PlayerPrefs.DeleteKey(LegacyPrefsKey);
            PlayerPrefs.DeleteKey(LegacyNotifiedKey);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        // Cloud save: copy the two sets out so they can be serialized.
        public static void Export(out List<string> seenList, out List<string> notifiedList)
        {
            EnsureLoaded();
            seenList = new List<string>(seen);
            notifiedList = new List<string>(notified);
        }

        // Cloud save: replace the two sets from a downloaded payload.
        public static void Import(List<string> seenList, List<string> notifiedList)
        {
            seen.Clear();
            notified.Clear();
            if (seenList != null)
                foreach (string k in seenList)
                    if (!string.IsNullOrEmpty(k)) seen.Add(k);
            if (notifiedList != null)
                foreach (string k in notifiedList)
                    if (!string.IsNullOrEmpty(k)) notified.Add(k);
            loaded = true;
            account = Who;
            Save();
            SaveNotified();
        }

        static readonly Dictionary<string, string> notes = new Dictionary<string, string>
        {
            { "burst balloon", "A red balloon popped at midnight. Its ribbon is still caught in the snowy bush." },
            { "firework box", "The last rocket lit up the sky. A box of empty tubes stayed behind on the ledge." },
            { "insect spray", "The tide left this spray bottle by the rocks. A little liquid still sloshes inside." },
            { "newspaper", "Yesterday's headlines, dropped here by someone in a hurry. Paper like this rots into the soil within weeks." },
            { "cardboard box", "The goods are gone, but the box is still here." },
            { "paper bag", "Every supermarket trip means another paper bag to carry things home." },
            { "plastic bottle", "The water went down someone's throat, but the empty bottle stayed on the ground." },
            { "plastic bag", "So thin, so small — how long before this bag disappears in the soil?" },
            { "detergent jug", "A heavy jug, cap still on. Whatever was inside has long since drained away." },
            { "aluminium can", "Soda has been all the rage with the kids lately." },
            { "green glass bottle", "It is chipped and cracked, yet it still shines in the sun." },
            { "blue t-shirt", "Dried stiff by the sun. A name is still sewn inside the collar." },
            { "banana peel", "The ants are already queuing up for it." },
            { "fish skeleton", "Someone cooked this fish and ate it down to the bones." },
            { "battery", "It is dead. Leaving it in the soil cannot hurt anything — or can it?" },
            { "hazardous container", "The warning label is worn, but a warning is still a warning." },
        };

        static readonly Dictionary<string, string> materialNotes = new Dictionary<string, string>
        {
            { "burst balloon", "Thin rubber and a ribbon." },
            { "firework box", "Cardboard tubes with traces of soot." },
            { "insect spray", "A plastic bottle with pesticide residue." },
            { "newspaper", "Made of paper." },
            { "cardboard box", "Made of cardboard." },
            { "paper bag", "Made of paper." },
            { "plastic bottle", "Made of PET plastic." },
            { "plastic bag", "Made of thin plastic film." },
            { "detergent jug", "Made of rigid plastic." },
            { "aluminium can", "Made of aluminium." },
            { "green glass bottle", "Made of glass." },
            { "blue t-shirt", "Made of cotton fabric." },
            { "banana peel", "Made of natural plant matter." },
            { "fish skeleton", "Made of natural bone." },
            { "battery", "Made of metal and chemical compounds that can leak harmful substances into soil and water." },
            { "hazardous container", "Made of thick plastic and chemical residue that can harm people and the environment." },
        };

        public static string Note(TrashData data)
        {
            string key = Key(data);
            if (key.Length > 0 && notes.TryGetValue(key, out string text)) return text;
            return data != null ? data.displayName + " — a kind of trash you have not found before." : string.Empty;
        }

        public static string MaterialNote(TrashData data)
        {
            string key = Key(data);
            if (key.Length > 0 && materialNotes.TryGetValue(key, out string text)) return text;
            return string.Empty;
        }
    }
}
