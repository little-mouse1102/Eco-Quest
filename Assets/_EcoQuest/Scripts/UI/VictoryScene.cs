using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // Which level was just finished; set by Level1Game before the Victory scene opens.
    public static class VictoryState
    {
        public static int Level = 1;
        public static string NextScene = "Level2_WaterwayCleanup";
        // set when "Next Level" is pressed: the Map plays the clearing animation for this level
        public static int PendingMapReveal;
    }

    // The shared victory page (Scenes/Victory.unity). It is a standalone UI page: this script fills in the
    // level number, reward avatars and achievement trophies and plays the reveal animation
    // (Victory pops up -> level name -> new avatars -> achievements -> buttons).
    public sealed class VictoryScene : MonoBehaviour
    {
        public Image title;
        public Text levelName;
        public Text rewardTitle;
        public Text achievementTitle;
        public Image tayinAvatar, ashiAvatar;
        public Image[] achievementIcons = new Image[3];
        public Text[] achievementNames = new Text[3];
        public Button nextButton, homeButton;
        public Sprite[] tayinAvatars = new Sprite[5];   // index 1..4 = the avatar unlocked by that level
        public Sprite[] ashiAvatars = new Sprite[5];
        [Tooltip("How many achievement trophies each level shows: index 0 = Level 1 ... index 3 = Level 4. Values 1-3. The shown trophies are centred automatically.")]
        public int[] achievementCountPerLevel = { 3, 3, 3, 3 };
        public AudioClip victoryChime, trophyChime, sparkle;

        static readonly string[] LevelNames = { "A Fresh Beginning", "The Forgotten Park", "The Plastic Tide", "The Heart of Nature" };

        class Anim
        {
            public GameObject go;
            public RectTransform rt;
            public CanvasGroup cg;
            public Vector2 basePos;
            public Vector3 baseScale;
            public Vector2 slide;
            public float start, dur;
            public float fromScale = 1f;
            public bool fade, scale, slideIn, isButton;
            public bool done, playTrophyChime;
        }

        readonly List<Anim> anims = new List<Anim>();
        float animTime;
        bool introStarted;
        bool showTrophyGuide;
        AudioSource celebrationAudio;

        struct Piece
        {
            public RectTransform rt;
            public float x, y, vy, phase, sway, spin;
        }

        readonly List<Piece> pieces = new List<Piece>();
        RectTransform confettiRoot;
        System.Random rng = new System.Random();
        float elapsed;

        void Start()
        {
            Time.timeScale = 1f;
            // When Victory is loaded additively over a level, keep the level's camera visible behind it:
            // disable the camera that came with the Victory scene (it would otherwise clear the background).
            if (FindObjectsOfType<Camera>().Length > 1)
            {
                foreach (var root in gameObject.scene.GetRootGameObjects())
                    foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                        if (cam != null) cam.gameObject.SetActive(false);
            }
            if (FindObjectOfType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            // settings gear is on the level's overlay canvas; lift it above the victory page so it stays usable there
            var settings = FindObjectOfType<SettingsPanel>();
            if (settings != null)
            {
                var settingsCanvas = settings.GetComponent<Canvas>();
                if (settingsCanvas != null) settingsCanvas.sortingOrder = 5000;
            }

            int level = Mathf.Clamp(VictoryState.Level, 1, 4);
            if (title != null) title.color = Color.white;
            if (levelName != null) levelName.text = LevelNames[level - 1];
            if (rewardTitle != null) rewardTitle.text = "New Avatars Unlocked!";

            if (tayinAvatar != null && tayinAvatars != null && level < tayinAvatars.Length) tayinAvatar.sprite = tayinAvatars[level];
            if (ashiAvatar != null && ashiAvatars != null && level < ashiAvatars.Length) ashiAvatar.sprite = ashiAvatars[level];
            if (tayinAvatar != null) tayinAvatar.gameObject.SetActive(tayinAvatar.sprite != null);
            if (ashiAvatar != null) ashiAvatar.gameObject.SetActive(ashiAvatar.sprite != null);

            Achievements.Kind[] kinds = { Achievements.Kind.Clear, Achievements.Kind.PerfectSort, Achievements.Kind.NoRespawn };
            var earnedTrophies = new bool[kinds.Length];
            for (int i = 0; i < 3; i++)
            {
                bool got = Achievements.Has(kinds[i], level);
                earnedTrophies[i] = got;
                if (achievementIcons != null && i < achievementIcons.Length && achievementIcons[i] != null)
                    achievementIcons[i].color = got ? Color.white : new Color(0.42f, 0.42f, 0.42f, 0.65f);
                if (achievementNames != null && i < achievementNames.Length && achievementNames[i] != null)
                    achievementNames[i].color = got ? Color.white : new Color(0.82f, 0.84f, 0.80f);
            }

            // per-level achievement count (Inspector array); extra trophies are hidden and the rest centred
            int wantTrophies = 3;
            if (achievementCountPerLevel != null && achievementCountPerLevel.Length > level - 1)
                wantTrophies = Mathf.Clamp(achievementCountPerLevel[level - 1], 1, 3);
            var panelRoot = transform.Find("Panel");
            Transform animRoot = panelRoot != null ? panelRoot : transform;
            for (int i = 0; i < 3; i++)
            {
                var tr = FindDeep(animRoot, "Trophy" + i);
                if (tr != null && i >= wantTrophies) tr.gameObject.SetActive(false);
            }
            CenterTrophiesIfNeeded();

            bool lastLevel = level >= 4;
            if (nextButton != null)
            {
                nextButton.gameObject.SetActive(true);
                // Next Level goes back to the Map first, so the player sees the cleared level colour,
                // its trash disappear and the next level unlock there before entering it.
                nextButton.onClick.AddListener(() =>
                {
                    // every level (including the last one) goes back to the Map first;
                    // after level 4 the Map shows its bottom-right Next button, which leads to Ending.
                    VictoryState.PendingMapReveal = level;
                    LoadingScreen.Go("Map");
                });
                var label = nextButton.GetComponentInChildren<Text>();
                if (label != null) label.text = lastLevel ? "End" : "Next Level";
            }
            if (homeButton != null)
            {
                homeButton.gameObject.SetActive(!lastLevel);
                homeButton.onClick.AddListener(() => LoadingScreen.Go("Home"));
            }
            if (lastLevel && nextButton != null)
            {
                // the single End button sits in the middle
                var r = (RectTransform)nextButton.transform; var p = r.anchoredPosition; p.x = 0f; r.anchoredPosition = p;
            }

            showTrophyGuide = !PlayerProfile.Current.seenTrophyGuide;
            if (showTrophyGuide)
            {
                nextButton.interactable = false;
                homeButton.interactable = false;
            }
            BuildConfetti();
            SetupIntro(earnedTrophies);

            if (victoryChime != null || trophyChime != null)
            {
                celebrationAudio = gameObject.AddComponent<AudioSource>();
                celebrationAudio.playOnAwake = false;
                celebrationAudio.spatialBlend = 0f;
                if (victoryChime != null) celebrationAudio.PlayOneShot(victoryChime, 0.48f);
            }

            if (sparkle != null)
            {
                var sparkleAudio = gameObject.AddComponent<AudioSource>();
                sparkleAudio.playOnAwake = false;
                sparkleAudio.spatialBlend = 0f;
                sparkleAudio.clip = sparkle;
                sparkleAudio.volume = 0.32f;
                sparkleAudio.loop = false;
                sparkleAudio.Play();
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (pieces.Count > 0)
            {
                elapsed += dt;
                for (int i = 0; i < pieces.Count; i++)
                {
                    var p = pieces[i];
                    p.y -= p.vy * dt;
                    float x = p.x + Mathf.Sin(elapsed * 1.3f + p.phase) * p.sway;
                    if (p.y < -1120f)
                    {
                        p.y = 70f + (float)rng.NextDouble() * 200f;
                        p.x = (float)rng.NextDouble() * 1920f;
                        p.phase = (float)rng.NextDouble() * 6.28f;
                    }
                    if (p.rt == null) continue;
                    p.rt.anchoredPosition = new Vector2(x, p.y);
                    p.rt.localRotation = Quaternion.Euler(0f, 0f, p.phase * 57.3f + elapsed * p.spin);
                    pieces[i] = p;
                }
            }

            if (!introStarted || anims.Count == 0) return;
            animTime += dt;
            bool finished = true;
            for (int i = 0; i < anims.Count; i++)
            {
                var a = anims[i];
                if (a.done) continue;
                if (a.playTrophyChime && animTime >= a.start)
                {
                    a.playTrophyChime = false;
                    if (trophyChime != null) celebrationAudio.PlayOneShot(trophyChime, 0.38f);
                }
                float k = Mathf.Clamp01((animTime - a.start) / a.dur);
                if (k < 1f) finished = false;
                if (a.fade && a.cg != null) a.cg.alpha = EaseOutCubic(k);
                if (a.scale && a.rt != null)
                    a.rt.localScale = a.baseScale * Mathf.Lerp(a.fromScale, 1f, EaseOutBack(k));
                if (a.slideIn && a.rt != null)
                    a.rt.anchoredPosition = a.basePos + a.slide * (1f - EaseOutCubic(k));
                if (k >= 1f)
                {
                    if (a.cg != null) { a.cg.alpha = 1f; a.cg.blocksRaycasts = true; }
                    if (a.rt != null) { a.rt.localScale = a.baseScale; a.rt.anchoredPosition = a.basePos; }
                    a.done = true;
                }
            }
            if (finished)
            {
                introStarted = false;
                if (showTrophyGuide) ShowTrophyGuide();
            }
        }

        // Use the Victory artwork and all three rules, including unearned trophies.
        void ShowTrophyGuide()
        {
            var panel = FindDeep(transform, "Panel").GetComponent<Image>();
            var guide = GuideImage(transform, "TrophyGuide", panel.sprite, Vector2.zero, panel.rectTransform.sizeDelta);
            panel.gameObject.SetActive(false);
            GuideLabel(guide.transform, "How to earn trophies", 49, 0, 348, 830, 82, true);
            string[] rules = {
                "Clear all the trash in the level.",
                "Sort every item without ever trying the wrong bin.",
                "Finish the level without respawning."
            };
            for (int i = 0; i < rules.Length; i++)
            {
                float y = 183f - i * 196f;
                GuideImage(guide.transform, "Trophy" + i, achievementIcons[i].sprite,
                    new Vector2(-335, y), new Vector2(120, 138)).preserveAspect = true;
                GuideLabel(guide.transform, achievementNames[i].text, 39, 85, y + 41, 646, 55, false, true);
                GuideLabel(guide.transform, rules[i], 33, 85, y - 28, 646, 90, false);
            }

            var ok = GuideImage(guide.transform, "GotIt", nextButton.image.sprite,
                new Vector2(0, -371), nextButton.image.rectTransform.sizeDelta);
            GuideLabel(ok.transform, "Got it", 40, 0, 4, 200, 70, true);
            var button = ok.gameObject.AddComponent<Button>();
            button.targetGraphic = ok;
            button.onClick.AddListener(() =>
            {
                var profile = PlayerProfile.Current;
                profile.seenTrophyGuide = true;
                profile.Save();
                Destroy(guide.gameObject);
                panel.gameObject.SetActive(true);
                nextButton.interactable = true;
                homeButton.interactable = true;
            });
        }

        static Image GuideImage(Transform parent, string name, Sprite art, Vector2 position, Vector2 size)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = art;
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        void GuideLabel(Transform parent, string text, int size, float x, float y, float w, float h, bool centered, bool heading = false)
        {
            var label = new GameObject("Label", typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchoredPosition = new Vector2(x, y);
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.font = achievementTitle.font;
            label.fontSize = size;
            label.text = text;
            label.raycastTarget = false;
            label.alignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            label.color = centered ? Color.white : heading ? new Color32(47, 102, 39, 255) : new Color32(43, 60, 37, 255);
            if (centered)
            {
                var outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(72, 128, 40, 255);
                outline.effectDistance = new Vector2(3f, -3f);
            }
        }

        // ---------------------------------------------------------------- intro animation

        void SetupIntro(bool[] earnedTrophies)
        {
            var panel = transform.Find("Panel");
            Transform root = panel != null ? panel : transform;

            GameObject titleGo = title != null ? title.gameObject : FindGo(root, "Title");
            GameObject levelGo = levelName != null ? levelName.gameObject : FindGo(root, "LevelName");
            GameObject rewardGo = rewardTitle != null ? rewardTitle.gameObject : FindGo(root, "RewardTitle");
            GameObject achTitleGo = achievementTitle != null ? achievementTitle.gameObject : FindGo(root, "AchievementsTitle");

            // "Victory" word: pops up first
            Add(titleGo, 0.00f, 0.55f, fade: true, fromScale: 0.15f, scale: true);
            // level name: fades + slides up under it
            Add(levelGo, 0.50f, 0.38f, fade: true, slide: new Vector2(0f, -24f));
            // rewards: heading + both avatars (mask + ring + name)
            Add(rewardGo, 0.90f, 0.32f, fade: true);
            Add(FindGo(root, "TayinAvatarMask"), 1.00f, 0.50f, fade: true, fromScale: 0.35f, scale: true);
            Add(FindGo(root, "TayinAvatarRing"), 1.00f, 0.50f, fade: true, fromScale: 0.35f, scale: true);
            Add(FindGo(root, "TayinName"), 1.08f, 0.32f, fade: true, slide: new Vector2(0f, -14f));
            Add(FindGo(root, "AshiAvatarMask"), 1.14f, 0.50f, fade: true, fromScale: 0.35f, scale: true);
            Add(FindGo(root, "AshiAvatarRing"), 1.14f, 0.50f, fade: true, fromScale: 0.35f, scale: true);
            Add(FindGo(root, "AshiName"), 1.22f, 0.32f, fade: true, slide: new Vector2(0f, -14f));
            // achievements: heading, then the trophies one by one
            Add(achTitleGo, 1.55f, 0.32f, fade: true);
            float t = 1.65f;
            for (int i = 0; i < 3; i++)
            {
                var trophy = FindDeep(root, "Trophy" + i);
                if (trophy == null || !trophy.gameObject.activeSelf) continue;
                Add(trophy.gameObject, t, 0.45f, fade: true, fromScale: 0.2f, scale: true,
                    playTrophyChime: earnedTrophies[i]);
                t += 0.17f;
            }
            // buttons last
            Add(nextButton != null ? nextButton.gameObject : null, t + 0.25f, 0.35f, fade: true, fromScale: 0.7f, scale: true, isButton: true);
            Add(homeButton != null ? homeButton.gameObject : null, t + 0.35f, 0.35f, fade: true, fromScale: 0.7f, scale: true, isButton: true);

            introStarted = true;
            animTime = 0f;
        }

        void Add(GameObject go, float start, float dur, bool fade = false, float fromScale = 1f, bool scale = false, Vector2? slide = null,
            bool isButton = false, bool playTrophyChime = false)
        {
            if (go == null || !go.activeSelf) return;
            var rt = go.transform as RectTransform;
            if (rt == null) return;
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            var a = new Anim();
            a.go = go; a.rt = rt; a.cg = cg;
            a.basePos = rt.anchoredPosition; a.baseScale = rt.localScale;
            a.start = start; a.dur = Mathf.Max(0.01f, dur);
            a.fromScale = fromScale; a.fade = fade; a.scale = scale;
            a.slideIn = slide.HasValue; a.slide = slide.HasValue ? slide.Value : Vector2.zero;
            a.isButton = isButton;
            a.playTrophyChime = playTrophyChime;
            if (fade) cg.alpha = 0f;
            if (isButton) cg.blocksRaycasts = false;
            if (scale) rt.localScale = a.baseScale * fromScale;
            if (a.slideIn) rt.anchoredPosition = a.basePos + a.slide;
            anims.Add(a);
        }

        // If some Trophy objects are switched off in the scene (1 or 2 achievements shown instead of 3),
        // centre the remaining trophies at the same spacing so they never look off to one side.
        void CenterTrophiesIfNeeded()
        {
            var panel = transform.Find("Panel");
            Transform root = panel != null ? panel : transform;
            var trophies = new List<RectTransform>();
            for (int i = 0; i < 3; i++)
            {
                var t = FindDeep(root, "Trophy" + i);
                if (t != null) trophies.Add((RectTransform)t);
            }
            if (trophies.Count == 3)
            {
                float minX = Mathf.Min(trophies[0].anchoredPosition.x, Mathf.Min(trophies[1].anchoredPosition.x, trophies[2].anchoredPosition.x));
                float maxX = Mathf.Max(trophies[0].anchoredPosition.x, Mathf.Max(trophies[1].anchoredPosition.x, trophies[2].anchoredPosition.x));
                float spacing = (maxX - minX) * 0.5f;
                var visible = new List<RectTransform>();
                foreach (var t in trophies) if (t.gameObject.activeSelf) visible.Add(t);
                int n = visible.Count;
                if (n == 0 || n == 3) return;
                visible.Sort((a, b) => a.anchoredPosition.x.CompareTo(b.anchoredPosition.x));
                for (int i = 0; i < n; i++)
                {
                    var p = visible[i].anchoredPosition;
                    p.x = (i - (n - 1) * 0.5f) * spacing;
                    visible[i].anchoredPosition = p;
                }
            }
        }

        static GameObject FindGo(Transform root, string name)
        {
            var t = FindDeep(root, name);
            return t != null ? t.gameObject : null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        static float EaseOutCubic(float x) { return 1f - Mathf.Pow(1f - x, 3f); }
        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        // ---------------------------------------------------------------- confetti

        void BuildConfetti()
        {
            // only the Ending ribbons and flowers fall on the victory page (no shredded-paper confetti, no fireworks)
            var ribbonList = new List<Sprite>();
            var flowerList = new List<Sprite>();
            var sprites = Resources.LoadAll<Sprite>("Victory");
            if (sprites != null)
            {
                for (int i = 0; i < sprites.Length; i++)
                {
                    var sp = sprites[i];
                    if (sp == null) continue;
                    string n = sp.name;
                    if (n.StartsWith("Ribbon_")) ribbonList.Add(sp);
                    else if (n.StartsWith("Flower_")) flowerList.Add(sp);
                }
            }
            if (ribbonList.Count == 0 && flowerList.Count == 0) return;

            var rootGo = new GameObject("Confetti", typeof(RectTransform));
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.SetAsLastSibling();                 // falls in front of the panel, but does not catch clicks
            confettiRoot = (RectTransform)rootGo.transform;
            confettiRoot.anchorMin = Vector2.zero; confettiRoot.anchorMax = Vector2.one;
            confettiRoot.offsetMin = Vector2.zero; confettiRoot.offsetMax = Vector2.zero;

            // the same large ribbons and flowers as Ending, but more of them and falling faster
            for (int i = 0; i < 14 && ribbonList.Count > 0; i++) AddFallingPiece(ribbonList[rng.Next(ribbonList.Count)], 80f, 135f, 150f, 250f, 28f, 52f, 38f);
            for (int i = 0; i < 26 && flowerList.Count > 0; i++) AddFallingPiece(flowerList[rng.Next(flowerList.Count)], 42f, 78f, 170f, 300f, 16f, 36f, 70f);
        }

        void AddFallingPiece(Sprite sp, float minW, float maxW, float minVy, float maxVy, float minSway, float maxSway, float spinDeg)
        {
            if (sp == null) return;
            var go = new GameObject("Piece" + pieces.Count, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(confettiRoot, false);
            var im = go.GetComponent<Image>();
            im.sprite = sp; im.raycastTarget = false; im.preserveAspect = true;
            var rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0.5f, 0.5f);
            float w = Mathf.Lerp(minW, maxW, (float)rng.NextDouble());
            rt.sizeDelta = new Vector2(w, w * sp.rect.height / sp.rect.width);
            var p = new Piece();
            p.rt = rt;
            p.x = (float)rng.NextDouble() * 1920f;
            p.y = -(float)rng.NextDouble() * 1120f;
            p.vy = Mathf.Lerp(minVy, maxVy, (float)rng.NextDouble());
            p.phase = (float)rng.NextDouble() * 6.28f;
            p.sway = Mathf.Lerp(minSway, maxSway, (float)rng.NextDouble());
            p.spin = ((float)rng.NextDouble() * 2f - 1f) * spinDeg;
            rt.anchoredPosition = new Vector2(p.x, p.y);
            pieces.Add(p);
        }

    }
}
