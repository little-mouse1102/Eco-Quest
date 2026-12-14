using UnityEngine;

namespace EcoQuest
{
    public sealed partial class Level1Game
    {
        [Header("Water sound")]
        [SerializeField] private AudioClip splashSfx;

        private float nextSplash;

        private void PlaySplash()
        {
            if (splashSfx == null || Time.time < nextSplash) return;
            nextSplash = Time.time + .4f;
            AudioSource.PlayClipAtPoint(splashSfx, levelCamera.transform.position, .45f);
        }
    }
}
