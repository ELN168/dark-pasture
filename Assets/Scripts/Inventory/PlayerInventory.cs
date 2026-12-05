using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Manages the Ranger's 4 equipment slots (Bow, Quiver, Cloak, Charm) and pack bag.
    /// Aggregates equipped stat totals for PlayerStats and notifies UI on any change.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        private readonly LootItem[] equippedSlots = new LootItem[BalanceConfig.EquipmentSlotCount];
        private readonly List<LootItem> bagItems = new List<LootItem>(BalanceConfig.InventoryBagCapacity);

        public int BagCapacity => BalanceConfig.InventoryBagCapacity;
        public int BagCount => bagItems.Count;
        public bool IsBagFull => bagItems.Count >= BagCapacity;
        public IReadOnlyList<LootItem> BagItems => bagItems;

        public event Action OnInventoryChanged;

        public LootItem GetEquipped(EquipmentSlot slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= equippedSlots.Length)
            {
                return null;
            }

            return equippedSlots[idx];
        }

        /// <summary>
        /// Attempts to add a looted item into the pack bag. Returns false if full.
        /// </summary>
        public bool TryAddItem(LootItem item)
        {
            if (item == null || IsBagFull)
            {
                return false;
            }

            bagItems.Add(item);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Equips the item at bagIndex into its matching slot, swapping any previously equipped item back to the bag.
        /// </summary>
        public bool EquipFromBag(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= bagItems.Count)
            {
                return false;
            }

            LootItem incoming = bagItems[bagIndex];
            if (incoming == null)
            {
                return false;
            }

            int slotIdx = (int)incoming.Slot;
            LootItem previous = equippedSlots[slotIdx];
            equippedSlots[slotIdx] = incoming;

            if (previous != null)
            {
                bagItems[bagIndex] = previous;
            }
            else
            {
                bagItems.RemoveAt(bagIndex);
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Moves an equipped item back into the pack bag if space is available.
        /// </summary>
        public bool UnequipSlot(EquipmentSlot slot)
        {
            int slotIdx = (int)slot;
            if (slotIdx < 0 || slotIdx >= equippedSlots.Length)
            {
                return false;
            }

            LootItem current = equippedSlots[slotIdx];
            if (current == null || IsBagFull)
            {
                return false;
            }

            equippedSlots[slotIdx] = null;
            bagItems.Add(current);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Discards an unequipped item from the bag to free space.
        /// </summary>
        public bool DiscardFromBag(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= bagItems.Count)
            {
                return false;
            }

            bagItems.RemoveAt(bagIndex);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Returns true if any item currently in the pack has a higher power score than the equipped item in its slot.
        /// </summary>
        public bool HasUpgradeInBag()
        {
            for (int i = 0; i < bagItems.Count; i++)
            {
                LootItem candidate = bagItems[i];
                if (candidate == null)
                {
                    continue;
                }

                LootItem current = GetEquipped(candidate.Slot);
                float currentScore = current != null ? current.PowerScore : 0f;
                if (candidate.PowerScore > currentScore + 0.05f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Sums all implicit and bonus affix stats across the 4 equipped slots.
        /// </summary>
        public EquipmentStatTotals ComputeEquippedTotals()
        {
            EquipmentStatTotals totals = new EquipmentStatTotals();
            for (int i = 0; i < equippedSlots.Length; i++)
            {
                if (equippedSlots[i] != null)
                {
                    totals.AddTotals(equippedSlots[i].ComputeStatTotals());
                }
            }

            return totals;
        }
    }
}
