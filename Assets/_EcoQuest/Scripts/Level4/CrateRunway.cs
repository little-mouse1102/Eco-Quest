using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class CrateRunway : MonoBehaviour
    {
        [SerializeField] private float leftTravel;

        [SerializeField] private Collider2D rightWall;
        [SerializeField] private Collider2D crateShape;

        internal Collider2D SupportWall => rightWall;

        private void Awake()
        {
            // Keep the only step to the summit on its terrace. End the runway at the stone wall.
            var joint = gameObject.AddComponent<SliderJoint2D>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedAnchor = GetComponent<Rigidbody2D>().position;
            joint.autoConfigureAngle = false;
            joint.angle = 0f;
            float rightTravel = rightWall.bounds.min.x - crateShape.bounds.max.x - .01f;
            joint.limits = new JointTranslationLimits2D { min = -rightTravel, max = leftTravel };
            joint.useLimits = true;
        }
    }
}

