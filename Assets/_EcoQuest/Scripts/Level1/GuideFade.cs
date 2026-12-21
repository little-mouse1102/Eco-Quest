using UnityEngine;

namespace EcoQuest
{
    public sealed partial class Level1Game
    {
        [Header("HUD near fade")]
        [SerializeField] private float fadeAlpha = .25f;
        [SerializeField] private float fadeSpeed = 5f;
        [SerializeField] private float fadeMargin = .6f;

        private float hudAlpha = 1f;
        private float progressAlpha = 1f;
        private const float TopHudBand = 180f;   // logical pixels from the top where the HUD buttons fade
        private SettingsPanel gearPanel;

        private float StepAlpha(float alpha, bool near)
        {
            return Mathf.MoveTowards(alpha, near ? fadeAlpha : 1f, Time.deltaTime * fadeSpeed);
        }

        private void UpdateHudFade()
        {
            if (playerBody == null) return;
            if (victoryOpen)
            {
                hudAlpha = 1f;
                if (gearPanel != null) gearPanel.SetGearAlpha(1f);
                return;
            }
            Bounds near = playerBody.bounds;
            Bounds raw = playerBody.bounds;
            near.Expand(fadeMargin * 2f);
            Rect toolbar = Rect.MinMaxRect(PauseButton.x, PauseButton.y, HasTutorial ? TutorialButton.xMax : BoardButton.xMax, PauseButton.yMax);
            // fade all top HUD buttons once the girl reaches the upper part of the level,
            // as well as when she is directly close to the top-left toolbar
            bool topNear = ScreenBox(raw).yMin < TopHudBand;
            bool toolbarNear = topNear || toolbar.Overlaps(ScreenBox(near));
            hudAlpha = StepAlpha(hudAlpha, toolbarNear);

            // keep the top-right settings gear in sync with the top-left buttons
            if (gearPanel == null) gearPanel = FindObjectOfType<SettingsPanel>();
            if (gearPanel != null) gearPanel.SetGearAlpha(hudAlpha);

            if (progressFrame == null) return;
            // Fade the frame, fill and counter together; keep them visible.
            bool progressNear = ScreenBox(near).Overlaps(ScreenBox(progressFrame.bounds)) ||
                ScreenBox(near).Overlaps(progressCountRect);
            progressAlpha = StepAlpha(progressAlpha, progressNear);
            var color = progressFrame.color;
            color.a = progressAlpha;
            progressFrame.color = color;
        }
    }
}
