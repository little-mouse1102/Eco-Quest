using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class RailMotion : MonoBehaviour
    {
        [SerializeField] private float travel;
        private Rigidbody2D body;
        private float upper;
        private float lower;
        private bool lowered;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            upper = body.position.y;
            lower = upper - travel;
        }

        public bool AtBottom => Mathf.Abs(body.position.y - lower) < .015f;

        public void SetLowered(bool value) => lowered = value;

        private void FixedUpdate()
        {
            float next = Mathf.MoveTowards(body.position.y, lowered ? lower : upper,
                travel * Time.fixedDeltaTime / 2f);
            body.MovePosition(new Vector2(body.position.x, next));
        }
    }
}
