using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class FloatingCrate : InteractableBase
    {
        [SerializeField] private BoxCollider2D solid;
        [SerializeField] private float waterHeight = -4.14f;
        [SerializeField] private BoxCollider2D dropShelf;
        private Rigidbody2D body;
        private float drySurface;
        private Vector2 start;
        private bool falling;
        private bool tidal;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            start = body.position;
            drySurface = waterHeight;
            LockHorizontal(true);
        }

        // Used by mid-level Save: remember where the crate was left, including floating in water.
        public Vector2 CurrentPosition => body != null ? body.position : (Vector2)transform.position;

        public void RestorePosition(Vector2 position)
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            body.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            LockHorizontal(true);
            body.WakeUp();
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
            return !IsInWater && !LeavingShelf && character.min.y < crate.max.y - .15f &&
                character.max.y > crate.min.y + .15f && gap <= .28f;
        }

        public float SideFrom(float playerX) => Mathf.Sign(body.position.x - playerX);

        public void Push(float speed)
        {
            if (LeavingShelf) return;
            // Keep a foothold between the shelf crate and the garden step.
            // Once off the shelf, the counterweight is free to move in the basin.
            if (speed > 0f && dropShelf != null && solid.bounds.min.y >= dropShelf.bounds.max.y - .04f &&
                body.position.x >= start.x + .15f)
                speed = 0f;
            // Keep the launch speed if the player releases the box mid-fall.
            if (speed == 0f && body.velocity.y < -.1f && !IsInWater) return;
            LockHorizontal(speed == 0f);
            body.velocity = new Vector2(speed, body.velocity.y);
        }

        private void LockHorizontal(bool locked)
        {
            // Leave gravity, buoyancy and the level 4 runway joint in control of Y.
            if (locked) falling = false;
            if (((body.constraints & RigidbodyConstraints2D.FreezePositionX) != 0) == locked) return;
            if (locked) body.constraints |= RigidbodyConstraints2D.FreezePositionX;
            else body.constraints &= ~RigidbodyConstraints2D.FreezePositionX;
        }

        internal void SetWaterHeight(float surface)
        {
            tidal = true;
            waterHeight = surface;
            if (IsInWater && body != null && body.IsSleeping()) body.WakeUp();
        }

        internal bool IsTidalRaft => tidal && IsInWater;
        private bool IsInWater => solid.bounds.min.y < waterHeight;

        internal bool IsFloatingSurface(Collider2D surface) => surface == solid && IsInWater;

        // Once the centre passes the support edge, finish sliding the square
        // clear of the lip even when the player releases E.
        private bool LeavingShelf => dropShelf != null &&
            body.position.x < dropShelf.bounds.min.x && solid.bounds.min.y > dropShelf.bounds.max.y - .18f;

        private void FixedUpdate()
        {
            // A restored high tide can be more than two units above the resting box.
            float resetLine = tidal ? Mathf.Min(start.y, drySurface) - 2f : waterHeight - 2f;
            if (LeavingShelf)
            {
                bool clear = solid.bounds.max.x < dropShelf.bounds.min.x - .07f;
                LockHorizontal(clear);
                body.velocity = new Vector2(clear ? 0f : -1.45f, body.velocity.y);
                return;
            }
            if (body.position.y < resetLine)
            {
                LockHorizontal(true);
                body.position = start;
                body.velocity = Vector2.zero;
                return;
            }

            if (!IsInWater)
            {
                if (body.velocity.y < -.1f) falling = true;
                else if (falling) Push(0f);
                return;
            }
            // Preserve the X reached by the push or fall. Only buoyancy acts at sea.
            LockHorizontal(true);

            // Use the submerged depth and vertical speed to settle the dynamic box at the waterline.
            float floatingCenter = waterHeight + solid.bounds.extents.y * (tidal ? 0f : .36f);
            float acceleration = 9.81f * body.gravityScale +
                (floatingCenter - body.position.y) * 125f - body.velocity.y * 18f;
            body.AddForce(Vector2.up * acceleration * body.mass);
        }
    }
}
