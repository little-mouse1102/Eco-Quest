using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoQuest
{
    public sealed class Level1Game : MonoBehaviour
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
        [SerializeField] private string completionTitle = "A Fresh Beginning";
        private readonly HashSet<TrashData> sorted = new HashSet<TrashData>();
        private TrashData selected;
        private string notice;
        private float noticeUntil;
        private float displayedProgress;
        private GUIStyle label;
        private GUIStyle centered;
        private Rect viewport;
        private bool paused;
        private bool guideOpen;
        private bool complete;
        private bool waitingForTide;

        public int SortedCount => sorted.Count;
        public bool ExitUnlocked => SortedCount == config.totalTrashCount;
        public bool IsComplete => complete;

        private void Awake()
        {
            progressFrame = GameObject.Find("Leaf progress sticker")?.GetComponent<SpriteRenderer>();
            backpackFrame = GameObject.Find("Backpack sticker")?.GetComponent<SpriteRenderer>();
            inventory = Player.GetComponent<Inventory>();
            interactor = Player.GetComponent<PlayerInteractor>();
            body = Player.GetComponent<Rigidbody2D>();
            checkpoint = body.position;
            playerBody = Player.GetComponent<Collider2D>();
            inventory.NoticeChanged += ShowNotice;
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.NoticeChanged -= ShowNotice;
            if (paused || guideOpen || complete) Time.timeScale = 1f;
        }

        private void Update()
        {
            FitCamera();
            displayedProgress = Mathf.MoveTowards(displayedProgress, (float)SortedCount / config.totalTrashCount,
                Time.unscaledDeltaTime * .8f);

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (guideOpen) ToggleOverlay(false, false);
                else if (!complete) ToggleOverlay(!paused, false);
            }

            if (paused || guideOpen || complete || waitingForTide) return;
            if (body.position.y < -5.75f || (hasWater &&
                (playerBody.bounds.min.y < waterHeight || ashi.transform.position.y < waterHeight)))
            {
                Player.ReturnTo(checkpoint);
                ashi.ResetToStart();
                ShowNotice(hasWater ? "Watch out for the water!" : "Back at the starting point.");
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
                ShowNotice(BinPrompt(category));
                return false;
            }
            if (!config.placedTrash.Contains(item) || sorted.Contains(item)) return false;
            if (!inventory.TryRemove(item)) return false;
            sorted.Add(item);
            selected = null;
            if (ExitUnlocked) gate.sprite = gateOpen;
            StartCoroutine(ThrowSticker(item.Icon, binMouth));
            if (sortSound != null) AudioSource.PlayClipAtPoint(sortSound, levelCamera.transform.position, .32f);
            ShowNotice(ExitUnlocked ? "All sorted! The gate is open." : $"Sorted: {item.displayName}");
            return true;
        }

        public bool TryFinish()
        {
            if (!ExitUnlocked)
            {
                ShowNotice($"Sort all {config.totalTrashCount} items to open the gate ({SortedCount}/{config.totalTrashCount}).");
                return false;
            }
            complete = true;
            ashi.Celebrate();
            if (finishSound != null) AudioSource.PlayClipAtPoint(finishSound, levelCamera.transform.position, .3f);
            ToggleOverlay(false, false);
            return true;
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
            noticeUntil = 0f;
        }

        private void ShowNotice(string message)
        {
            notice = message;
            noticeUntil = Time.unscaledTime + 3.1f;
        }

        public void SetTideWaiting(bool waiting)
        {
            waitingForTide = waiting;
            if (waiting)
            {
                Player.ReturnTo(checkpoint);
                ashi.ResetToStart();
                ShowNotice("Flooded! Wait for the tide to recede.");
            }
            else ShowNotice("The tide is out. You can move again.");
            UpdateControls();
        }

        private void UpdateControls()
        {
            bool active = !paused && !guideOpen && !complete && !waitingForTide;
            Player.enabled = active;
            interactor.enabled = active;
        }

        private void ToggleOverlay(bool pause, bool guide)
        {
            paused = pause;
            guideOpen = guide;
            bool frozen = paused || guideOpen || complete;
            UpdateControls();
            Time.timeScale = frozen ? 0f : 1f;
        }

        private void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(gameObject.scene.name);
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
            if (viewport.width <= 0f) FitCamera();
            Matrix4x4 oldMatrix = GUI.matrix;
            float scale = viewport.width / Width;
            GUI.matrix = Matrix4x4.TRS(new Vector3(viewport.x, viewport.y, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            label = label ?? new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            centered = centered ?? new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            DrawHUD();
            if (paused || guideOpen || complete) DrawOverlay();
            GUI.matrix = oldMatrix;
        }

        private void DrawProgressFill()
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
            GUI.DrawTexture(fill, progressFill, ScaleMode.StretchToFill, true, 0f, Color.white, 0f,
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
            if (!paused && !guideOpen && !complete && Hit(slot, input)) Select(index);
        }

        private void DrawHUD()
        {
            DrawProgressFill();
            Text(new Rect(1357, 46, 72, 32), $"{SortedCount} / {config.totalTrashCount}", 22, true);
            //fix bug in the pause button, it was not switchable when the game was paused
            Text(new Rect(23,22,91,49),paused ? "▶" : "Ⅱ", 32, true);
            if (paused)
            {
                if (Hit(new Rect(23, 19, 91, 54))) ToggleOverlay(false, false);
            }
            else if (!guideOpen && !complete)
            {
                if (Hit(new Rect(23, 19, 91, 54))) ToggleOverlay(true, false);
                if (Hit(new Rect(53, 113, 345, 153))) ToggleOverlay(false, true);
            }
            for (int i = 0; i < inventory.Capacity; i++)
            {
                Rect slot = GetInventorySlot(i);
                TrySelectInventorySlot(i, slot, Event.current);
                Text(new Rect(slot.x + 4, slot.y + 2, 18, 18), $"{i + 1}", 14);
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

            if (paused || guideOpen || complete) return;
            Text(new Rect(65, 98, 313, 37), "SORTING GUIDE  ·  CLICK TO OPEN", 18, true);
            bool isNotice = Time.unscaledTime < noticeUntil;
            string message = isNotice ? notice : interactor.CurrentPrompt;
            if (selected != null)
            {
                Rect details = new Rect(418, string.IsNullOrEmpty(message) ? 905 : 859, 692, 40);
                Fill(details, new Color(.99f, .96f, .83f, .97f));
                Text(details, $"{selected.displayName}   •   {selected.description}", 19, true);
            }
            if (!string.IsNullOrEmpty(message))
            {
                Fill(new Rect(418, 905, 692, 40), new Color(.99f, .96f, .83f, .97f));
                Text(new Rect(429, 905, 670, 40), message, 19, true);
            }
            Text(new Rect(26, 994, 568, 27), "A / D  Move    •    Space  Jump    •    W / S  Climb    •    E  Interact", 19);
            Text(new Rect(26, 1024, 550, 25), $"Click waste in your bag, then press E at its bin ({config.totalTrashCount} total).", 17);
            Text(new Rect(1112, 996, 400, 27), config.levelName, 19, true);
        }

        private void DrawOverlay()
        {
            Fill(new Rect(0, 0, Width, Height), new Color(.11f, .19f, .11f, .46f));
            Rect panel = guideOpen ? new Rect(432, 276, 664, 530) : new Rect(475, 342, 578, 396);
            Fill(panel, new Color32(92, 76, 44, 255));
            Fill(new Rect(panel.x + 5, panel.y + 5, panel.width - 10, panel.height - 10), Cream);
            string title = guideOpen ? "Sorting guide" : complete ? completionTitle : "Paused";
            Text(new Rect(panel.x, panel.y + 23, panel.width, 62), title, 38, true);
            if (guideOpen)
            {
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
                    GUI.DrawTexture(new Rect(rect.x + 55, rect.y + 5, 37, 39), binExamples[i], ScaleMode.ScaleToFit);
                    Text(new Rect(rect.x + 109, rect.y, rect.width - 109, rect.height), rules[i], 20);
                }
                if (ActionButton(new Rect(panel.center.x - 118, panel.yMax - 84, 236, 50), "Back to level"))
                    ToggleOverlay(false, false);
            }
            else
            {
                Text(new Rect(panel.x, panel.y + 104, panel.width, 42),
                    complete ? $"{SortedCount} / {config.totalTrashCount} items sorted • Level complete" : $"Cleanup progress   {SortedCount} / {config.totalTrashCount}", 22, true);
                if (!complete && ActionButton(new Rect(panel.center.x - 118, panel.y + 174, 236, 56), "Resume"))
                    ToggleOverlay(false, false);
                if (complete && !string.IsNullOrEmpty(nextScene) &&
                    ActionButton(new Rect(panel.center.x - 118, panel.y + 174, 236, 56), "Next level"))
                {
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(nextScene);
                }
                if (ActionButton(new Rect(panel.center.x - 118, panel.y + 257, 236, 56),
                    complete ? "Play again" : "Restart level")) Restart();
            }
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
            if (input.type != EventType.MouseDown || input.button != 0 || !rect.Contains(input.mousePosition)) return false;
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

        private void Text(Rect rectangle, string value, int size, bool center = false)
        {
            GUIStyle style = center ? centered : label;
            style.fontSize = size;
            style.normal.textColor = Ink;
            GUI.Label(rectangle, value, style);
        }
    }
}
