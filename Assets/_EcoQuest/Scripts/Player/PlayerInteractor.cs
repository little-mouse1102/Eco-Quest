using System;
using UnityEngine;
namespace EcoQuest
{
    [RequireComponent(typeof(Inventory))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [Header("交互检测")]
        [SerializeField] private Transform interactionOrigin;
        [SerializeField] private float interactionRadius = 1.5f; // 来源：Step 3 交互范围默认值，可在 Inspector 调整
        [SerializeField] private bool drawInteractionGizmo = true;
        [SerializeField] private bool requireClearReach;
        private Collider2D playerShape;
        private int groundMask;
        private int interactableLayer = -1;
        private Component currentComponent;
        private IInteractable currentInteractable;
        internal Func<IInteractable> LessonTarget;
        internal IInteractable CurrentTarget => currentInteractable;
        public event Action<string> PromptChanged;
        public string CurrentPrompt => currentComponent != null && currentInteractable != null && currentInteractable.CanInteract
            ? currentInteractable.GetPrompt()
            : string.Empty;

        private void Awake()
        {
            if (interactionOrigin == null) interactionOrigin = transform;
            playerShape = GetComponent<Collider2D>();
            groundMask = LayerMask.GetMask("Ground");
            interactableLayer = LayerMask.NameToLayer("Interactable");
            if (interactableLayer < 0) Debug.LogError("EcoQuest requires a layer named 'Interactable'.", this);
            if (!CompareTag("Player")) gameObject.tag = "Player";
        }

        private void Update()
        {
            FindNearestInteractable();
            if (Input.GetKeyDown(KeyCode.E)) Interact();
        }

        private void Interact()
        {
            if (TryGetComponent(out PlayerController player) && player.IsPushing)
            {
                player.ReleaseCrate();
                if (!(currentInteractable is TrashItem trash) || !trash.PrioritizePickup) return;
            }

            if (currentComponent != null && currentInteractable != null && currentInteractable.CanInteract)
            {
                currentInteractable.Interact(gameObject);
                FindNearestInteractable();
            }
        }

        private void FindNearestInteractable()
        {
            Component nearestComponent = null;
            IInteractable nearest = null;
            float nearestDistance = float.MaxValue;
            int priority = -1;
            IInteractable target = LessonTarget?.Invoke();
            if (interactableLayer >= 0)
            {
                Collider2D[] hits = Physics2D.OverlapCircleAll(interactionOrigin.position, interactionRadius, 1 << interactableLayer);
                foreach (Collider2D hit in hits)
                {
                    if (requireClearReach)
                    {
                        RaycastHit2D obstruction = Physics2D.Linecast(interactionOrigin.position, hit.bounds.center, groundMask);
                        if (obstruction && !obstruction.transform.IsChildOf(hit.transform))
                        {
                            // The lamp switch sits behind the movable box. Its handle
                            // remains reachable, but never through a solid wall.
                            if (!hit.TryGetComponent<SnowLampCircuit>(out _) || obstruction.rigidbody == null ||
                                !obstruction.rigidbody.TryGetComponent<FloatingCrate>(out _)) continue;
                        }
                    }
                    MonoBehaviour[] behaviours = hit.GetComponentsInParent<MonoBehaviour>();
                    foreach (MonoBehaviour behaviour in behaviours)
                    {
                        if (!(behaviour is IInteractable candidate) || !candidate.CanInteract) continue;
                        if (target != null && target != candidate) continue;
                        float distance = (behaviour.transform.position - interactionOrigin.position).sqrMagnitude;
                        // The west bush overlaps the left pushing position in Stoneworks.
                        int rank = candidate is SnowLampCircuit ? 3 :
                            candidate is TrashItem item && item.PrioritizePickup ? 2 :
                            candidate is FloatingCrate crate && crate.CanPushFrom(playerShape) ? 1 : 0;
                        if (rank < priority || (rank == priority && distance >= nearestDistance)) continue;
                        priority = rank;
                        nearest = candidate;
                        nearestComponent = behaviour;
                        nearestDistance = distance;
                    }
                }
            }
            if (currentComponent != null && nearestComponent == currentComponent) return;
            currentComponent = nearestComponent;
            currentInteractable = nearest;
            PromptChanged?.Invoke(CurrentPrompt);
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawInteractionGizmo) return;
            Gizmos.color = Color.cyan;
            Transform origin = interactionOrigin != null ? interactionOrigin : transform;
            Gizmos.DrawWireSphere(origin.position, interactionRadius);
        }
    }
}
