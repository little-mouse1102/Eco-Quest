using UnityEngine;

namespace EcoQuest
{
    // Small idle motion for the two top-right icons on the Home screen.
    //   - the medal (Achievements) swings as if hanging from the top of its ribbon
    //   - the book (Garbage Book) gently opens and closes around its spine, like a slow page turn
    // Each icon's "Label" is a child of the icon. Rotating the icon would carry the text with it,
    // so the label is pinned upright in its original place every frame.
    public class HomeIconMotion : MonoBehaviour
    {
        public RectTransform achievementIcon;   // medal: pivot should sit at the top centre
        public RectTransform bookIcon;          // book: pivot should sit on the left edge (spine)

        public float medalSwayAngle = 5f;       // degrees left / right
        public float medalSwaySpeed = 1.5f;     // radians per second

        public float bookPageAngle = 12f;       // degrees around Y: cover gently opening / closing
        public float bookPageSpeed = 1.1f;      // radians per second
        public float bookTiltAngle = 1.5f;      // degrees around Z: small flutter
        public float bookTiltPhase = 0.8f;      // start offset of the flutter (0 = in step with the medal)

        struct LabelPin
        {
            public RectTransform label;
            public Vector3 posInParent;     // label position in the canvas space (at rest)
            public Vector2 anchoredPos;     // to restore when this component is disabled
            public Quaternion localRot;
        }

        LabelPin medalLabel;
        LabelPin bookLabel;
        Quaternion medalBaseRot;
        Quaternion bookBaseRot;
        bool ready;

        void Awake()
        {
            medalBaseRot = achievementIcon != null ? achievementIcon.localRotation : Quaternion.identity;
            bookBaseRot = bookIcon != null ? bookIcon.localRotation : Quaternion.identity;
            medalLabel = CaptureLabel(achievementIcon);
            bookLabel = CaptureLabel(bookIcon);
            ready = true;
        }

        static LabelPin CaptureLabel(RectTransform icon)
        {
            var pin = new LabelPin();
            if (icon == null) return pin;
            pin.label = icon.Find("Label") as RectTransform;
            if (pin.label != null)
            {
                pin.posInParent = icon.parent.InverseTransformPoint(pin.label.position);
                pin.anchoredPos = pin.label.anchoredPosition;
                pin.localRot = pin.label.localRotation;
            }
            return pin;
        }

        void LateUpdate()
        {
            if (!ready) return;
            float t = Time.unscaledTime;

            if (achievementIcon != null)
            {
                float z = Mathf.Sin(t * medalSwaySpeed) * medalSwayAngle;
                achievementIcon.localRotation = medalBaseRot * Quaternion.Euler(0f, 0f, z);
                Pin(achievementIcon, medalLabel);
            }

            if (bookIcon != null)
            {
                float y = Mathf.Sin(t * bookPageSpeed) * bookPageAngle;              // open / close
                float z = Mathf.Sin(t * bookPageSpeed + bookTiltPhase) * bookTiltAngle;       // tiny flutter
                bookIcon.localRotation = bookBaseRot * Quaternion.Euler(0f, y, z);
                Pin(bookIcon, bookLabel);
            }
        }

        // Keep the label where it would be if its icon had not rotated.
        static void Pin(RectTransform icon, LabelPin p)
        {
            if (p.label == null) return;
            Transform parent = icon.parent;
            p.label.position = parent.TransformPoint(p.posInParent);
            p.label.rotation = parent.rotation;
        }

        void OnDisable()
        {
            if (!ready) return;
            if (achievementIcon != null) achievementIcon.localRotation = medalBaseRot;
            if (bookIcon != null) bookIcon.localRotation = bookBaseRot;
            Restore(medalLabel);
            Restore(bookLabel);
        }

        static void Restore(LabelPin p)
        {
            if (p.label == null) return;
            p.label.anchoredPosition = p.anchoredPos;
            p.label.localRotation = p.localRot;
        }
    }
}
