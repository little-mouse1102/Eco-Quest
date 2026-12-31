using System;
using UnityEngine;

namespace EcoQuest
{
    // The decorations shown in the Garden Shop window (see ShopShowcase.cs).
    // The first four are the garden decorations of Home and can be exchanged for seeds.
    // The fifth place is kept for the fireworks: they are never sold, they are the reward
    // for clearing the new extra level (see MarkNewLevelCleared below).
    public static class GardenDecor
    {
        public const int Rainbow = 0, Pinwheel = 1, Butterfly = 2, Flower = 3, Fireworks = 4;
        public const int Count = 5;

        // shown on the shop cards, in the same order as the numbers above
        public static readonly string[] Names = { "Rainbow", "Pinwheel", "Butterfly", "Flower", "Fireworks" };

        // seed prices. A perfect run of the four levels gives 100 seeds in all (10 + 3 x 5 per level),
        // so the four decorations add up to exactly that: 10 + 20 + 30 + 40 = 100.
        public static readonly int[] Prices = { 40, 30, 20, 10, 0 };

        public const int FireworksBit = 1 << Fireworks;

        // Raised after anything in the collection changes (a decoration was bought, or the
        // fireworks arrived). HomeGarden listens to this so the lawn shows the new decoration at once.
        public static event Action Changed;

        public static bool IsReward(int item)
        {
            return item == Fireworks;
        }

        public static bool Owned(int item)
        {
            var p = PlayerProfile.Current;
            if (item == Fireworks) return p.newLevelCleared != 0 || (p.decorMask & FireworksBit) != 0;
            return (p.decorMask & (1 << item)) != 0;
        }

        public static bool CanAfford(int item)
        {
            return PlayerProfile.Current.seeds >= Prices[item];
        }

        // Exchange seeds for a decoration. Returns false when it is already owned,
        // is the fireworks reward, or there are not enough seeds yet.
        public static bool Buy(int item)
        {
            if (item < 0 || item >= Count || item == Fireworks) return false;
            if (Owned(item) || !CanAfford(item)) return false;
            var p = PlayerProfile.Current;
            p.seeds -= Prices[item];
            p.decorMask |= 1 << item;
            p.Save();
            if (Changed != null) Changed();
            return true;
        }

        // Call this once when the new extra level is cleared for the first time
        // (next to Achievements.LevelCleared on that level's victory page):
        // the fireworks become the player's decoration reward.
        public static void MarkNewLevelCleared()
        {
            var p = PlayerProfile.Current;
            bool changed = p.newLevelCleared == 0 || (p.decorMask & FireworksBit) == 0;
            p.newLevelCleared = 1;
            p.decorMask |= FireworksBit;
            p.Save();
            if (changed && Changed != null) Changed();
        }
    }
}
