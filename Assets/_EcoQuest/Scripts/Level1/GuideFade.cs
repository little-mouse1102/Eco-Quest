using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    public sealed partial class Level1Game
    {
        [Header("HUD near fade")]
        [SerializeField] private float fadeAlpha = .25f;
        [SerializeField] private float fadeSpeed = 5f;
        [SerializeField] private float fadeMargin = .6f;

        private static readonly string[] BinGuideNames =
        {
            "Guide backdrop sticker",
            "Guide Green bin",
            "Guide Blue bin",
            "Guide White bin",
            "Guide Black bin",
        };

        private SpriteRenderer[] binGuideSprites;
        private SpriteRenderer[] pauseSprites;
        private SpriteRenderer[] progressSprites;
        private float binGuideAlpha = 1f;
        private float pauseAlpha = 1f;
        private float progressAlpha = 1f;

        private void BuildHudFade()
        {
            binGuideSprites = FindSprites(BinGuideNames);
            pauseSprites = FindSprites(new[] { "Pause sticker" });
            progressSprites = FindSprites(new[] { "Leaf progress sticker" });
        }

        private static SpriteRenderer[] FindSprites(string[] names)
        {
            var list = new List<SpriteRenderer>(names.Length);
            for (int i = 0; i < names.Length; i++)
            {
                GameObject go = GameObject.Find(names[i]);
                if (go == null) continue;
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                if (sr != null) list.Add(sr);
            }
            return list.ToArray();
        }

        private bool PlayerNear(SpriteRenderer[] sprites)
        {
            if (sprites == null) return false;
            Bounds player = playerBody.bounds;
            player.Expand(fadeMargin * 2f);
            for (int i = 0; i < sprites.Length; i++)
            {
                SpriteRenderer sr = sprites[i];
                if (sr != null && player.Intersects(sr.bounds)) return true;
            }
            return false;
        }

        private float StepAlpha(float alpha, bool near)
        {
            return Mathf.MoveTowards(alpha, near ? fadeAlpha : 1f, Time.deltaTime * fadeSpeed);
        }

        private static void ApplyAlpha(SpriteRenderer[] sprites, float alpha)
        {
            if (sprites == null) return;
            for (int i = 0; i < sprites.Length; i++)
            {
                SpriteRenderer sr = sprites[i];
                if (sr == null) continue;
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }
        }

        private void UpdateHudFade()
        {
            if (binGuideSprites == null) BuildHudFade();
            if (playerBody == null) return;

            binGuideAlpha = StepAlpha(binGuideAlpha, PlayerNear(binGuideSprites));
            pauseAlpha = StepAlpha(pauseAlpha, PlayerNear(pauseSprites));
            progressAlpha = StepAlpha(progressAlpha, PlayerNear(progressSprites));

            ApplyAlpha(binGuideSprites, binGuideAlpha);
            ApplyAlpha(pauseSprites, pauseAlpha);
            ApplyAlpha(progressSprites, progressAlpha);
        }
    }
}
