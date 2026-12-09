using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    /// <summary>
    /// Editable configuration for a level and its placed trash.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "EcoQuest/Level Config")]
    public sealed class LevelConfig : ScriptableObject
    {
        [Header("关卡信息")]
        public string levelName;

        // Step 1 specifies four trash items for Level 1; see document section 2.2 / Table 3.
        [Header("垃圾配置")]
        public int totalTrashCount = 4;
        public List<TrashData> placedTrash = new List<TrashData>();
    }
}
