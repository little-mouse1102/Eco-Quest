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

        public bool PlayerOnPlate => OnButton(player);
        private bool wasRaised;
        private float delay;
        private float ropeLength;
        private float pulleyRadius;
        private float initialSpan;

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
            if (box.min.y < pad.min.y - .04f || box.min.y > pad.max.y) return false;
            // The box loads the whole plate. Leave standing room at the
            // boarding edge, and require Tayin to step onto the pad.
            return weight == player
                ? box.center.x >= pad.min.x && box.center.x <= pad.max.x
                : box.max.x > pad.min.x && box.min.x < pad.max.x;
        }

        private void FixedUpdate()
        {
            bool held = OnButton(crate) || PlayerOnPlate;
            indicator.sprite = held ? pressed : released;

            // A horizontal lever normally drives a wall down. Here its second
            // position winds the hoist up after allowing time to board.
            bool raised = lever.Lowered;
            // After recalling the deck with the plate, allow another boarding
            // window at the middle stop, even with the upper lever still set.
            if (raised && (!wasRaised || held)) delay = boardingTime;
            wasRaised = raised;
            delay = Mathf.Max(0f, delay - Time.fixedDeltaTime);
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
