using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    public enum ItemRarity
    {
        Common = 0, // White
        Fine = 1,   // Blue
        Gilded = 2, // Yellow
        Relic = 3   // Orange
    }

    public enum EquipmentSlot
    {
        Bow = 0,
        Quiver = 1,
        Cloak = 2,
        Charm = 3
    }

    public enum AffixType
    {
        FlatDamage,
        AttackSpeedPct,
        CritChancePct,
        MaxHp,
        MoveSpeedPct,
        CooldownReductionPct,
        MultishotLevel
    }

    [System.Serializable]
    public struct ItemAffix
    {
        public AffixType Type;
        public float Value;

        public ItemAffix(AffixType type, float value)
        {
            Type = type;
            Value = value;
        }

        public string FormatShort()
        {
            switch (Type)
            {
                case AffixType.FlatDamage:
                    return $"+{Mathf.RoundToInt(Value)} ATK";
                case AffixType.AttackSpeedPct:
                    return $"+{Mathf.RoundToInt(Value * 100f)}% ASPD";
                case AffixType.CritChancePct:
                    return $"+{Mathf.RoundToInt(Value * 100f)}% CRIT";
                case AffixType.MaxHp:
                    return $"+{Mathf.RoundToInt(Value)} HP";
                case AffixType.MoveSpeedPct:
                    return $"+{Mathf.RoundToInt(Value * 100f)}% SPD";
                case AffixType.CooldownReductionPct:
                    return $"-{Mathf.RoundToInt(Value * 100f)}% CD";
                case AffixType.MultishotLevel:
                    return $"+{Mathf.RoundToInt(Value)} MULTI";
                default:
                    return string.Empty;
            }
        }
    }

    public struct EquipmentStatTotals
    {
        public float FlatDamage;
        public float AttackSpeedPct;
        public float CritChancePct;
        public float MaxHp;
        public float MoveSpeedPct;
        public float CooldownReductionPct;
        public int MultishotBonus;

        public void AddAffix(ItemAffix affix)
        {
            switch (affix.Type)
            {
                case AffixType.FlatDamage:
                    FlatDamage += affix.Value;
                    break;
                case AffixType.AttackSpeedPct:
                    AttackSpeedPct += affix.Value;
                    break;
                case AffixType.CritChancePct:
                    CritChancePct += affix.Value;
                    break;
                case AffixType.MaxHp:
                    MaxHp += affix.Value;
                    break;
                case AffixType.MoveSpeedPct:
                    MoveSpeedPct += affix.Value;
                    break;
                case AffixType.CooldownReductionPct:
                    CooldownReductionPct += affix.Value;
                    break;
                case AffixType.MultishotLevel:
                    MultishotBonus += Mathf.RoundToInt(affix.Value);
                    break;
            }
        }

        public void AddTotals(EquipmentStatTotals other)
        {
            FlatDamage += other.FlatDamage;
            AttackSpeedPct += other.AttackSpeedPct;
            CritChancePct += other.CritChancePct;
            MaxHp += other.MaxHp;
            MoveSpeedPct += other.MoveSpeedPct;
            CooldownReductionPct += other.CooldownReductionPct;
            MultishotBonus += other.MultishotBonus;
        }
    }

    /// <summary>
    /// Runtime instance of a generated equipment item with original Dark Pasture naming and affixes.
    /// </summary>
    public class LootItem
    {
        private static int nextInstanceId = 1;

        public int InstanceId { get; }
        public string DisplayName { get; }
        public EquipmentSlot Slot { get; }
        public ItemRarity Rarity { get; }
        public int ItemLevel { get; }
        public ItemAffix ImplicitAffix { get; }
        public List<ItemAffix> Affixes { get; }
        public float PowerScore { get; }

        public LootItem(
            string displayName,
            EquipmentSlot slot,
            ItemRarity rarity,
            int itemLevel,
            ItemAffix implicitAffix,
            List<ItemAffix> affixes)
        {
            InstanceId = nextInstanceId++;
            DisplayName = displayName;
            Slot = slot;
            Rarity = rarity;
            ItemLevel = Mathf.Max(1, itemLevel);
            ImplicitAffix = implicitAffix;
            Affixes = affixes ?? new List<ItemAffix>();
            PowerScore = ComputePowerScore();
        }

        public EquipmentStatTotals ComputeStatTotals()
        {
            EquipmentStatTotals totals = new EquipmentStatTotals();
            totals.AddAffix(ImplicitAffix);
            for (int i = 0; i < Affixes.Count; i++)
            {
                totals.AddAffix(Affixes[i]);
            }
            return totals;
        }

        private float ComputePowerScore()
        {
            EquipmentStatTotals t = ComputeStatTotals();
            return t.FlatDamage * 3.0f
                + t.AttackSpeedPct * 120f
                + t.CritChancePct * 150f
                + t.MaxHp * 0.45f
                + t.MoveSpeedPct * 90f
                + t.CooldownReductionPct * 110f
                + t.MultishotBonus * 45f;
        }

        public static Color GetRarityColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Fine:
                    return new Color(0.32f, 0.72f, 1.00f, 1f);
                case ItemRarity.Gilded:
                    return new Color(1.00f, 0.85f, 0.24f, 1f);
                case ItemRarity.Relic:
                    return new Color(1.00f, 0.48f, 0.14f, 1f);
                default:
                    return new Color(0.92f, 0.94f, 0.96f, 1f);
            }
        }

        public static string GetRarityLabel(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Fine: return "FINE";
                case ItemRarity.Gilded: return "GILDED";
                case ItemRarity.Relic: return "RELIC";
                default: return "COMMON";
            }
        }

        public static string GetSlotLabel(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Bow: return "BOW";
                case EquipmentSlot.Quiver: return "QUIVER";
                case EquipmentSlot.Cloak: return "CLOAK";
                case EquipmentSlot.Charm: return "CHARM";
                default: return "GEAR";
            }
        }
    }
}
