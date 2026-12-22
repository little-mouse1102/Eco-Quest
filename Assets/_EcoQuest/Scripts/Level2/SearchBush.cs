using UnityEngine;

namespace EcoQuest
{
    public sealed class SearchBush : InteractableBase
    {
        [SerializeField] private GameObject hiddenTrash;

        [SerializeField] private string objectLabel = "bush";

        public GameObject HiddenTrash => hiddenTrash;

        public override string GetPrompt() => $"E   Search {objectLabel}";

        public override void Interact(GameObject interactor)
        {
            if (!CanInteract || !interactor.CompareTag("Player")) return;
            SetCanInteract(false);
            if (hiddenTrash != null) hiddenTrash.SetActive(true);
            gameObject.SetActive(false);
        }
    }
}
