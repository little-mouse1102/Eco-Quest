using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace EcoQuest
{
    // Thin wrapper over the PlayFab Client REST API built on UnityWebRequest. It has
    // no native SDK dependency, so it works on every platform Unity supports
    // (Windows/macOS/Linux, Android, iOS, WebGL) and never blocks the main thread.
    //
    // PlayFab HTTP response shape:
    //   success -> {"code":200,"status":"OK","data":{ ...result fields... }}
    //   error   -> {"code":4xx,"status":"...","error":"...","errorCode":n,"errorMessage":"..."}
    public static class PlayFabClient
    {
        public class ApiResult<T>
        {
            public bool Ok;
            public string Error;   // empty on success
            public T Data;
        }

        const string SaveKey = "save";

        // ------------------------------------------------------------------ models
        [Serializable] class LoginWithPlayFabRequest { public string TitleId; public string Username; public string Password; }
        [Serializable] class RegisterPlayFabUserRequest { public string TitleId; public string Username; public string Email; public string Password; public bool RequireBothUsernameAndEmail; }
        // Keep the avatar separate from the private save. Only the selected sprite key is public.
        [Serializable] class AvatarData { public string challengeAvatar; }
        [Serializable] class AvatarWrite { public AvatarData Data; public string Permission; }
        [Serializable] class AvatarRead { public string PlayFabId; public List<string> Keys; }
        [Serializable] class Lookup { public string Username; }
        [Serializable] class AccountId { public string PlayFabId; }
        [Serializable] class AccountResult { public AccountId AccountInfo; }
        [Serializable] class AccountResponse { public AccountResult data; }
        [Serializable] class GetUserDataRequest { public List<string> Keys; }
        [Serializable] class UpdateUserDataRequest { public UpdateDataContainer Data; public string Permission; }
        [Serializable] class UpdateDataContainer { public string save; }
        [Serializable] class ErrorBody { public int code; public string status; public string error; public int errorCode; public string errorMessage; }

        [Serializable] public class EntityTokenResponse { public string EntityToken; public string TokenExpiration; }
        [Serializable] public class LoginResult { public string SessionTicket; public string PlayFabId; public bool NewlyCreated; public EntityTokenResponse EntityToken; }
        [Serializable] public class GetUserDataResult { public SaveDataContainer Data; public int DataVersion; }
        [Serializable] public class SaveDataContainer { public SaveDataRecord save, challengeAvatar; }
        [Serializable] public class SaveDataRecord { public string Value; public string LastUpdated; public string Permission; }
        [Serializable] public class UpdateUserDataResult { public int DataVersion; }

        // Success wrappers: PlayFab nests the result object under "data".
        [Serializable] class LoginResponse { public LoginResult data; }
        [Serializable] class GetUserDataResponse { public GetUserDataResult data; }
        [Serializable] class UpdateUserDataResponse { public UpdateUserDataResult data; }

        [Serializable] class EntityRequest { }
        [Serializable] class TokenEnvelope { public EntityTokenResponse data; }

        // Older Remember Me sessions contain only a client ticket.
        public static async Task<string> GetEntityTokenAsync(string ticket)
        {
            var raw = await PostAsync("/Authentication/GetEntityToken", new EntityRequest(), ticket);
            return raw.Ok ? JsonUtility.FromJson<TokenEnvelope>(raw.Data)?.data?.EntityToken : null;
        }

        // --- leaderboard / statistics (v2 entity, uses X-EntityToken) ---
        [Serializable] class UpdateUserTitleDisplayNameRequest { public string DisplayName; }
        [Serializable] public class UpdateUserTitleDisplayNameResult { }
        [Serializable] class StatisticUpdate { public string Name; public List<string> Scores; public string Metadata; }
        [Serializable] class UpdateStatisticsRequest { public List<StatisticUpdate> Statistics; }
        [Serializable] public class UpdateStatisticsResult { }
        [Serializable] class GetLeaderboardRequest { public string LeaderboardName; public int PageSize; public int StartingPosition; }
        [Serializable] public class GetEntityLeaderboardResult { public List<EntityLeaderboardEntry> Rankings; public int EntryCount; }
        [Serializable] public class EntityKey { public string Id; }
        [Serializable] public class EntityLeaderboardEntry { public EntityKey Entity; public string DisplayName; public int Rank; public List<string> Scores; public string Metadata; }

        [Serializable] class UpdateUserTitleDisplayNameResponse { public UpdateUserTitleDisplayNameResult data; }
        [Serializable] class UpdateStatisticsResponse { public UpdateStatisticsResult data; }
        [Serializable] class GetLeaderboardResponse { public GetEntityLeaderboardResult data; }

        // ------------------------------------------------------------------ API
        public static async Task<ApiResult<LoginResult>> RegisterAsync(string username, string password)
        {
            var req = new RegisterPlayFabUserRequest
            {
                TitleId = PlayFabConfig.TitleId,
                Username = username,
                Email = username + "@ecoquest.local",   // PlayFab needs an email; the game only asks for a name
                Password = password,
                RequireBothUsernameAndEmail = false     // log in with the username alone
            };
            var raw = await PostAsync("/Client/RegisterPlayFabUser", req, null);
            var result = new ApiResult<LoginResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<LoginResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        public static async Task<ApiResult<LoginResult>> LoginAsync(string username, string password)
        {
            var req = new LoginWithPlayFabRequest { TitleId = PlayFabConfig.TitleId, Username = username, Password = password };
            var raw = await PostAsync("/Client/LoginWithPlayFab", req, null);
            var result = new ApiResult<LoginResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<LoginResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        public static async Task<ApiResult<GetUserDataResult>> GetUserDataAsync(string sessionTicket)
        {
            var req = new GetUserDataRequest { Keys = new List<string> { SaveKey, "challengeAvatar" } };
            var raw = await PostAsync("/Client/GetUserData", req, sessionTicket);
            var result = new ApiResult<GetUserDataResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<GetUserDataResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        public static async Task<ApiResult<UpdateUserDataResult>> UpdateUserDataAsync(string sessionTicket, string saveJson)
        {
            var req = new UpdateUserDataRequest
            {
                Data = new UpdateDataContainer { save = saveJson },
                Permission = "Private"
            };
            var raw = await PostAsync("/Client/UpdateUserData", req, sessionTicket);
            var result = new ApiResult<UpdateUserDataResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<UpdateUserDataResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        public static async Task PublishAvatarAsync(string ticket, string avatar)
        {
            if (string.IsNullOrEmpty(ticket)) return;
            try
            {
                var request = new AvatarWrite { Data = new AvatarData { challengeAvatar = avatar }, Permission = "Public" };
                var result = await PostAsync("/Client/UpdateUserData", request, ticket);
                if (!result.Ok) Debug.LogWarning("Could not update leaderboard portrait: " + result.Error);
            }
            catch (Exception e) { Debug.LogWarning("Could not update leaderboard portrait: " + e.Message); }
        }

        public static async Task<string> GetAvatarAsync(string ticket, string username)
        {
            // Existing leaderboard metadata stores the login name, not the client's PlayFabId.
            var account = await PostAsync("/Client/GetAccountInfo", new Lookup { Username = username }, ticket);
            if (!account.Ok) return null;
            string id = JsonUtility.FromJson<AccountResponse>(account.Data)?.data?.AccountInfo?.PlayFabId;
            if (string.IsNullOrEmpty(id)) return null;
            var request = new AvatarRead { PlayFabId = id, Keys = new List<string> { "challengeAvatar" } };
            var raw = await PostAsync("/Client/GetUserData", request, ticket);
            return raw.Ok ? JsonUtility.FromJson<GetUserDataResponse>(raw.Data)?.data?.Data?.challengeAvatar?.Value : null;
        }

        // Makes the player's PlayFab display name match their login name, so the leaderboard can show it.
        public static async Task<ApiResult<UpdateUserTitleDisplayNameResult>> UpdateUserTitleDisplayNameAsync(string sessionTicket, string displayName)
        {
            var req = new UpdateUserTitleDisplayNameRequest { DisplayName = displayName };
            var raw = await PostAsync("/Client/UpdateUserTitleDisplayName", req, sessionTicket);
            var result = new ApiResult<UpdateUserTitleDisplayNameResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<UpdateUserTitleDisplayNameResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        // Submits the player's best score to the v2 entity statistic. Higher value ranks first.
        public static async Task<ApiResult<UpdateStatisticsResult>> UpdateStatisticsAsync(string entityToken, string statName, int value, string metadata)
        {
            var req = new UpdateStatisticsRequest
            {
                Statistics = new List<StatisticUpdate> { new StatisticUpdate { Name = statName, Scores = new List<string> { value.ToString() }, Metadata = metadata } }
            };
            var raw = await PostAsync("/Statistic/UpdateStatistics", req, null, entityToken);
            var result = new ApiResult<UpdateStatisticsResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<UpdateStatisticsResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        public static async Task<ApiResult<GetEntityLeaderboardResult>> GetLeaderboardAsync(string entityToken, string leaderboardName, int pageSize, int first = 1)
        {
            var req = new GetLeaderboardRequest { LeaderboardName = leaderboardName, PageSize = pageSize, StartingPosition = first };
            var raw = await PostAsync("/Leaderboard/GetLeaderboard", req, null, entityToken);
            var result = new ApiResult<GetEntityLeaderboardResult> { Ok = raw.Ok, Error = raw.Error };
            if (raw.Ok)
            {
                var w = JsonUtility.FromJson<GetLeaderboardResponse>(raw.Data);
                result.Data = w != null ? w.data : null;
            }
            return result;
        }

        // ------------------------------------------------------------------ core
        // Sends a POST and returns the raw response text on success (2xx), or an error message.
        static async Task<ApiResult<string>> PostAsync<TReq>(string api, TReq body, string sessionTicket = null, string entityToken = null)
        {
            var result = new ApiResult<string>();
            string json = JsonUtility.ToJson(body);
            using (var www = new UnityWebRequest(PlayFabConfig.Endpoint + api, UnityWebRequest.kHttpVerbPOST))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                if (body is AvatarRead || body is AvatarWrite || body is Lookup || entityToken != null || api == "/Authentication/GetEntityToken") www.timeout = 8;
                www.uploadHandler = new UploadHandlerRaw(bytes);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(sessionTicket))
                    www.SetRequestHeader("X-Authorization", sessionTicket);
                if (!string.IsNullOrEmpty(entityToken))
                    www.SetRequestHeader("X-EntityToken", entityToken);

                var op = www.SendWebRequest();
                var tcs = new TaskCompletionSource<bool>();
                op.completed += (AsyncOperation _) => { tcs.TrySetResult(true); };
                await tcs.Task;

                string text = www.downloadHandler.text;
                if (www.result == UnityWebRequest.Result.ConnectionError ||
                    www.result == UnityWebRequest.Result.ProtocolError ||
                    www.result == UnityWebRequest.Result.DataProcessingError)
                {
                    result.Error = ReadError(text) ?? ("NetworkError: " + www.error);
                    return result;
                }

                var err = JsonUtility.FromJson<ErrorBody>(text);
                if (err != null && (err.errorCode != 0 || !string.IsNullOrEmpty(err.error)))
                {
                    result.Error = string.IsNullOrEmpty(err.errorMessage) ? err.error : err.errorMessage;
                    return result;
                }

                result.Data = text;
                result.Ok = true;
                return result;
            }
        }

        static string ReadError(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var err = JsonUtility.FromJson<ErrorBody>(text);
            if (err != null && !string.IsNullOrEmpty(err.error))
                return string.IsNullOrEmpty(err.errorMessage) ? err.error : err.errorMessage;
            return null;
        }
    }
}
