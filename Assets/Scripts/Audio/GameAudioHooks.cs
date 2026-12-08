using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Bosses;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Audio
{
    /// <summary>
    /// Gives the game's events their sounds and shouts: dice, blows, deaths, abilities, chests, coins, locks, bosses.
    /// Everything here listens to events that already exist, so the systems themselves stay unaware of audio. The only
    /// direct call is <see cref="AbilityUsed"/> from <see cref="AbilityExecutor"/>.
    /// Sounds come from <see cref="AudioLibrary"/> by name; a missing clip is silence, never an error.
    /// </summary>
    public static class GameAudioHooks
    {
        private static float lastDiceAt = -10f;
        private static float lastImpactAt = -10f;
        private static float lastCoinAt = -10f;
        private static int lastGold = int.MinValue;
        private static PlayerUnit cachedHero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            lastDiceAt = lastImpactAt = lastCoinAt = -10f;
            lastGold = int.MinValue;
            cachedHero = null;

            DiceSystem.OnDiceRolled -= HandleDice;
            DiceSystem.OnDiceRolled += HandleDice;
            CombatUnit.OnAnyUnitDamaged -= HandleDamaged;
            CombatUnit.OnAnyUnitDamaged += HandleDamaged;
            CombatUnit.OnAnyUnitDied -= HandleDied;
            CombatUnit.OnAnyUnitDied += HandleDied;
            PlayerUnit.OnDeathsDoorResolved -= HandleDeathsDoor;
            PlayerUnit.OnDeathsDoorResolved += HandleDeathsDoor;
            TurnManager.OnCombatEnded -= HandleCombatEnded;
            TurnManager.OnCombatEnded += HandleCombatEnded;
            TurnManager.OnUnitTurnStarted -= HandleTurnStarted;
            TurnManager.OnUnitTurnStarted += HandleTurnStarted;
            DungeonRoomController.OnRoomCombatStarted -= HandleCombatStarted;
            DungeonRoomController.OnRoomCombatStarted += HandleCombatStarted;
            PlayerProgressionManager.OnMilestoneReached -= HandleLevelUp;
            PlayerProgressionManager.OnMilestoneReached += HandleLevelUp;

            CursedCommanderBoss.OnReinforcementsSummoned -= HandleCommanderSummon;
            CursedCommanderBoss.OnReinforcementsSummoned += HandleCommanderSummon;
            GargoyleKingBoss.OnStoneFormActivated -= HandleStoneForm;
            GargoyleKingBoss.OnStoneFormActivated += HandleStoneForm;
            GargoyleKingBoss.OnQuakeTelegraphed -= HandleQuakeTelegraphed;
            GargoyleKingBoss.OnQuakeTelegraphed += HandleQuakeTelegraphed;
            GargoyleKingBoss.OnGroundStompTriggered -= HandleQuake;
            GargoyleKingBoss.OnGroundStompTriggered += HandleQuake;
            GargoyleKingBoss.OnPetrifyingGaze -= HandleKingGaze;
            GargoyleKingBoss.OnPetrifyingGaze += HandleKingGaze;
            GargoyleKingBoss.OnRingShown -= HandleKingRing;
            GargoyleKingBoss.OnRingShown += HandleKingRing;
            MirrorTwinBoss.OnLightningCast -= HandleTwinLightning;
            MirrorTwinBoss.OnLightningCast += HandleTwinLightning;
            ShadowMageMalakorBoss.OnBossTeleported -= HandleWitchTeleport;
            ShadowMageMalakorBoss.OnBossTeleported += HandleWitchTeleport;
            ShadowMageMalakorBoss.OnIllusionsSpawned -= HandleWitchIllusions;
            ShadowMageMalakorBoss.OnIllusionsSpawned += HandleWitchIllusions;
            EnemyUnit.OnEnemyYielded -= HandleYielded;
            EnemyUnit.OnEnemyYielded += HandleYielded;

            ChestRewardInteraction.OnAnyChestOpened -= HandleChest;
            ChestRewardInteraction.OnAnyChestOpened += HandleChest;
            InventoryManager.OnGoldChanged -= HandleGold;
            InventoryManager.OnGoldChanged += HandleGold;
            ShopManager.OnItemPurchased -= HandlePurchase;
            ShopManager.OnItemPurchased += HandlePurchase;
            ShopManager.OnItemSold -= HandleSale;
            ShopManager.OnItemSold += HandleSale;
            LockpickInteraction.OnLockpickAttempt -= HandleLockpick;
            LockpickInteraction.OnLockpickAttempt += HandleLockpick;
            SavePoint.OnGameSavedAtShrine -= HandleSaved;
            SavePoint.OnGameSavedAtShrine += HandleSaved;
            QuestManager.OnQuestAccepted -= HandleQuestAccepted;
            QuestManager.OnQuestAccepted += HandleQuestAccepted;
            PentagramPortal.OnTeleported -= HandlePortal;
            PentagramPortal.OnTeleported += HandlePortal;
            TowerChallenge.Completed -= HandleTowerChallenge;
            TowerChallenge.Completed += HandleTowerChallenge;
            MirrorWordGate.Spoken -= HandleMirrorWord;
            MirrorWordGate.Spoken += HandleMirrorWord;
        }

        #region Helpers

        /// <summary>Plays a named sound through the SFX pool. False when there is no such clip (or no pool yet).</summary>
        public static bool Play(string name, Vector3 position = default, float volume = 1f, bool pitch = true)
        {
            if (!Application.isPlaying) return false;
            SFXManager sfx = SFXManager.Instance;
            return sfx != null && sfx.PlayNamed(name, position, volume, pitch);
        }

        private static PlayerUnit Hero()
        {
            // Party (2026-11-29): the hero the player controls, from the registry
            return Party.Leader;
        }

        private static string HeroSlug()
        {
            PlayerUnit hero = Hero();
            return hero != null ? VoiceLines.SlugFor(hero) : null;
        }

        /// <summary>The creature noise of an enemy without a speaking voice (rats, wolves, the dead...), or null.</summary>
        public static string CreatureSound(CombatUnit unit)
        {
            if (unit == null || unit is PlayerUnit) return null;
            if (unit is WolfUnit) return "WolfGrowl";
            if (unit is MimicUnit) return "MimicBite";

            string name = unit.UnitName ?? string.Empty;
            if (Has(name, "Rat")) return "RatSqueak";
            if (Has(name, "Wolf")) return "WolfGrowl";
            if (Has(name, "Zombie") || Has(name, "Dead Miner") || Has(name, "Aldous")) return "ZombieGroan";
            if (Has(name, "Wisp")) return "GhostWail";
            if (Has(name, "Skeleton")) return "SkeletonRattle";
            if (Has(name, "Gourd") || Has(name, "Pumpkin")) return "PumpkinSquash";
            if (Has(name, "Reaper") || Has(name, "Ghost") || Has(name, "Decoy")) return "GhostWail";
            if (Has(name, "Stone") || Has(name, "Gargoyle")) return "StoneGuard";
            if (Has(name, "Mimic")) return "MimicBite";
            return null;
        }

        private static bool Has(string text, string part)
        {
            return text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Vector3 At(Component c)
        {
            return c != null ? c.transform.position : default;
        }

        #endregion

        #region Dice

        private static void HandleDice(DiceResult result)
        {
            if (!Application.isPlaying) return;
            if (Time.unscaledTime - lastDiceAt < 0.25f) return;
            lastDiceAt = Time.unscaledTime;

            Play("DiceRoll", default, 0.8f);
            if (result.rolledByEnemy) return;

            if (result.isCriticalSuccess)
            {
                Play("CriticalSuccess", default, 0.8f, false);
                VoiceLines.Bark(VoiceLines.Narrator, "nat20", 1f, 0.9f, 1);
            }
            else if (result.isCriticalFail)
            {
                Play("CriticalFailure", default, 0.8f, false);
                VoiceLines.Bark(VoiceLines.Narrator, "nat1", 1f, 0.9f, 1);
            }
        }

        #endregion

        #region Combat

        /// <summary>Called by <see cref="AbilityExecutor"/> when a unit starts an ability.</summary>
        public static void AbilityUsed(CombatUnit caster, AbilitySO ability)
        {
            if (!Application.isPlaying || caster == null || ability == null) return;
            string id = ability.BaseAbilityID;
            if (string.IsNullOrEmpty(id)) return;

            Play("Ability_" + id, At(caster), 0.9f);
            if (caster is PlayerUnit) VoiceLines.Bark(VoiceLines.SlugFor(caster), id, 0.65f);
        }

        private static void HandleCombatStarted(DungeonRoomController room)
        {
            if (!Application.isPlaying) return;
            cachedHero = null;
            Play("CombatStart", default, 0.8f, false);

            // A boss (or any enemy with a voice) opens the fight; otherwise the hero does, most of the time
            if (room != null && room.roomEnemies != null)
            {
                for (int i = 0; i < room.roomEnemies.Count; i++)
                {
                    GameObject go = room.roomEnemies[i];
                    if (go == null || !go.activeInHierarchy) continue;
                    string slug = VoiceLines.SlugFor(go.GetComponent<CombatUnit>());
                    if (slug != null && VoiceLines.Bark(slug, "combat_start", 1f, 0.8f, 1)) return;
                }
            }
            VoiceLines.Bark(HeroSlug(), "combat_start", 0.7f, 0.8f, 1);
        }

        private static void HandleTurnStarted(CombatUnit unit)
        {
            if (!Application.isPlaying || unit == null) return;
            if (unit is PlayerUnit)
            {
                Play("TurnStart", default, 0.5f, false);
                return;
            }

            string slug = VoiceLines.SlugFor(unit);
            if (slug != null) VoiceLines.Bark(slug, "attack", 0.3f, 0.3f);
            else if (UnityEngine.Random.value < 0.4f) Play(CreatureSound(unit), At(unit), 0.7f);
        }

        private static void HandleDamaged(CombatUnit unit, int amount, bool isCritical)
        {
            if (!Application.isPlaying || unit == null || amount <= 0) return;

            if (Time.unscaledTime - lastImpactAt > 0.08f)
            {
                lastImpactAt = Time.unscaledTime;
                Play(unit is PlayerUnit ? "DamageTaken" : "SwordHit", At(unit), isCritical ? 1f : 0.8f);
            }

            if (unit is PlayerUnit)
            {
                VoiceLines.Bark(VoiceLines.SlugFor(unit), "hurt", 0.7f, 0.1f);
                return;
            }

            if (isCritical && VoiceLines.Bark(HeroSlug(), "crit", 1f, 0.5f, 1)) return;

            string slug = VoiceLines.SlugFor(unit);
            if (slug != null) VoiceLines.Bark(slug, "hurt", 0.4f, 0.15f);
            else if (UnityEngine.Random.value < 0.5f) Play(CreatureSound(unit), At(unit), 0.7f);
        }

        private static void HandleDied(CombatUnit unit)
        {
            if (!Application.isPlaying || unit == null) return;

            if (unit is PlayerUnit)
            {
                VoiceLines.Bark(VoiceLines.SlugFor(unit), "defeat", 1f, 0.3f, 3);
                return;
            }

            string name = unit.UnitName ?? string.Empty;
            if (unit is MirrorTwinBoss) Play("MirrorShatter", At(unit), 1f, false);
            else if (Has(name, "Skeleton")) Play("BoneCollapse", At(unit), 0.9f);
            else if (Has(name, "Gourd") || Has(name, "Pumpkin")) Play("PumpkinSquash", At(unit), 0.9f);
            else Play("EnemyDeath", At(unit), 0.8f);

            string slug = VoiceLines.SlugFor(unit);
            if (slug != null && VoiceLines.Bark(slug, "death", 1f, 0.2f, 2)) return;
            VoiceLines.Bark(HeroSlug(), "kill", 0.4f, 0.7f);
        }

        private static void HandleDeathsDoor(PlayerUnit hero, bool survived)
        {
            if (!Application.isPlaying || !survived) return;
            VoiceLines.Bark(VoiceLines.SlugFor(hero), "deaths_door", 1f, 0.4f, 2);
        }

        private static void HandleCombatEnded(bool victory)
        {
            if (!Application.isPlaying) return;
            if (victory)
            {
                Play("Victory", default, 0.7f, false);
                VoiceLines.Bark(HeroSlug(), "victory", 0.8f, 1.6f);
            }
            else
            {
                VoiceLines.Bark(VoiceLines.Narrator, "defeat", 1f, 2.5f, 1);
            }
        }

        private static void HandleLevelUp(int oldLevel, int newLevel)
        {
            if (!Application.isPlaying || newLevel <= oldLevel) return;
            VoiceLines.Bark(HeroSlug(), "levelup", 1f, 1.2f, 1);
        }

        #endregion

        #region Bosses

        private static void HandleCommanderSummon(CursedCommanderBoss boss)
        {
            VoiceLines.Bark("commander", "summon", 1f, 0f, 1);
        }

        private static void HandleStoneForm(GargoyleKingBoss boss)
        {
            Play("StoneForm", At(boss), 1f, false);
            VoiceLines.Bark("king", "stone_form", 1f, 0.2f, 2);
        }

        private static void HandleQuakeTelegraphed(GargoyleKingBoss boss, Vector2Int center)
        {
            VoiceLines.Bark("king", "quake", 1f, 0f, 1);
        }

        private static void HandleQuake(GargoyleKingBoss boss, List<Vector2Int> tiles)
        {
            Play("Earthquake", At(boss), 1f, false);
        }

        private static void HandleKingGaze(GargoyleKingBoss boss, PlayerUnit target)
        {
            VoiceLines.Bark("king", "gaze", 1f, 0f, 1);
        }

        private static void HandleKingRing(GargoyleKingBoss boss)
        {
            // he remembers his queen: this one cuts through whatever else is being said
            VoiceLines.Bark("king", "ring", 1f, 0f, 3);
        }

        private static void HandleTwinLightning(MirrorTwinBoss boss)
        {
            VoiceLines.Bark("twin", "lightning", 0.8f, 0f, 1);
        }

        private static void HandleWitchTeleport(ShadowMageMalakorBoss boss, Vector2Int from, Vector2Int to)
        {
            VoiceLines.Bark("witch", "teleport", 0.5f, 0.2f);
        }

        private static void HandleWitchIllusions(ShadowMageMalakorBoss boss, int count)
        {
            if (count > 0) VoiceLines.Bark("witch", "illusion", 1f, 0f, 1);
        }

        private static void HandleYielded(EnemyUnit enemy)
        {
            if (enemy is ShadowMageMalakorBoss) VoiceLines.Bark("witch", "yield", 1f, 0f, 2);
        }

        #endregion

        #region World

        private static void HandleChest(ChestRewardInteraction chest, int gold)
        {
            Play("ChestOpen", At(chest), 0.9f);
            VoiceLines.Bark(HeroSlug(), "chest", 0.5f, 0.6f);
        }

        private static void HandleGold(int gold)
        {
            int before = lastGold;
            lastGold = gold;
            if (!Application.isPlaying || before == int.MinValue || gold <= before) return;
            // Not while a scene (and its save data) is still loading
            if (Time.timeSinceLevelLoad < 1.5f || Time.unscaledTime - lastCoinAt < 0.3f) return;
            lastCoinAt = Time.unscaledTime;
            Play("CoinPickup", default, 0.7f);
        }

        private static void HandlePurchase(ItemSO item)
        {
            lastCoinAt = Time.unscaledTime;
            Play("CoinPurse", default, 0.8f);
        }

        private static void HandleSale(ItemSO item)
        {
            lastCoinAt = Time.unscaledTime;
            Play("CoinPickup", default, 0.8f);
        }

        private static void HandleLockpick(bool success)
        {
            Play(success ? "LockOpen" : "LockFail", default, 0.9f);
            string hero = HeroSlug();
            if (hero == VoiceLines.Sylvaine) VoiceLines.Bark(hero, success ? "lockpick_ok" : "lockpick_fail", 0.8f, 0.5f);
        }

        private static void HandleSaved(SavePoint shrine, PlayerUnit hero)
        {
            Play("SaveRune", At(shrine), 0.8f, false);
        }

        private static void HandleQuestAccepted(QuestSO quest)
        {
            Play("QuestAccept", default, 0.7f, false);
        }

        private static void HandlePortal(PentagramPortal from, PentagramPortal to)
        {
            Play("Portal", At(to), 0.9f);
        }

        private static void HandleTowerChallenge()
        {
            Play("RuneActivate", default, 0.9f, false);
        }

        private static void HandleMirrorWord()
        {
            Play("SecretDoor", default, 0.9f, false);
        }

        #endregion
    }
}
