using UnityEngine;

namespace EcoQuest
{
    public sealed class Level1Station : InteractableBase
    {
        public Level1Game level;
        public bool isExit;
        public TrashCategory category;
        private Transform binArt;
        private Vector3 binArtBase;
        private float shakeLeft;

        public override string GetPrompt()
        {
            if (isExit) return level.ExitUnlocked ? "E   Enter the gate" :
                level.IsSnowLevel ? "Sort an item to open the gate" : "Sort every item to open the gate";
            return level.BinPrompt(category);
        }

        public override void Interact(GameObject interactor)
        {
            if (interactor != level.Player.gameObject) return;
            if (isExit) level.TryFinish();
            else level.TrySort(category, (Vector2)transform.position + Vector2.up * .30f, this);
        }

        // The bin artwork is a sibling of this invisible interaction object. Shake only the artwork,
        // never the collider, so the player can immediately try again.
        public void Shake()
        {
            if (binArt == null)
            {
                Transform parent = transform.parent;
                if (parent != null)
                {
                    string wanted = name.Replace("interaction", "art");
                    foreach (Transform sibling in parent)
                    {
                        if (sibling.name == wanted) { binArt = sibling; break; }
                    }
                }
                if (binArt == null) return;
                binArtBase = binArt.localPosition;
            }
            shakeLeft = .28f;
        }

        private void Update()
        {
            if (binArt == null) return;
            if (shakeLeft > 0f)
            {
                shakeLeft = Mathf.Max(0f, shakeLeft - Time.unscaledDeltaTime);
                float k = shakeLeft / .28f;
                float x = Mathf.Sin(shakeLeft * 70f) * .045f * k;
                Vector3 p = binArtBase;
                p.x += x;
                binArt.localPosition = p;
                if (shakeLeft <= 0f) binArt.localPosition = binArtBase;
            }
        }
    }
}
