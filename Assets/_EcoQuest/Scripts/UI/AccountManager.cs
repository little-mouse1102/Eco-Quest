using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace EcoQuest
{
    // Accounts. With a PlayFab Title ID configured (PlayFabConfig), accounts live in the
    // PlayFab cloud and the game state is synced there, so the same name + password works on
    // any device. Without a Title ID the game keeps its original behaviour: accounts are saved
    // in a small local file, with only a salted SHA-256 hash of each password kept.
    public static class AccountManager
    {
        [Serializable] class Account { public string name; public string salt; public string hash; public bool cloud; }
        [Serializable] class SaveData { public List<Account> accounts = new List<Account>(); public string lastUser = ""; public string rememberedUser = "";
                                    public List<string> remembered = new List<string>(); public bool autoLogin; }

        static SaveData data;
        static string FilePath => Path.Combine(Application.persistentDataPath, "accounts.json");

        public static string CurrentUser { get; private set; }

        static void Load()
        {
            if (data != null) return;
            try
            {
                data = File.Exists(FilePath) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
            }
            catch (Exception e) { Debug.LogWarning("Could not read accounts file: " + e.Message); }
            if (data == null) data = new SaveData();
            if (data.remembered == null) data.remembered = new List<string>();
            // older save files kept only one remembered player
            if (!string.IsNullOrEmpty(data.rememberedUser) && !data.remembered.Contains(data.rememberedUser))
            {
                data.remembered.Add(data.rememberedUser);
                data.lastUser = data.rememberedUser;
                data.autoLogin = true;
            }
            data.rememberedUser = "";
        }

        static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(data, true)); }
            catch (Exception e) { Debug.LogWarning("Could not save accounts file: " + e.Message); }
        }

        public static bool HasAnyAccount { get { Load(); return data.accounts.Count > 0; } }
        public static string LastUser { get { Load(); return data.lastUser; } }

        public static bool Exists(string name)
        {
            Load();
            return Find(name) != null;
        }

        // every login name known on this device (used to stop two players showing the same name)
        public static List<string> AllNames()
        {
            Load();
            var list = new List<string>();
            foreach (var a in data.accounts) list.Add(a.name);
            return list;
        }

        static Account Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach (var a in data.accounts)
                if (string.Equals(a.name, name.Trim(), StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }

        // Makes sure this device remembers a cloud account's name, so the "Remember me" list and
        // local profile cache keep working after a cloud register / log in.
        static void EnsureLocalAccount(string name)
        {
            Load();
            if (Find(name) == null)
                data.accounts.Add(new Account { name = name, salt = "", hash = "", cloud = true });
        }

        // Makes a new account and logs in with it. Returns a status the UI can turn into a message.
        public static async Task<AuthStatus> RegisterAsync(string name, string password)
        {
            name = (name ?? "").Trim();
            if (string.IsNullOrEmpty(name)) return AuthStatus.Other;

            if (PlayFabConfig.IsConfigured)
            {
                var status = await CloudSave.RegisterAsync(name, password);
                if (status != AuthStatus.Success) return status;
                EnsureLocalAccount(name);
                data.lastUser = name;
                CurrentUser = name;
                _ = CloudSave.EnsureDisplayNameAsync(name);
                PlayerProfile.CreateNew(name);   // a new account always gets a clean profile
                ClearAccountScopedData();
                Save();
                return AuthStatus.Success;
            }

            Load();
            if (Find(name) != null) return AuthStatus.NameTaken;
            string salt = Guid.NewGuid().ToString("N");
            data.accounts.Add(new Account { name = name, salt = salt, hash = Hash(salt, password) });
            data.lastUser = name;
            CurrentUser = name;
            PlayerProfile.CreateNew(name);   // a new account always gets a clean profile, even with orphan files
            ClearAccountScopedData();
            Save();
            return AuthStatus.Success;
        }

        // Checks a name and password and logs in, downloading the account's cloud save if present.
        public static async Task<AuthStatus> LogInAsync(string name, string password)
        {
            name = (name ?? "").Trim();

            if (PlayFabConfig.IsConfigured)
            {
                var status = await CloudSave.LoginAsync(name, password);
                if (status != AuthStatus.Success) return status;
                EnsureLocalAccount(name);
                data.lastUser = name;
                CurrentUser = name;
                _ = CloudSave.EnsureDisplayNameAsync(name);
                await CloudSave.PullAsync();
                LoadOrCreateProfile(name);   // switch avatar / achievement / progress state with the account
                Save();
                return AuthStatus.Success;
            }

            Load();
            var a = Find(name);
            if (a == null || a.hash != Hash(a.salt, password)) return AuthStatus.WrongCredentials;
            data.lastUser = a.name;
            CurrentUser = a.name;
            LoadOrCreateProfile(a.name);   // switch avatar / achievement / progress state with the account
            Save();
            return AuthStatus.Success;
        }

        // Players who ticked "Remember me" (shown in the Log in drop-down list)
        public static List<string> RememberedNames(string startsWith = "")
        {
            Load();
            var list = new List<string>();
            foreach (var n in data.remembered)
            {
                var a = Find(n);
                if (a != null && a.name.StartsWith(startsWith.Trim(), StringComparison.OrdinalIgnoreCase)) list.Add(a.name);
            }
            return list;
        }

        public static bool IsRemembered(string name)
        {
            Load();
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var n in data.remembered)
                if (string.Equals(n, name.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Call after a successful log in or register: remember this player for next time, or forget them
        public static void SetRemember(bool on)
        {
            Load();
            if (CurrentUser == null) return;
            data.remembered.RemoveAll(n => string.Equals(n, CurrentUser, StringComparison.OrdinalIgnoreCase));
            if (on) data.remembered.Add(CurrentUser);
            data.autoLogin = on;
            if (PlayFabConfig.IsConfigured) CloudSave.RememberSession(CurrentUser, on);
            Save();
        }

        // Log in as a remembered player without typing the password (picked from the drop-down list).
        // With cloud accounts this reuses a session ticket saved on this device; a new device asks for the password.
        public static async Task<AuthStatus> LogInRememberedAsync(string name)
        {
            Load();
            var a = Find(name);
            if (a == null || !IsRemembered(a.name)) return AuthStatus.WrongCredentials;

            if (PlayFabConfig.IsConfigured)
            {
                CurrentUser = a.name;   // set early so the pulled save scopes to this account
                if (!await CloudSave.RestoreSessionAsync(a.name))
                {
                    CurrentUser = null;
                    return AuthStatus.WrongCredentials;   // saved session expired -> type the password
                }
                data.lastUser = a.name;
                LoadOrCreateProfile(a.name);
                Save();
                return AuthStatus.Success;
            }

            CurrentUser = a.name;
            data.lastUser = a.name;
            LoadOrCreateProfile(a.name);
            Save();
            return AuthStatus.Success;
        }

        // "Welcome back": at start, continue as the last player if they are remembered
        public static async Task<bool> ContinueRememberedAsync()
        {
            Load();
            if (!data.autoLogin || !IsRemembered(data.lastUser) || Find(data.lastUser) == null) return false;
            string name = Find(data.lastUser).name;

            if (PlayFabConfig.IsConfigured)
            {
                CurrentUser = name;
                if (!await CloudSave.RestoreSessionAsync(name))
                {
                    CurrentUser = null;
                    return false;
                }
                LoadOrCreateProfile(name);
                return true;
            }

            CurrentUser = name;
            LoadOrCreateProfile(name);
            return true;
        }

        // "Switch account": log out. The player stays in the remembered list, but the game will not log in by itself
        public static void LogOut()
        {
            Load();
            LevelSavePrompt.RollbackUnsavedAccountProgress();
            if (PlayFabConfig.IsConfigured && !string.IsNullOrEmpty(CurrentUser))
                CloudSave.Flush();   // best-effort final push before dropping the session
            CurrentUser = null;
            CloudSave.ClearSession();
            PlayerProfile.Unload();
            LevelSavePrompt.Clear();
            Achievements.RestoreAttempt(false, false);
            VictoryState.PendingMapReveal = 0;
            Level1Game.ResetTransient();
            data.autoLogin = false;
            Save();
        }

        // A first-time login may find old PlayerPrefs keys left behind by a recycled name; make
        // sure the account truly starts fresh. Existing profiles keep their own progress.
        static void LoadOrCreateProfile(string accountName)
        {
            if (PlayerProfile.Exists(accountName))
            {
                PlayerProfile.Load(accountName);
                return;
            }
            PlayerProfile.CreateNew(accountName);
            ClearAccountScopedData();
        }

        // Clear only per-account state, never settings or accounts.
        static void ClearAccountScopedData()
        {
            TrashCodex.Reset();
            LevelProgress.ClearAll();
            Level1Game.ResetForAccount();
            LevelSavePrompt.Clear();
            Achievements.RestoreAttempt(false, false);
            VictoryState.ClearPendingMapReveal();
        }

        static string Hash(string salt, string password)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(salt + password));
                var sb = new StringBuilder();
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
