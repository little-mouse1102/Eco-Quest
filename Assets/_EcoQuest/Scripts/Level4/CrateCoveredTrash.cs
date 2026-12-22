using UnityEngine;

namespace EcoQuest
{
    public sealed class CrateCoveredTrash : MonoBehaviour
    {
        [SerializeField] private Collider2D crate;
        [SerializeField] private GameObject trash;
        [SerializeField] private float clearDistance = .88f;

        public GameObject Trash => trash;
        private Vector2 start;

        private void Awake() => start = crate.bounds.center;

        private void FixedUpdate()
        {
            if (((Vector2)crate.bounds.center - start).sqrMagnitude < clearDistance * clearDistance) return;
            trash.SetActive(true);
            enabled = false;
        }
    }
}
