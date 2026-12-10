using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class FloatingCrate : InteractableBase
    {
        [SerializeField] private BoxCollider2D solid;
        [SerializeField] private float waterHeight = -4.14f;
        private Rigidbody2D body;
        private Vector2 start;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            start = body.position;
        }

        public override string GetPrompt() => "E   Grab or release crate";

        public override void Interact(GameObject interactor)
        {
            if (interactor.TryGetComponent(out PlayerController player))
                player.ToggleCrate(this);
        }

        public bool CanPushFrom(Collider2D player)
        {
            Bounds crate = solid.bounds;
            Bounds character = player.bounds;
            float gap = Mathf.Max(crate.min.x - character.max.x, character.min.x - crate.max.x);
            return !IsInWater && character.min.y < crate.max.y - .15f &&
                character.max.y > crate.min.y + .15f && gap <= .28f;
        }

        public float SideFrom(float playerX) => Mathf.Sign(body.position.x - playerX);

        public void Push(float speed)
        {
            body.velocity = new Vector2(speed, body.velocity.y);
        }

        private bool IsInWater => solid.bounds.min.y < waterHeight;

        private void FixedUpdate()
        {
            if (body.position.y < waterHeight - 2f)
            {
                body.position = start;
                body.velocity = Vector2.zero;
                return;
            }

            if (!IsInWater) return;

            // Use the submerged depth and vertical speed to settle the dynamic box at the waterline.
            float floatingCenter = waterHeight + solid.bounds.extents.y * .36f;
            float acceleration = 9.81f * body.gravityScale +
                (floatingCenter - body.position.y) * 125f - body.velocity.y * 18f;
            body.AddForce(Vector2.up * acceleration * body.mass);
            body.velocity = new Vector2(Mathf.MoveTowards(body.velocity.x, 0f, 6f * Time.fixedDeltaTime),
                body.velocity.y);
        }
    }
}
