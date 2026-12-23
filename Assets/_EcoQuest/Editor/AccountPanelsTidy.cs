#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Tidy Account Panels.
    // Spaces out the Register and Log in panels (smaller Name / Password labels, everything a bit lower),
    // and adds the drop-down list of remembered players under the Log in name box.
    // Safe to run again: it sets the same places each time.
    public static class AccountPanelsTidy
    {
        private const string Art = "Assets/_EcoQuest/Art/UI_Login_HUD/Register/";
        private const float Left = -275f;     // left edge of the labels and boxes

        [MenuItem("EcoQuest/Tidy Account Panels")]
        public static void Tidy()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Tidy Account Panels."); return; }
            GameObject ui = GameObject.Find("LoginUI");
            if (ui == null) { Debug.LogWarning("LoginUI not found."); return; }

            // the input box picture can stretch without bending its round ends (used for the drop-down)
            var imp = AssetImporter.GetAtPath(Art + "InputBox.png") as TextureImporter;
            if (imp != null && imp.spriteBorder == Vector4.zero)
            {
                imp.spriteBorder = new Vector4(90, 80, 90, 80);
                imp.SaveAndReimport();
            }

            // Remember me only on the Log in panel (the usual way)
            Transform regTog = ui.transform.Find("RegisterUI/Panel/RememberToggle");
            if (regTog != null)
            {
                var reg = ui.transform.Find("RegisterUI").GetComponent<RegisterPanel>();
                Undo.RecordObject(reg, "Tidy Account Panels");
                reg.rememberToggle = null;
                EditorUtility.SetDirty(reg);
                Undo.DestroyObjectImmediate(regTog.gameObject);
            }

            // everything sits below the shiny highlight at the top of the board
            Layout(ui.transform.Find("RegisterUI/Panel"), "CreateButton", 185f, 58f, 0f, -140f, -235f, 280f);
            // Log in panel: title a little higher, more space between the rows
            Layout(ui.transform.Find("LoginPanelUI/Panel"), "LoginButton", 210f, 70f, -150f, -192f, -275f, 250f,
                   140f, LoginNameBoxY, -10f, -80f);
            AddSavedList(ui.transform.Find("LoginPanelUI"));

            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Debug.Log("Account panels tidied.");
        }

        const float NameBoxY = 60f;
        const float LoginNameBoxY = 70f;

        static void Layout(Transform p, string mainButton, float titleY, float titleH, float rememberY, float errorY, float buttonY, float buttonW,
                           float nameLabelY = 118f, float nameBoxY = NameBoxY, float pwLabelY = -14f, float pwBoxY = -72f)
        {
            if (p == null) return;
            Size(p, "Title", 0f, titleY, titleH, false);
            Size(p, "Label_Name", Left, nameLabelY, 40f, true);
            Place(p, "NameField", 0f, nameBoxY);
            Size(p, "Label_Password", Left, pwLabelY, 40f, true);
            Place(p, "PasswordField", 0f, pwBoxY);
            var tog = p.Find("RememberToggle") as RectTransform;
            if (tog != null) Place(p, "RememberToggle", Left + tog.sizeDelta.x / 2f, rememberY);
            Place(p, "ErrorText", 0f, errorY);
            var btn = p.Find(mainButton) as RectTransform;
            if (btn != null)
            {
                Undo.RecordObject(btn, "Tidy Account Panels");
                btn.sizeDelta = new Vector2(buttonW, buttonW * btn.sizeDelta.y / btn.sizeDelta.x);
                btn.anchoredPosition = new Vector2(0f, buttonY);
            }
        }

        // height h, keep the picture's shape; leftAlign puts its left edge at x
        static void Size(Transform p, string name, float x, float y, float h, bool leftAlign)
        {
            var rt = p.Find(name) as RectTransform;
            if (rt == null) return;
            Undo.RecordObject(rt, "Tidy Account Panels");
            var img = rt.GetComponent<Image>();
            float aspect = img != null && img.sprite != null ? img.sprite.rect.width / img.sprite.rect.height : rt.sizeDelta.x / rt.sizeDelta.y;
            rt.sizeDelta = new Vector2(h * aspect, h);
            rt.anchoredPosition = new Vector2(leftAlign ? x + h * aspect / 2f : x, y);
        }

        static void Place(Transform p, string name, float x, float y)
        {
            var rt = p.Find(name) as RectTransform;
            if (rt == null) return;
            Undo.RecordObject(rt, "Tidy Account Panels");
            rt.anchoredPosition = new Vector2(x, y);
        }

        static void AddSavedList(Transform logUi)
        {
            if (logUi == null) return;
            var rp = logUi.GetComponent<RegisterPanel>();
            Transform panel = logUi.Find("Panel");
            Transform existing = panel.Find("SavedList");
            RectTransform list;
            if (existing == null)
            {
                var go = new GameObject("SavedList", typeof(RectTransform), typeof(Image), typeof(Shadow));
                Undo.RegisterCreatedObjectUndo(go, "Tidy Account Panels");
                go.transform.SetParent(panel, false);
                list = (RectTransform)go.transform;
                var img = go.GetComponent<Image>();
                img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "InputBox.png");
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.2f;
                go.GetComponent<Shadow>().effectColor = new Color(0.1f, 0.25f, 0.1f, 0.35f);
                go.GetComponent<Shadow>().effectDistance = new Vector2(0f, -6f);
            }
            else list = (RectTransform)existing;

            Undo.RecordObject(list, "Tidy Account Panels");
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = new Vector2(560f, 80f);
            list.anchoredPosition = new Vector2(0f, LoginNameBoxY - 41f - 4f);   // just under the name box
            list.SetAsLastSibling();                                      // drawn on top of everything below it

            Undo.RecordObject(rp, "Tidy Account Panels");
            rp.savedList = list;
            EditorUtility.SetDirty(rp);
        }
    }
}
#endif
