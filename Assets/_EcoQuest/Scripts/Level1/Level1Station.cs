using UnityEngine;

namespace EcoQuest
{
    public sealed class Level1Station : InteractableBase
    {
        public Level1Game level;
        public bool isExit;
        public TrashCategory category;

        public override string GetPrompt()
        {
            if (isExit) return level.ExitUnlocked ? "E   Enter the gate" : "Sort every item to open the gate";
            return level.BinPrompt(category);
        }

        public override void Interact(GameObject interactor)
        {
            if (interactor != level.Player.gameObject) return;
            if (isExit) level.TryFinish();
            else level.TrySort(category, (Vector2)transform.position + Vector2.up * .30f);
        }
    }
}
