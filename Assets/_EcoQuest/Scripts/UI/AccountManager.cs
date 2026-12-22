using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace EcoQuest
{
    // Local accounts, saved in a small file on this computer (no database, no internet).
    // Passwords are never saved as plain text: only a salted SHA-256 hash is kept.
    public static class AccountManager
    {
        [Serializable] class Account { public string name; public string salt; public string hash; }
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

        // every login name (used to stop two players showing the same name)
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

        // Makes a new account and logs in with it. Returns false if the name is taken.
        public static bool Register(string name, string password)
        {
            Load();
            name = name.Trim();
            if (Find(name) != null) return false;
            string salt = Guid.NewGuid().ToString("N");
            data.accounts.Add(new Account { name = name, salt = salt, hash = Hash(salt, password) });
            data.lastUser = name;
            CurrentUser = name;
            PlayerProfile.CreateNew(name);   // a new account always gets a clean profile, even with orphan files
            ClearAccountScopedData();
            Save();
            return true;
        }

        // Checks a name and password. Logs in and returns true if they match.
        public static bool LogIn(string name, string password)
        {
            Load();
            var a = Find(name);
            if (a == null || a.hash != Hash(a.salt, password)) return false;
            data.lastUser = a.name;
            CurrentUser = a.name;
            LoadOrCreateProfile(a.name);   // switch avatar / achievement / progress state with the account
            Save();
            return true;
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
            Save();
        }

        // Log in as a remembered player without typing the password (picked from the drop-down list)
        public static bool LogInRemembered(string name)
        {
            Load();
            var a = Find(name);
            if (a == null || !IsRemembered(a.name)) return false;
            CurrentUser = a.name;
            data.lastUser = a.name;
            LoadOrCreateProfile(a.name);
            Save();
            return true;
        }

        // "Welcome back": at start, continue as the last player if they are remembered
        public static bool ContinueRemembered()
        {
            Load();
            if (!data.autoLogin || !IsRemembered(data.lastUser) || Find(data.lastUser) == null) return false;
            CurrentUser = Find(data.lastUser).name;
            LoadOrCreateProfile(CurrentUser);
            return true;
        }

        // "Switch account": log out. The player stays in the remembered list, but the game will not log in by itself
        public static void LogOut()
        {
            Load();
            LevelSavePrompt.RollbackUnsavedAccountProgress();
            CurrentUser = null;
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
