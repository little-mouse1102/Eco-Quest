using UnityEngine;

namespace EcoQuest
{
    /// <summary>
    /// Static display and classification data for one trash item.
    /// </summary>
    [CreateAssetMenu(fileName = "TrashData", menuName = "EcoQuest/Trash Data")]
    public sealed class TrashData : ScriptableObject
    {
        [Header("显示信息")]
        public string displayName;
        [TextArea(2, 5)]
        public string description;

        [Header("分类规则（文档 2.2 / Table 3）")]
        public TrashCategory category;

        [Header("资源")]
        [SerializeField] private Sprite icon;
        public Sprite Icon => icon;
        [SerializeField] private Sprite lockedIcon;
        public Sprite LockedIcon => lockedIcon;

        [Header("音效")]
        public AudioClip pickupSfx;
    }
}
