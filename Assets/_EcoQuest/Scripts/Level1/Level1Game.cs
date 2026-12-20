using System.Collections;
using System.Collections.Generic;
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
        private SpriteRenderer backpackFrame;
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
        private bool settingsOpen;
        private bool paused;
        private bool guideOpen;
        private bool complete;
        private bool waitingForTide;

        public int SortedCount => sorted.Count;
        public bool ExitUnlocked => SortedCount == config.totalTrashCount;
        public bool IsComplete => complete;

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
            backpackFrame = GameObject.Find("Backpack sticker")?.GetComponent<SpriteRenderer>();
            inventory = Player.GetComponent<Inventory>();
	    HookUnlockCards(); 
            interactor = Player.GetComponent<PlayerInteractor>();
            body = Player.GetComponent<Rigidbody2D>();
            checkpoint = body.position;
            playerBody = Player.GetComponent<Collider2D>();
        }

        private void OnDestroy()
        {
            if (paused || guideOpen || complete || LessonPaused) Time.timeScale = 1f;
        }

        private void Update()
        {
            FitCamera();
	        UpdateUnlockCard();
            UpdateHudFade();
            displayedProgress = Mathf.MoveTowards(displayedProgress, (float)SortedCount / config.totalTrashCount,
                Time.unscaledDeltaTime * .8f);

            if (settingsOpen || LoadingScreen.Busy) return;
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

            if (paused || guideOpen || complete || waitingForTide) return;
            if (LessonPaused)
            {
                UpdateLesson();
                return;
            }
            if (body.position.y < -5.75f || (hasWater &&
                (playerBody.bounds.min.y < waterHeight || ashi.transform.position.y < waterHeight)))
            {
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

        public bool TrySort(TrashCategory category, Vector2 binMouth)
        {
            TrashData item = selected;
            if (item == null || item.category != category)
            {
                if (item != null) Achievements.WrongSort();   // wrong bin: no Perfect Sort badge for this level
                return false;
            }
            if (!config.placedTrash.Contains(item) || sorted.Contains(item)) return false;
            if (!inventory.TryRemove(item)) return false;
            sorted.Add(item);
            if (lesson == Lesson.Collect && item == paper)
            {
                PlayerPrefs.SetInt(TutorialKey, 1);
                PlayerPrefs.Save();
                lesson = Lesson.None;
                interactor.LessonTarget = null;
            }
            selected = null;
            if (ExitUnlocked) gate.sprite = gateOpen;
            StartCoroutine(ThrowSticker(item.Icon, binMouth));
            if (sortSound != null) AudioSource.PlayClipAtPoint(sortSound, levelCamera.transform.position, .32f);
            return true;
        }

        public bool TryFinish()
        {
            if (!ExitUnlocked || complete || LoadingScreen.Busy)
            {
                return false;
            }
            complete = true;
            string sceneName = gameObject.scene.name;
            if (sceneName.StartsWith("Level") && sceneName.Length > 5 && char.IsDigit(sceneName[5]))
            {
                int level = sceneName[5] - '0';
                Achievements.LevelCleared(level);
                VictoryState.Level = level;
                VictoryState.NextScene = nextScene;
                StartCoroutine(LeaveLevel(level));
            }
            ashi.Celebrate();
            Player.GetComponent<PlayerAnimator>()?.Celebrate();
            if (finishSound != null) AudioSource.PlayClipAtPoint(finishSound, levelCamera.transform.position, .3f);
            ToggleOverlay(false, false);
            return true;
        }

        private IEnumerator LeaveLevel(int level)
        {
            // Let the gate celebration and sound play before changing scenes.
            yield return new WaitForSecondsRealtime(1.1f);
            LoadingScreen.Go(level == PlayerProfile.MaxLevel ? "Ending" : "Victory");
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

        public void SetTideWaiting(bool waiting)
        {
            waitingForTide = waiting;
            if (waiting)
            {
                Achievements.Respawned();
                Player.ReturnTo(checkpoint);
                ashi.ResetToStart();
                PlaySplash();
            }
            UpdateControls();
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

        public void SetSettingsOpen(bool open)
        {
            settingsOpen = open;
            ToggleOverlay(paused, guideOpen);
        }

        private void Restart()
        {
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
            if (settingsOpen) return;
            if (viewport.width <= 0f) FitCamera();
            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = viewport.width / Width;
            GUI.matrix = Matrix4x4.TRS(new Vector3(viewport.x, viewport.y, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            label = label ?? new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            centered = centered ?? new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            DrawHUD();
	        DrawUnlockCard();
            if (paused || guideOpen) DrawOverlay();
            else if (lesson != Lesson.None) DrawLesson();
            GUI.matrix = oldMatrix;
        }

        private void DrawProgressFill(float alpha = 1f)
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
            GUI.DrawTexture(fill, progressFill, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, alpha), 0f,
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
            if (paused || guideOpen || complete || LessonPaused || !Hit(slot, input)) return;
            Select(index);
        }

        private void DrawHUD()
        {
            DrawProgressFill(progressAlpha);
            Text(new Rect(1357, 46, 72, 32), $"{SortedCount} / {config.totalTrashCount}", 22, true, progressAlpha);
            bool available = !guideOpen && !complete && !IsPreview;
            if (ArtButton(PauseButton, paused ? resumeIcon : pauseIcon, available, hudAlpha))
                ToggleOverlay(!paused, false);
            if (ArtButton(BoardButton, recycleIcon, available && !paused &&
                (!LessonPaused || lesson == Lesson.Board), hudAlpha))
                ToggleOverlay(false, true);
            if (lesson == Lesson.None && ArtButton(TutorialButton, tutorialIcon, available && !paused, hudAlpha))
                OpenPreview();

            for (int i = 0; i < inventory.Capacity; i++)
            {
                Rect slot = GetInventorySlot(i);
                TrySelectInventorySlot(i, slot, Event.current);
                if (i >= inventory.Count) continue;
                TrashData item = inventory.Items[i];
                if (item == selected)
                {
                    Fill(new Rect(slot.x + 4, slot.y + 3, 73, 74), new Color(.55f, .72f, .34f, .32f));
                    Fill(new Rect(slot.x + 14, slot.y + 74, 53, 3), Green);
                }
                if (item.Icon != null)
                    GUI.DrawTexture(new Rect(slot.x + 17, slot.y + 15, 48, 51), item.Icon.texture, ScaleMode.ScaleToFit, true);
            }

        }

        private void DrawOverlay()
        {
            Fill(new Rect(0, 0, Width, Height), Shade);
            if (guideOpen)
            {
                Rect panel = new Rect(404, 276, 720, 530);
                Panel(panel, Cream);
                Text(new Rect(panel.x, panel.y + 23, panel.width, 62), "Sorting guide", 38, true);
                string[] rules = {
                    "Paper   •   Newspaper, cardboard", "Plastic   •   Bottles, shopping bags",
                    "Glass, fabric & aluminium   •   Cans, glass bottles",
                    "Food & other waste   •   Banana peels, fish bones",
                    "Hazardous waste   •   Batteries and chemical containers"
                };
                for (int i = 0; i < rules.Length; i++)
                {
                    Rect rect = new Rect(panel.x + 51, panel.y + 107 + i * 61, panel.width - 102, 49);
                    Fill(new Rect(rect.x, rect.y, 5, rect.height), BinColors[i]);
                    GUI.DrawTexture(new Rect(rect.x + 14, rect.y + 3, 34, 44), binIcons[i], ScaleMode.ScaleToFit);
                    Text(new Rect(rect.x + 66, rect.y, rect.width - 66, rect.height), rules[i], 20);
                }
                if (ActionButton(new Rect(panel.center.x - 118, panel.yMax - 84, 236, 50), "Back to level"))
                    ToggleOverlay(false, false);
            }
            else
            {
                // All slices use the supplied 1200 x 1280 panel coordinates.
                GUI.DrawTexture(new Rect(464, 220, 600, 640), blankPanel);
                GUI.DrawTextureWithTexCoords(new Rect(464, 220, 600, 200), pausePanel,
                    new Rect(0f, 880f / 1280f, 1f, 400f / 1280f));
                Rect resume = new Rect(574, 420, 380, 122);
                if (ArtButton(resume, continueButton)) ToggleOverlay(false, false);
                if (ArtButton(new Rect(574, 542, 380, 122), restartButton)) Restart();
                if (ArtButton(new Rect(574, 664, 380, 122), homeButton)) LoadingScreen.Go("Home");
                if (lesson == Lesson.Pause) Outline(resume);
            }
        }

        private static bool ArtButton(Rect rect, Texture2D art, bool enabled = true, float alpha = 1f)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Rect draw = hover ? new Rect(rect.center - rect.size * .525f, rect.size * 1.05f) : rect;
            Color old = GUI.color;
            GUI.color = new Color(1, 1, 1, hover ? 1f : alpha);
            GUI.DrawTexture(draw, art, ScaleMode.ScaleToFit);
            GUI.color = old;
            return enabled && Hit(rect);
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
