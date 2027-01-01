using UnityEngine;

namespace EcoQuest
{
    // PlayFab cloud settings for Eco-Quest.
    //
    // 1. Create a PlayFab title at https://developer.playfab.com (Game Manager >
    //    "My Studios & Titles" > New title).
    // 2. Open the title, copy its "Title ID" (a 4-5 character string).
    // 3. Paste it into TitleIdOverride below.
    //
    // You can also drop a JSON file "PlayFabConfig.json" into
    // Assets/_EcoQuest/Resources with the content { "titleId": "XXXXX" }; the
    // asset is read first and overrides this constant. While no Title ID is set
    // the game keeps working exactly as before (local accounts, no internet).
    public static class PlayFabConfig
    {
        // TODO: paste your PlayFab Title ID here, e.g. "A1B2C"
        const string TitleIdOverride = "1D0842";

        static string titleId;
        static bool loaded;

        public static string TitleId
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    if (!string.IsNullOrEmpty(TitleIdOverride))
                    {
                        titleId = TitleIdOverride.Trim();
                    }
                    else
                    {
                        var asset = Resources.Load<TextAsset>("PlayFabConfig");
                        if (asset != null)
                        {
                            var cfg = JsonUtility.FromJson<TitleConfig>(asset.text);
                            if (cfg != null && !string.IsNullOrEmpty(cfg.titleId))
                                titleId = cfg.titleId.Trim();
                        }
                    }
                }
                return titleId ?? "";
            }
        }

        [System.Serializable]
        class TitleConfig { public string titleId = ""; }

        public static bool IsConfigured { get { return !string.IsNullOrEmpty(TitleId); } }

        public static string Endpoint { get { return "https://" + TitleId + ".playfabapi.com"; } }
    }
}
