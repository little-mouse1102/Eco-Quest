using UnityEngine;

namespace EcoQuest
{
    public sealed class LinkedRailControls : InteractableBase
    {
        [SerializeField] private RailMotion wall;
        [SerializeField] private RailMotion platform;
        [SerializeField] private SpriteRenderer firstLever;
        [SerializeField] private SpriteRenderer secondLever;
        [SerializeField] private Sprite left;
        [SerializeField] private Sprite right;
        private bool shifted;

        public override string GetPrompt() => "E   Switch both rails";

        public override void Interact(GameObject interactor)
        {
            if (!CanInteract || !interactor.CompareTag("Player")) return;
            Toggle();
        }

        internal void Toggle()
        {
            shifted = !shifted;
            firstLever.sprite = shifted ? left : right;
            secondLever.sprite = firstLever.sprite;
            wall.SetLowered(shifted);
            platform.SetLowered(shifted);
        }
    }
}
