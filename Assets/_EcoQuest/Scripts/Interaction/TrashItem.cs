using UnityEngine;
namespace EcoQuest
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class TrashItem : InteractableBase
    {
        [Header("垃圾数据")]
        [SerializeField] private TrashData trashData;
        [SerializeField] private bool english;
        [SerializeField] private bool prioritizePickup;
        public bool PrioritizePickup => prioritizePickup;
        public TrashData Data => trashData;

        private void Awake()
        {
            if (prioritizePickup) GetComponent<Collider2D>().isTrigger = true;
        }

        public override string GetPrompt()
        {
            string itemName = trashData != null ? trashData.displayName : "垃圾";
            return english ? $"E   Pick up {itemName}" : $"按 E 拾取：{itemName}";
        }

        public override void Interact(GameObject interactor)
        {
            if (!CanInteract || trashData == null || interactor == null || !interactor.CompareTag("Player")) return;
            Inventory inventory = interactor.GetComponent<Inventory>();
            if (inventory == null) inventory = interactor.GetComponentInParent<Inventory>();
            if (inventory == null)
            {
                Debug.LogError("Player is missing an Inventory component.", interactor);
                return;
            }
            if (!inventory.TryAdd(trashData)) return;

            PlayerAnimator playerAnimator = interactor.GetComponent<PlayerAnimator>();
            if (playerAnimator != null) playerAnimator.PlayCollectAnimation();

            if (trashData.pickupSfx != null) AudioSource.PlayClipAtPoint(trashData.pickupSfx, transform.position);
            SetCanInteract(false);
            Destroy(gameObject);
        }

        public void SetData(TrashData data) { trashData = data; }
    }
}
