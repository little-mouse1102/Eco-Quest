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
        // Set when a level is cleared; the Map plays the clearing animation once, no matter whether
        // the player goes there via "Next Level" or goes Home first (and even after a restart).
        public static int PendingMapReveal;
        // Bits 0/1/2 = Clear / Perfect Sort / No Respawn earned for the first time by this clear.
        public static int NewTrophyMask;
        // The same bits, for every trophy reached in this run, new or not. -1 = no run yet.
        public static int RunTrophyMask = -1;
        // True when this level's avatars were already unlocked by an earlier clear.
        public static bool AvatarsAlreadyUnlocked;
        public static string SeedRewardAccount;
        public static int SeedsBeforeReward, SeedsAfterReward;
        public static bool SeedRewardsAvailable;

        static string PendingMapRevealKey => "EcoQuest.MapReveal." + PlayerProfile.AccountName;

        public static void RememberPendingMapReveal(int level)
        {
            PendingMapReveal = level;
            PlayerPrefs.SetInt(PendingMapRevealKey, level);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        public static int TakePendingMapReveal()
        {
            int level = PendingMapReveal;
            int saved = PlayerPrefs.GetInt(PendingMapRevealKey, 0);
            if (saved > level) level = saved;
            PendingMapReveal = 0;
            PlayerPrefs.DeleteKey(PendingMapRevealKey);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            return level;
        }

        public static void ClearPendingMapReveal()
        {
            PendingMapReveal = 0;
            PlayerPrefs.DeleteKey(PendingMapRevealKey);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        public static int ExportPendingMapReveal()
        {
            return PlayerPrefs.GetInt(PendingMapRevealKey, 0);
        }

        public static void ImportPendingMapReveal(int level)
        {
            if (level <= 0) { ClearPendingMapReveal(); return; }
            RememberPendingMapReveal(level);
        }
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
        [Tooltip("How many achievement trophies each level shows: index 0 = Level 1 ... index 3 = Level 4. Values 1-3.")]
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
        public bool ButtonsReady { get; private set; }
        AudioSource celebrationAudio;
        AudioSource drumAudio;
        bool drumStarted;
        const float DrumStart = 1.25f, DrumFade = 0.8f, DrumVolume = 0.55f;

        struct Piece
        {
            public RectTransform rt;
            public float x, y, vy, phase, sway, spin;
        }

        readonly List<Piece> pieces = new List<Piece>();
        RectTransform confettiRoot;
        System.Random rng = new System.Random();
        float elapsed;
        bool seedPageStarted;
        float seedPageDelay;

        void LateUpdate()
        {
            if (!ButtonsReady || seedPageStarted || !VictoryState.SeedRewardsAvailable ||
                VictoryState.SeedRewardAccount != PlayerProfile.AccountName) return;
            seedPageDelay += Time.unscaledDeltaTime;
            if (seedPageDelay < 1.2f) return;
            seedPageStarted = true;
            SeedRewardPage.Show(this);
        }

        void Start()
        {
            Time.timeScale = 1f;
            // Victory is additive over the level; stop the level's looping BGM so the success page
            // does not keep playing that level's background music.
            foreach (var music in FindObjectsOfType<MusicPlayer>(true))
                if (music != null) music.Stop();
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
            Dress();
            if (title != null) title.color = Color.white;
            if (levelName != null) levelName.text = LevelNames[level - 1];
            if (rewardTitle != null)
                rewardTitle.text = VictoryState.AvatarsAlreadyUnlocked
                    ? "Avatars"
                    : "New Avatars";

            if (tayinAvatar != null && tayinAvatars != null && level < tayinAvatars.Length) tayinAvatar.sprite = tayinAvatars[level];
            if (ashiAvatar != null && ashiAvatars != null && level < ashiAvatars.Length) ashiAvatar.sprite = ashiAvatars[level];
            if (tayinAvatar != null) tayinAvatar.gameObject.SetActive(tayinAvatar.sprite != null);
            if (ashiAvatar != null) ashiAvatar.gameObject.SetActive(ashiAvatar.sprite != null);

            Achievements.Kind[] kinds = { Achievements.Kind.Clear, Achievements.Kind.PerfectSort, Achievements.Kind.NoRespawn };
            var earnedTrophies = new bool[kinds.Length];
            for (int i = 0; i < 3; i++)
            {
                // only what was reached in this run; a trophy from an earlier run stays grey here
                bool got = VictoryState.RunTrophyMask >= 0
                    ? (VictoryState.RunTrophyMask & (1 << i)) != 0
                    : Achievements.Has(kinds[i], level);
                earnedTrophies[i] = got;
                if (achievementIcons != null && i < achievementIcons.Length && achievementIcons[i] != null)
                {
                    achievementIcons[i].color = Color.white;
                    if (!got) achievementIcons[i].sprite = Resources.Load<Sprite>("Victory/Ach_Grey");
                }
                if (achievementNames != null && i < achievementNames.Length && achievementNames[i] != null)
                    achievementNames[i].color = got ? Ink : new Color32(165, 160, 155, 255);
            }

            // per-level achievement count (Inspector array); extra trophies are hidden and the rest stay in their rows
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
            bool lastLevel = level >= 4;
            if (nextButton != null)
            {
                nextButton.gameObject.SetActive(true);
                // Next Level goes back to the Map first, so the player sees the cleared level colour,
                // its trash disappear and the next level unlock there before entering it.
                nextButton.onClick.AddListener(() =>
                {
                    // after level 4 the last story plays at once (the first time), and it opens the Ending itself
                    if (lastLevel && PortalCleanDirector.ShouldPlay())
                    {
                        StoryFade.OpenFromBlack(PortalCleanDirector.SceneName, 0.4f);
                        return;
                    }
                    // otherwise the button goes back to the Map. After level 4 the Map has a Next button to the Ending.
                    // The reveal was already recorded at the first clear; do not record it again
                    // here, or replaying a cleared level would re-run the next-level reveal.
                    // the story of this level plays once first (see CleanStory.cs); it opens the Map at its end
                    string story = CleanStory.NextScene();
                    if (story != null) StoryFade.OpenFromBlack(story, 0.4f);
                    else LoadingScreen.Go("Map");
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

            BuildConfetti();
            // The seed page comes next, so there are no buttons yet. They come out after its Continue.
            if (VictoryState.SeedRewardsAvailable && VictoryState.SeedRewardAccount == PlayerProfile.AccountName)
            {
                if (nextButton != null) nextButton.gameObject.SetActive(false);
                if (homeButton != null) homeButton.gameObject.SetActive(false);
            }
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

            AudioClip drums = Resources.Load<AudioClip>("VictoryDrums");
            if (drums != null)
            {
                drumAudio = gameObject.AddComponent<AudioSource>();
                drumAudio.playOnAwake = false;
                drumAudio.spatialBlend = 0f;
                drumAudio.clip = drums;
                drumAudio.loop = true;    // keep drumming for the whole success page
                drumAudio.volume = 0f;   // fades in after the avatars appear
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

            if (drumAudio != null)
            {
                if (!drumStarted && animTime >= DrumStart)
                {
                    drumStarted = true;
                    drumAudio.Play();
                }
                if (drumStarted)
                    drumAudio.volume = Mathf.Clamp01((animTime - DrumStart) / DrumFade) * DrumVolume;
            }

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
                ButtonsReady = true;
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

            foreach (var pad in pads) Add(pad, 0.70f, 0.32f, fade: true);
            Add(hint, 1.30f, 0.32f, fade: true);
            // "Victory" word: pops up first
            Add(titleBack, 0.00f, 0.55f, fade: true, fromScale: 0.15f, scale: true);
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
                if (earnedTrophies[i] && (VictoryState.NewTrophyMask & (1 << i)) != 0)
                    AddNewBadge(trophy.transform, new Vector2(138f, 34f));
                Add(trophy.gameObject, t, 0.45f, fade: true, fromScale: 0.2f, scale: true,
                    playTrophyChime: earnedTrophies[i]);
                t += 0.17f;
            }
            // buttons last
            Add(nextButton != null ? nextButton.gameObject : null, t + 0.25f, 0.35f, fade: true, fromScale: 0.7f, scale: true, isButton: true);
            Add(homeButton != null ? homeButton.gameObject : null, t + 0.35f, 0.35f, fade: true, fromScale: 0.7f, scale: true, isButton: true);

            introStarted = true;
            ButtonsReady = false;
            animTime = 0f;
        }

        // Called by the seed page after Continue: Next Level and Home come out now.
        public void ShowButtons()
        {
            if (nextButton != null) nextButton.gameObject.SetActive(true);
            if (homeButton != null) homeButton.gameObject.SetActive(VictoryState.Level < 4);
            Add(nextButton != null ? nextButton.gameObject : null, animTime + 0.05f, 0.35f, fade: true, fromScale: 0.7f, scale: true, isButton: true);
            Add(homeButton != null ? homeButton.gameObject : null, animTime + 0.15f, 0.35f, fade: true, fromScale: 0.7f, scale: true, isButton: true);
            introStarted = true;
            ButtonsReady = false;
        }

        // the red NEW label on a corner
        void AddNewBadge(Transform on, Vector2 at)
        {
            if (on == null || on.Find("NewBadge") != null) return;
            var label = NewImage(on, "NewBadge", UiShapes.Box(20, new Color32(240, 96, 84, 255), Color.white, 3f), at, new Vector2(92f, 40f));
            label.type = Image.Type.Sliced;
            NewText(label.transform, "Word", "NEW", 24, Color.white, new Vector2(0f, 1f), new Vector2(90f, 36f));
        }

        // ---------------------------------------------------------------- the look of the page
        // A cream board with a yellow sewn edge. "Victory" sits on the upper edge, the new avatars are on the left and
        // the achievements on the right, and the buttons are inside. All places are from the middle of the board.
        static readonly Color Ink = new Color32(92, 51, 31, 255);
        static readonly Color Honey = new Color32(200, 104, 24, 255);      // the level name, from the gold word "Victory"
        readonly List<GameObject> pads = new List<GameObject>();
        GameObject hint, titleBack;

        void Dress()
        {
            Transform root = transform.Find("Shade/Panel");
            if (root == null) root = transform;
            var board = root.GetComponent<Image>();
            if (board != null)
            {
                board.sprite = Resources.Load<Sprite>("Victory/Victory_Board");
                board.type = Image.Type.Simple;
                board.preserveAspect = false;
                // the picture is a little bigger than the board (1020 x 775) because of its soft shadow
                board.rectTransform.sizeDelta = new Vector2(1100f, 860f);
                board.rectTransform.anchoredPosition = new Vector2(0f, -57.5f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var pad = NewImage(root, side < 0 ? "AvatarPad" : "AchievementPad", UiShapes.Box(28, new Color32(255, 240, 200, 255)),
                    new Vector2(224f * side, 16.5f), new Vector2(412f, 438f));
                pad.type = Image.Type.Sliced;
                pad.transform.SetSiblingIndex(0);
                pads.Add(pad.gameObject);
            }

            if (title != null)
            {
                Put(title.rectTransform, 0f, 385f, 560f, 176f);
                // a white sticker shape behind the word, so the edge of the board does not show between the letters
                titleBack = NewImage(title.transform.parent, "TitleBack", Resources.Load<Sprite>("Victory/Victory_Word_Back"),
                    new Vector2(0f, 385f), new Vector2(620f, 236f)).gameObject;
                titleBack.transform.SetSiblingIndex(title.transform.GetSiblingIndex());
            }
            Write(levelName, 40, Honey, 0f, 269f, 800f);
            Write(rewardTitle, 33, Ink, -224f, 199f, 400f);
            Write(achievementTitle, 33, Ink, 224f, 199f, 400f);

            string[] who = { "Tayin", "Ashi" };
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -324f : -124f;
                var mask = FindDeep(root, who[i] + "AvatarMask") as RectTransform;
                if (mask != null) Put(mask, x, 49f, 134f, 134f);
                var face = i == 0 ? tayinAvatar : ashiAvatar;
                if (face != null) face.rectTransform.sizeDelta = new Vector2(134f, 134f);
                var ring = FindDeep(root, who[i] + "AvatarRing") as RectTransform;
                if (ring != null)
                {
                    Put(ring, x, 49f, 156f, 156f);
                    ring.GetComponent<Image>().sprite = Resources.Load<Sprite>("Victory/Avatar_Ring");
                    if (!VictoryState.AvatarsAlreadyUnlocked) AddNewBadge(ring, new Vector2(56f, 66f));
                }
                var name = FindDeep(root, who[i] + "Name");
                if (name != null) Write(name.GetComponent<Text>(), 31, Ink, x, -53f, 190f);
            }
            var words = NewText(root, "AvatarHint", "Use them in your\nprofile!", 27, new Color32(140, 112, 90, 255),
                new Vector2(-224f, -136f), new Vector2(380f, 80f));
            hint = words.gameObject;

            for (int i = 0; i < 3; i++)
            {
                var row = FindDeep(root, "Trophy" + i) as RectTransform;
                if (row == null) continue;
                Put(row, 224f, 121f - 116f * i, 372f, 102f);
                var back = NewImage(row, "Row", UiShapes.Box(24, Color.white), Vector2.zero, new Vector2(372f, 102f));
                back.type = Image.Type.Sliced;
                back.transform.SetAsFirstSibling();
                if (i < achievementIcons.Length && achievementIcons[i] != null) Put(achievementIcons[i].rectTransform, -126f, 0f, 72f, 82f);
                if (i >= achievementNames.Length || achievementNames[i] == null) continue;
                Write(achievementNames[i], 31, Ink, 62f, 0f, 260f);
                achievementNames[i].alignment = TextAnchor.MiddleLeft;
            }
            Button[] buttons = { nextButton, homeButton };
            for (int i = 0; i < 2; i++)
            {
                // the blue picture has more empty space around it, so it gets a bigger box: on the page both are 253 x 88
                if (buttons[i] == null) continue;
                buttons[i].GetComponent<Image>().preserveAspect = false;
                Put((RectTransform)buttons[i].transform, i == 0 ? -145f : 145f, i == 0 ? -270f : -271f, i == 0 ? 262f : 271.4f, i == 0 ? 98f : 117.7f);
            }
        }

        static void Put(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // dark words without an edge: they are easy to read on the cream paper
        static void Write(Text text, int size, Color color, float x, float y, float width)
        {
            if (text == null) return;
            text.fontSize = size;
            text.color = color;
            foreach (var edge in text.GetComponents<Shadow>()) edge.enabled = false;      // Outline is a Shadow too
            Put(text.rectTransform, x, y, width, 56f);
        }

        static Image NewImage(Transform parent, string name, Sprite sprite, Vector2 at, Vector2 size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.raycastTarget = false;
            Put(image.rectTransform, at.x, at.y, size.x, size.y);
            return image;
        }

        Text NewText(Transform parent, string name, string words, int size, Color color, Vector2 at, Vector2 box)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = levelName != null ? levelName.font : Resources.Load<Font>("Settings/Fredoka-SemiBold");
            text.text = words;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            Put(text.rectTransform, at.x, at.y, box.x, box.y);
            return text;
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
            var shade = transform.Find("Shade");
            rootGo.transform.SetParent(shade != null ? shade : transform, false);
            rootGo.transform.SetAsFirstSibling();                // falls behind the board, so it never covers the words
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
