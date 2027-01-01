using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoQuest
{
    public sealed partial class Level1Game : MonoBehaviour
    {
        public PlayerController Player;
        public Camera levelCamera;
        public AshiCompanion ashi;
        public SpriteRenderer gate;
        public Sprite gateOpen;
        public Texture2D progressFill;
        private SpriteRenderer progressFrame;
        private SpriteRenderer playerRenderer;
        private Rect progressCountRect = new Rect(344f, 984f, 120f, 32f);
        private GUIStyle progressCountStyle;
        private SpriteRenderer backpackFrame;
        private Vector3 backpackBasePosition;
        private bool backpackBasePositionSet;
        private float backpackShakeLeft;
        [SerializeField] private float backpackShakeDuration = .34f;
        [SerializeField] private float backpackShakePixels = 14f;
        private AudioClip backpackFullClip;
        private AudioSource backpackFullAudio;
        private bool triedLoadBackpackFullClip;
        private AudioClip wrongSortClip;
        private AudioSource wrongSortAudio;
        private bool triedLoadWrongSortClip;
        public AudioClip sortSound;
        public AudioClip finishSound;
        public LevelConfig config;
        public Texture2D flatFill;
        public Texture2D[] binIcons;
        public Texture2D[] binExamples;

        private const float Width = 1528f;
        private const float Height = 1080f;
        private static readonly Color Ink = new Color32(57, 67, 43, 255);
        private static readonly Color Cream = new Color32(255, 246, 218, 255);
        private static readonly Color Green = new Color32(122, 165, 74, 255);
        private static readonly Color[] BinColors = {
            new Color32(55, 128, 187, 255), new Color32(240, 230, 204, 255),
            new Color32(101, 161, 67, 255), new Color32(64, 62, 59, 255),
            new Color32(192, 78, 61, 255)
        };

        private Inventory inventory;
        private PlayerInteractor interactor;
        private Rigidbody2D body;
        private Vector2 checkpoint;
        private Collider2D playerBody;
        [SerializeField] private bool hasWater;
        [SerializeField] private float waterHeight;
        [SerializeField] private string nextScene;
        private readonly HashSet<TrashData> sorted = new HashSet<TrashData>();
        private TrashData selected;
        private float displayedProgress;
        private GUIStyle label;
        private GUIStyle centered;
        private Rect viewport;
        [Header("Level navigation")]
        [SerializeField] private Texture2D pauseIcon, resumeIcon, recycleIcon, tutorialIcon;
        [SerializeField] private Texture2D pausePanel, blankPanel, continueButton, restartButton, homeButton;
        // Sorting guide styling: same green flower frame / green button / Fredoka font as Settings
        private Font guideFont;
        private Texture2D guidePanel, guideButton, guideBackButton;
        private float guideButtonScale = 1f;
        private bool guideButtonDown;
        // pause page: new button pictures (text is part of each picture)
        private Texture2D pauseContinuePic, pauseRestartPic, pauseHomePic;
        private float pauseContinueScale = 1f, pauseRestartScale = 1f, pauseHomeScale = 1f;
        private bool pauseContinueDown, pauseRestartDown, pauseHomeDown;
        // Save? confirmation on the Pause page (same blue card / Yes / No pictures as Log out)
        private bool savePromptOpen;
        private Texture2D savePanelBlue, saveYesPic, saveNoPic;
        private float saveYesScale = 1f, saveNoScale = 1f;
        private bool saveYesDown, saveNoDown;
        // tutorial / rules preview: new game-console frame and check button picture
        private Texture2D rulesFramePic, rulesCheckPic;
        private float rulesCheckScale = 1f;
        private bool rulesCheckDown;
        // top-left toolbar buttons use the same smooth ButtonJuice-style scale as the settings gear
        private float toolbarPauseScale = 1f, toolbarBoardScale = 1f, toolbarTutorialScale = 1f;
        private bool toolbarPauseDown, toolbarBoardDown, toolbarTutorialDown;
        private Texture2D gearIcon;
        private float gearButtonScale = 1f;
        private bool gearButtonDown;
        private SettingsPanel gearPanel;
        private bool settingsOpen;
        private bool paused;
        private bool guideOpen;
        private bool complete;
        private bool waitingForTide;
        private readonly List<Renderer> tideHiddenRenderers = new List<Renderer>();
        private bool tideGirlHidden;
        private bool victoryOpen;
        private ChallengeDigits challengeClock;
        private float snowElapsed;       // level_new challenge timer (seconds)

        public int SortedCount => sorted.Count;
        internal bool IsSnowLevel => gameObject.scene.name == "level_new";
        public bool ExitUnlocked => IsSnowLevel ? SortedCount > 0 : SortedCount == config.totalTrashCount;
        public bool IsComplete => complete;
        public bool VictoryOpen => victoryOpen;

        private void Awake()
        {
            // Clear the letterbox outside the gameplay camera after leaving a full-screen menu.
            var background = new GameObject("Level backdrop", typeof(Camera));
            background.transform.SetParent(transform, false);
            var clear = background.GetComponent<Camera>();
            clear.depth = levelCamera.depth - 1;
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = levelCamera.backgroundColor;
            clear.cullingMask = 0;
            progressFrame = GameObject.Find("Leaf progress sticker")?.GetComponent<SpriteRenderer>();
            gearIcon = Resources.Load<Texture2D>("Settings/Gear");
            LayoutProgressCounter();
            if (IsSnowLevel)
            {
                snowLights = FindObjectOfType<SnowLampCircuit>();
                challengeClock = ChallengeDigits.Hud(transform);
            }
            playerRenderer = Player.GetComponent<SpriteRenderer>();
            backpackFrame = GameObject.Find("Backpack sticker")?.GetComponent<SpriteRenderer>();
            PlaceBackpackBottomCenter();
            if (backpackFrame != null)
            {
                backpackBasePosition = backpackFrame.transform.position;
                backpackBasePositionSet = true;
            }
            inventory = Player.GetComponent<Inventory>();
            if (inventory != null) inventory.FullPickupAttempted += OnBackpackFull;
	    HookUnlockCards(); 
            RestoreLevelProgress();
            TrashCodex.BeginAttempt();
            BeginTutorialAttempt();
            interactor = Player.GetComponent<PlayerInteractor>();
            body = Player.GetComponent<Rigidbody2D>();
            checkpoint = body.position;
            playerBody = Player.GetComponent<Collider2D>();
            // Sorting guide uses the same frame, button picture and font as the Settings page
            guideFont = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            guidePanel = Resources.Load<Texture2D>("Settings/Panel");
            guideButton = Resources.Load<Texture2D>("Settings/Btn_Green");
            guideBackButton = Resources.Load<Texture2D>("Settings/BackToLevel");
            pauseContinuePic = Resources.Load<Texture2D>("Settings/PauseContinue");
            pauseRestartPic = Resources.Load<Texture2D>("Settings/PauseRestart");
            pauseHomePic = Resources.Load<Texture2D>("Settings/PauseHome");
            savePanelBlue = Resources.Load<Texture2D>("Settings/Panel_Blue");
            saveYesPic = Resources.Load<Texture2D>("Settings/Btn_Green");
            saveNoPic = Resources.Load<Texture2D>("Settings/Btn_Blue");
            rulesFramePic = Resources.Load<Texture2D>("Settings/RulesFrame");
            rulesCheckPic = Resources.Load<Texture2D>("Settings/RulesCheck");
        }

        private void RestoreLevelProgress()
        {
            if (config == null || inventory == null) return;
            if (!LevelProgress.Load(gameObject.scene.name, out List<string> sortedNames, out List<string> carriedNames,
                    out string cratePositions, out bool wrongSortAtSave, out bool respawnedAtSave, out string worldSnapshot))
                return;

            pendingCratePositions = cratePositions;    // restored in Start, after every object's Awake
            pendingWorldSnapshot = worldSnapshot;
            Achievements.RestoreAttempt(wrongSortAtSave, respawnedAtSave);

            var savedNames = new HashSet<string>();
            foreach (string name in sortedNames)
            {
                var data = FindPlaced(name);
                if (data != null && sorted.Add(data)) savedNames.Add(name);
            }
            var carry = new List<TrashData>();
            foreach (string name in carriedNames)
            {
                var data = FindPlaced(name);
                if (data == null || sorted.Contains(data)) continue;
                bool duplicate = false;
                for (int i = 0; i < carry.Count; i++) if (carry[i] == data) { duplicate = true; break; }
                if (duplicate) continue;
                carry.Add(data);
                savedNames.Add(name);
            }
            if (carry.Count > 0) inventory.Restore(carry);

            // Hide the world copies of everything already sorted or carried; the remaining trash
            // objects stay in place. Hidden trash revealed by bushes/crates must also stay hidden.
            var hide = new HashSet<GameObject>();
            foreach (var item in FindObjectsOfType<TrashItem>(true))
            {
                if (item == null || item.Data == null) continue;
                if (!savedNames.Contains(LevelProgress.Normalize(item.Data))) continue;
                item.gameObject.SetActive(false);
                hide.Add(item.gameObject);
            }
            foreach (var bush in FindObjectsOfType<SearchBush>(true))
                if (bush != null && bush.HiddenTrash != null && hide.Contains(bush.HiddenTrash))
                    bush.gameObject.SetActive(false);
            foreach (var covered in FindObjectsOfType<CrateCoveredTrash>(true))
                if (covered != null && covered.Trash != null && hide.Contains(covered.Trash))
                    covered.enabled = false;

            if (gate != null && ExitUnlocked) gate.sprite = gateOpen;
            displayedProgress = config.totalTrashCount > 0 ? (float)SortedCount / config.totalTrashCount : 0f;
        }

        TrashData FindPlaced(string normalizedName)
        {
            foreach (var data in config.placedTrash)
                if (data != null && LevelProgress.Normalize(data) == normalizedName) return data;
            return null;
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.InventoryChanged -= TutorialInventoryChanged;
                inventory.FullPickupAttempted -= OnBackpackFull;
            }
            if (paused || guideOpen || complete || LessonPaused) Time.timeScale = 1f;
        }

        private void Update()
        {
            FitCamera();
	        UpdateUnlockCard();
            UpdateHudFade();
            UpdateBackpackShake();
            displayedProgress = Mathf.MoveTowards(displayedProgress, (float)SortedCount / config.totalTrashCount,
                Time.unscaledDeltaTime * .8f);

            if (challengeClock && !complete)
            {
                if (!paused && !settingsOpen && !savePromptOpen && !guideOpen && !LoadingScreen.Busy)
                    snowElapsed += Time.deltaTime;
                challengeClock.Tick(snowElapsed, clockAlpha * (paused || guideOpen || settingsOpen ? .5f : 1f),
                    levelCamera.rect.yMax);
            }

            if (settingsOpen || LoadingScreen.Busy) return;
            if (savePromptOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) { savePromptOpen = false; LevelSavePrompt.Clear(); }
                return;
            }
            if (IsPreview)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) ClosePreview();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (guideOpen) ToggleOverlay(false, false);
                else if (!complete) ToggleOverlay(!paused, false);
            }

            // test shortcut: in level 4 press F8 to jump straight to its Victory page
            if (!paused && !guideOpen && !complete && !waitingForTide && !LessonPaused &&
                gameObject.scene.name == "Level4_Stoneworks" && Input.GetKeyDown(KeyCode.F8))
                DebugFinishLevel4();

            if (paused || guideOpen || complete || waitingForTide) return;
            if (LessonPaused)
            {
                UpdateLesson();
                return;
            }
            if (body.position.y < -5.75f || (hasWater &&
                (playerBody.bounds.min.y < waterHeight || ashi.transform.position.y < waterHeight)))
            {
                if (hasWater && playerBody.bounds.min.y < waterHeight)
                    WaterSplashFx.Show(playerBody.bounds.center, 1f);
                Achievements.Respawned();
                Player.ReturnTo(checkpoint);
                ashi.ResetToStart();
                PlaySplash();
            }

        }

        public string BinPrompt(TrashCategory category)
        {
            if (selected == null)
                return inventory.Count == 0 ? "Pick up waste first" : "Click a piece of waste in your bag first";
            return selected.category == category
                ? $"E   Throw {selected.displayName} into {BinName(category)}"
                : $"{selected.displayName} goes in {BinName(selected.category)}";
        }

        public bool TrySort(TrashCategory category, Vector2 binMouth, Level1Station bin = null)
        {
            TrashData item = selected;
            if (item == null) return false;
            if (item.category != category)
            {
                Achievements.WrongSort();   // wrong bin: no Perfect Sort badge for this level
                if (bin != null) bin.Shake();
                PlayWrongSortSound();
                return false;
            }
            if (!config.placedTrash.Contains(item) || sorted.Contains(item)) return false;
            if (!inventory.TryRemove(item)) return false;
            sorted.Add(item);
            if (lesson == Lesson.Collect && item == paper)
            {
                PlayerPrefs.SetInt(TutorialKey, NewspaperSorted);
                PlayerPrefs.Save();
                CloudSave.MarkDirty();
                lesson = Lesson.None;
                interactor.LessonTarget = null;
            }
            selected = null;
            if (ExitUnlocked)
            {
                gate.sprite = gateOpen;
                // Only the first level has the interactive basics lesson. The clear badge
                // is saved per account when the player actually uses the gate.
                guidingToExit = preview == Lesson.Basics && !Achievements.Has(Achievements.Kind.Clear, 1);
            }
            StartCoroutine(ThrowSticker(item.Icon, binMouth));
            if (sortSound != null) AudioSource.PlayClipAtPoint(sortSound, levelCamera.transform.position, .32f);
            return true;
        }

        private void PlayWrongSortSound()
        {
            if (wrongSortClip == null && !triedLoadWrongSortClip)
            {
                triedLoadWrongSortClip = true;
                wrongSortClip = Resources.Load<AudioClip>("WrongSort");
            }
            if (wrongSortClip == null) return;
            if (wrongSortAudio == null)
            {
                wrongSortAudio = gameObject.AddComponent<AudioSource>();
                wrongSortAudio.playOnAwake = false;
                wrongSortAudio.spatialBlend = 0f;
                wrongSortAudio.volume = .5f;
            }
            wrongSortAudio.PlayOneShot(wrongSortClip);
        }

        public bool TryFinish()
        {
            if (!ExitUnlocked || complete || LoadingScreen.Busy)
            {
                return false;
            }
            complete = true;
            TrashCodex.CommitAttempt();
            CommitTutorialAttempt();
            string sceneName = gameObject.scene.name;
            if (sceneName.StartsWith("Level") && sceneName.Length > 5 && char.IsDigit(sceneName[5]))
            {
                int level = sceneName[5] - '0';
                LevelProgress.Clear(sceneName);   // cleared level: next replay starts fresh
                Achievements.LevelCleared(level);
                VictoryState.Level = level;
                VictoryState.NextScene = nextScene;
                StartCoroutine(LeaveLevel(level));
            }
            else if (IsSnowLevel)
            {
                // The special map has no numbered campaign slot or story cutscene.
                LevelProgress.Clear(sceneName);
                victoryOpen = true;
                if (challengeClock) challengeClock.gameObject.SetActive(false);
                if (backpackFrame != null) backpackFrame.enabled = false;
                LeaderboardStore.Finish(SortedCount, snowElapsed);
                PlayerProfile.MarkRankingLevelCleared();      // the lock of the fireworks in the shop can be opened
                StartCoroutine(NewYearVictory.Enter(levelCamera, gate));
            }
            ashi.Celebrate();
            Player.GetComponent<PlayerAnimator>()?.Celebrate();
            if (finishSound != null) AudioSource.PlayClipAtPoint(finishSound, levelCamera.transform.position, .3f);
            ToggleOverlay(false, false);
            return true;
        }

        // Test shortcut for level 4: finish the level immediately and open its Victory page,
        // so the whole End -> Map -> Next -> Ending flow can be checked without playing the level.
        private void DebugFinishLevel4()
        {
            if (complete) return;
            complete = true;
            TrashCodex.CommitAttempt();
            CommitTutorialAttempt();
            LevelProgress.Clear(gameObject.scene.name);
            Achievements.LevelCleared(4);
            VictoryState.Level = 4;
            VictoryState.NextScene = nextScene;
            StartCoroutine(LeaveLevel(4));
            ashi.Celebrate();
            Player.GetComponent<PlayerAnimator>()?.Celebrate();
            if (finishSound != null) AudioSource.PlayClipAtPoint(finishSound, levelCamera.transform.position, .3f);
            ToggleOverlay(false, false);
        }

        private IEnumerator LeaveLevel(int level)
        {
            // Let the gate celebration and sound play, then open the Victory page ADDITIVELY on top of
            // this finished level (the level / its completion screen stays behind it as the background).
            yield return new WaitForSecondsRealtime(1.1f);
            victoryOpen = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene("Victory", LoadSceneMode.Additive);
        }

        private IEnumerator ThrowSticker(Sprite icon, Vector2 destination)
        {
            if (icon == null) yield break;

            GameObject flyingItem = new GameObject("Thrown recycling sticker");
            flyingItem.transform.SetParent(transform);
            SpriteRenderer visual = flyingItem.AddComponent<SpriteRenderer>();
            visual.sprite = icon;
            visual.sortingOrder = 30;
            Vector2 origin = Player.transform.position + Vector3.right * (Player.IsFacingRight ? .3f : -.3f);
            float initialSize = .44f / Mathf.Max(icon.bounds.size.x, icon.bounds.size.y);

            const float duration = .32f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float fraction = elapsed / duration;
                Vector2 position = Vector2.Lerp(origin, destination, fraction);
                position.y += Mathf.Sin(fraction * Mathf.PI) * .54f;
                flyingItem.transform.position = position;
                flyingItem.transform.localScale = Vector3.one * (initialSize * Mathf.Lerp(1f, .55f, fraction));
                flyingItem.transform.rotation = Quaternion.Euler(0f, 0f, fraction * 150f);
                yield return null;
            }

            Destroy(flyingItem);
        }

        public static string BinName(TrashCategory category)
        {
            switch (category)
            {
                case TrashCategory.Paper: return "the blue bin";
                case TrashCategory.Plastic: return "the white bin";
                case TrashCategory.GlassFabricAluminum: return "the green bin";
                case TrashCategory.FoodAndOther: return "the black bin";
                default: return "the red bin";
            }
        }

        private void Select(int slot)
        {
            selected = slot < inventory.Count && slot >= 0 ? inventory.Items[slot] : null;
        }

        // girlTouched: the tide actually reached the girl (not only Ashi).
        public void SetTideWaiting(bool waiting, bool girlTouched = false)
        {
            waitingForTide = waiting;
            if (waiting)
            {
                Achievements.Respawned();
                // Tide levels: the girl and Ashi disappear under the water and only reappear
                // at the start after the tide has fully gone down.
                if (girlTouched) WaterSplashFx.Show(playerBody.bounds.center, 1.12f);
                if (girlTouched) HideGirlUnderTide();
                Player.ReturnTo(checkpoint);
                ashi.ResetToStart();
                PlaySplash();
            }
            else if (tideGirlHidden)
            {
                // the tide has gone: put her back at the original starting point and show her again
                Player.ReturnTo(checkpoint);
                ShowGirlAfterTide();
            }
            UpdateControls();
        }

        private void HideGirlUnderTide()
        {
            if (tideGirlHidden) return;
            tideHiddenRenderers.Clear();
            // both the girl and Ashi disappear under the water together
            if (Player != null)
            {
                foreach (var r in Player.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    r.enabled = false;
                    tideHiddenRenderers.Add(r);
                }
            }
            if (ashi != null)
            {
                foreach (var r in ashi.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    r.enabled = false;
                    tideHiddenRenderers.Add(r);
                }
            }
            tideGirlHidden = true;
        }

        private void ShowGirlAfterTide()
        {
            if (!tideGirlHidden) return;
            foreach (var r in tideHiddenRenderers)
                if (r != null) r.enabled = true;
            tideHiddenRenderers.Clear();
            tideGirlHidden = false;
        }

        private void UpdateControls()
        {
            bool active = !settingsOpen && !LessonPaused && !paused && !guideOpen && !complete && !waitingForTide;
            Player.enabled = active;
            interactor.enabled = active;
        }

        private void ToggleOverlay(bool pause, bool guide)
        {
            if (paused && !pause && lesson == Lesson.Pause) lesson = Lesson.Board;
            if (guideOpen && !guide && lesson == Lesson.Board) lesson = Lesson.Progress;
            paused = pause;
            guideOpen = guide;
            bool frozen = settingsOpen || LessonPaused || paused || guideOpen || complete;
            UpdateControls();
            Time.timeScale = frozen ? 0f : 1f;
        }

        // Take a snapshot of the current level and show the Save? card over the Pause page.
        // Yes commits it and goes through the Saving page; No discards it and goes through Loading.
        void OpenSavePrompt()
        {
            if (LoadingScreen.Busy || savePromptOpen) return;
            LevelSavePrompt.Begin(gameObject.scene.name, sorted, inventory.Items,
                CaptureCratePositions(), Achievements.WrongSortHappened, Achievements.RespawnedHappened,
                CaptureWorldSnapshot());
            savePromptOpen = true;
        }

        string pendingCratePositions;

        string CaptureCratePositions()
        {
            var parts = new List<string>();
            foreach (var crate in FindObjectsOfType<FloatingCrate>(true))
            {
                if (crate == null) continue;
                Vector2 p = crate.CurrentPosition;
                parts.Add(crate.name + "|" +
                    p.x.ToString("R", CultureInfo.InvariantCulture) + "|" +
                    p.y.ToString("R", CultureInfo.InvariantCulture));
            }
            return string.Join("\n", parts);
        }

        void RestoreCratePositions(string data)
        {
            if (string.IsNullOrEmpty(data)) return;
            var crates = FindObjectsOfType<FloatingCrate>(true);
            foreach (string entry in data.Split('\n'))
            {
                string[] parts = entry.Split('|');
                if (parts.Length != 3) continue;
                if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) continue;
                if (!float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) continue;
                foreach (var crate in crates)
                {
                    if (crate == null || crate.name != parts[0]) continue;
                    crate.RestorePosition(new Vector2(x, y));
                    break;
                }
            }
        }

        public void SetSettingsOpen(bool open)
        {
            settingsOpen = open;
            // The settings gear is available on Victory. Do not touch the finished level's
            // time scale or controls there; completion already keeps the player disabled.
            if (!complete) ToggleOverlay(paused, guideOpen);
        }

        private void Restart()
        {
            // Restart is not "leave without saving": tutorial progress already earned stays.
            // The previous attempt's codex changes are rolled back and its achievement failure
            // flags are cleared, so the restarted run is a fresh attempt.
            TrashCodex.RollbackAttempt();
            CommitTutorialAttempt();
            Achievements.ResetAttempt();
            LevelProgress.Clear(gameObject.scene.name);
            restartingScene = gameObject.scene.name;
            LoadingScreen.Go(gameObject.scene.name);
        }

        private void FitCamera()
        {
            float scale = Mathf.Min(Screen.width / Width, Screen.height / Height);
            Vector2 size = new Vector2(Width, Height) * scale;
            viewport = new Rect((Screen.width - size.x) * .5f, (Screen.height - size.y) * .5f, size.x, size.y);
            levelCamera.pixelRect = viewport;
        }

        private void OnGUI()
        {
            if (victoryOpen) return;                 // the Victory page is drawn on top of the finished level
            if (viewport.width <= 0f) FitCamera();
            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = viewport.width / Width;
            GUI.matrix = Matrix4x4.TRS(new Vector3(viewport.x, viewport.y, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            label = label ?? new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            centered = centered ?? new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            // The HUD stays visible behind the Settings page; only the page's own overlays are hidden.
            DrawHUD();
            if (!settingsOpen)
            {
                // draw the gear before the tutorial / pause / guide dim layer, so the settings
                // button is dimmed together with the rest of the HUD behind those pages
                DrawGearButton();
                if (paused || guideOpen) DrawOverlay();
                else if (lesson != Lesson.None) DrawLesson();
                else if (guidingToExit && !complete) DrawExitGuide();
                // First-pick cards must be on top of the tutorial/guide layer, not behind it.
                if (!paused && !guideOpen) DrawUnlockCard();
            }
            if (savePromptOpen) DrawSavePrompt();
            // The world SpriteRenderer draws the player; nearby HUD buttons already fade.
            GUI.matrix = oldMatrix;
        }

        // Keep the scene-authored bar position and place its counter beside it.
        private void LayoutProgressCounter()
        {
            if (progressFrame == null || levelCamera == null) return;
            Rect bar = ScreenBox(progressFrame.bounds);
            progressCountRect = new Rect(bar.xMax - 30f, bar.center.y - 16f, 120f, 32f);
        }

        // Put the backpack tray (the four item cells) at the bottom centre of every level.
        private void PlaceBackpackBottomCenter()
        {
            if (backpackFrame == null || levelCamera == null) return;
            float viewHeight = 2f * levelCamera.orthographicSize;
            float viewWidth = viewHeight * Width / Height;
            Vector3 c = levelCamera.transform.position;
            Bounds b = backpackFrame.bounds;
            float trayHeight = b.size.y / viewHeight * Height;
            const float bottomMargin = 14f;
            float centerY = Height - bottomMargin - trayHeight * 0.5f;
            Rect pr = levelCamera.pixelRect;
            float vx = pr.width > 0f ? Mathf.Clamp01((Screen.width * 0.5f - pr.x) / pr.width) : 0.5f;
            float worldX = levelCamera.ViewportToWorldPoint(new Vector3(vx, 0.5f, -levelCamera.transform.position.z)).x;
            float worldY = c.y + viewHeight * 0.5f - centerY / Height * viewHeight;
            Vector3 delta = new Vector3(worldX - b.center.x, worldY - b.center.y, 0f);
            backpackFrame.transform.position += delta;
        }

        private void OnBackpackFull()
        {
            backpackShakeLeft = backpackShakeDuration;
            PlayBackpackFullSound();
        }

        private void PlayBackpackFullSound()
        {
            if (backpackFullClip == null && !triedLoadBackpackFullClip)
            {
                triedLoadBackpackFullClip = true;
                backpackFullClip = Resources.Load<AudioClip>("BackpackFull");
            }
            if (backpackFullClip == null) return;
            if (backpackFullAudio == null)
            {
                backpackFullAudio = gameObject.AddComponent<AudioSource>();
                backpackFullAudio.playOnAwake = false;
                backpackFullAudio.spatialBlend = 0f;
                backpackFullAudio.volume = .6f;
            }
            backpackFullAudio.PlayOneShot(backpackFullClip);
        }

        private void UpdateBackpackShake()
        {
            if (backpackFrame == null || !backpackBasePositionSet) return;
            if (backpackShakeLeft > 0f)
            {
                backpackShakeLeft = Mathf.Max(0f, backpackShakeLeft - Time.unscaledDeltaTime);
                float k = backpackShakeLeft / Mathf.Max(.01f, backpackShakeDuration);
                float worldPerPixel = 2f * levelCamera.orthographicSize / Height;
                float x = Mathf.Sin(backpackShakeLeft * 75f) * backpackShakePixels * k * worldPerPixel;
                backpackFrame.transform.position = backpackBasePosition + new Vector3(x, 0f, 0f);
            }
            else if (backpackFrame.transform.position != backpackBasePosition)
            {
                backpackFrame.transform.position = backpackBasePosition;
            }
        }

        private void DrawProgressFill(float alpha = 1f, float brightness = 1f)
        {
            if (progressFrame == null || progressFill == null || displayedProgress <= 0f) return;

            Bounds frame = progressFrame.bounds;
            Vector3 topLeft = levelCamera.WorldToViewportPoint(new Vector3(frame.min.x, frame.max.y, frame.center.z));
            Vector3 bottomRight = levelCamera.WorldToViewportPoint(new Vector3(frame.max.x, frame.min.y, frame.center.z));
            float frameWidth = (bottomRight.x - topLeft.x) * Width;
            float frameHeight = (topLeft.y - bottomRight.y) * Height;

            // Interior of the capsule on the original 2147 x 480 frame artwork.
            const float left = 485f / 2147f;
            const float right = 2041f / 2147f;
            const float top = 172f / 480f;
            const float bottom = 317f / 480f;
            var fill = new Rect(topLeft.x * Width + frameWidth * left,
                (1f - topLeft.y) * Height + frameHeight * top,
                frameWidth * (right - left) * Mathf.Clamp01(displayedProgress), frameHeight * (bottom - top));
            GUI.DrawTexture(fill, progressFill, ScaleMode.StretchToFill, true, 0f,
                new Color(brightness, brightness, brightness, alpha), 0f,
                Mathf.Min(fill.width, fill.height) * .5f);
        }

        private Rect GetInventorySlot(int index)
        {
            const float originalFrameX = 600f;
            const float originalFrameY = 946f;
            Vector2 origin = new Vector2(originalFrameX, originalFrameY);
            Vector2 scale = Vector2.one;
            if (backpackFrame != null)
            {
                Bounds frame = backpackFrame.bounds;
                Vector3 topLeft = levelCamera.WorldToViewportPoint(new Vector3(frame.min.x, frame.max.y, frame.center.z));
                Vector3 bottomRight = levelCamera.WorldToViewportPoint(new Vector3(frame.max.x, frame.min.y, frame.center.z));
                origin = new Vector2(topLeft.x * Width, (1f - topLeft.y) * Height);
                scale = new Vector2((bottomRight.x - topLeft.x) * Width / 468f,
                    (topLeft.y - bottomRight.y) * Height / 130f);
            }

            return new Rect(origin.x + (31f + 105f * index) * scale.x, origin.y + 30f * scale.y,
                86f * scale.x, 76f * scale.y);
        }

        private void TrySelectInventorySlot(int index, Rect slot, Event input)
        {
            if (settingsOpen || savePromptOpen || paused || guideOpen || complete || LessonPaused || !Hit(slot, input)) return;
            bool tutorialPaperClick = lesson == Lesson.Collect && paper != null &&
                index >= 0 && index < inventory.Count && inventory.Items[index] == paper;
            if (tutorialPaperClick) PlayTutorialClick();
            else UiButtonClickSound.Play();
            Select(index);
        }

        // Draw a copy of the girl's current animation sprite above the IMGUI HUD while she is near the top.
        // The original world sprite stays behind; this copy makes her appear in front of the HUD buttons.
        private void DrawPlayerAboveHud()
        {
            if (playerRenderer == null || !playerRenderer.enabled || playerBody == null) return;
            if (ScreenBox(playerBody.bounds).yMin >= TopHudBand) return;
            DrawWorldRenderer(playerRenderer);
        }

        // Draw a world sprite above the HUD / dim layer in its original colours. Used by the tutorial's
        // Home-style highlights so the target object shows in colour while everything else is dimmed.
        private void DrawWorldRenderer(SpriteRenderer sr)
        {
            if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy) return;
            Sprite sp = sr.sprite;
            if (sp == null) return;
            Texture2D tex = sp.texture;
            if (tex == null) return;
            Rect tr = sp.textureRect;
            if (tr.width <= 0f || tr.height <= 0f) return;

            Bounds b = sr.bounds;
            Vector3 topLeft = levelCamera.WorldToViewportPoint(new Vector3(b.min.x, b.max.y, b.center.z));
            Vector3 bottomRight = levelCamera.WorldToViewportPoint(new Vector3(b.max.x, b.min.y, b.center.z));
            if (topLeft.z <= 0f) return;
            Rect r = Rect.MinMaxRect(topLeft.x * Width, (1f - topLeft.y) * Height,
                bottomRight.x * Width, (1f - bottomRight.y) * Height);
            if (r.width <= 0f || r.height <= 0f) return;

            Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            Color oldColor = GUI.color;
            GUI.color = sr.color;
            bool flip = sr.flipX ^ (sr.transform.lossyScale.x < 0f);
            if (flip)
            {
                Matrix4x4 oldMatrix = GUI.matrix;
                GUI.matrix = oldMatrix * Matrix4x4.TRS(new Vector3(r.center.x * 2f, 0f, 0f),
                    Quaternion.identity, new Vector3(-1f, 1f, 1f));
                GUI.DrawTextureWithTexCoords(r, tex, uv, true);
                GUI.matrix = oldMatrix;
            }
            else
            {
                GUI.DrawTextureWithTexCoords(r, tex, uv, true);
            }
            GUI.color = oldColor;
        }

        private void DrawProgressCounter(float alpha, bool highlighted = false)
        {
            if (progressCountStyle == null)
            {
                progressCountStyle = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
            var st = progressCountStyle;
            st.font = GUI.skin.font;
            st.fontSize = 22;
            st.wordWrap = false;
            st.richText = false;
            Color face = highlighted ? Color.white : new Color(Ink.r, Ink.g, Ink.b, 1f);
            Color edge = highlighted ? new Color(0.36f, 0.62f, 0.22f, 1f) : face;
            st.normal.textColor = edge; st.hover.textColor = edge; st.active.textColor = edge; st.focused.textColor = edge;
            st.onNormal.textColor = edge; st.onHover.textColor = edge; st.onActive.textColor = edge; st.onFocused.textColor = edge;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            string count = $"{SortedCount} / {config.totalTrashCount}";
            if (highlighted)
            {
                // white number with a green edge, so it stays readable on the dimmed tutorial background
                const float d = 2.5f;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        GUI.Label(new Rect(progressCountRect.x + dx * d, progressCountRect.y + dy * d,
                            progressCountRect.width, progressCountRect.height), count, st);
                    }
            }
            st.normal.textColor = face; st.hover.textColor = face; st.active.textColor = face; st.focused.textColor = face;
            st.onNormal.textColor = face; st.onHover.textColor = face; st.onActive.textColor = face; st.onFocused.textColor = face;
            GUI.Label(progressCountRect, count, st);
            GUI.color = old;
        }

        // The three top-left buttons (pause / sorting guide / tutorial scroll).
        // brightness < 1 lets them sit dimmed in the background behind an open page; alwaysShowTutorial
        // keeps the tutorial icon visible (dimmed) while a tutorial page is open.
        private void DrawToolbar(bool available, float alpha, float brightness = 1f, bool alwaysShowTutorial = false)
        {
            bool pauseClicked = ToolbarButton(PauseButton, paused ? resumeIcon : pauseIcon, available, alpha, brightness,
                ref toolbarPauseScale, ref toolbarPauseDown);
            if (pauseClicked)
            {
                if (lesson == Lesson.Pause && !paused) PlayTutorialClick();
                else UiButtonClickSound.Play();
                ToggleOverlay(!paused, false);
            }
            bool boardClicked = ToolbarButton(BoardButton, recycleIcon, available && !paused &&
                (!LessonPaused || lesson == Lesson.Board), alpha, brightness,
                ref toolbarBoardScale, ref toolbarBoardDown);
            if (boardClicked)
            {
                if (lesson == Lesson.Board) PlayTutorialClick();
                else UiButtonClickSound.Play();
                ToggleOverlay(false, true);
            }
            // Keep the tutorial icon in the top-left row all the time; it only goes dim / non-clickable
            // while a tutorial or page is open.
            bool showTutorial = HasTutorial;
            if (showTutorial && ToolbarButton(TutorialButton, tutorialIcon,
                available && !paused && lesson == Lesson.None, alpha, brightness,
                ref toolbarTutorialScale, ref toolbarTutorialDown))
            {
                UiButtonClickSound.Play();
                OpenPreview();
            }
        }

        // IMGUI version of ButtonJuice for the three top-left HUD buttons:
        // hover 1.08, press 0.92, smooth speed 14, click fires on release (like the settings gear).
        private static bool ToolbarButton(Rect rect, Texture2D art, bool enabled, float alpha, float brightness,
            ref float scale, ref bool down)
        {
            Event e = Event.current;
            bool hover = enabled && rect.Contains(e.mousePosition);
            bool clicked = false;
            if (!enabled)
            {
                down = false;
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && hover)
            {
                down = true; e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0)
            {
                if (!hover) down = false;
                clicked = down && hover;
                down = false;
                if (clicked) e.Use();
            }
            if (e.type == EventType.Repaint)
            {
                float target = !enabled ? 1f : down ? 0.92f : hover ? 1.08f : 1f;
                scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
            Rect draw = new Rect(rect.center - rect.size * (scale * 0.5f), rect.size * scale);
            Color old = GUI.color;
            GUI.color = new Color(brightness, brightness, brightness, hover ? 1f : alpha);
            GUI.DrawTexture(draw, art, ScaleMode.ScaleToFit);
            GUI.color = old;
            return clicked;
        }

        // The same blue Log out confirmation card, shown over the Pause page.
        private void DrawSavePrompt()
        {
            if (savePanelBlue == null) return;
            Color old = GUI.color;
            GUI.color = Color.white;

            // darken the pause page a little more, like the Log out confirm backdrop
            Fill(new Rect(0, 0, Width, Height), new Color(0f, 0f, 0f, 0.35f));

            float cw = 560f;
            float ch = cw * savePanelBlue.height / savePanelBlue.width;
            // sit slightly below centre so the Paused heading above stays fully visible
            Rect card = new Rect((Width - cw) * 0.5f, (Height - ch) * 0.5f + 32f, cw, ch);
            GUI.DrawTexture(card, savePanelBlue, ScaleMode.StretchToFill, true);

            GuideText(new Rect(card.x, card.center.y - 55f - 40f, card.width, 80f), "Save?", 50,
                Color.white, new Color(0.34f, 0.53f, 0.74f), TextAnchor.MiddleCenter, 3f);

            float y = card.center.y + 75f;
            float yesW = 210f, noW = 210f;
            float yesH = saveYesPic != null ? yesW * saveYesPic.height / saveYesPic.width : 80f;
            float noH = saveNoPic != null ? noW * saveNoPic.height / saveNoPic.width : 93f;
            Rect yes = new Rect(card.center.x - 125f - yesW * 0.5f, y - yesH * 0.5f, yesW, yesH);
            Rect no = new Rect(card.center.x + 125f - noW * 0.5f, y - noH * 0.5f, noW, noH);

            bool yesClicked = PictureButton(yes, saveYesPic, ref saveYesScale, ref saveYesDown);
            Rect yesDraw = new Rect(yes.center - yes.size * (saveYesScale * 0.5f), yes.size * saveYesScale);
            GuideText(new Rect(yesDraw.x, yesDraw.y - 4f, yesDraw.width, yesDraw.height), "Yes", 44,
                Color.white, new Color(0.43f, 0.65f, 0.33f), TextAnchor.MiddleCenter, 3f);

            bool noClicked = PictureButton(no, saveNoPic, ref saveNoScale, ref saveNoDown);
            Rect noDraw = new Rect(no.center - no.size * (saveNoScale * 0.5f), no.size * saveNoScale);
            GuideText(new Rect(noDraw.x, noDraw.y - 4f, noDraw.width, noDraw.height), "No", 44,
                Color.white, new Color(0.25f, 0.45f, 0.67f), TextAnchor.MiddleCenter, 3f);

            GUI.color = old;
            if (yesClicked)
            {
                UiButtonClickSound.Play();
                savePromptOpen = false;
                LevelSavePrompt.CommitAndSaving();
            }
            else if (noClicked)
            {
                UiButtonClickSound.Play();
                savePromptOpen = false;
                LevelSavePrompt.DiscardAndLoading();
            }
        }

        private void DrawGearButton()
        {
            if (gearIcon == null) return;
            Rect rect = new Rect(Width - 100f, 22f, 78f, 78f * gearIcon.height / gearIcon.width);
            bool enabled = !complete && !LoadingScreen.Busy && !savePromptOpen &&
                lesson == Lesson.None && !paused && !guideOpen;
            if (!ToolbarButton(rect, gearIcon, enabled, progressAlpha, 1f, ref gearButtonScale, ref gearButtonDown)) return;
            UiButtonClickSound.Play();
            if (gearPanel == null) gearPanel = FindObjectOfType<SettingsPanel>();
            if (gearPanel != null) gearPanel.Open();
        }

        private void DrawHUD()
        {
            float dim = settingsOpen ? 0.55f : 1f;   // match the dimmed background behind the Settings page
            LayoutProgressCounter();
            DrawProgressFill(progressAlpha, dim);
            // progress counter sits next to the progress bar, on the same horizontal centre line;
            // it uses its own style so hover / click can never tint the number
            if (progressFrame != null) DrawProgressCounter(progressAlpha * dim);
            bool available = !settingsOpen && !guideOpen && !complete && !IsPreview && !savePromptOpen;
            DrawToolbar(available, hudAlpha, dim, settingsOpen);

            Color oldInventoryColor = GUI.color;
            GUI.color = new Color(dim, dim, dim, oldInventoryColor.a * bagAlpha);
            for (int i = 0; i < inventory.Capacity; i++)
            {
                Rect slot = GetInventorySlot(i);
                TrySelectInventorySlot(i, slot, Event.current);
                if (i >= inventory.Count) continue;
                TrashData item = inventory.Items[i];
                if (item == selected)
                {
                    Fill(new Rect(slot.x + 4, slot.y + 3, 73, 74), new Color(.55f, .72f, .34f, .32f * bagAlpha));
                    Fill(new Rect(slot.x + 14, slot.y + 74, 53, 3), new Color(Green.r, Green.g, Green.b, Green.a * bagAlpha));
                }
                if (item.Icon != null)
                    GUI.DrawTexture(new Rect(slot.x + 17, slot.y + 15, 48, 51), item.Icon.texture, ScaleMode.ScaleToFit, true);
            }
            GUI.color = oldInventoryColor;

        }

        private void DrawOverlay()
        {
            Fill(new Rect(0, 0, Width, Height), Shade);
            if (guideOpen)
            {
                // keep the three HUD buttons visible but dimmed in the background behind the guide
                DrawToolbar(false, 1f, 0.45f, true);
                // wider green flower frame; same Fredoka font and white-with-colour-edge style as Settings
                const float pw = 920f, ph = 895f;
                Color oldGuiColor = GUI.color, oldContent = GUI.contentColor;
                bool oldEnabled = GUI.enabled;
                GUI.color = Color.white; GUI.contentColor = Color.white; GUI.enabled = true;
                Rect panel = new Rect((Width - pw) * 0.5f, (Height - ph) * 0.5f, pw, ph);
                if (guidePanel != null) GUI.DrawTexture(panel, guidePanel, ScaleMode.StretchToFill, true);
                else Panel(panel, Cream);
                GuideText(new Rect(panel.x, panel.y + 100f, panel.width, 88f), "Sorting guide", 58,
                    Color.white, new Color(0.36f, 0.62f, 0.22f), TextAnchor.MiddleCenter, 3f);
                string[] rules = {
                    "Paper   •   Newspaper, cardboard", "Plastic   •   Bottles, shopping bags",
                    "Glass, fabric & aluminium   •   Cans, glass bottles",
                    "Food & other waste   •   Banana peels, fish bones",
                    "Hazardous waste   •   Batteries and chemical containers"
                };
                for (int i = 0; i < rules.Length; i++)
                {
                    float ry = panel.y + 212f + i * 92f;
                    // the whole group (colour bar + bin + left-aligned text) is shifted right so that
                    // the longest line has the same margin to the left and right panel edge
                    Fill(new Rect(panel.x + 100f, ry + 6f, 6f, 56f), BinColors[i]);
                    GUI.DrawTexture(new Rect(panel.x + 122f, ry + 2f, 54f, 64f), binIcons[i], ScaleMode.ScaleToFit);
                    GuideText(new Rect(panel.x + 196f, ry, panel.width - 196f - 90f, 68f), rules[i], 24,
                        Color.white, new Color(0.36f, 0.62f, 0.22f), TextAnchor.MiddleLeft, 2.2f);
                }
                const float bw = 320f;
                float bh = guideBackButton != null ? bw * guideBackButton.height / guideBackButton.width : 122f;
                Rect back = new Rect(panel.center.x - bw * 0.5f, panel.y + 690f, bw, bh);
                bool clicked = GuideButton(back, "Back to level");
                if (lesson == Lesson.Board)
                {
                    // tutorial: keep only Back to level in colour, dim the rest of the guide, show the mouse hint
                    Fill(new Rect(0, 0, Width, Height), new Color(Shade.r, Shade.g, Shade.b, 0.5f));
                    Rect draw = new Rect(back.center - back.size * (guideButtonScale * 0.5f),
                        back.size * guideButtonScale);
                    if (guideBackButton != null) GUI.DrawTexture(draw, guideBackButton, ScaleMode.StretchToFill, true);
                    else if (guideButton != null) GUI.DrawTexture(draw, guideButton, ScaleMode.StretchToFill, true);
                    DrawMouseHint(back);
                }
                GUI.color = oldGuiColor; GUI.contentColor = oldContent; GUI.enabled = oldEnabled;
                if (clicked)
                {
                    if (lesson == Lesson.Board) PlayTutorialClick();
                    else UiButtonClickSound.Play();
                    ToggleOverlay(false, false);
                }
            }
            else
            {
                // Paused page: same green flower frame and Fredoka heading style as Settings,
                // with the three newly cut button pictures (Continue / Restart / Home).
                Color oldGuiColor = GUI.color, oldContent = GUI.contentColor;
                bool oldEnabled = GUI.enabled;
                GUI.color = Color.white; GUI.contentColor = Color.white; GUI.enabled = true;
                // the HUD buttons stay in the background but dimmed, just like the rest of the page
                DrawToolbar(false, 1f, 0.45f, true);
                const float pw = 760f, ph = 739f;
                Rect panel = new Rect((Width - pw) * 0.5f, (Height - ph) * 0.5f, pw, ph);
                if (guidePanel != null) GUI.DrawTexture(panel, guidePanel, ScaleMode.StretchToFill, true);
                else Panel(panel, Cream);
                GuideText(new Rect(panel.x, panel.y + 74f, panel.width, 140f), "Paused", 96,
                    Color.white, new Color(0.36f, 0.62f, 0.22f), TextAnchor.MiddleCenter, 3.8f);

                if (savePromptOpen)
                {
                    // The Save? card replaces the Pause buttons while it is up, but the green Paused
                    // page and its heading stay visible behind it.
                    GUI.color = oldGuiColor; GUI.contentColor = oldContent; GUI.enabled = oldEnabled;
                    return;
                }

                const float bw = 330f;
                float ch = pauseContinuePic != null ? bw * pauseContinuePic.height / pauseContinuePic.width : 117f;
                float rh = pauseRestartPic != null ? bw * pauseRestartPic.height / pauseRestartPic.width : 118f;
                float hh = pauseHomePic != null ? bw * pauseHomePic.height / pauseHomePic.width : 117f;
                // Home on top, Restart in the middle, Continue at the bottom
                Rect home = new Rect(panel.center.x - bw * 0.5f, panel.y + 232f, bw, hh);
                Rect restart = new Rect(panel.center.x - bw * 0.5f, panel.y + 369f, bw, rh);
                Rect resume = new Rect(panel.center.x - bw * 0.5f, panel.y + 506f, bw, ch);
                bool tutorialPause = lesson == Lesson.Pause;
                bool canUsePause = !savePromptOpen;
                bool toHome = PictureButton(home, pauseHomePic, ref pauseHomeScale, ref pauseHomeDown, !tutorialPause && canUsePause);
                bool retry = PictureButton(restart, pauseRestartPic, ref pauseRestartScale, ref pauseRestartDown, !tutorialPause && canUsePause);
                bool again = PictureButton(resume, pauseContinuePic, ref pauseContinueScale, ref pauseContinueDown, canUsePause);
                if (lesson == Lesson.Pause)
                {
                    // Home-style tutorial highlight: dim the rest of the pause page and keep only
                    // the Continue button in colour (no rectangular frame), with the little mouse hint.
                    Fill(new Rect(0, 0, Width, Height), new Color(Shade.r, Shade.g, Shade.b, 0.5f));
                    Rect draw = new Rect(resume.center - resume.size * (pauseContinueScale * 0.5f),
                        resume.size * pauseContinueScale);
                    if (pauseContinuePic != null) GUI.DrawTexture(draw, pauseContinuePic, ScaleMode.StretchToFill, true);
                    DrawMouseHint(resume);
                }
                GUI.color = oldGuiColor; GUI.contentColor = oldContent; GUI.enabled = oldEnabled;
                if (again)
                {
                    if (lesson == Lesson.Pause) PlayTutorialClick();
                    else UiButtonClickSound.Play();
                    ToggleOverlay(false, false);
                }
                if (retry) { UiButtonClickSound.Play(); Restart(); }
                if (toHome) { UiButtonClickSound.Play(); OpenSavePrompt(); }
            }
        }

        private static bool ArtButton(Rect rect, Texture2D art, bool enabled = true, float alpha = 1f, float brightness = 1f)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Rect draw = hover ? new Rect(rect.center - rect.size * .525f, rect.size * 1.05f) : rect;
            Color old = GUI.color;
            GUI.color = new Color(brightness, brightness, brightness, hover ? 1f : alpha);
            GUI.DrawTexture(draw, art, ScaleMode.ScaleToFit);
            GUI.color = old;
            return enabled && Hit(rect);
        }

        // Settings-style words: Fredoka font, white fill with a coloured edge.
        // Every text state is given the same colour and GUI colours are reset, so hovering / clicking
        // the words never tints them grey or pale.
        private void GuideText(Rect rect, string value, int size, Color face, Color edge, TextAnchor align, float dist)
        {
            Color oldColor = GUI.color, oldContent = GUI.contentColor;
            GUI.color = Color.white; GUI.contentColor = Color.white;
            var st = new GUIStyle(GUI.skin.label);
            st.font = guideFont != null ? guideFont : GUI.skin.font;
            st.fontSize = size; st.alignment = align; st.fontStyle = FontStyle.Normal;
            st.wordWrap = false; st.richText = false; st.clipping = TextClipping.Clip;
            SetTextColors(st, edge);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    GUI.Label(new Rect(rect.x + dx * dist, rect.y + dy * dist, rect.width, rect.height), value, st);
                }
            }
            SetTextColors(st, face);
            GUI.Label(rect, value, st);
            GUI.color = oldColor; GUI.contentColor = oldContent;
        }

        private static void SetTextColors(GUIStyle st, Color c)
        {
            st.normal.textColor = c; st.hover.textColor = c; st.active.textColor = c; st.focused.textColor = c;
            st.onNormal.textColor = c; st.onHover.textColor = c; st.onActive.textColor = c; st.onFocused.textColor = c;
        }

        // the green Settings-style button: hover only grows it (like Login/Register); label stays fixed
        private bool GuideButton(Rect rect, string value)
        {
            Event e = Event.current;
            bool hover = rect.Contains(e.mousePosition);
            bool clicked = false;
            if (e.type == EventType.MouseDown && e.button == 0 && hover)
            {
                guideButtonDown = true; e.Use();                 // press: shrink, release decides the click
            }
            else if (e.type == EventType.MouseUp && e.button == 0)
            {
                clicked = guideButtonDown && hover;
                guideButtonDown = false;
                if (clicked) e.Use();
            }
            if (e.type == EventType.Repaint)
            {
                float target = guideButtonDown ? 0.92f : hover ? 1.08f : 1f;
                guideButtonScale = Mathf.Lerp(guideButtonScale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
            Rect draw = new Rect(rect.center - rect.size * (guideButtonScale * 0.5f), rect.size * guideButtonScale);
            if (guideBackButton != null)
            {
                // the supplied picture already has "Back to level" baked in; hover only enlarges it
                GUI.DrawTexture(draw, guideBackButton, ScaleMode.StretchToFill, true);
                return clicked;
            }
            if (guideButton != null) GUI.DrawTexture(draw, guideButton, ScaleMode.StretchToFill, true);
            else Fill(rect, new Color32(122, 165, 74, 255));
            GuideText(new Rect(draw.x, draw.y + 4f, draw.width, draw.height), value, 44,
                Color.white, new Color(0.25f, 0.45f, 0.12f), TextAnchor.MiddleCenter, 3f);
            return clicked;
        }

        // Picture-only button (text is baked into the picture): hover 1.08, press 0.92,
        // release inside triggers the click - same feel as the Settings buttons.
        private bool PictureButton(Rect rect, Texture2D pic, ref float scale, ref bool down, bool enabled = true)
        {
            Event e = Event.current;
            bool hover = enabled && rect.Contains(e.mousePosition);
            bool clicked = false;
            if (!enabled)
            {
                down = false;
            }
            else if (e.type == EventType.MouseDown && e.button == 0 && hover)
            {
                down = true; e.Use();
            }
            else if (e.type == EventType.MouseUp && e.button == 0)
            {
                clicked = down && hover;
                down = false;
                if (clicked) e.Use();
            }
            if (e.type == EventType.Repaint)
            {
                float target = !enabled ? 1f : down ? 0.92f : hover ? 1.08f : 1f;
                scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
            Rect draw = new Rect(rect.center - rect.size * (scale * 0.5f), rect.size * scale);
            if (pic != null) GUI.DrawTexture(draw, pic, ScaleMode.StretchToFill, true);
            return clicked;
        }

        private bool ActionButton(Rect rect, string value)
        {
            Fill(rect, new Color32(209, 226, 169, 255));
            Text(rect, value, 22, true);
            return Hit(rect);
        }

        private static bool Hit(Rect rect) => Hit(rect, Event.current);

        private static bool Hit(Rect rect, Event input)
        {
            if (LoadingScreen.Busy || input.type != EventType.MouseDown || input.button != 0 || !rect.Contains(input.mousePosition)) return false;
            input.Use();
            return true;
        }

        private void Fill(Rect rectangle, Color tint)
        {
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rectangle, flatFill);
            GUI.color = previous;
        }

        private void Text(Rect rectangle, string value, int size, bool center = false, float alpha = 1f)
        {
            GUIStyle style = center ? centered : label;
            style.fontSize = size;
            style.normal.textColor = new Color(Ink.r, Ink.g, Ink.b, alpha);
            GUI.Label(rectangle, value, style);
        }
    }
}
