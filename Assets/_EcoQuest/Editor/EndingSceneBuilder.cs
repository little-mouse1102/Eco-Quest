#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Build Ending Scene.
    // Makes Scenes/Ending.unity from the Login scene (same background, camera fit and floating stones),
    // removes the login parts, and adds the ending: Tayin, Ashi, titles, fireworks and falling pieces.
    // The Ending scene is on its own: it is not added to Build Settings and nothing opens it yet.
    // Safe to run again: parts that are already there are only re-linked, not moved.
    public static class EndingSceneBuilder
    {
        private const string Scenes = "Assets/_EcoQuest/Scenes/";
        private const string Art = "Assets/_EcoQuest/Art/Ending/";
        private const string Sounds = "Assets/_EcoQuest/Audio/KenneyPlatformer/Sounds/";

        [MenuItem("EcoQuest/Build Ending Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Build Ending Scene."); return; }
            EditorSceneManager.SaveOpenScenes();

            string endingPath = Scenes + "Ending.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(endingPath) == null)
                AssetDatabase.CopyAsset(Scenes + "Login.unity", endingPath);
            var scene = EditorSceneManager.OpenScene(endingPath, OpenSceneMode.Single);

            // the login parts are not needed here
            foreach (var n in new[] { "IntroDirector", "TitleGroup", "LoginUI", "Tayin_Idle", "EventSystem" })
            {
                var go = GameObject.Find(n);
                if (go != null) Object.DestroyImmediate(go);
            }

            SetupSprites(Art);
            var root = GameObject.Find("Ending");
            if (root == null) root = new GameObject("Ending");

            // characters
            var tayin = Character(root.transform, "Ending_Tayin", "Assets/_EcoQuest/Art/Characters/Tayin/Tayin_Celebrate.png", 2.6f, 0f, new Vector3(-2.1f, -2.75f, 0f));
            var ashi = Character(root.transform, "Ending_Ashi", "Assets/_EcoQuest/Art/Characters/Ashi/Ashi_Celebrate.png", 1.75f, 0f, new Vector3(2.1f, -3.17f, 0f));

            // titles (over the portal, like the Eco Quest title)
            var saved = Picture(root.transform, "Title_WorldSaved", Art + "Title_WorldSaved.png", 11f, new Vector3(0f, 2.6f, 0f), 10);
            var thanks = Picture(root.transform, "Title_ThankYou", Art + "Title_ThankYou.png", 10.5f, new Vector3(0f, 2.3f, 0f), 10);

            // fireworks
            var fwGo = Child(root.transform, "Fireworks");
            var fw = Get<FireworkShow>(fwGo);
            fw.sparks = LoadAll(Art + "Sparks");
            fw.flash = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Firework_Burst.png");
            fw.popSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_gem.ogg");
            fw.order = 1;                             // behind the portal stones and characters
            fw.useNightColors = true;                 // soft, light colours for the ending
            fw.bursts = LoadAll(Art + "Fireworks");     // the five drawn fireworks
            fw.piecesPerBurst = 0;                        // no extra flying sparks, only the drawn burst

            // falling confetti, ribbons, flowers and leaves
            var fallGo = Child(root.transform, "Falling");
            var fall = Get<FallingStuff>(fallGo);
            Sprite[] flowers = { S("Flower_Yellow"), S("Flower_Pink"), S("Flower_Blue") };
            fall.kinds = new[]
            {
                new FallingStuff.Kind { name = "Confetti", sprites = LoadAll(Art + "Confetti"), perSecond = 9f,
                    size = new Vector2(0.22f, 0.42f), fallSpeed = new Vector2(1.2f, 2.1f), sway = 0.3f, swaySpeed = 0.7f, spin = 200f, flutter = 1.3f, order = 12 },
                new FallingStuff.Kind { name = "Ribbons", sprites = LoadAll(Art + "Ribbons"), perSecond = 0.7f,
                    size = new Vector2(1.1f, 1.6f), fallSpeed = new Vector2(0.8f, 1.2f), sway = 0.7f, swaySpeed = 0.35f, spin = 40f, flutter = 0.45f, order = 12 },
                new FallingStuff.Kind { name = "Flowers", sprites = flowers, perSecond = 1.1f,
                    size = new Vector2(0.45f, 0.75f), fallSpeed = new Vector2(0.7f, 1.1f), sway = 0.55f, swaySpeed = 0.45f, spin = 70f, flutter = 0.6f, order = 12 },
            };

            // no party poppers (removed: did not fit the art style)
            foreach (var pname in new[] { "Popper_Left", "Popper_Right" })
            {
                var old = root.transform.Find(pname);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // part C: the team credits
            var cgo = Child(root.transform, "Credits");
            var cr = Get<CreditsRoll>(cgo);
            string[] names = { "Xiao Jiayi", "Hu Chang", "Li Xinyi", "Wu Xinxu", "Liu Yihan" };
            float[] scales = { 1f, 1f, 1f, 1.04f, 1.06f };   // bear ears / longer look need a little more
            cr.members = new CreditsRoll.Member[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                cr.members[i] = new CreditsRoll.Member
                {
                    name = names[i],
                    walk = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Credits/Member" + (i + 1) + "_Step1.png"),
                    walk2 = null,
                    front = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Credits/Member" + (i + 1) + "_Front.png"),
                    scale = scales[i],
                    steps = Steps(i + 1),
                };
            }
            cr.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf");
            cr.headingY = 1.25f;               // "Made by" a little lower
            cr.headingSize = 0.14f;            // and bigger
            cr.frameTime = 0.07f;              // 6 pictures per step, like the Login girl
            cr.stepOrder = new[] { 0, 1, 2, 3, 2, 1 };
            cr.stepRate = 1f / (6 * 0.07f);    // the little bounce: highest when the legs pass
            cr.walkSpeed = 2.3f;               // feet move about as fast as the ground passes
            cr.walkHeight = 0.93f;
            cr.enterFrom = 8.4f;
            cr.feetY = -4.0f;                  // same grass line as Tayin and Ashi
            cr.nameY = -4.55f;
            cr.nameMaxWidth = 2.1f;
            cr.popSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_magic.ogg");
            EditorUtility.SetDirty(cr);

            // the director that runs it all
            var dir = Get<EndingDirector>(root);
            var pc = GameObject.Find("PortalCenter");
            dir.portalCenter = pc != null ? pc.transform : null;
            dir.tayin = tayin; dir.ashi = ashi;
            dir.tayinFirst = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Tayin/Tayin_Idle.png");
            var run1 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Ashi/Ashi_Run_01.png");
            var run2 = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Ashi/Ashi_Run_02.png");
            dir.ashiFly = run1;                         // front-view running, two frames in turn
            dir.ashiFlyFrames = new[] { run1, run2 };
            dir.ashiFlyHeight = 1.9f;
            dir.ashiFlyTilt = 0f;
            dir.ashiFirst = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Ashi/Ashi_Happy.png");
            dir.tayinLand = tayin.transform.position; dir.ashiLand = ashi.transform.position;
            dir.worldSaved = saved.transform; dir.thankYou = thanks.transform;
            dir.fireworks = fw; dir.falling = fall;
            dir.credits = cr;
            dir.poppers = new ConfettiPopper[0];
            dir.jumpSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_jump-high.ogg");
            dir.landSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_bump.ogg");

            EditorUtility.SetDirty(dir); EditorUtility.SetDirty(fw); EditorUtility.SetDirty(fall);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = root;
            Debug.Log("Ending scene built: " + endingPath + "  (sparks " + fw.sparks.Length + ", confetti " + fall.kinds[0].sprites.Length + ")");
        }

        static T Get<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");

        static GameObject Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        // height > 0: scale to that world height; else use the given scale
        static SpriteRenderer Character(Transform parent, string name, string path, float height, float scale, Vector3 pos)
        {
            var go = Child(parent, name);
            var animator = go.GetComponent<Animator>();
            if (animator != null) Object.DestroyImmediate(animator);      // a still picture now, no idle animation
            var sr = Get<SpriteRenderer>(go);
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            sr.sortingOrder = 6;
            float s = height > 0f && sr.sprite != null ? height / (sr.sprite.rect.height / sr.sprite.pixelsPerUnit) : scale;
            go.transform.localScale = new Vector3(s, s, 1f);
            go.transform.position = pos;
            return sr;
        }

        static SpriteRenderer Picture(Transform parent, string name, string path, float width, Vector3 pos, int order)
        {
            bool isNew = parent.Find(name) == null;
            var go = Child(parent, name);
            var sr = Get<SpriteRenderer>(go);
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            sr.sortingOrder = order;
            if (isNew && sr.sprite != null)
            {
                float s = width / (sr.sprite.rect.width / sr.sprite.pixelsPerUnit);
                go.transform.localScale = new Vector3(s, s, 1f);
                go.transform.position = pos;
            }
            return sr;
        }

        static Sprite[] LoadAll(string folder)
        {
            var list = new List<Sprite>();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid));
                if (s != null) list.Add(s);
            }
            return list.ToArray();
        }

        static void SetupSprites(string folder)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                if (imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single && !imp.mipmapEnabled) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
        }

        static Sprite[] Steps(int member)
        {
            var list = new Sprite[4];
            for (int k = 0; k < 4; k++)
                list[k] = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Credits/Member" + member + "_Step" + (k + 1) + ".png");
            return list;
        }
    }
}
#endif
