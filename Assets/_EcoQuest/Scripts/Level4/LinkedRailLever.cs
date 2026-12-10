using UnityEngine;

namespace EcoQuest
{
    public sealed class LinkedRailLever : InteractableBase
    {
        [SerializeField] private LinkedRailControls controls;

        public override string GetPrompt() => controls.GetPrompt();

        public override void Interact(GameObject interactor)
        {
            if (CanInteract) controls.Interact(interactor);
        }
    }
}
