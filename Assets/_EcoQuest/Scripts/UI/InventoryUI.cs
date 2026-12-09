using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace EcoQuest
{
    [RequireComponent(typeof(Inventory))]
    [RequireComponent(typeof(PlayerInteractor))]
    public sealed class InventoryUI : MonoBehaviour
    {
        [Header("屏幕与排版")]
        [SerializeField] private float referenceWidth = 1920f; // 来源：项目分辨率设定 1920x1080
        [SerializeField] private float referenceHeight = 1080f; // 来源：项目分辨率设定 1920x1080
        [SerializeField] private float bottomMargin = 24f; // 来源：Step 3 & 4 默认排版
        [SerializeField] private float topMargin = 24f; // 来源：Step 3 提示默认排版
        [SerializeField] private float slotWidth = 116f; // 来源：Step 3 & 4 默认排版
        [SerializeField] private float slotHeight = 72f; // 来源：Step 3 & 4 默认排版
        [SerializeField] private float slotSpacing = 8f; // 来源：Step 3 & 4 默认排版
        [SerializeField] private float descriptionWidth = 360f; // 来源：Step 3 & 4 默认排版
        [SerializeField] private float panelPadding = 12f; // 来源：Step 3 & 4 默认排版
        [SerializeField] private float promptWidth = 620f; // 来源：Step 3 提示默认排版
        [SerializeField] private float promptHeight = 54f; // 来源：Step 3 提示默认排版
        [SerializeField] private int canvasSortOrder = 1000; // 来源：本任务要求 UI 覆盖场景背景
        [SerializeField] private int slotFontSize = 20; // 来源：Step 3 & 4 默认字号
        [SerializeField] private int descriptionFontSize = 18; // 来源：Step 3 & 4 默认字号

        private Inventory inventory;
        private PlayerInteractor playerInteractor;
        private readonly List<Text> slotLabels = new List<Text>();
        private Text promptLabel;
        private Text descriptionLabel;
        private Text noticeLabel;

        private void Awake()
        {
            inventory = GetComponent<Inventory>();
            playerInteractor = GetComponent<PlayerInteractor>();
            inventory.InventoryChanged += RefreshSlots;
            inventory.NoticeChanged += ShowNotice;
            playerInteractor.PromptChanged += ShowPrompt;
        }

        private void Start()
        {
            CreateCanvas();
            EnsureEventSystem();
            RefreshSlots();
            ShowPrompt(playerInteractor.CurrentPrompt);
            ShowNotice("按 E 拾取附近垃圾；点击背包格查看介绍。");
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.InventoryChanged -= RefreshSlots;
                inventory.NoticeChanged -= ShowNotice;
            }
            if (playerInteractor != null) playerInteractor.PromptChanged -= ShowPrompt;
        }

        private void CreateCanvas()
        {
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasObject = new GameObject("EcoQuestInventoryCanvas", typeof(RectTransform), typeof(Canvas));
                canvas = canvasObject.GetComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = canvasSortOrder;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(referenceWidth, referenceHeight);
            scaler.matchWidthOrHeight = 0.5f;

            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null) canvas.gameObject.AddComponent<GraphicRaycaster>();

            Transform uiRoot = canvas.transform.Find("EcoQuestInventoryRoot");
            if (uiRoot != null) Destroy(uiRoot.gameObject);
            GameObject rootObject = new GameObject("EcoQuestInventoryRoot", typeof(RectTransform));
            rootObject.transform.SetParent(canvas.transform, false);
            RectTransform rootRect = rootObject.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            CreateInventoryPanel(rootObject.transform);
            CreateDescriptionPanel(rootObject.transform);
            CreatePromptPanel(rootObject.transform);
        }

        private void CreateInventoryPanel(Transform parent)
        {
            int count = inventory.Capacity;
            float width = count * slotWidth + Mathf.Max(0, count - 1) * slotSpacing + panelPadding * 2f;
            float descriptionTotalWidth = inventory.Capacity * slotWidth
                + Mathf.Max(0, inventory.Capacity - 1) * slotSpacing
                + panelPadding * 2f + slotSpacing + descriptionWidth;
            RectTransform panel = CreatePanel("InventoryPanel", parent,
                new Vector2(-descriptionTotalWidth * 0.5f, bottomMargin), new Vector2(width, slotHeight + panelPadding * 2f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Color(0.06f, 0.12f, 0.09f, 0.9f));

            HorizontalLayoutGroup layout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(panelPadding);
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = slotSpacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            for (int i = 0; i < count; i++)
            {
                int slotIndex = i;
                Button button = CreateSlotButton(panel, i);
                button.onClick.AddListener(() => ShowItemDescription(slotIndex));
            }
        }

        private Button CreateSlotButton(RectTransform parent, int index)
        {
            GameObject buttonObject = new GameObject($"InventorySlot_{index + 1}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            buttonObject.transform.SetParent(parent, false);
            buttonObject.GetComponent<RectTransform>().sizeDelta = new Vector2(slotWidth, slotHeight);
            Image image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.19f, 0.31f, 0.24f, 1f);
            LayoutElement layout = buttonObject.GetComponent<LayoutElement>();
            layout.preferredWidth = slotWidth;
            layout.preferredHeight = slotHeight;

            Button button = buttonObject.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = image.color;
            colors.highlightedColor = new Color(0.28f, 0.43f, 0.31f, 1f);
            colors.pressedColor = new Color(0.12f, 0.23f, 0.16f, 1f);
            button.colors = colors;

            slotLabels.Add(CreateText("Label", buttonObject.transform, string.Empty, slotFontSize, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white, 6f));
            return button;
        }

        private void CreateDescriptionPanel(Transform parent)
        {
            float width = inventory.Capacity * slotWidth + Mathf.Max(0, inventory.Capacity - 1) * slotSpacing + panelPadding * 2f;
            float descriptionTotalWidth = width + slotSpacing + descriptionWidth;
            RectTransform panel = CreatePanel("InventoryDescriptionPanel", parent,
                new Vector2(-descriptionTotalWidth * 0.5f + width + slotSpacing, bottomMargin),
                new Vector2(descriptionWidth, slotHeight + panelPadding * 2f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Color(0.06f, 0.12f, 0.09f, 0.9f));

            descriptionLabel = CreateText("Description", panel, "点击已拾取的垃圾格查看介绍。", descriptionFontSize, TextAnchor.UpperLeft, FontStyle.Normal, Color.white, panelPadding);
            noticeLabel = CreateText("Notice", panel, string.Empty, descriptionFontSize, TextAnchor.LowerLeft, FontStyle.Bold, new Color(0.82f, 0.93f, 0.72f, 1f), panelPadding);
            RectTransform noticeRect = noticeLabel.rectTransform;
            noticeRect.anchorMin = Vector2.zero;
            noticeRect.anchorMax = new Vector2(1f, 0f);
            noticeRect.pivot = Vector2.zero;
            noticeRect.sizeDelta = new Vector2(-panelPadding * 2f, 34f);
            noticeRect.anchoredPosition = new Vector2(panelPadding, panelPadding);
        }

        private void CreatePromptPanel(Transform parent)
        {
            RectTransform panel = CreatePanel("InteractionPromptPanel", parent,
                new Vector2(0f, -topMargin), new Vector2(promptWidth, promptHeight),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Color(0.06f, 0.12f, 0.09f, 0.82f));
            promptLabel = CreateText("Prompt", panel, string.Empty, descriptionFontSize, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white, panelPadding);
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 position, Vector2 size,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Color color)
        {
            GameObject panelObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(parent, false);
            RectTransform rect = panelObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            panelObject.GetComponent<Image>().color = color;
            return rect;
        }

        private static Text CreateText(string name, Transform parent, string value, int fontSize, TextAnchor alignment,
            FontStyle style, Color color, float padding)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
            Text text = textObject.GetComponent<Text>();
            // Unity 2022.3 uses LegacyRuntime.ttf for the built-in runtime UI font.
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.fontStyle = style;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            new GameObject("EcoQuestEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private void RefreshSlots()
        {
            if (inventory == null || slotLabels.Count == 0) return;
            for (int i = 0; i < slotLabels.Count; i++)
            {
                slotLabels[i].text = i < inventory.Items.Count && inventory.Items[i] != null
                    ? inventory.Items[i].displayName
                    : $"空位 {i + 1}";
            }
        }

        private void ShowItemDescription(int slotIndex)
        {
            if (inventory == null || slotIndex < 0 || slotIndex >= inventory.Items.Count) return;
            TrashData item = inventory.Items[slotIndex];
            if (item != null && descriptionLabel != null)
            {
                descriptionLabel.text = $"{item.displayName}\n{item.description}";
            }
        }

        private void ShowPrompt(string prompt)
        {
            if (promptLabel == null) return;
            promptLabel.text = prompt;
            promptLabel.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(prompt));
        }

        private void ShowNotice(string message)
        {
            if (noticeLabel != null) noticeLabel.text = message;
        }
    }
}
