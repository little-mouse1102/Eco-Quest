using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // Mid-level progress: which pieces of trash are already sorted / carried in the backpack.
    // Saved per account and per level scene, so leaving with Save? and coming back keeps the
    // already-sorted pieces gone and only restores the remaining ones.
    public static class LevelProgress
    {
        static string Base(string level)
        {
            return "EcoQuest.LevelProgress." + PlayerProfile.AccountName + "." + level;
        }

        public static string Normalize(TrashData data)
        {
            if (data == null || string.IsNullOrEmpty(data.displayName)) return string.Empty;
            return data.displayName.Trim().ToLowerInvariant();
        }

        public static void Save(string level, IEnumerable<string> sorted, IEnumerable<string> carried)
        {
            PlayerPrefs.SetString(Base(level) + ".Sorted", string.Join("|", sorted));
            PlayerPrefs.SetString(Base(level) + ".Carried", string.Join("|", carried));
            PlayerPrefs.Save();
        }

        public static bool Load(string level, out List<string> sorted, out List<string> carried)
        {
            sorted = new List<string>();
            carried = new List<string>();
            string sk = Base(level) + ".Sorted", ck = Base(level) + ".Carried";
            if (!PlayerPrefs.HasKey(sk) && !PlayerPrefs.HasKey(ck)) return false;
            string s = PlayerPrefs.GetString(sk, string.Empty);
            string c = PlayerPrefs.GetString(ck, string.Empty);
            if (!string.IsNullOrEmpty(s))
                foreach (string k in s.Split('|'))
                    if (!string.IsNullOrEmpty(k)) sorted.Add(k);
            if (!string.IsNullOrEmpty(c))
                foreach (string k in c.Split('|'))
                    if (!string.IsNullOrEmpty(k)) carried.Add(k);
            return sorted.Count > 0 || carried.Count > 0;
        }

        public static void Clear(string level)
        {
            PlayerPrefs.DeleteKey(Base(level) + ".Sorted");
            PlayerPrefs.DeleteKey(Base(level) + ".Carried");
            PlayerPrefs.Save();
        }
    }

    // Holds the snapshot taken when Home is pressed in a level, until the Save?/No prompt on Home
    // is answered. Yes actually commits it; No and Escape throw it away.
    public static class LevelSavePrompt
    {
        public static bool HasPending { get; private set; }
        static string level;
        static string sorted;
        static string carried;

        public static void Begin(string sceneName, IEnumerable<TrashData> sortedItems, IEnumerable<TrashData> carriedItems)
        {
            level = sceneName;
            var s = new List<string>();
            foreach (var d in sortedItems)
            {
                string k = LevelProgress.Normalize(d);
                if (k.Length > 0) s.Add(k);
            }
            var c = new List<string>();
            foreach (var d in carriedItems)
            {
                string k = LevelProgress.Normalize(d);
                if (k.Length > 0) c.Add(k);
            }
            sorted = string.Join("|", s);
            carried = string.Join("|", c);
            HasPending = true;
        }

        public static void CommitAndSaving()
        {
            if (HasPending) LevelProgress.Save(level, Split(sorted), Split(carried));
            Clear();
            Time.timeScale = 1f;
            LoadingScreen.GoSaving("Home");
        }

        public static void DiscardAndLoading()
        {
            Clear();
            Time.timeScale = 1f;
            LoadingScreen.Go("Home");
        }

        public static void Clear()
        {
            HasPending = false;
            level = null; sorted = null; carried = null;
        }

        static IEnumerable<string> Split(string value)
        {
            if (string.IsNullOrEmpty(value)) yield break;
            foreach (string k in value.Split('|'))
                if (!string.IsNullOrEmpty(k)) yield return k;
        }
    }
}
