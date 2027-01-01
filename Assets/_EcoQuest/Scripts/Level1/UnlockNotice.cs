using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    public sealed partial class Level1Game
    {
        [Header("First pick card")]
        [SerializeField] private bool showUnlockCards = true;
        [SerializeField] private Sprite unlockCardFrame;
        [SerializeField] private Sprite unlockNewBadge;
        [SerializeField] private AudioClip unlockSfx;

        private static readonly Rect UnlockCardRect = new Rect(464f, 118f, 600f, 124f);
        private const float UnlockCardTime = 3.5f;
        private const float UnlockCardFadeIn = 0.15f;
        private const float UnlockCardFadeOut = 0.30f;

        private const float BadgeLeft = 18f;
        private const float BadgeSize = 82f;
        private const float BadgeInset = 7f;
        private const float TextLeft = 118f;
        private const float TitleHeight = 38f;
        private const int TitleSize = 30;
        private const int BodySize = 20;

        private const float NewTagRight = 18f;
        private const float NewTagTop = 18f;
        private const float NewTagWidth = 56f;
        private const float NewTagHeight = 26f;

        private readonly Queue<TrashData> unlockQueue = new Queue<TrashData>();
        private TrashData unlockItem;
        private float unlockShownAt;
        private bool triedLoadFrame;
        private bool triedLoadBadge;
        private AudioSource unlockAudio;
        private GUIStyle unlockTitleStyle;
        private GUIStyle unlockBodyStyle;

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
            if (IsSnowLevel && (paused || guideOpen || settingsOpen || savePromptOpen))
            {
                // Keep a new discovery visible for its full duration after Continue.
                if (unlockItem != null) unlockShownAt += Time.unscaledDeltaTime;
                return;
            }
            if (unlockItem == null)
            {
                if (unlockQueue.Count == 0) return;
                unlockItem = unlockQueue.Dequeue();
                unlockShownAt = Time.unscaledTime;
                PlayUnlockSound();
                return;
            }

            if (Time.unscaledTime - unlockShownAt >= UnlockCardTime) unlockItem = null;
        }

        private void PlayUnlockSound()
        {
            if (unlockSfx == null) return;
            if (unlockAudio == null)
            {
                unlockAudio = gameObject.AddComponent<AudioSource>();
                unlockAudio.playOnAwake = false;
                unlockAudio.spatialBlend = 0f;
                unlockAudio.volume = 0.7f;
            }
            unlockAudio.PlayOneShot(unlockSfx);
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
                alignment = TextAnchor.UpperLeft,
                fontStyle = FontStyle.Bold      // the description under the name is thicker
            };
            unlockBodyStyle.normal.textColor = new Color(78f / 255f, 86f / 255f, 64f / 255f);
        }

        // Fredoka white name with a navy outline, matching the Garbage Book card names.
        private void DrawUnlockTitle(Rect rect, string text)
        {
            var st = unlockTitleStyle;
            st.font = guideFont != null ? guideFont : GUI.skin.font;
            st.fontSize = TitleSize;
            st.fontStyle = FontStyle.Normal;
            st.alignment = TextAnchor.UpperLeft;
            st.wordWrap = false;
            st.richText = false;
            Color edge = new Color(0.12f, 0.25f, 0.45f, 1f);
            st.normal.textColor = edge; st.hover.textColor = edge; st.active.textColor = edge; st.focused.textColor = edge;
            st.onNormal.textColor = edge; st.onHover.textColor = edge; st.onActive.textColor = edge; st.onFocused.textColor = edge;
            const float d = 2.5f;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    GUI.Label(new Rect(rect.x + dx * d, rect.y + dy * d, rect.width, rect.height), text, st);
                }
            Color face = Color.white;
            st.normal.textColor = face; st.hover.textColor = face; st.active.textColor = face; st.focused.textColor = face;
            st.onNormal.textColor = face; st.onHover.textColor = face; st.onActive.textColor = face; st.onFocused.textColor = face;
            GUI.Label(rect, text, st);
        }

        private void LoadUnlockArt()
        {
            if (unlockCardFrame == null && !triedLoadFrame)
            {
                triedLoadFrame = true;
                unlockCardFrame = Resources.Load<Sprite>("UnlockCardFrame");
            }
            if (unlockNewBadge == null && !triedLoadBadge)
            {
                triedLoadBadge = true;
                unlockNewBadge = Resources.Load<Sprite>("UnlockNewBadge");
            }
        }

        private static void RoundedBox(Rect r, Color fill, Color border, float borderWidth, float radius)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, border, 0f, radius);
            Rect inner = new Rect(r.x + borderWidth, r.y + borderWidth,
                r.width - borderWidth * 2f, r.height - borderWidth * 2f);
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f,
                Mathf.Max(0f, radius - borderWidth));
        }

        private void FallbackCard(Rect card)
        {
            Panel(card, Cream);
            Rect badge = new Rect(card.x + BadgeLeft, card.y + (card.height - BadgeSize) * .5f,
                BadgeSize, BadgeSize);
            RoundedBox(badge, new Color32(243, 231, 196, 255), Ink, 3f, 14f);
        }

        private void DrawUnlockCard()
        {
            if (unlockItem == null) return;

            EnsureUnlockStyles();
            LoadUnlockArt();

            float k = Mathf.Clamp01((Time.unscaledTime - unlockShownAt) / UnlockCardTime);
            float alpha = Mathf.Clamp01(Mathf.Min(k / UnlockCardFadeIn, (1f - k) / UnlockCardFadeOut));
            alpha *= unlockAlpha;   // fade with the top HUD when the girl is up near the card

            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            Rect card = UnlockCardRect;
            // no drop shadow under the card
            if (unlockCardFrame != null)
                GUI.DrawTexture(card, unlockCardFrame.texture, ScaleMode.StretchToFill, true);
            else
                FallbackCard(card);

            Rect badge = new Rect(card.x + BadgeLeft, card.y + (card.height - BadgeSize) * .5f,
                BadgeSize, BadgeSize);
            if (unlockItem.Icon != null)
            {
                float s = BadgeSize - BadgeInset * 2f;
                GUI.DrawTexture(new Rect(badge.x + BadgeInset, badge.y + BadgeInset, s, s),
                    unlockItem.Icon.texture, ScaleMode.ScaleToFit, true);
            }

            if (unlockNewBadge != null)
            {
                Rect tag = new Rect(card.xMax - NewTagRight - NewTagWidth, card.y + NewTagTop,
                    NewTagWidth, NewTagHeight);
                GUI.DrawTexture(tag, unlockNewBadge.texture, ScaleMode.ScaleToFit, true);
            }

            float textX = card.x + TextLeft;
            float textW = card.xMax - 20f - textX;
            string note = TrashCodex.Note(unlockItem);

            unlockBodyStyle.fontSize = BodySize;
            float bodyH = unlockBodyStyle.CalcHeight(new GUIContent(note), textW);
            float block = TitleHeight + 4f + bodyH;
            float top = card.y + Mathf.Max(8f, (card.height - block) * .5f);

            DrawUnlockTitle(new Rect(textX, top, textW, TitleHeight), unlockItem.displayName);
            GUI.Label(new Rect(textX, top + TitleHeight + 4f, textW, bodyH), note, unlockBodyStyle);

            GUI.color = previous;
        }
    }
}
