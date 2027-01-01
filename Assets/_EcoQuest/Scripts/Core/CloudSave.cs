using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace EcoQuest
{
    // Outcome of a register / log in attempt, so the UI can show the right message.
    public enum AuthStatus { Success, NameTaken, WrongCredentials, NetworkError, NotConfigured, InvalidTitle, Other }

    // Cloud bridge between the game's local persistence (JSON files + PlayerPrefs) and
    // PlayFab player data. Local storage stays the immediate cache; the cloud is pulled on
    // log in and pushed (debounced) whenever the local state changes, so the whole existing
    // synchronous save system keeps working untouched.
    public static class CloudSave
    {
        [Serializable]
        class CloudPayload
        {
            public string profile;                              // PlayerProfile JSON
            public List<LevelProgress.Entry> levels;            // mid-level progress
            public List<string> codexSeen;                      // garbage book
            public List<string> codexNotified;
            public List<int> tutorial;                          // [Newspaper, L1, L2, L3, L4]
            public int mapReveal;                               // pending next-level reveal
        }

        [Serializable]
        class SessionEntry { public string name; public string ticket; }

        [Serializable]
        class SessionsData { public List<SessionEntry> tickets = new List<SessionEntry>(); }

        public static string SessionTicket { get; private set; }
        public static string EntityToken { get; private set; }
        static bool dirty;
        static bool pumping;
        static SessionsData sessions;

        static string SessionsPath { get { return Path.Combine(Application.persistentDataPath, "cloud_sessions.json"); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HookQuit()
        {
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LogConfig()
        {
            if (PlayFabConfig.IsConfigured)
                Debug.Log("Eco-Quest cloud: PlayFab Title ID '" + PlayFabConfig.TitleId + "'.");
            else
                Debug.Log("Eco-Quest cloud: no PlayFab Title ID set - running with local accounts only.");
        }

        static void OnQuit()
        {
            if (SessionTicket != null) Flush();
        }

        // ------------------------------------------------------------------ auth
        public static async Task<AuthStatus> RegisterAsync(string name, string password)
        {
            if (!PlayFabConfig.IsConfigured) return AuthStatus.NotConfigured;
            var r = await PlayFabClient.RegisterAsync(name, password);
            if (r.Ok)
            {
                SessionTicket = r.Data.SessionTicket;
                EntityToken = r.Data.EntityToken != null ? r.Data.EntityToken.EntityToken : null;
                return AuthStatus.Success;
            }
            return MapRegisterError(r.Error);
        }

        public static async Task<AuthStatus> LoginAsync(string name, string password)
        {
            if (!PlayFabConfig.IsConfigured) return AuthStatus.NotConfigured;
            var r = await PlayFabClient.LoginAsync(name, password);
            if (r.Ok)
            {
                SessionTicket = r.Data.SessionTicket;
                EntityToken = r.Data.EntityToken != null ? r.Data.EntityToken.EntityToken : null;
                return AuthStatus.Success;
            }
            return MapLoginError(r.Error);
        }

        // Makes the PlayFab display name match the login name so the leaderboard can show it.
        public static async Task EnsureDisplayNameAsync(string username)
        {
            if (string.IsNullOrEmpty(SessionTicket) || string.IsNullOrEmpty(username)) return;
            try
            {
                var r = await PlayFabClient.UpdateUserTitleDisplayNameAsync(SessionTicket, username);
                if (!r.Ok) Debug.LogWarning("Set display name failed: " + r.Error);
            }
            catch (System.Exception e) { Debug.LogWarning("Set display name failed: " + e.Message); }
        }

        // Log in again using a session ticket saved earlier on this device ("Remember me").
        // CurrentUser must already be set so the pulled data scopes to the right account.
        public static async Task<bool> RestoreSessionAsync(string name)
        {
            if (!PlayFabConfig.IsConfigured) return false;
            var session = GetRememberedSession(name);
            if (session == null || string.IsNullOrEmpty(session.ticket)) return false;

            // A GetUserData call both validates the ticket and fetches the save in one round trip.
            var r = await PlayFabClient.GetUserDataAsync(session.ticket);
            if (!r.Ok)
            {
                ForgetSession(name);
                return false;
            }
            SessionTicket = session.ticket;
            EntityToken = null;
            try { EntityToken = await PlayFabClient.GetEntityTokenAsync(session.ticket); }
            catch (Exception e) { Debug.LogWarning("Challenge sign-in unavailable: " + e.Message); }
            await PullAsync();
            return true;
        }

        public static void ClearSession() { SessionTicket = null; EntityToken = null; }

        // ------------------------------------------------------------------ remember-me ticket (device-local)
        public static void RememberSession(string name, bool on)
        {
            var data = LoadSessions();
            data.tickets.RemoveAll(t => string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase));
            if (on && !string.IsNullOrEmpty(SessionTicket))
                data.tickets.Add(new SessionEntry { name = name, ticket = SessionTicket });
            SaveSessions(data);
        }

        public static void ForgetSession(string name)
        {
            var data = LoadSessions();
            data.tickets.RemoveAll(t => string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase));
            SaveSessions(data);
        }

        static SessionEntry GetRememberedSession(string name)
        {
            foreach (var t in LoadSessions().tickets)
                if (string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        static SessionsData LoadSessions()
        {
            if (sessions != null) return sessions;
            try
            {
                sessions = File.Exists(SessionsPath) ? JsonUtility.FromJson<SessionsData>(File.ReadAllText(SessionsPath)) : null;
            }
            catch (Exception e) { Debug.LogWarning("Could not read cloud sessions: " + e.Message); }
            if (sessions == null) sessions = new SessionsData();
            if (sessions.tickets == null) sessions.tickets = new List<SessionEntry>();
            return sessions;
        }

        static void SaveSessions(SessionsData data)
        {
            try { File.WriteAllText(SessionsPath, JsonUtility.ToJson(data, true)); }
            catch (Exception e) { Debug.LogWarning("Could not save cloud sessions: " + e.Message); }
        }

        // ------------------------------------------------------------------ pull / push
        public static async Task<bool> PullAsync()
        {
            if (SessionTicket == null) return false;
            try
            {
                var r = await PlayFabClient.GetUserDataAsync(SessionTicket);
                if (!r.Ok) return false;
                string json = r.Data != null && r.Data.Data != null && r.Data.Data.save != null
                    ? r.Data.Data.save.Value : null;
                if (string.IsNullOrEmpty(json)) return true;   // brand-new account: nothing to apply
                var payload = JsonUtility.FromJson<CloudPayload>(json);
                if (payload == null) return true;
                ApplyPayload(payload);
                // Migrate existing players, or retry a portrait update missed while offline.
                if (r.Data?.Data?.challengeAvatar?.Value != PlayerProfile.Current.avatar)
                    LeaderboardStore.AvatarChanged();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Cloud save pull failed: " + e.Message);
                return false;
            }
        }

        // Immediate push (best-effort). Called on log out / quit and by the debounced pump.
        public static void Flush()
        {
            if (SessionTicket == null) return;
            _ = FlushAsync();
        }

        public static async Task FlushAsync()
        {
            if (SessionTicket == null) return;
            dirty = false;
            await PushNowCoreAsync();
        }

        // Call from any local save (PlayerProfile.Save, LevelProgress.Save, etc.). Schedules a
        // single debounced push so rapid saves do not spam the server.
        public static void MarkDirty()
        {
            dirty = true;
            if (!pumping) _ = PumpAsync();
        }

        static async Task PumpAsync()
        {
            if (pumping) return;
            pumping = true;
            try
            {
                await Task.Delay(2000);          // debounce: wait for the burst of saves to settle
                while (dirty && SessionTicket != null)
                {
                    dirty = false;
                    await PushNowCoreAsync();
                }
            }
            catch (Exception e) { Debug.LogWarning("Cloud save pump failed: " + e.Message); }
            finally { pumping = false; }
        }

        static async Task PushNowCoreAsync()
        {
            if (SessionTicket == null) return;
            var payload = CollectPayload();
            if (payload == null) return;
            try
            {
                var r = await PlayFabClient.UpdateUserDataAsync(SessionTicket, JsonUtility.ToJson(payload));
                if (!r.Ok) Debug.LogWarning("Cloud save push failed: " + r.Error);
            }
            catch (Exception e) { Debug.LogWarning("Cloud save push failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ payload
        static CloudPayload CollectPayload()
        {
            var prof = PlayerProfile.Current;
            if (prof == null) return null;

            var p = new CloudPayload();
            p.profile = JsonUtility.ToJson(prof);
            p.levels = LevelProgress.CaptureAll();
            TrashCodex.Export(out p.codexSeen, out p.codexNotified);
            p.tutorial = Level1Game.ExportTutorial();
            p.mapReveal = VictoryState.ExportPendingMapReveal();
            return p;
        }

        static void ApplyPayload(CloudPayload p)
        {
            if (p == null) return;
            if (!string.IsNullOrEmpty(p.profile))
            {
                var prof = JsonUtility.FromJson<PlayerProfile>(p.profile);
                if (prof != null) PlayerProfile.Import(prof);
            }
            if (p.levels != null) LevelProgress.ApplyAll(p.levels);
            if (p.codexSeen != null || p.codexNotified != null)
                TrashCodex.Import(p.codexSeen, p.codexNotified);
            if (p.tutorial != null) Level1Game.ImportTutorial(p.tutorial);
            if (p.mapReveal != 0) VictoryState.ImportPendingMapReveal(p.mapReveal);
        }

        // ------------------------------------------------------------------ error mapping
        static AuthStatus MapRegisterError(string error)
        {
            if (string.IsNullOrEmpty(error)) return AuthStatus.Other;
            if (IsTitleError(error)) return AuthStatus.InvalidTitle;
            if (IsNetwork(error)) return AuthStatus.NetworkError;
            string e = error.ToLowerInvariant();
            if (e.Contains("already") || e.Contains("exists") || e.Contains("taken") ||
                e.Contains("in use") || e.Contains("not available") || e.Contains("available"))
                return AuthStatus.NameTaken;
            return AuthStatus.Other;
        }

        static AuthStatus MapLoginError(string error)
        {
            if (string.IsNullOrEmpty(error)) return AuthStatus.WrongCredentials;
            if (IsTitleError(error)) return AuthStatus.InvalidTitle;
            if (IsNetwork(error)) return AuthStatus.NetworkError;
            return AuthStatus.WrongCredentials;
        }

        static bool IsTitleError(string error)
        {
            if (string.IsNullOrEmpty(error)) return false;
            string e = error.ToLowerInvariant();
            return e.Contains("invalidapiendpoint") || e.Contains("could not determine a title") || e.Contains("title id");
        }

        static bool IsNetwork(string error)
        {
            if (string.IsNullOrEmpty(error)) return false;
            if (error.StartsWith("NetworkError", StringComparison.OrdinalIgnoreCase)) return true;
            string e = error.ToLowerInvariant();
            return e.Contains("timeout") || e.Contains("dns") || e.Contains("connect") ||
                   e.Contains("host") || e.Contains("unreachable") || e.Contains("resolve");
        }
    }
}
