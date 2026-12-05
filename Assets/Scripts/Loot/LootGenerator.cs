using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Procedural generator for original Dark Pasture equipment items, rarities, affixes, and names.
    /// All weights and numeric bounds come from BalanceConfig.
    /// </summary>
    public static class LootGenerator
    {
        private static readonly string[] Prefixes =
        {
            "Ashwood", "Briar", "Moonlit", "Thornbound", "Duskweave", "Mistral",
            "Ironbark", "Fallow", "Sable", "Windward", "Tallow", "Meadow"
        };

        private static readonly string[] RelicPrefixes =
        {
            "Pastureborn", "Hearthguard", "Nightfield", "Galeweaver",
            "Cinderhorn", "Starmeadow", "Thorncrest", "Rootwarden"
        };

        private static readonly string[] BowBases = { "Longbow", "Recurve", "Hunter Bow", "Yew Bow", "Warbow" };
        private static readonly string[] QuiverBases = { "Quiver", "Arrow Case", "Fletch Sack", "Reed Quiver", "Stalker Quiver" };
        private static readonly string[] CloakBases = { "Cloak", "Mantle", "Cowl", "Field Coat", "Pasture Cape" };
        private static readonly string[] CharmBases = { "Charm", "Talisman", "Bell Token", "Horn Locket", "Lantern Sigil" };

        private static readonly AffixType[] RollableAffixPool =
        {
            AffixType.FlatDamage,
            AffixType.AttackSpeedPct,
            AffixType.CritChancePct,
            AffixType.MaxHp,
            AffixType.MoveSpeedPct,
            AffixType.CooldownReductionPct
        };

        /// <summary>
        /// Rolls a rarity tier for a normal monster kill (boosted by endless tier).
        /// </summary>
        public static ItemRarity RollNormalRarity(int endlessTier = 0)
        {
            float relicBonus = Mathf.Max(0, endlessTier) * BalanceConfig.EndlessRelicBonusPerTier;
            float wRelic = BalanceConfig.RarityWeightRelic + relicBonus;
            float wGilded = BalanceConfig.RarityWeightGilded + relicBonus * 0.5f;
            float wFine = BalanceConfig.RarityWeightFine;
            float wCommon = Mathf.Max(0.15f, BalanceConfig.RarityWeightCommon - relicBonus * 1.5f);

            float total = wCommon + wFine + wGilded + wRelic;
            float roll = Random.value * total;

            if (roll < wRelic) return ItemRarity.Relic;
            roll -= wRelic;
            if (roll < wGilded) return ItemRarity.Gilded;
            roll -= wGilded;
            if (roll < wFine) return ItemRarity.Fine;
            return ItemRarity.Common;
        }

        /// <summary>
        /// Rolls a guaranteed high-rarity item (Gilded or Relic) for Elite or Final Boss drops.
        /// </summary>
        public static ItemRarity RollBossGuaranteedRarity(bool isFinalBoss, int endlessTier = 0)
        {
            float baseRelic = isFinalBoss ? BalanceConfig.FinalBossRelicChance : BalanceConfig.EliteBossRelicChance;
            float relicChance = Mathf.Clamp(baseRelic + Mathf.Max(0, endlessTier) * BalanceConfig.EndlessRelicBonusPerTier * 2f, 0.1f, 0.92f);
            return Random.value < relicChance ? ItemRarity.Relic : ItemRarity.Gilded;
        }

        /// <summary>
        /// Rolls a bonus Fine+ rarity (Fine / Gilded / Relic) for secondary boss drops.
        /// </summary>
        public static ItemRarity RollFineOrBetterRarity(int endlessTier = 0)
        {
            float relicBonus = Mathf.Max(0, endlessTier) * BalanceConfig.EndlessRelicBonusPerTier;
            float roll = Random.value;
            if (roll < 0.14f + relicBonus) return ItemRarity.Relic;
            if (roll < 0.48f + relicBonus) return ItemRarity.Gilded;
            return ItemRarity.Fine;
        }

        /// <summary>
        /// Generates a complete LootItem for a given item level and rarity (random slot if not forced).
        /// </summary>
        public static LootItem GenerateItem(int itemLevel, ItemRarity rarity, EquipmentSlot? forcedSlot = null)
        {
            int clampedLevel = Mathf.Clamp(itemLevel, 1, BalanceConfig.MaxPlayerLevel + 10);
            EquipmentSlot slot = forcedSlot ?? (EquipmentSlot)Random.Range(0, BalanceConfig.EquipmentSlotCount);
            float rarityScale = BalanceConfig.RarityPowerMultipliers[Mathf.Clamp((int)rarity, 0, BalanceConfig.RarityPowerMultipliers.Length - 1)];

            ItemAffix implicitAffix = RollImplicitAffix(slot, clampedLevel, rarityScale);
            List<ItemAffix> affixes = RollBonusAffixes(rarity, clampedLevel, rarityScale);
            string displayName = BuildOriginalName(slot, rarity, affixes);

            return new LootItem(displayName, slot, rarity, clampedLevel, implicitAffix, affixes);
        }

        private static ItemAffix RollImplicitAffix(EquipmentSlot slot, int itemLevel, float rarityScale)
        {
            int levelSteps = Mathf.Max(0, itemLevel - 1);
            float jitter = Random.Range(0.92f, 1.08f);

            switch (slot)
            {
                case EquipmentSlot.Bow:
                {
                    float dmg = (BalanceConfig.BaseBowFlatDamage + levelSteps * BalanceConfig.BaseBowDamagePerItemLevel) * rarityScale * jitter;
                    return new ItemAffix(AffixType.FlatDamage, Mathf.Max(1f, Mathf.Round(dmg)));
                }
                case EquipmentSlot.Quiver:
                {
                    float aspd = (BalanceConfig.BaseQuiverAttackSpeedPct + levelSteps * BalanceConfig.BaseQuiverAttackSpeedPerItemLevel) * rarityScale * jitter;
                    return new ItemAffix(AffixType.AttackSpeedPct, Mathf.Round(aspd * 100f) / 100f);
                }
                case EquipmentSlot.Cloak:
                {
                    float hp = (BalanceConfig.BaseCloakMaxHp + levelSteps * BalanceConfig.BaseCloakMaxHpPerItemLevel) * rarityScale * jitter;
                    return new ItemAffix(AffixType.MaxHp, Mathf.Max(5f, Mathf.Round(hp)));
                }
                default:
                {
                    float crit = (BalanceConfig.BaseCharmCritChancePct + levelSteps * BalanceConfig.BaseCharmCritPerItemLevel) * rarityScale * jitter;
                    return new ItemAffix(AffixType.CritChancePct, Mathf.Round(crit * 100f) / 100f);
                }
            }
        }

        private static List<ItemAffix> RollBonusAffixes(ItemRarity rarity, int itemLevel, float rarityScale)
        {
            int count = GetAffixCount(rarity);
            var result = new List<ItemAffix>(count);
            if (count <= 0)
            {
                return result;
            }

            var available = new List<AffixType>(RollableAffixPool);

            // Relic items have a 45% chance to roll +1 Multishot Tier as a signature affix
            bool rolledMultishot = false;
            if (rarity == ItemRarity.Relic && Random.value < 0.45f)
            {
                result.Add(new ItemAffix(AffixType.MultishotLevel, 1f));
                rolledMultishot = true;
            }

            int remaining = count - (rolledMultishot ? 1 : 0);
            for (int i = 0; i < remaining && available.Count > 0; i++)
            {
                int pickIdx = Random.Range(0, available.Count);
                AffixType type = available[pickIdx];
                available.RemoveAt(pickIdx);
                result.Add(RollSingleAffix(type, itemLevel, rarityScale));
            }

            return result;
        }

        private static int GetAffixCount(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Fine:
                    return Random.Range(BalanceConfig.AffixCountFineMin, BalanceConfig.AffixCountFineMax + 1);
                case ItemRarity.Gilded:
                    return Random.Range(BalanceConfig.AffixCountGildedMin, BalanceConfig.AffixCountGildedMax + 1);
                case ItemRarity.Relic:
                    return Random.Range(BalanceConfig.AffixCountRelicMin, BalanceConfig.AffixCountRelicMax + 1);
                default:
                    return Random.Range(BalanceConfig.AffixCountCommonMin, BalanceConfig.AffixCountCommonMax + 1);
            }
        }

        private static ItemAffix RollSingleAffix(AffixType type, int itemLevel, float rarityScale)
        {
            int steps = Mathf.Max(0, itemLevel - 1);
            float scale = 0.85f + rarityScale * 0.25f;

            switch (type)
            {
                case AffixType.FlatDamage:
                {
                    float v = (Random.Range(BalanceConfig.AffixFlatDamageMin, BalanceConfig.AffixFlatDamageMax) + steps * BalanceConfig.AffixFlatDamagePerLevel) * scale;
                    return new ItemAffix(type, Mathf.Max(1f, Mathf.Round(v)));
                }
                case AffixType.AttackSpeedPct:
                {
                    float v = (Random.Range(BalanceConfig.AffixAttackSpeedMin, BalanceConfig.AffixAttackSpeedMax) + steps * BalanceConfig.AffixAttackSpeedPerLevel) * scale;
                    return new ItemAffix(type, Mathf.Round(v * 100f) / 100f);
                }
                case AffixType.CritChancePct:
                {
                    float v = (Random.Range(BalanceConfig.AffixCritChanceMin, BalanceConfig.AffixCritChanceMax) + steps * BalanceConfig.AffixCritChancePerLevel) * scale;
                    return new ItemAffix(type, Mathf.Round(v * 100f) / 100f);
                }
                case AffixType.MaxHp:
                {
                    float v = (Random.Range(BalanceConfig.AffixMaxHpMin, BalanceConfig.AffixMaxHpMax) + steps * BalanceConfig.AffixMaxHpPerLevel) * scale;
                    return new ItemAffix(type, Mathf.Max(5f, Mathf.Round(v)));
                }
                case AffixType.MoveSpeedPct:
                {
                    float v = (Random.Range(BalanceConfig.AffixMoveSpeedMin, BalanceConfig.AffixMoveSpeedMax) + steps * BalanceConfig.AffixMoveSpeedPerLevel) * scale;
                    return new ItemAffix(type, Mathf.Round(v * 100f) / 100f);
                }
                case AffixType.CooldownReductionPct:
                {
                    float v = (Random.Range(BalanceConfig.AffixCooldownReductionMin, BalanceConfig.AffixCooldownReductionMax) + steps * BalanceConfig.AffixCooldownReductionPerLevel) * scale;
                    return new ItemAffix(type, Mathf.Round(v * 100f) / 100f);
                }
                default:
                    return new ItemAffix(AffixType.FlatDamage, 2f);
            }
        }

        private static string BuildOriginalName(EquipmentSlot slot, ItemRarity rarity, List<ItemAffix> affixes)
        {
            string baseName = PickBaseName(slot);
            if (rarity == ItemRarity.Common)
            {
                return baseName;
            }

            string prefix = rarity == ItemRarity.Relic
                ? RelicPrefixes[Random.Range(0, RelicPrefixes.Length)]
                : Prefixes[Random.Range(0, Prefixes.Length)];

            if (affixes == null || affixes.Count == 0 || rarity == ItemRarity.Fine)
            {
                return $"{prefix} {baseName}";
            }

            string suffix = PickSuffix(affixes[0].Type);
            return $"{prefix} {baseName} {suffix}";
        }

        private static string PickBaseName(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Bow: return BowBases[Random.Range(0, BowBases.Length)];
                case EquipmentSlot.Quiver: return QuiverBases[Random.Range(0, QuiverBases.Length)];
                case EquipmentSlot.Cloak: return CloakBases[Random.Range(0, CloakBases.Length)];
                default: return CharmBases[Random.Range(0, CharmBases.Length)];
            }
        }

        private static string PickSuffix(AffixType type)
        {
            switch (type)
            {
                case AffixType.FlatDamage: return Random.value < 0.5f ? "of Piercing" : "of Thorns";
                case AffixType.AttackSpeedPct: return Random.value < 0.5f ? "of Gale" : "of Quickdraw";
                case AffixType.CritChancePct: return Random.value < 0.5f ? "of Keen Eye" : "of the Hawk";
                case AffixType.MaxHp: return Random.value < 0.5f ? "of Vigor" : "of Endurance";
                case AffixType.MoveSpeedPct: return Random.value < 0.5f ? "of Striding" : "of Fleetfoot";
                case AffixType.CooldownReductionPct: return Random.value < 0.5f ? "of Rhythm" : "of Clarity";
                case AffixType.MultishotLevel: return "of Volleys";
                default: return "of the Pasture";
            }
        }
    }
}
