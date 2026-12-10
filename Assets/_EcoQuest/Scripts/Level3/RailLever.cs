using UnityEngine;

namespace EcoQuest
{
    public sealed class RailLever : InteractableBase
    {
        [SerializeField] private RailMotion rail;
        [SerializeField] private SpriteRenderer artwork;
        [SerializeField] private Sprite left;
        [SerializeField] private Sprite right;
        private bool lowered;

        public override string GetPrompt() => lowered ? "E   Raise the wall" : "E   Lower the wall";

        public override void Interact(GameObject interactor)
        {
            if (!interactor.CompareTag("Player")) return;
            lowered = !lowered;
            artwork.sprite = lowered ? left : right;
            rail.SetLowered(lowered);
        }
    }
}
