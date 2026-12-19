using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Small idle motion for the two top-right icons on the Home screen.
    //   - the medal (Achievements) swings as if hanging from the top of its ribbon
    //   - the book (Garbage Book) gently opens and closes around its spine
    // The words under the icons are children of their icons (bound to them): they move with the
    // icon, while the small counter-rotation below keeps the letters level (not tilted).
    public class HomeIconMotion : MonoBehaviour
    {
        public RectTransform achievementIcon;   // medal: pivot should sit at the top centre
        public RectTransform bookIcon;          // book: pivot should sit at the top centre

        public float medalSwayAngle = 5f;       // degrees left / right
        public float medalSwaySpeed = 1.5f;     // radians per second

        public float bookPageAngle = 12f;       // degrees around Y: cover gently opening / closing
        public float bookPageSpeed = 1.1f;      // radians per second
        public float bookTiltAngle = 1.5f;      // degrees around Z: small flutter
        public float bookTiltPhase = 0.8f;      // start offset of the flutter (0 = in step with the medal)

        Quaternion medalBaseRot;
        Quaternion bookBaseRot;
        RectTransform medalLabel;
        RectTransform bookLabel;
        Quaternion medalLabelBaseRot;
        Quaternion bookLabelBaseRot;

        void Awake()
        {
            medalBaseRot = achievementIcon != null ? achievementIcon.localRotation : Quaternion.identity;
            bookBaseRot = bookIcon != null ? bookIcon.localRotation : Quaternion.identity;
            medalLabel = FindLabelChild(achievementIcon);
            bookLabel = FindLabelChild(bookIcon);
            medalLabelBaseRot = medalLabel != null ? medalLabel.localRotation : Quaternion.identity;
            bookLabelBaseRot = bookLabel != null ? bookLabel.localRotation : Quaternion.identity;
        }

        // the text object is the label child of the icon (AchievementsLabel / GarbageBookLabel)
        static RectTransform FindLabelChild(RectTransform icon)
        {
            if (icon == null) return null;
            foreach (var t in icon.GetComponentsInChildren<Text>(true)) return t.rectTransform;
            return null;
        }

        void LateUpdate()
        {
            float t = Time.unscaledTime;

            if (achievementIcon != null)
            {
                float z = Mathf.Sin(t * medalSwaySpeed) * medalSwayAngle;
                achievementIcon.localRotation = medalBaseRot * Quaternion.Euler(0f, 0f, z);
                KeepUpright(achievementIcon, medalLabel);
            }

            if (bookIcon != null)
            {
                float y = Mathf.Sin(t * bookPageSpeed) * bookPageAngle;              // open / close
                float z = Mathf.Sin(t * bookPageSpeed + bookTiltPhase) * bookTiltAngle;  // tiny flutter
                bookIcon.localRotation = bookBaseRot * Quaternion.Euler(0f, y, z);
                KeepUpright(bookIcon, bookLabel);
            }
        }

        // label stays attached to the icon (it is a child and follows the icon's bottom edge),
        // but its letters stay level with the screen instead of tilting with the icon
        static void KeepUpright(RectTransform icon, RectTransform label)
        {
            if (label == null) return;
            label.rotation = icon.parent.rotation;
        }

        void OnDisable()
        {
            if (achievementIcon != null) achievementIcon.localRotation = medalBaseRot;
            if (bookIcon != null) bookIcon.localRotation = bookBaseRot;
            if (medalLabel != null) medalLabel.localRotation = medalLabelBaseRot;
            if (bookLabel != null) bookLabel.localRotation = bookLabelBaseRot;
        }
    }
}
