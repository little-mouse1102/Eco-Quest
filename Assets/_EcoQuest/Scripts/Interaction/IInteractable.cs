using UnityEngine;
namespace EcoQuest
{
    public interface IInteractable
    {
        bool CanInteract { get; }
        void Interact(GameObject interactor);
        string GetPrompt();
    }
}
