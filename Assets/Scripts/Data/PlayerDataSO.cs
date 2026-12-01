using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Data
{
    /// <summary>
    /// Persistent ScriptableObject holding hero milestone progression, attribute improvements,
    /// and upgraded abilities across scenes.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerData", menuName = "CastleOfDice/Data/PlayerData", order = 15)]
    public class PlayerDataSO : ScriptableObject
    {
        #region Session Instance

        private static PlayerDataSO s_session;

        /// <summary>
        /// The progression store shared by every scene in this play session. Uses Resources/PlayerData
        /// when such an asset exists, otherwise a runtime-only instance (never written back to disk).
        /// Every zone scene spawns its own hero prefab, so this is what carries the chosen class and
        /// upgrades across scene loads.
        /// </summary>
        public static PlayerDataSO Session
        {
            get
            {
                if (s_session == null)
                {
                    s_session = Resources.Load<PlayerDataSO>("PlayerData");
                    if (s_session == null)
                    {
                        s_session = CreateInstance<PlayerDataSO>();
                        s_session.name = "PlayerData (Session)";
                        s_session.hideFlags = HideFlags.DontSave;
                    }
                }
                return s_session;
            }
            set => s_session = value;
        }

        // Party (Vili, 2026-11-29): progression of the heroes travelling with the leader, by class
        private static readonly Dictionary<CharacterClassType, PlayerDataSO> s_companions =
            new Dictionary<CharacterClassType, PlayerDataSO>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCompanionStatics()
        {
            s_companions.Clear();
        }

        /// <summary>
        /// Progression store of the hero of <paramref name="classType"/>: the leader's <see cref="Session"/> when the
        /// leader is of that class, otherwise that companion's own runtime store (created on first use).
        /// </summary>
        public static PlayerDataSO ForClass(CharacterClassType classType)
        {
            PlayerDataSO session = Session;
            CharacterClassType? leaderType = session != null ? session.HeroClassType : null;
            if (leaderType.HasValue && leaderType.Value == classType) return session;
            return CompanionData(classType);
        }

        /// <summary>
        /// The companion store of <paramref name="classType"/>, never the leader's <see cref="Session"/>. Created on
        /// first use as a runtime-only instance.
        /// </summary>
        public static PlayerDataSO CompanionData(CharacterClassType classType)
        {
            if (!s_companions.TryGetValue(classType, out PlayerDataSO data) || data == null)
            {
                data = CreateInstance<PlayerDataSO>();
                data.name = "PlayerData (" + classType + ")";
                data.hideFlags = HideFlags.DontSave;
                data.storedClassType = (int)classType;
                s_companions[classType] = data;
            }
            return data;
        }

        /// <summary>Whether a companion store exists for <paramref name="classType"/>.</summary>
        public static bool HasCompanionData(CharacterClassType classType)
        {
            return s_companions.TryGetValue(classType, out PlayerDataSO data) && data != null;
        }

        /// <summary>
        /// Fills <paramref name="buffer"/> with the companions' stores (not the leader's), ordered by class.
        /// A store of the leader's own class is skipped.
        /// </summary>
        public static void GetCompanionData(List<PlayerDataSO> buffer)
        {
            buffer.Clear();
            PlayerDataSO session = Session;
            CharacterClassType? leaderType = session != null ? session.HeroClassType : null;
            foreach (CharacterClassType type in Enum.GetValues(typeof(CharacterClassType)))
            {
                if (leaderType.HasValue && leaderType.Value == type) continue;
                if (s_companions.TryGetValue(type, out PlayerDataSO data) && data != null) buffer.Add(data);
            }
        }

        /// <summary>
        /// Party (Vili, 2026-11-29): the player takes control of the companion of <paramref name="companionType"/>.
        /// The scene's hero always reads <see cref="Session"/>, so the two heroes' own progression trades places:
        /// the session gets the companion's (class, level, XP, bonuses, HP) and the companion's store object gets
        /// the old leader's, filed under the old leader's class. Gold and scrap stay in the session. Returns the
        /// companion store (now holding the old leader), or null when there is no such companion.
        /// </summary>
        public static PlayerDataSO SwapLeaderWith(CharacterClassType companionType)
        {
            PlayerDataSO session = Session;
            CharacterClassType? leaderType = session != null ? session.HeroClassType : null;
            if (session == null || !leaderType.HasValue || leaderType.Value == companionType) return null;
            if (!s_companions.TryGetValue(companionType, out PlayerDataSO companion) || companion == null) return null;

            PlayerDataSO oldLeader = CreateInstance<PlayerDataSO>();
            oldLeader.hideFlags = HideFlags.DontSave;
            try
            {
                oldLeader.CopyHeroFrom(session);
                session.CopyHeroFrom(companion);
                companion.CopyHeroFrom(oldLeader);
                companion.name = "PlayerData (" + leaderType.Value + ")";
            }
            finally
            {
                if (Application.isPlaying) Destroy(oldLeader); else DestroyImmediate(oldLeader);
            }

            s_companions.Remove(companionType);
            s_companions[leaderType.Value] = companion;
            return companion;
        }

        /// <summary>Copies one hero's own progression (not gold or scrap) from <paramref name="other"/>.</summary>
        public void CopyHeroFrom(PlayerDataSO other)
        {
            if (other == null) return;
            selectedClass = other.selectedClass;
            storedClassType = other.HeroClassType.HasValue ? (int)other.HeroClassType.Value : -1;
            currentLevel = other.currentLevel;
            experience = other.experience;
            pendingLevelUps = other.pendingLevelUps;
            hasTough = other.hasTough;
            maxHPBonus = other.maxHPBonus;
            attributeBonusModifier = other.attributeBonusModifier;
            permanentWeaponDamageBonus = other.permanentWeaponDamageBonus;
            permanentArmorClassBonus = other.permanentArmorClassBonus;
            upgradedAbilityIndices.Clear();
            upgradedAbilityIndices.AddRange(other.upgradedAbilityIndices);
            currentHP = other.currentHP;
            lifeState = other.lifeState;
        }

        /// <summary>
        /// Forgets every companion store (new adventure, loading a save). The old stores are left alone, not
        /// destroyed: a companion still standing in the scene keeps writing into its old store harmlessly until
        /// the party rebuilds it with the new one.
        /// </summary>
        public static void ClearCompanionData()
        {
            s_companions.Clear();
        }

        #endregion

        #region Progression Data

        [Header("Hero")]
        [Tooltip("Class chosen in the main menu; applied to the hero prefab in every zone scene.")]
        [SerializeField] private CharacterClassSO selectedClass;

        [Tooltip("Class of a companion store whose class asset is not loaded (-1 = none).")]
        [SerializeField] private int storedClassType = -1;

        [Header("Milestone Progression")]
        [Range(1, 5)]
        [SerializeField] private int currentLevel = 1;

        [Tooltip("Experience points earned this adventure (Vili, 2026-10-12).")]
        [SerializeField] private int experience = 0;

        [Tooltip("Levels reached whose level-up pick is still to be made (playtest 2026-12-01: every hero levels).")]
        [SerializeField] private int pendingLevelUps = 0;

        [Tooltip("The Tough feat (level 4 pick): +2 Max HP per level.")]
        [SerializeField] private bool hasTough = false;

        [Header("Permanent Stat Bonuses")]
        [SerializeField] private int maxHPBonus = 0;
        [SerializeField] private int attributeBonusModifier = 0;
        [SerializeField] private int permanentWeaponDamageBonus = 0;
        [SerializeField] private int permanentArmorClassBonus = 0;

        [Header("Ability Upgrades")]
        [SerializeField] private List<int> upgradedAbilityIndices = new List<int>();

        [Header("Currency & Resources")]
        [SerializeField] private int gold = 0;
        [SerializeField] private int scrapMetal = 0;

        [Header("Health")]
        [Tooltip("Hero HP carried between zones and saves (-1 = full health).")]
        [SerializeField] private int currentHP = -1;

        [Tooltip("Up (0), downed (1) or dead (2), carried between zones and saves (BG3 rules, 2026-11-30).")]
        [SerializeField] private int lifeState = 0;

        #endregion

        #region Public Properties

        /// <summary>Hero class chosen for this adventure (null = keep the scene prefab's class).</summary>
        public CharacterClassSO SelectedClass
        {
            get => selectedClass;
            set => selectedClass = value;
        }

        /// <summary>
        /// The class this store belongs to: the class asset's type, otherwise the type a companion store was made
        /// for, otherwise null.
        /// </summary>
        public CharacterClassType? HeroClassType
        {
            get
            {
                if (selectedClass != null) return selectedClass.ClassType;
                if (storedClassType >= 0) return (CharacterClassType)storedClassType;
                return null;
            }
        }

        public int CurrentLevel
        {
            get => currentLevel;
            set => currentLevel = Mathf.Clamp(value, 1, PlayerUnit.MaxLevel);
        }

        /// <summary>Experience points earned this adventure.</summary>
        public int Experience
        {
            get => experience;
            set => experience = Mathf.Max(0, value);
        }

        /// <summary>
        /// Levels this hero has reached without making that level's pick yet (party XP, playtest 2026-12-01). The
        /// party frame shows LEVEL UP on the hero while it is above 0; the next pick is for level CurrentLevel - n + 1.
        /// </summary>
        public int PendingLevelUps
        {
            get => pendingLevelUps;
            set => pendingLevelUps = Mathf.Clamp(value, 0, PlayerUnit.MaxLevel - 1);
        }

        /// <summary>The level the hero's next waiting pick is for (0 when none waits).</summary>
        public int NextPendingLevel => pendingLevelUps > 0 ? Mathf.Clamp(currentLevel - pendingLevelUps + 1, 2, PlayerUnit.MaxLevel) : 0;

        /// <summary>Whether the hero took the Tough feat (+2 Max HP per level).</summary>
        public bool HasTough
        {
            get => hasTough;
            set => hasTough = value;
        }

        public int MaxHPBonus
        {
            get => maxHPBonus;
            set => maxHPBonus = Mathf.Max(0, value);
        }

        public int AttributeBonusModifier
        {
            get => attributeBonusModifier;
            set => attributeBonusModifier = Mathf.Max(0, value);
        }

        public int WeaponDamageBonus
        {
            get => permanentWeaponDamageBonus;
            set => permanentWeaponDamageBonus = Mathf.Max(0, value);
        }

        public int ArmorClassBonus
        {
            get => permanentArmorClassBonus;
            set => permanentArmorClassBonus = Mathf.Max(0, value);
        }

        public IReadOnlyList<int> UpgradedAbilityIndices => upgradedAbilityIndices;

        public int Gold
        {
            get => gold;
            set => gold = Mathf.Max(0, value);
        }

        public int ScrapMetal
        {
            get => scrapMetal;
            set => scrapMetal = Mathf.Max(0, value);
        }

        /// <summary>Hero HP carried between zones and saves (-1 or 0 = full health).</summary>
        public int CurrentHP
        {
            get => currentHP;
            set => currentHP = value > 0 ? value : -1;
        }

        /// <summary>Whether the hero is up, downed or dead (BG3 rules, Vili 2026-11-30).</summary>
        public HeroLifeState LifeState
        {
            get => (HeroLifeState)Mathf.Clamp(lifeState, 0, 2);
            set => lifeState = (int)value;
        }

        #endregion

        #region Management Methods

        /// <summary>
        /// Resets progression to default Level 1 state.
        /// </summary>
        public void ResetData()
        {
            currentLevel = 1;
            experience = 0;
            pendingLevelUps = 0;
            hasTough = false;
            maxHPBonus = 0;
            attributeBonusModifier = 0;
            permanentWeaponDamageBonus = 0;
            permanentArmorClassBonus = 0;
            upgradedAbilityIndices.Clear();
            gold = 0;
            scrapMetal = 0;
            currentHP = -1;
            lifeState = 0;
        }

        /// <summary>
        /// Records an ability index as upgraded to Rank 2.
        /// </summary>
        public void RegisterUpgradedAbility(int slotIndex)
        {
            if (!upgradedAbilityIndices.Contains(slotIndex))
            {
                upgradedAbilityIndices.Add(slotIndex);
            }
        }

        /// <summary>
        /// Applies saved progression stats to a live PlayerUnit instance.
        /// </summary>
        public void ApplyToPlayer(PlayerUnit player)
        {
            if (player == null) return;

            // Absolute (base + bonus) application: safe to call on every scene load and after loading a save.
            // Read the carried HP first: applying progression reports the hero's health back to this store.
            int carriedHP = currentHP;
            player.ApplyProgression(currentLevel, maxHPBonus, attributeBonusModifier,
                permanentWeaponDamageBonus, permanentArmorClassBonus, upgradedAbilityIndices, hasTough);
            if (carriedHP > 0)
            {
                player.SetCurrentHP(carriedHP);
            }

            // Downed or dead lasts past the fight, the zone change and a reload (BG3)
            player.ApplySavedLifeState(LifeState);
        }

        /// <summary>
        /// Synchronizes all progression data from the active PlayerUnit into this ScriptableObject.
        /// </summary>
        public void SyncFromPlayer(PlayerUnit player)
        {
            if (player == null) return;

            currentLevel = player.Level;
            hasTough = player.HasTough;
            maxHPBonus = player.MaxHPBonus;
            attributeBonusModifier = player.AttributeBonusModifier;
            permanentWeaponDamageBonus = player.WeaponDamageBonus;
            permanentArmorClassBonus = player.ArmorClassBonus;
            player.GetUpgradedAbilitySlots(upgradedAbilityIndices);
            CurrentHP = player.IsAlive ? player.CurrentHP : -1;
            LifeState = player.LifeState;
        }

        #endregion
    }
}
