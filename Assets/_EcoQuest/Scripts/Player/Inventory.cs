using System;
using System.Collections.Generic;
using UnityEngine;
namespace EcoQuest
{
    public sealed class Inventory : MonoBehaviour
    {
        [Header("背包规则")]
        [SerializeField] private int capacity = 4; // 来源：Step 3 & 4，背包固定为 4 格
        [SerializeField] private bool english;
        [SerializeField] private List<TrashData> items = new List<TrashData>();
        public event Action InventoryChanged;
        public event Action<string> NoticeChanged;
        public event Action<TrashData> FirstCollected;
        public event Action FullPickupAttempted;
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
                FullPickupAttempted?.Invoke();
                Notify(english ? "The backpack is full." : $"背包已满（{items.Count}/{capacity}）。");
                return false;
            }
            items.Add(item);
            if (TrashCodex.Unlock(item)) FirstCollected?.Invoke(item);
            InventoryChanged?.Invoke();
            Notify(english ? $"Picked up: {item.displayName}" : $"已拾取：{item.displayName}");
            return true;
        }

        // Put saved carried trash back without firing pickup notifications / new-entry cards.
        public void Restore(IEnumerable<TrashData> saved)
        {
            if (saved == null) return;
            foreach (var item in saved)
            {
                if (item == null || items.Count >= capacity) continue;
                items.Add(item);
            }
            InventoryChanged?.Invoke();
        }

        public bool TryRemove(TrashData item)
        {
            if (item == null || !items.Remove(item)) return false;
            InventoryChanged?.Invoke();
            return true;
        }

        public void Notify(string message) { NoticeChanged?.Invoke(message); }
    }
}
