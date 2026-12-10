using UnityEngine;

namespace EcoQuest
{
    public sealed class RailPressurePlate : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Collider2D plate;
        [SerializeField] private RailMotion rail;
        [SerializeField] private SpriteRenderer artwork;
        [SerializeField] private Sprite released;
        [SerializeField] private Sprite pressed;
        private Collider2D feet;
        private bool held;
        private float remaining;

        private void Awake() => feet = player.GetComponent<Collider2D>();

        private void FixedUpdate()
        {
            Bounds character = feet.bounds;
            Bounds pad = plate.bounds;
            bool standing = player.IsGrounded && !player.IsOnLadder && player.VerticalSpeed <= .1f &&
                character.center.x >= pad.min.x && character.center.x <= pad.max.x &&
                character.min.y >= pad.min.y - .04f && character.min.y <= pad.max.y;
            if (standing != held)
            {
                held = standing;
                artwork.sprite = held ? pressed : released;
                remaining = 3f;
            }

            if (!held && rail.AtBottom) remaining = Mathf.Max(0f, remaining - Time.fixedDeltaTime);
            rail.SetLowered(held || remaining > 0f);
        }
    }
}
