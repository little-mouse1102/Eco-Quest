using System;
using System.Collections.Generic;
using UnityEngine;
namespace EcoQuest
{
    public sealed class Inventory : MonoBehaviour
    {
        [Header("背包规则")]
        [SerializeField] private int capacity = 4; // 来源：Step 3 & 4，背包固定为 4 格
        [SerializeField] private List<TrashData> items = new List<TrashData>();
        public event Action InventoryChanged;
        public event Action<string> NoticeChanged;
        public int Capacity => capacity;
        public int Count => items.Count;
        public IReadOnlyList<TrashData> Items => items;
        public bool IsFull => items.Count >= capacity;

        public bool TryAdd(TrashData item)
        {
            if (item == null)
            {
                Notify("无法拾取：垃圾数据为空。");
                return false;
            }
            if (IsFull)
            {
                Notify($"背包已满（{items.Count}/{capacity}）。");
                return false;
            }
            items.Add(item);
            InventoryChanged?.Invoke();
            Notify($"已拾取：{item.displayName}");
            return true;
        }

        public void Notify(string message) { NoticeChanged?.Invoke(message); }
    }
}
