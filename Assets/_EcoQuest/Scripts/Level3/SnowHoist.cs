using UnityEngine;

namespace EcoQuest
{
    // The switch retracts the rope. Removing the counterweight releases the first stop.
    [DefaultExecutionOrder(-40)]
    public sealed class SnowHoist : MonoBehaviour
    {
        [SerializeField] private RailMotion lift;
        [SerializeField] private RailLever lever;
        [SerializeField] private Transform middleStop;
        [SerializeField] private Transform pulley;
        [SerializeField] private Transform rope;
        [SerializeField] private Transform deck;
        [SerializeField] private BoxCollider2D crate;
        [SerializeField] private BoxCollider2D button;
        [SerializeField] private Collider2D player;
        [SerializeField] private SpriteRenderer indicator;
        [SerializeField] private Sprite pressed;
        [SerializeField] private Sprite released;
        [SerializeField] private float boardingTime = 2.5f;

        private bool wasRaised;
        private float delay;
        private float ropeLength;
        private float pulleyRadius;
        private float initialSpan;
        [SerializeField] private BoxCollider2D landing;
        [SerializeField] private BoxCollider2D platform;
        private bool returning;

        private void Start()
        {
            ropeLength = rope.GetComponent<SpriteRenderer>().sprite.bounds.size.y;
            pulleyRadius = pulley.GetComponent<SpriteRenderer>().bounds.extents.x;
            initialSpan = pulley.position.y - deck.position.y;
            wasRaised = lever.Lowered;
        }

        private bool OnButton(Collider2D weight)
        {
            Bounds pad = button.bounds;
            Bounds box = weight.bounds;
            return box.min.y >= pad.min.y - .04f && box.min.y <= pad.max.y &&
                   box.max.x > pad.min.x && box.min.x < pad.max.x;
        }

        private void FixedUpdate()
        {
            bool held = OnButton(crate) || OnButton(player);
            indicator.sprite = held ? pressed : released;

            // A horizontal lever normally drives a wall down. Here its second
            // position winds the hoist up after allowing time to board.
            bool raised = lever.Lowered;
            if (raised && !wasRaised) delay = boardingTime;
            wasRaised = raised;
            delay = Mathf.Max(0f, delay - Time.fixedDeltaTime);
            // On returning to the checkpoint after a fall, call the car back
            // even if the counterweight is already at the bottom of the basin.
            if (!held && player.bounds.center.x < landing.bounds.max.x &&
                player.bounds.min.y <= landing.bounds.max.y + .12f)
                returning = true;
            if (returning && player.IsTouching(platform) &&
                player.bounds.min.y >= deck.position.y - .3f)
                returning = false;
            held |= returning;
            lift.SetLowered(!held && raised && delay <= 0f);
            lift.IntermediateStop = !held && !lift.Lowered
                ? (Vector2?)middleStop.position : null;
        }

        private void LateUpdate()
        {
            float span = Mathf.Max(0f, pulley.position.y - deck.position.y);
            float turn = (initialSpan - span) / pulleyRadius * Mathf.Rad2Deg;
            pulley.localRotation = Quaternion.Euler(0f, 0f, turn);
            rope.position = (pulley.position + deck.position) * .5f;
            Vector3 scale = rope.localScale;
            scale.y = span / ropeLength;
            rope.localScale = scale;
        }
    }
}
