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
        [Serializable] class GetUserDataRequest { public List<string> Keys; }
        [Serializable] class UpdateUserDataRequest { public UpdateDataContainer Data; public string Permission; }
        [Serializable] class UpdateDataContainer { public string save; }
        [Serializable] class ErrorBody { public int code; public string status; public string error; public int errorCode; public string errorMessage; }

        [Serializable] public class LoginResult { public string SessionTicket; public string PlayFabId; public bool NewlyCreated; }
        [Serializable] public class GetUserDataResult { public SaveDataContainer Data; public int DataVersion; }
        [Serializable] public class SaveDataContainer { public SaveDataRecord save; }
        [Serializable] public class SaveDataRecord { public string Value; public string LastUpdated; public string Permission; }
        [Serializable] public class UpdateUserDataResult { public int DataVersion; }

        // Success wrappers: PlayFab nests the result object under "data".
        [Serializable] class LoginResponse { public LoginResult data; }
        [Serializable] class GetUserDataResponse { public GetUserDataResult data; }
        [Serializable] class UpdateUserDataResponse { public UpdateUserDataResult data; }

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
            var req = new GetUserDataRequest { Keys = new List<string> { SaveKey } };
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

        // ------------------------------------------------------------------ core
        // Sends a POST and returns the raw response text on success (2xx), or an error message.
        static async Task<ApiResult<string>> PostAsync<TReq>(string api, TReq body, string sessionTicket)
        {
            var result = new ApiResult<string>();
            string json = JsonUtility.ToJson(body);
            using (var www = new UnityWebRequest(PlayFabConfig.Endpoint + api, UnityWebRequest.kHttpVerbPOST))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                www.uploadHandler = new UploadHandlerRaw(bytes);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(sessionTicket))
                    www.SetRequestHeader("X-Authorization", sessionTicket);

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
