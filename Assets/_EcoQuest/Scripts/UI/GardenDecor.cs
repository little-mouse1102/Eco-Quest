using System;
using UnityEngine;

namespace EcoQuest
{
    // The decorations shown in the Garden Shop window (see ShopShowcase.cs).
    // Every decoration has a lock. After its level is cleared, a click in the shop opens the lock.
    // Then it can be exchanged for seeds. An owned decoration goes to Home when the player uses it.
    public static class GardenDecor
    {
        public const int Rainbow = 0, Pinwheel = 1, Butterfly = 2, Flower = 3, Fireworks = 4, Night = 5;
        public const int Count = 6;

        // shown on the shop cards, in the same order as the numbers above
        public static readonly string[] Names = { "Rainbow", "Pinwheel", "Butterfly", "Tulip", "Fireworks", "Night Sky" };

        // seed prices. A perfect first run of the four levels gives 100 seeds (10 + 3 x 5 per level),
        // so the first four (10 + 20 + 30 + 40) can all be bought. The fireworks and the night are for players who
        // play the levels again (10 seeds for every clear).
        public static readonly int[] Prices = { 40, 30, 20, 10, 50, 50 };

        // the level that has to be cleared before the lock can be opened, in the same order (0 = the ranking level)
        public static readonly int[] UnlockLevel = { 4, 3, 2, 1, 0, 0 };

        // its level is cleared, so the lock can be opened
        public static bool CanUnlock(int item)
        {
            var p = PlayerProfile.Current;
            return UnlockLevel[item] == 0 ? p.newLevelCleared > 0 : p.levelsCleared >= UnlockLevel[item];
        }

        // the lock is gone (decorations bought before there were locks have none)
        public static bool Unlocked(int item)
        {
            return Owned(item) || (PlayerProfile.Current.decorLockOpen & (1 << item)) != 0;
        }

        // The player clicked the lock in the shop. Returns false when the level is not cleared yet.
        public static bool OpenLock(int item)
        {
            if (Unlocked(item) || !CanUnlock(item)) return false;
            var p = PlayerProfile.Current;
            p.decorLockOpen |= 1 << item;
            p.Save();
            return true;
        }

        // Buying a decoration does not put it on Home: the player chooses up to this many in the shop.
        public const int MaxInUse = 4;

        // the decorations on Home, one bit for each
        public static int UsedMask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < Count; i++)
                    if ((PlayerProfile.Current.decorUsed & (1 << i)) != 0 && Owned(i)) mask |= 1 << i;
                return mask;
            }
        }

        public static bool InUse(int item)
        {
            return (UsedMask & (1 << item)) != 0;
        }

        // The player said Yes to "Save your garden?": these decorations are on Home from now on.
        public static void SaveUsed(int mask)
        {
            var p = PlayerProfile.Current;
            p.decorUsed = mask;
            p.Save();
            if (Changed != null) Changed();
        }

        // Raised after a decoration was bought or the player saved the garden.
        // HomeGarden listens to this, so the lawn changes at once.
        public static event Action Changed;

        public static bool Owned(int item)
        {
            return (PlayerProfile.Current.decorMask & (1 << item)) != 0;
        }

        public static bool CanAfford(int item)
        {
            return PlayerProfile.Current.seeds >= Prices[item];
        }

        // Exchange seeds for a decoration. Returns false when it is already owned
        // or still locked, or there are not enough seeds yet.
        public static bool Buy(int item)
        {
            if (item < 0 || item >= Count) return false;
            if (Owned(item) || !Unlocked(item) || !CanAfford(item)) return false;
            var p = PlayerProfile.Current;
            p.seeds -= Prices[item];
            p.decorMask |= 1 << item;
            p.Save();
            if (Changed != null) Changed();
            return true;
        }
    }
}
