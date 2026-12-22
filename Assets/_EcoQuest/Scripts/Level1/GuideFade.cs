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
        private const float TopHudBand = 180f;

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
                progressAlpha = 1f;
                if (progressFrame != null)
                {
                    var full = progressFrame.color;
                    full.a = 1f;
                    progressFrame.color = full;
                }
                return;
            }
            Bounds near = playerBody.bounds;
            near.Expand(fadeMargin * 2f);
            Rect nearBox = ScreenBox(near);
            Rect toolbar = Rect.MinMaxRect(PauseButton.x, PauseButton.y, HasTutorial ? TutorialButton.xMax : BoardButton.xMax, PauseButton.yMax);
            hudAlpha = StepAlpha(hudAlpha, toolbar.Overlaps(nearBox));

            bool gearNear = new Rect(Width - 100f, 22f, 78f, 78f).Overlaps(nearBox);
            bool progressNear = false;
            if (progressFrame != null)
                progressNear = nearBox.Overlaps(ScreenBox(progressFrame.bounds)) ||
                    nearBox.Overlaps(progressCountRect);

            progressAlpha = StepAlpha(progressAlpha, gearNear || progressNear);
            if (progressFrame == null) return;
            var color = progressFrame.color;
            color.a = progressAlpha;
            progressFrame.color = color;
        }
    }
}
