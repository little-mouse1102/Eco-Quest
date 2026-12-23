#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Panel Titles.
    // Puts "Create Account" on top of the Register panel and "Login" on top of the Log in panel.
    // Run it once. A title that is already there is left as it is.
    public static class PanelTitlesPlacer
    {
        private const string Art = "Assets/_EcoQuest/Art/UI_Login_HUD/Register/";

        [MenuItem("EcoQuest/Place Panel Titles")]
        public static void Place()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Place Panel Titles."); return; }
            RegisterPanelPlacer.SetupSprite(Art + "Title_CreateAccount.png");
            RegisterPanelPlacer.SetupSprite(Art + "Title_Login.png");

            GameObject ui = GameObject.Find("LoginUI");
            if (ui == null) { Debug.LogWarning("LoginUI not found."); return; }

            int added = 0;
            // same letter height on both: "Login" is taller only because of the tail of the g
            added += AddTitle(ui.transform.Find("RegisterUI/Panel"), "Title_CreateAccount", new Vector2(0, 286), 63f);
            added += AddTitle(ui.transform.Find("LoginPanelUI/Panel"), "Title_Login", new Vector2(0, 275), 86f);

            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Debug.Log("Panel titles added: " + added);
        }

        static int AddTitle(Transform panel, string sprite, Vector2 pos, float height)
        {
            if (panel == null || panel.Find("Title") != null) return 0;
            var img = RegisterPanelPlacer.NewImage("Title", RegisterPanelPlacer.S(sprite), panel, pos, 0f, height);
            Undo.RegisterCreatedObjectUndo(img.gameObject, "Place Panel Titles");
            img.transform.SetSiblingIndex(1);   // just above the board picture
            return 1;
        }
    }
}
#endif
