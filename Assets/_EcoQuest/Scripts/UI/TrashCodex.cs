using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    public static class TrashCodex
    {
        const bool Persist = true;
        const string PrefsKey = "EcoQuest.TrashCodex.v1";

        static readonly HashSet<string> seen = new HashSet<string>();
        static readonly HashSet<string> notified = new HashSet<string>();
        static bool loaded;
        const string NotifiedKey = "EcoQuest.TrashCodex.Notified.v1";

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
            if (loaded) return;
            loaded = true;
            if (!Persist) return;
            string saved = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(saved))
            {
                foreach (string key in saved.Split('|'))
                {
                    if (string.IsNullOrEmpty(key)) continue;
                    seen.Add(key);
                    string current;
                    if (aliases.TryGetValue(key, out current)) seen.Add(current);
                }
            }
            string savedNotified = PlayerPrefs.GetString(NotifiedKey, string.Empty);
            if (!string.IsNullOrEmpty(savedNotified))
            {
                foreach (string key in savedNotified.Split('|'))
                {
                    if (string.IsNullOrEmpty(key)) continue;
                    notified.Add(key);
                    string current;
                    if (aliases.TryGetValue(key, out current)) notified.Add(current);
                }
            }
        }

        static void Save()
        {
            if (!Persist) return;
            PlayerPrefs.SetString(PrefsKey, string.Join("|", seen));
            PlayerPrefs.Save();
        }

        static void SaveNotified()
        {
            if (!Persist) return;
            PlayerPrefs.SetString(NotifiedKey, string.Join("|", notified));
            PlayerPrefs.Save();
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
            loaded = true;
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.DeleteKey(NotifiedKey);
            PlayerPrefs.Save();
        }

        static readonly Dictionary<string, string> notes = new Dictionary<string, string>
        {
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

        public static string Note(TrashData data)
        {
            string key = Key(data);
            if (key.Length > 0 && notes.TryGetValue(key, out string text)) return text;
            return data != null ? data.displayName + " — a kind of trash you have not found before." : string.Empty;
        }
    }
}
