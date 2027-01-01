using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace EcoQuest
{
    public static class LeaderboardStore
    {
        // PlayFab: one Max statistic linked to a descending leaderboard of the same name.
        public const string StatName = "level_new_score";
        const string CacheKey = "EcoQuest.level_new.finishes.v1";
        const int TimeFactor = 1000000;

        [Serializable]
        public class Entry
        {
            public string id, avatar;
            [NonSerialized] public bool needsPortrait;
            public int count, timeSeconds;
            public int Score => Encode(count, timeSeconds);
        }

        [Serializable]
        class Records { public List<Entry> entries = new List<Entry>(); }

        public class Board
        {
            public List<Entry> entries;
            public string status;
        }

        public static int Encode(int count, float seconds) =>
            count * TimeFactor + TimeFactor - 1 - Mathf.Clamp(Mathf.FloorToInt(seconds), 0, TimeFactor - 1);

        public static string FormatTime(int seconds) => (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");

        static Dictionary<string, Entry> ReadLocal()
        {
            var best = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var saved = JsonUtility.FromJson<Records>(PlayerPrefs.GetString(CacheKey, "{}"));
                if (saved?.entries != null)
                    foreach (var entry in saved.entries) KeepBest(best, entry);
            }
            catch (ArgumentException) { Debug.LogWarning("Unreadable local challenge results."); }
            if (best.TryGetValue(PlayerProfile.AccountName, out var mine))
                mine.avatar = PlayerProfile.Current.avatar;
            return best;
        }

        static void SaveLocal(Dictionary<string, Entry> best)
        {
            PlayerPrefs.SetString(CacheKey, JsonUtility.ToJson(new Records { entries = new List<Entry>(best.Values) }));
            PlayerPrefs.Save();
        }

        public static void AvatarChanged()
        {
            var best = ReadLocal();
            if (best.ContainsKey(PlayerProfile.AccountName)) SaveLocal(best);
            _ = PlayFabClient.PublishAvatarAsync(CloudSave.SessionTicket, PlayerProfile.Current.avatar);
        }

        static void KeepBest(Dictionary<string, Entry> best, Entry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.count <= 0) return;
            if (!best.TryGetValue(entry.id, out var old) || old.Score < entry.Score) best[entry.id] = entry;
        }

        static Board Rank(Dictionary<string, Entry> best, string status)
        {
            var rows = new List<Entry>(best.Values);
            rows.Sort((a,b) => a.Score != b.Score ? b.Score.CompareTo(a.Score)
                : StringComparer.OrdinalIgnoreCase.Compare(a.id, b.id));
            return new Board { entries = rows, status = status };
        }

        static Task<Board> loading;
        public static Board Preview { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { loading = null; Preview = null; }

        // Called exactly once at the exit. A direct editor play without login is temporary.
        public static void Finish(int count, float elapsed)
        {
            var best = ReadLocal();
            string id = AccountManager.CurrentUser;
            bool guest = string.IsNullOrWhiteSpace(id);
            if (guest) id = "Guest";
            var run = new Entry { id = id, count = count, timeSeconds = Mathf.FloorToInt(elapsed) };
            if (guest) best.Clear();
            KeepBest(best, run);
            best[id].avatar = PlayerProfile.Current.avatar;
            if (!guest)
            {
                SaveLocal(best);
                _ = PlayFabClient.PublishAvatarAsync(CloudSave.SessionTicket, best[id].avatar);
            }
            Preview = Rank(best, guest ? "Guest run" : "Local results");
            loading = guest ? Task.FromResult(Preview) : Sync(best[id], Preview);
        }

        public static Task<Board> Open()
        {
            if (loading == null)
            {
                Preview = Rank(ReadLocal(), "Local results");
                loading = Sync(null, Preview);
            }
            var task = loading;
            loading = null;
            return task;
        }

        static async Task<Board> Sync(Entry mine, Board fallback)
        {
            try
            {
                string token = CloudSave.EntityToken;
                if (string.IsNullOrEmpty(token)) return fallback;
                bool uploaded = true;
                if (mine != null)
                {
                    var result = await PlayFabClient.UpdateStatisticsAsync(token, StatName, mine.Score, mine.id);
                    uploaded = result.Ok;
                    if (!uploaded) Debug.LogWarning("Challenge saved locally: " + result.Error);
                }

                var best = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                int first = 1;
                while (true)
                {
                    var page = await PlayFabClient.GetLeaderboardAsync(token, StatName, 100, first);
                    var rows = page.Data?.Rankings;
                    if (!page.Ok || rows == null)
                    {
                        Debug.LogWarning("Showing local challenge records: " + page.Error);
                        return fallback;
                    }
                    foreach (var row in rows)
                    {
                        if (row.Scores == null || row.Scores.Count == 0 || !int.TryParse(row.Scores[0], out int score)) continue;
                        string name = string.IsNullOrWhiteSpace(row.Metadata) ? row.DisplayName : row.Metadata;
                        if (string.IsNullOrWhiteSpace(name)) name = row.Entity?.Id;
                        KeepBest(best, new Entry { id = name, count = score / TimeFactor,
                            timeSeconds = TimeFactor - 1 - score % TimeFactor });
                    }
                    first += rows.Count;
                    if (rows.Count == 0 || first > page.Data.EntryCount) break;
                }
                // A freshly submitted statistic can take a moment to reach the leaderboard.
                KeepBest(best, mine);
                foreach (var local in fallback.entries)
                    if (best.TryGetValue(local.id, out var row)) row.avatar = local.avatar;
                foreach (var row in best.Values)
                {
                    if (string.Equals(row.id, AccountManager.CurrentUser, StringComparison.OrdinalIgnoreCase))
                        row.avatar = PlayerProfile.Current.avatar;
                    else row.needsPortrait = true;
                }
                return Rank(best, uploaded ? "" : "Your result is saved locally");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Challenge sync unavailable: " + e.Message);
                return fallback;
            }
        }
    }
}
