#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Fit Login UI To Level Screen.
    // The levels are made for a 1280 x 905 window. The camera keeps the same height in any window,
    // so the Login buttons and panels should also follow the height (match 1), not a mix of width and height.
    public static class LoginScreenFitter
    {
        [MenuItem("EcoQuest/Fit Login Camera To Background")]
        public static void FitCamera()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            Camera cam = Camera.main;
            if (cam == null) { Debug.LogWarning("Main Camera not found."); return; }
            var fit = cam.GetComponent<LoginCameraFit>();
            if (fit == null) fit = Undo.AddComponent<LoginCameraFit>(cam.gameObject);
            Undo.RecordObject(fit, "Fit Login Camera");
            fit.liftPerZoom = 0.64f;
            EditorUtility.SetDirty(fit);

            // the tall background has more sky added above than ground below:
            // move its pivot so the old picture stays exactly where it was (portal, stones and title still line up)
            const string bgPath = "Assets/_EcoQuest/Art/Environment/Login/Background.jpg";
            var imp = AssetImporter.GetAtPath(bgPath) as TextureImporter;
            if (imp != null)
            {
                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(0.5f, (67f + 1449f / 2f) / 1821f);
                imp.SetTextureSettings(settings);
                imp.maxTextureSize = 4096;            // keep the picture sharp
                imp.SaveAndReimport();
            }

            // floating stones a bit bigger, so they still stand out after the zoom-out
            GameObject stones = GameObject.Find("PortalStones");
            if (stones != null)
                foreach (Transform t in stones.transform)
                    if (t.name.StartsWith("Stone_"))
                    {
                        Undo.RecordObject(t, "Fit Login Camera");
                        t.localScale = new Vector3(1.3f, 1.3f, 1f);
                    }
            EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            EditorSceneManager.SaveScene(cam.gameObject.scene);
            Debug.Log("Login camera fitted: full background width, lifted sky, stones x1.3.");
        }

        [MenuItem("EcoQuest/Raise Login Title And Buttons")]
        public static void Raise()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            // title (with Tayin, Ashi and the flowers) a little higher over the portal
            GameObject title = GameObject.Find("TitleGroup");
            if (title != null)
            {
                Undo.RecordObject(title.transform, "Raise Login");
                title.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            }
            // bottom buttons a little higher, so Switch account is not on the edge
            GameObject ui = GameObject.Find("LoginUI");
            if (ui != null)
            {
                SetY(ui.transform, "Buttons/RegisterButton", -300f);
                SetY(ui.transform, "Buttons/LoginButton", -300f);
                SetY(ui.transform, "WelcomeText", -205f);
                SetY(ui.transform, "StartButton", -318f);
                SetY(ui.transform, "SwitchButton", -415f);
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Login title and buttons raised.");
        }

        // The portal in the background picture was lifted by 80 pixels = 0.6 units
        const float PortalLift = 80f / 134.17f;

        [MenuItem("EcoQuest/Lift Portal And Add Stones")]
        public static void LiftPortal()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            // heart and floating stones follow the portal (absolute values, safe to run again)
            GameObject stones = GameObject.Find("PortalStones");
            if (stones != null)
            {
                Undo.RecordObject(stones.transform, "Lift Portal");
                stones.transform.localPosition = new Vector3(0f, PortalLift, 0f);
            }
            // the point Tayin is pulled into
            GameObject centre = GameObject.Find("PortalCenter");
            if (centre != null)
            {
                Undo.RecordObject(centre.transform, "Lift Portal");
                centre.transform.position = new Vector3(0f, 1.3f + PortalLift, 0f);
            }
            // a few new stones above the portal: uneven heights, sizes and gaps, so they look natural
            if (stones != null)
            {
                for (int i = stones.transform.childCount - 1; i >= 0; i--)
                {
                    Transform c = stones.transform.GetChild(i);
                    if (c.name.StartsWith("Stone_Top_")) Undo.DestroyObjectImmediate(c.gameObject);
                }
                // the grey stone by the rock arch was cut from the rock by mistake: remove it
                Transform grey = stones.transform.Find("Stone_07");
                if (grey != null) Undo.DestroyObjectImmediate(grey.gameObject);

                string[] from = { "Stone_03", "Stone_06", "Stone_08", "Stone_02" };
                Vector2[] at = { new Vector2(-2.6f, 4.8f), new Vector2(-0.3f, 5.85f), new Vector2(2.1f, 5.25f), new Vector2(0.9f, 4.6f) };
                float[] size = { 1.05f, 0.62f, 0.85f, 0.42f };
                float[] tilt = { -14f, 22f, -6f, 35f };
                bool[] flip = { false, true, true, false };
                for (int i = 0; i < from.Length; i++)
                {
                    Transform src = stones.transform.Find(from[i]);
                    if (src == null) continue;
                    GameObject copy = Object.Instantiate(src.gameObject, stones.transform);
                    copy.name = "Stone_Top_" + (i + 1);
                    Undo.RegisterCreatedObjectUndo(copy, "Lift Portal");
                    copy.transform.localPosition = new Vector3(at[i].x, at[i].y, 0f);
                    copy.transform.localScale = new Vector3(flip[i] ? -size[i] : size[i], size[i], 1f);
                    copy.transform.localRotation = Quaternion.Euler(0f, 0f, tilt[i]);
                }
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Portal stones and Tayin's target lifted; stones added above the portal.");
        }

        static void SetY(Transform root, string path, float y)
        {
            var rt = root.Find(path) as RectTransform;
            if (rt == null) return;
            Undo.RecordObject(rt, "Raise Login");
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }

        [MenuItem("EcoQuest/Fit Login UI To Level Screen")]
        public static void Fit()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            GameObject ui = GameObject.Find("LoginUI");
            if (ui == null) { Debug.LogWarning("LoginUI not found."); return; }
            var scaler = ui.GetComponent<CanvasScaler>();
            Undo.RecordObject(scaler, "Fit Login UI");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            EditorUtility.SetDirty(scaler);
            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Debug.Log("Login UI now follows the screen height, like the level camera.");
        }
    }
}
#endif
