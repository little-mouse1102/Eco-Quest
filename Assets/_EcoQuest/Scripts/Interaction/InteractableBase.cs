using UnityEngine;
namespace EcoQuest
{
    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        [Header("交互设置")]
        [SerializeField] private bool canInteract = true;
        public bool CanInteract => canInteract;
        public abstract void Interact(GameObject interactor);
        public abstract string GetPrompt();
        protected void SetCanInteract(bool value) { canInteract = value; }
    }
}
