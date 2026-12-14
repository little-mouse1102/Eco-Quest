using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    public sealed partial class Level1Game
    {
        [Header("First pick card")]
        [SerializeField] private bool showUnlockCards = true;

        private static readonly Rect UnlockCardRect = new Rect(314f, 70f, 900f, 160f);
        private const float UnlockCardTime = 3.2f;
        private const float UnlockCardFadeIn = 0.15f;
        private const float UnlockCardFadeOut = 0.30f;

        private readonly Queue<TrashData> unlockQueue = new Queue<TrashData>();
        private TrashData unlockItem;
        private float unlockShownAt;
        private GUIStyle unlockTitleStyle;
        private GUIStyle unlockBodyStyle;
        private GUIStyle unlockTagStyle;

        private void HookUnlockCards()
        {
            if (inventory != null) inventory.FirstCollected += QueueUnlockCard;
        }

        private void QueueUnlockCard(TrashData item)
        {
            if (!showUnlockCards || item == null) return;
            unlockQueue.Enqueue(item);
        }

        private void UpdateUnlockCard()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.F9)) TrashCodex.Reset();
#endif
            if (unlockItem == null)
            {
                if (unlockQueue.Count == 0) return;
                unlockItem = unlockQueue.Dequeue();
                unlockShownAt = Time.unscaledTime;
                return;
            }

            if (Time.unscaledTime - unlockShownAt >= UnlockCardTime) unlockItem = null;
        }

        private void EnsureUnlockStyles()
        {
            if (unlockTitleStyle != null) return;

            unlockTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            unlockTitleStyle.normal.textColor = Ink;

            unlockBodyStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            unlockBodyStyle.normal.textColor = Ink;

            unlockTagStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            unlockTagStyle.normal.textColor = Cream;
        }

        private void DrawUnlockCard()
        {
            if (unlockItem == null) return;

            EnsureUnlockStyles();

            float k = Mathf.Clamp01((Time.unscaledTime - unlockShownAt) / UnlockCardTime);
            float alpha = Mathf.Clamp01(Mathf.Min(k / UnlockCardFadeIn, (1f - k) / UnlockCardFadeOut));

            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            Rect card = UnlockCardRect;
            Fill(new Rect(card.x + 7f, card.y + 9f, card.width, card.height), new Color(.06f, .14f, .16f, .22f));
            Panel(card, Cream);

            if (unlockItem.Icon != null)
            {
                GUI.DrawTexture(new Rect(card.x + 20f, card.y + 18f, 116f, 116f),
                    unlockItem.Icon.texture, ScaleMode.ScaleToFit, true);
            }

            unlockTitleStyle.fontSize = 34;
            GUI.Label(new Rect(card.x + 156f, card.y + 20f, card.width - 260f, 42f),
                unlockItem.displayName, unlockTitleStyle);

            unlockBodyStyle.fontSize = 22;
            GUI.Label(new Rect(card.x + 156f, card.y + 66f, card.width - 190f, 84f),
                TrashCodex.Note(unlockItem), unlockBodyStyle);

            Rect tag = new Rect(card.xMax - 96f, card.y + 18f, 68f, 30f);
            Fill(tag, Green);
            unlockTagStyle.fontSize = 16;
            GUI.Label(tag, "NEW", unlockTagStyle);

            GUI.color = previous;
        }
    }
}
