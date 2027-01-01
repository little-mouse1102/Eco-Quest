#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // EcoQuest > Build Home Scene: makes Scenes/Home.unity, puts the Enter picture on the Login Start button,
    // sends Login Start to Home, and adds Login, Home, Loading and Ending to Build Settings.
    public static class HomeSceneBuilder
    {
        const string Art = "Assets/_EcoQuest/Art/Home/";
        const string HomePath = "Assets/_EcoQuest/Scenes/Home.unity";
        const string LoginPath = "Assets/_EcoQuest/Scenes/Login.unity";
        const string FontPath = "Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf";
        static readonly string[] Pictures = { "Home_Background", "Icon_Achievement", "Icon_Codex", "Btn_Enter", "Avatar_Frame", "Avatar_Default", "Btn_Map", "Codex_Book", "Codex_Ribbon", "Btn_Arrow", "Card_Found", "Card_Unknown", "Codex_Disc", "Ach_Ribbon", "Level_Frame", "Ach_Book", "Ach_Clear", "Ach_PerfectSort", "Ach_NoFail", "Mask_Circle", "Btn_Gold", "Input_Name", "Btn_Plus", "Btn_Minus", "Profile_Panel", "Btn_Save", "Btn_CloseText", "Btn_Gender_Off", "Btn_Gender_On", "Icon_Lock", "Avatar_Cell_On", "Avatar_Cell_Off", "Avatar_Tayin_0_Default", "Avatar_Tayin_1_Wink", "Avatar_Tayin_2_Curious", "Avatar_Tayin_3_Laugh", "Avatar_Tayin_4_Sparkle", "Avatar_Ashi_0_Default", "Avatar_Ashi_1_Wink", "Avatar_Ashi_2_Surprised", "Avatar_Ashi_3_Laugh", "Avatar_Ashi_4_Sparkle", "Home_Picnic_1", "Home_Picnic_2", "Home_Picnic_3", "Home_Picnic_4", "Home_Picnic_Tail", "Icon_Codex_Flip", "Icon_Codex_Curl_1", "Icon_Codex_Curl_2", "Icon_Codex_Curl_3", "Icon_Codex_Curl_4", "Icon_Codex_Curl_5", "Icon_Codex_Curl_6" };

        static Sprite S(string n) { return AssetDatabase.LoadAssetAtPath<Sprite>(Art + n + ".png"); }

        [MenuItem("EcoQuest/Build Home Scene")]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ImportSprites();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.55f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            var round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var circle = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var navy = new Color(0.12f, 0.25f, 0.45f);   // same outline colour as the Login buttons

            var canvasGo = new GameObject("HomeUI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var ct = canvasGo.transform;

            // background
            var bg = Pic(ct, "Background", S("Home_Background"));
            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bg.raycastTarget = false;

            // picnic scene in the middle of the lawn (four pictures that fade into each other)
            var picnic = new GameObject("Picnic", typeof(RectTransform));
            picnic.transform.SetParent(ct, false);
            var prt = (RectTransform)picnic.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.sizeDelta = new Vector2(700f, 700f * 862f / 1300f);
            prt.anchoredPosition = new Vector2(0f, -265f);
            var picFrames = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var pi = Pic(prt, "Frame" + (i + 1), S("Home_Picnic_" + (i + 1)));
                pi.raycastTarget = false;
                Stretch(pi.rectTransform);
                picFrames[i] = pi;
            }
            // the wagging tail (cut out of picture 3); numbers are pixels in the 1300 x 862 pictures
            float k = 700f / 1300f;
            var tailImg = Pic(prt, "Tail", S("Home_Picnic_Tail"));
            tailImg.raycastTarget = false;
            var trt = tailImg.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0f, 1f);
            float tx0 = 719f, tx1 = 822f, ty0 = 418f, ty1 = 566f, tpx = 768f, tpy = 532f;
            trt.sizeDelta = new Vector2((tx1 - tx0) * k, (ty1 - ty0) * k);
            trt.pivot = new Vector2((tpx - tx0) / (tx1 - tx0), 1f - (tpy - ty0) / (ty1 - ty0));
            trt.anchoredPosition = new Vector2(tpx * k, -tpy * k);
            tailImg.color = new Color(1f, 1f, 1f, 0f);
            var anim = picnic.AddComponent<PicnicAnim>();
            anim.frames = picFrames;
            anim.tail = trt;

            // profile (top-left): avatar + name + hint
            var pbImg = Pic(ct, "ProfileButton", null);
            pbImg.color = new Color(1f, 1f, 1f, 0f);
            Place(pbImg.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -36f), new Vector2(540f, 170f));
            var profileBtn = pbImg.gameObject.AddComponent<Button>();
            var faceImg = Pic(pbImg.transform, "FaceMask", S("Mask_Circle"));
            faceImg.raycastTarget = false;
            // the frame picture is 170 wide and its ring centre is its centre; the face fills the whole hole (136 = 0.8 x 170, plus a bit under the ring)
            Place(faceImg.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(85f - 70f, 0f), new Vector2(140f, 140f));
            faceImg.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var faceArt = Pic(faceImg.transform, "Face", S("Avatar_Default"));
            faceArt.raycastTarget = false;
            Stretch(faceArt.rectTransform);
            var initial = Txt(faceImg.transform, "Initial", "", 60, Color.white, TextAnchor.MiddleCenter, font, navy, 3f);
            Stretch(initial.rectTransform);
            initial.gameObject.SetActive(false);
            var frame = Pic(pbImg.transform, "AvatarFrame", S("Avatar_Frame"));
            frame.raycastTarget = false;
            Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(170f, 170f));
            var nameT = Txt(pbImg.transform, "Name", "Player", 46, Color.white, TextAnchor.MiddleLeft, font, navy, 3f);
            Place(nameT.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(190f, 0f), new Vector2(340f, 60f));
            // "Click to edit" hint: only shown to new players (by the tutorial later), so it starts hidden
            var hint = Txt(pbImg.transform, "Hint", "Click to edit", 28, Color.white, TextAnchor.MiddleLeft, font, navy, 2f);
            Place(hint.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(190f, -40f), new Vector2(340f, 40f));
            hint.gameObject.SetActive(false);

            // top-right icon buttons
            // medal: ribbon is stuck to the top edge of the screen; the book is bottom-aligned with it (both labels on one line)
            // the whole pair sits a bit further left, so there is a comfortable gap to the red "?" button in the corner
            float medalH = 260f, bookH = 190f;
            var book = S("Icon_Codex");
            float bookW = bookH * book.rect.width / book.rect.height;
            var codexBtn = IconButton(ct, "CodexButton", book, "Garbage Book", -185f, -(medalH - bookH), bookH, font, navy);
            var achBtn = IconButton(ct, "AchievementButton", S("Icon_Achievement"), "Achievements", -(185f + bookW + 50f), 0f, medalH, font, navy);

            // the "?" help button (top-right corner), same panel as on the Login screen
            var help = HelpPanelPlacer.BuildInto(ct);

            // big Map button (bottom centre)
            var mapImg = Pic(ct, "MapButton", S("Btn_Map"));   // the picture already has the word "Map"
            mapImg.preserveAspect = true;
            Place(mapImg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(400f, 400f * 471f / 1000f));
            var mapBtn = mapImg.gameObject.AddComponent<Button>();

            // Garbage Book panel (drawn by CodexBook at run time; one entry per kind of garbage)
            var found = new Dictionary<string, TrashData>();
            foreach (var guid in AssetDatabase.FindAssets("t:TrashData"))
            {
                var d = AssetDatabase.LoadAssetAtPath<TrashData>(AssetDatabase.GUIDToAssetPath(guid));
                if (d == null || string.IsNullOrEmpty(d.displayName)) continue;
                if (d.name == "level_new_Diaper") continue; // unused prototype
                if (d.name.StartsWith("Trash_")) continue;   // old test data: same items with Chinese names
                string key = d.displayName.Trim().ToLowerInvariant();
                if (!found.ContainsKey(key) || (found[key].Icon == null && d.Icon != null)) found[key] = d;
            }
            var list = found.Values.ToList();
            list.Sort((x, y) => string.Compare(x.displayName, y.displayName, System.StringComparison.OrdinalIgnoreCase));
            var cbGo = new GameObject("CodexBook", typeof(RectTransform));
            cbGo.transform.SetParent(ct, false);
            Stretch(cbGo.GetComponent<RectTransform>());
            var codexBook = cbGo.AddComponent<CodexBook>();
            codexBook.font = font; codexBook.round = round; codexBook.circle = circle; codexBook.items = list.ToArray();
            codexBook.bookSprite = S("Codex_Book"); codexBook.ribbonSprite = S("Codex_Ribbon"); codexBook.arrowSprite = S("Btn_Arrow");
            codexBook.cardFound = S("Card_Found"); codexBook.cardUnknown = S("Card_Unknown"); codexBook.discSprite = S("Codex_Disc");

            // profile page (drawn by ProfilePanel at run time)
            var ppGo = new GameObject("ProfilePanel", typeof(RectTransform));
            ppGo.transform.SetParent(ct, false);
            Stretch(ppGo.GetComponent<RectTransform>());
            var profilePanel = ppGo.AddComponent<ProfilePanel>();
            profilePanel.font = font; profilePanel.round = round; profilePanel.circle = S("Mask_Circle");
            profilePanel.frame = S("Avatar_Frame");
            profilePanel.panelSprite = S("Profile_Panel"); profilePanel.saveSprite = S("Btn_Save"); profilePanel.closeBtnSprite = S("Btn_CloseText");
            profilePanel.genderOff = S("Btn_Gender_Off"); profilePanel.genderOn = S("Btn_Gender_On"); profilePanel.lockIcon = S("Icon_Lock");
            profilePanel.inputSprite = S("Input_Name"); profilePanel.goldSprite = S("Btn_Gold"); profilePanel.plusSprite = S("Btn_Plus"); profilePanel.minusSprite = S("Btn_Minus");
            profilePanel.cellOn = S("Avatar_Cell_On"); profilePanel.cellOff = S("Avatar_Cell_Off");
            profilePanel.closeSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/UI_Login_HUD/Register/Button_Close.png");
            string[] tayinNames = { "Default", "Wink", "Curious", "Laugh", "Sparkle" };
            string[] ashiNames = { "Default", "Wink", "Surprised", "Laugh", "Sparkle" };
            for (int i = 0; i < 5; i++)
            {
                profilePanel.tayin[i] = S("Avatar_Tayin_" + i + "_" + tayinNames[i]);
                profilePanel.ashi[i] = S("Avatar_Ashi_" + i + "_" + ashiNames[i]);
            }

            // achievements page (drawn by AchievementsPanel at run time)
            var apGo = new GameObject("AchievementsPanel", typeof(RectTransform));
            apGo.transform.SetParent(ct, false);
            Stretch(apGo.GetComponent<RectTransform>());
            var achPanel = apGo.AddComponent<AchievementsPanel>();
            achPanel.font = font; achPanel.round = round;
            achPanel.bookSprite = S("Ach_Book"); achPanel.ribbonSprite = S("Ach_Ribbon"); achPanel.frame = S("Level_Frame");
            achPanel.badgeClear = S("Ach_Clear"); achPanel.badgePerfect = S("Ach_PerfectSort"); achPanel.badgeNoFail = S("Ach_NoFail");

            // the About panel must draw above the Map button (and the Garbage Book)
            help.transform.SetAsLastSibling();

            // controller
            var ctrl = new GameObject("HomeMenu").AddComponent<HomeMenu>();
            ctrl.noticeLamp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Environment/street_lamp_on.png");
            ctrl.noticeCrate = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Environment/Level4-Kenney/block_planks.png");
            ctrl.noticeWater = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Environment/Water/Level5/water_top_l5.png");
            ctrl.noticeGate = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Environment/Level1-Stickers/Gate Open Sticker.png");
            ctrl.noticeFirework = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Trash/trash_2027_firework_box_other.png");
            codexBook.lockBadge = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Trash_Lock/lock.png");
            ctrl.nameText = nameT; ctrl.initialText = initial;
            ctrl.profileButton = profileBtn; ctrl.codexButton = codexBtn; ctrl.achievementButton = achBtn; ctrl.mapButton = mapBtn; ctrl.codexBook = codexBook;
            ctrl.achievementsPanel = achPanel; ctrl.profilePanel = profilePanel; ctrl.faceImage = faceArt; ctrl.hintObject = hint.gameObject;

            // idle motion: the medal hangs from the top of its ribbon, the book opens around its spine
            SetPivotKeepRect((RectTransform)achBtn.transform, new Vector2(0.5f, 1f));
            SetPivotKeepRect((RectTransform)codexBtn.transform, new Vector2(0.5f, 1f));
            // the words under the icons are children of their icons (bound to them),
            // anchored bottom-centre with a 2 px gap; HomeIconMotion keeps them upright while the icons swing
            var motion = ctrl.gameObject.AddComponent<HomeIconMotion>();
            motion.achievementIcon = (RectTransform)achBtn.transform;
            motion.bookIcon = (RectTransform)codexBtn.transform;
            // the book swings exactly like the medal, in step with it
            motion.bookPageAngle = 0f;
            motion.bookTiltAngle = motion.medalSwayAngle;
            motion.bookPageSpeed = motion.medalSwaySpeed;
            motion.bookTiltPhase = 0f;

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            EditorSceneManager.SaveScene(scene, HomePath);
            AddToBuildSettings();
            FixLogin();
            EditorSceneManager.OpenScene(HomePath, OpenSceneMode.Single);
            Debug.Log("Home scene built. Login Start now has the Enter picture and opens Home.");
        }

        [MenuItem("EcoQuest/Codex/Unlock All Items (test)")]
        static void UnlockAllTest()
        {
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:TrashData"))
            {
                var d = AssetDatabase.LoadAssetAtPath<TrashData>(AssetDatabase.GUIDToAssetPath(guid));
                if (d != null && TrashCodex.Unlock(d)) n++;
            }
            Debug.Log("Garbage Book: unlocked " + n + " new items (test).");
        }

        // test helpers for the avatar unlocks (they change the profile of the last logged-in account, or "Guest")
        static void SetLevelsTest(int n)
        {
            string who = string.IsNullOrEmpty(AccountManager.LastUser) ? "Guest" : AccountManager.LastUser;
            PlayerProfile.Load(who);
            PlayerProfile.Current.levelsCleared = n;
            PlayerProfile.Current.Save();
            Debug.Log("Profile of " + who + ": levels cleared = " + n + " (test).");
        }
        [MenuItem("EcoQuest/Profile/Levels cleared = 0 (test)")] static void L0() { SetLevelsTest(0); }
        [MenuItem("EcoQuest/Profile/Levels cleared = 2 (test)")] static void L2() { SetLevelsTest(2); }
        [MenuItem("EcoQuest/Profile/Levels cleared = 4 (test)")] static void L4() { SetLevelsTest(4); }

        [MenuItem("EcoQuest/Profile/Reset Level 1 Tutorial (test)")]
        static void ResetLevel1TutorialTest()
        {
            // clear the tutorial flags for every local account (and the guest) so the current login works too
            PlayerPrefs.DeleteKey("EcoQuest.Tutorial.Newspaper.guest");
            PlayerPrefs.DeleteKey("EcoQuest.Tutorial.Level1_AFreshBeginning.guest");
            foreach (string name in AccountManager.AllNames())
            {
                string suffix = "player." + name;
                PlayerPrefs.DeleteKey("EcoQuest.Tutorial.Newspaper." + suffix);
                PlayerPrefs.DeleteKey("EcoQuest.Tutorial.Level1_AFreshBeginning." + suffix);
            }
            PlayerPrefs.Save();
            Debug.Log("Level 1 initial tutorial reset for every account (test).");
        }

        [MenuItem("EcoQuest/Profile/Reset Home Tutorial (test)")]
        static void ResetHomeTutorialTest()
        {
            string who = string.IsNullOrEmpty(AccountManager.LastUser) ? "Guest" : AccountManager.LastUser;
            PlayerProfile.Load(who);
            PlayerProfile.Current.seenHomeTutorial = false;
            PlayerProfile.Current.profileSaved = false;
            PlayerProfile.Current.Save();
            Debug.Log("Profile of " + who + ": Home tutorial reset (test).");
        }

        [MenuItem("EcoQuest/Codex/Reset Garbage Book")]
        static void ResetCodexTest() { TrashCodex.Reset(); Debug.Log("Garbage Book reset."); }

        static void FixLogin()
        {
            var login = EditorSceneManager.OpenScene(LoginPath, OpenSceneMode.Single);
            var lm = Object.FindObjectOfType<LoginMenu>();
            if (lm == null || lm.startButton == null) { Debug.LogWarning("Could not find the Login Start button."); return; }
            var b = lm.startButton;
            var enter = S("Btn_Enter");
            var brt = b.GetComponent<RectTransform>();
            var juice = b.GetComponent<ButtonJuice>();
            var artRt = (juice != null && juice.art != null) ? juice.art : brt;
            float w = brt.rect.width;
            if (w < 60f) w = 420f;
            foreach (var img in b.GetComponentsInChildren<Image>(true))
            {
                img.sprite = enter; img.type = Image.Type.Simple; img.preserveAspect = true; img.color = Color.white;
                EditorUtility.SetDirty(img);
            }
            foreach (var t in b.GetComponentsInChildren<Text>(true)) t.gameObject.SetActive(false);
            var size = new Vector2(w, w * 377f / 900f);
            if (brt.anchorMin == brt.anchorMax) brt.sizeDelta = size;
            if (artRt != brt && artRt.anchorMin == artRt.anchorMax) artRt.sizeDelta = size;
            lm.nextScene = "Home";
            EditorUtility.SetDirty(lm);
            EditorSceneManager.MarkSceneDirty(login);
            EditorSceneManager.SaveScene(login);
        }

        static void AddToBuildSettings()
        {
            var list = EditorBuildSettings.scenes.ToList();
            Add(list, LoginPath, 0);
            Add(list, HomePath, 1);
            Add(list, "Assets/_EcoQuest/Scenes/Loading.unity", -1);
            Add(list, "Assets/_EcoQuest/Scenes/Ending.unity", -1);
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void Add(List<EditorBuildSettingsScene> list, string path, int at)
        {
            if (!File.Exists(path) || list.Any(s => s.path == path)) return;
            var sc = new EditorBuildSettingsScene(path, true);
            if (at >= 0 && at <= list.Count) list.Insert(at, sc); else list.Add(sc);
        }

        static void ImportSprites()
        {
            AssetDatabase.Refresh();
            foreach (var n in Pictures)
            {
                string p = Art + n + ".png";
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;   // optional picture, not drawn yet
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                if (n == "Level_Frame") ti.spriteBorder = new Vector4(40, 40, 40, 40);
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
        }

        static Button IconButton(Transform parent, string name, Sprite icon, string label, float x, float y, float h, Font font, Color navy)
        {
            var img = Pic(parent, name, icon);
            img.preserveAspect = true;
            Place(img.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(x, y), new Vector2(h * icon.rect.width / icon.rect.height, h));
            var btn = img.gameObject.AddComponent<Button>();
            // distinct name per icon ("AchievementsLabel", "GarbageBookLabel"), so the two never get mixed up
            var t = Txt(img.transform, label.Replace(" ", "") + "Label", label, 30, Color.white, TextAnchor.MiddleCenter, font, navy, 2f);
            Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(260f, 40f));
            return btn;
        }

        static Image Pic(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            return img;
        }

        static Text Txt(Transform parent, string name, string text, int size, Color col, TextAnchor anchor, Font font, Color? outline = null, float dist = 2f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (outline.HasValue)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = outline.Value; o.effectDistance = new Vector2(dist, -dist);
            }
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        // Change the pivot (rotation centre) without moving the icon on screen.
        static void SetPivotKeepRect(RectTransform rt, Vector2 pivot)
        {
            Vector2 delta = pivot - rt.pivot;
            rt.pivot = pivot;
            rt.anchoredPosition += new Vector2(delta.x * rt.sizeDelta.x, delta.y * rt.sizeDelta.y);
        }
    }
}
#endif
