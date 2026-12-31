using System;
using UnityEngine;

namespace EcoQuest
{
    // The decorations shown in the Garden Shop window (see ShopShowcase.cs).
    // Each one can be exchanged for seeds. An owned decoration goes to Home when the player uses it.
    public static class GardenDecor
    {
        public const int Rainbow = 0, Pinwheel = 1, Butterfly = 2, Flower = 3, Fireworks = 4;
        public const int Count = 5;

        // shown on the shop cards, in the same order as the numbers above
        public static readonly string[] Names = { "Rainbow", "Pinwheel", "Butterfly", "Tulip", "Fireworks" };

        // seed prices. A perfect first run of the four levels gives 100 seeds (10 + 3 x 5 per level),
        // so the first four (10 + 20 + 30 + 40) can all be bought. The fireworks are for players who
        // play the levels again (10 seeds for every clear).
        public static readonly int[] Prices = { 40, 30, 20, 10, 50 };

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
        // or there are not enough seeds yet.
        public static bool Buy(int item)
        {
            if (item < 0 || item >= Count) return false;
            if (Owned(item) || !CanAfford(item)) return false;
            var p = PlayerProfile.Current;
            p.seeds -= Prices[item];
            p.decorMask |= 1 << item;
            p.Save();
            if (Changed != null) Changed();
            return true;
        }
    }
}
