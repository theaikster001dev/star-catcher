using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fuseblock
{
    /// <summary>The player's bag of raw and refined materials.</summary>
    public class Satchel : MonoBehaviour
    {
        readonly Dictionary<ItemDefinition, int> counts = new Dictionary<ItemDefinition, int>();

        /// <summary>Tells the screen display when something was added (+) or taken (-).</summary>
        public event Action<ItemDefinition, int> Changed;

        public int Count(ItemDefinition item) => counts.TryGetValue(item, out int n) ? n : 0;

        public void Add(ItemDefinition item, int amount)
        {
            if (item == null || amount <= 0) return;
            counts[item] = Count(item) + amount;
            Changed?.Invoke(item, amount);
        }

        public bool Has(ItemAmount[] needed)
        {
            foreach (var n in needed) if (Count(n.item) < n.count) return false;
            return true;
        }

        /// <summary>Takes everything on the list, or takes nothing at all.</summary>
        public bool TryTake(ItemAmount[] needed)
        {
            if (!Has(needed)) return false;
            foreach (var n in needed)
            {
                counts[n.item] -= n.count;
                Changed?.Invoke(n.item, -n.count);
            }
            return true;
        }
    }
}
