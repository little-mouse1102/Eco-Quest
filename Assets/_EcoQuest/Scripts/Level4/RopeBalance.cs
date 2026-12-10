using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class RopeBalance : MonoBehaviour
    {
        [SerializeField] private AshiCompanion ashi;
        [SerializeField] private PlayerController player;
        private Rigidbody2D body;
        private BoxCollider2D deck;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            deck = GetComponent<BoxCollider2D>();
            body.centerOfMass = new Vector2(0f, -.55f);
            var hinge = gameObject.AddComponent<HingeJoint2D>();
            hinge.autoConfigureConnectedAnchor = false;
            hinge.anchor = Vector2.zero;
            hinge.connectedAnchor = body.position;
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
