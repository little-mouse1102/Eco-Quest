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

        private float StepAlpha(float alpha, bool near)
        {
            return Mathf.MoveTowards(alpha, near ? fadeAlpha : 1f, Time.deltaTime * fadeSpeed);
        }

        private void UpdateHudFade()
        {
            if (playerBody == null) return;
            Bounds near = playerBody.bounds;
            near.Expand(fadeMargin * 2f);
            Rect toolbar = Rect.MinMaxRect(PauseButton.x, PauseButton.y, TutorialButton.xMax, PauseButton.yMax);
            hudAlpha = StepAlpha(hudAlpha, toolbar.Overlaps(ScreenBox(near)));
            if (progressFrame == null) return;
            progressAlpha = StepAlpha(progressAlpha, near.Intersects(progressFrame.bounds));
            var color = progressFrame.color;
            color.a = progressAlpha;
            progressFrame.color = color;
        }
    }
}
