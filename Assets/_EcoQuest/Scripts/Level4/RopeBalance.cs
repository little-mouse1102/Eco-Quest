using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class RopeBalance : MonoBehaviour
    {
        [SerializeField] private AshiCompanion ashi;
        [SerializeField] private PlayerController player;
        [SerializeField] private Rigidbody2D movingAnchor;
        private Rigidbody2D body;
        internal RailMotion Carrier => movingAnchor != null ? movingAnchor.GetComponent<RailMotion>() : null;
        private BoxCollider2D deck;

        public Vector2 CurrentPosition => body.position;
        public float CurrentAngle => body.rotation;

        public void RestoreState(Vector2 position, float angle)
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            body.position = position;
            body.rotation = angle;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.WakeUp();
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            deck = GetComponent<BoxCollider2D>();
            body.centerOfMass = new Vector2(0f, -.55f);
            var hinge = gameObject.AddComponent<HingeJoint2D>();
            hinge.autoConfigureConnectedAnchor = false;
            hinge.anchor = Vector2.zero;
            if (movingAnchor == null)
            {
                hinge.connectedAnchor = body.position;
                return;
            }

            // The moving pulley carries the hinge, leaving the deck free to tip under load.
            hinge.connectedBody = movingAnchor;
            hinge.connectedAnchor = Vector2.zero;
            hinge.limits = new JointAngleLimits2D { min = -10f, max = 10f };
            hinge.useLimits = true;
        }

        private void FixedUpdate()
        {
            if (!player.IsGrounded) return;
            Vector2 paw = ashi.transform.position;
            Vector2 local = transform.InverseTransformPoint(paw);
            if (Mathf.Abs(local.x) > deck.size.x * .5f ||
                Mathf.Abs(local.y - deck.size.y * .5f) > .21f) return;

            body.AddForceAtPosition(Vector2.down * 2.5f, paw);
        }
    }
}
