using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // Mid-level progress: sorted/carried trash, crate positions, and whether this attempt already
    // has a wrong sort or a respawn. Saved per account and per level scene, so leaving with Save?
    // and coming back keeps all of that state.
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

        public static void Save(string level, IEnumerable<string> sorted, IEnumerable<string> carried,
                                string crates, bool wrongSort, bool respawned, string world)
        {
            PlayerPrefs.SetString(Base(level) + ".Sorted", string.Join("|", sorted));
            PlayerPrefs.SetString(Base(level) + ".Carried", string.Join("|", carried));
            PlayerPrefs.SetString(Base(level) + ".Crates", crates ?? string.Empty);
            PlayerPrefs.SetInt(Base(level) + ".WrongSort", wrongSort ? 1 : 0);
            PlayerPrefs.SetInt(Base(level) + ".Respawned", respawned ? 1 : 0);
            PlayerPrefs.SetString(Base(level) + ".World", world ?? string.Empty);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        public static bool Load(string level, out List<string> sorted, out List<string> carried,
                                out string crates, out bool wrongSort, out bool respawned, out string world)
        {
            sorted = new List<string>();
            carried = new List<string>();
            crates = string.Empty;
            wrongSort = false;
            respawned = false;
            world = string.Empty;
            string root = Base(level);
            string sk = root + ".Sorted", ck = root + ".Carried", crk = root + ".Crates",
                   wk = root + ".WrongSort", rk = root + ".Respawned", worldKey = root + ".World";
            if (!PlayerPrefs.HasKey(sk) && !PlayerPrefs.HasKey(ck) && !PlayerPrefs.HasKey(crk) &&
                !PlayerPrefs.HasKey(wk) && !PlayerPrefs.HasKey(rk) && !PlayerPrefs.HasKey(worldKey)) return false;
            string s = PlayerPrefs.GetString(sk, string.Empty);
            string c = PlayerPrefs.GetString(ck, string.Empty);
            if (!string.IsNullOrEmpty(s))
                foreach (string k in s.Split('|'))
                    if (!string.IsNullOrEmpty(k)) sorted.Add(k);
            if (!string.IsNullOrEmpty(c))
                foreach (string k in c.Split('|'))
                    if (!string.IsNullOrEmpty(k)) carried.Add(k);
            crates = PlayerPrefs.GetString(crk, string.Empty);
            wrongSort = PlayerPrefs.GetInt(wk, 0) != 0;
            respawned = PlayerPrefs.GetInt(rk, 0) != 0;
            world = PlayerPrefs.GetString(worldKey, string.Empty);
            return sorted.Count > 0 || carried.Count > 0 || !string.IsNullOrEmpty(crates) ||
                   wrongSort || respawned || !string.IsNullOrEmpty(world);
        }

        static readonly string[] LevelScenes =
        {
            "Level1_AFreshBeginning", "Level2_WaterwayCleanup", "Level3_TidalCavern", "Level4_Stoneworks", "level_new"
        };

        public static bool HasSavedRun(string level) => PlayerPrefs.HasKey(Base(level) + ".World");

        public static void ClearAll()
        {
            foreach (string level in LevelScenes) Clear(level);
        }

        public static void Clear(string level)
        {
            PlayerPrefs.DeleteKey(Base(level) + ".Sorted");
            PlayerPrefs.DeleteKey(Base(level) + ".Carried");
            PlayerPrefs.DeleteKey(Base(level) + ".Crates");
            PlayerPrefs.DeleteKey(Base(level) + ".WrongSort");
            PlayerPrefs.DeleteKey(Base(level) + ".Respawned");
            PlayerPrefs.DeleteKey(Base(level) + ".World");
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        [Serializable]
        public class Entry
        {
            public string level;
            public string sorted;
            public string carried;
            public string crates;
            public bool wrongSort;
            public bool respawned;
            public string world;
        }

        // Snapshot all saved levels into serializable entries for the cloud save.
        public static List<Entry> CaptureAll()
        {
            var list = new List<Entry>();
            foreach (string level in LevelScenes)
            {
                List<string> sorted, carried;
                string crates, world;
                bool wrongSort, respawned;
                if (!Load(level, out sorted, out carried, out crates, out wrongSort, out respawned, out world)) continue;
                list.Add(new Entry
                {
                    level = level,
                    sorted = string.Join("|", sorted),
                    carried = string.Join("|", carried),
                    crates = crates,
                    wrongSort = wrongSort,
                    respawned = respawned,
                    world = world
                });
            }
            return list;
        }

        // Restore saved levels from a cloud payload.
        public static void ApplyAll(List<Entry> entries)
        {
            if (entries == null) return;
            foreach (var e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.level)) continue;
                Save(e.level, Split(e.sorted), Split(e.carried), e.crates, e.wrongSort, e.respawned, e.world);
            }
        }

        static IEnumerable<string> Split(string value)
        {
            if (string.IsNullOrEmpty(value)) yield break;
            foreach (string k in value.Split('|'))
                if (!string.IsNullOrEmpty(k)) yield return k;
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
        static string crates;
        static string world;
        static bool wrongSort, respawned;

        public static void Begin(string sceneName, IEnumerable<TrashData> sortedItems, IEnumerable<TrashData> carriedItems,
                                 string crateSnapshot, bool wrongSortAtSave, bool respawnedAtSave, string worldSnapshot)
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
            crates = crateSnapshot ?? string.Empty;
            wrongSort = wrongSortAtSave;
            respawned = respawnedAtSave;
            world = worldSnapshot ?? string.Empty;
            HasPending = true;
        }

        public static void CommitAndSaving()
        {
            CommitWithoutLoading();
            Time.timeScale = 1f;
            LoadingScreen.GoSaving("Home");
        }

        // Used by Quit / window close: keep the same snapshot without starting a Loading scene.
        public static void CommitWithoutLoading()
        {
            if (HasPending) LevelProgress.Save(level, Split(sorted), Split(carried), crates, wrongSort, respawned, world);
            TrashCodex.CommitAttempt();
            Level1Game.CommitTutorialAttempt();
            Clear();
        }

        public static void DiscardAndLoading()
        {
            RollbackUnsavedAccountProgress();
            Clear();
            Time.timeScale = 1f;
            LoadingScreen.Go("Home");
        }

        public static void RollbackUnsavedAccountProgress()
        {
            TrashCodex.RollbackAttempt();
            Level1Game.RollbackTutorialAttempt();
        }

        public static void Clear()
        {
            HasPending = false;
            level = null; sorted = null; carried = null; crates = null;
            wrongSort = false; respawned = false;
            world = null;
        }

        static IEnumerable<string> Split(string value)
        {
            if (string.IsNullOrEmpty(value)) yield break;
            foreach (string k in value.Split('|'))
                if (!string.IsNullOrEmpty(k)) yield return k;
        }
    }
}
