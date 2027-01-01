using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class RailMotion : MonoBehaviour
    {
        [SerializeField] private float travel;
        private Rigidbody2D body;
        [SerializeField] private bool horizontal;
        private Vector2 start;
        private Vector2 end;
        private bool lowered;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            start = body.position;
            end = start + (horizontal ? Vector2.right : Vector2.down) * travel;
        }

        public float TravelSpeed => Mathf.Abs(travel) / 2f;

        public bool AtBottom => (body.position - end).sqrMagnitude < .015f * .015f;

        public bool Lowered => lowered;

        public Vector2 CurrentPosition => body.position;

        public void SetLowered(bool value) => lowered = value;

        // Restore the exact position at Save, then let FixedUpdate continue towards the saved target.
        public void RestoreState(Vector2 position, bool wasLowered)
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            body.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            lowered = wasLowered;
            body.WakeUp();
        }

        // A three-stop hoist may hold the car between the normal rail endpoints.
        internal Vector2? IntermediateStop { get; set; }

        private void FixedUpdate()
        {
            Vector2 next = Vector2.MoveTowards(body.position, IntermediateStop ?? (lowered ? end : start),
                TravelSpeed * Time.fixedDeltaTime);
            body.MovePosition(next);
        }
    }
}
