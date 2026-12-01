using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Economy;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Core
{
    /// <summary>
    /// One hero's own progression in a party save (version 6, Vili 2026-11-29). Gold, items, quests, flags and
    /// the position stay shared in <see cref="PlayerSaveData"/>.
    /// </summary>
    [Serializable]
    public class HeroSaveData
    {
        /// <summary>Hero class (<see cref="CharacterClassType"/>; -1 = unknown).</summary>
        public int characterClass = -1;
        public int currentLevel = 1;
        public int experience = 0;
        /// <summary>Levels reached whose pick is still to be made (party XP, 2026-12-01). Older saves: 0.</summary>
        public int pendingLevelUps = 0;
        public bool hasTough = false;
        public int maxHPBonus = 0;
        public int attributeBonusModifier = 0;
        public int permanentWeaponDamageBonus = 0;
        public int permanentArmorClassBonus = 0;
        public List<int> upgradedAbilityIndices = new List<int>();
        /// <summary>HP when saved (-1 = full health).</summary>
        public int currentHP = -1;
        /// <summary>Knocked out and waiting to be helped up.</summary>
        public bool downed = false;
        /// <summary>Dead for good until revived (version 7, BG3 rules).</summary>
        public bool dead = false;
        /// <summary>Joined the adventure (the leader and recruited heroes).</summary>
        public bool recruited = true;
        /// <summary>Travels in the active party of three (benched heroes wait at the camp).</summary>
        public bool inParty = true;

        /// <summary>Copies a progression store into a save entry.</summary>
        public static HeroSaveData From(PlayerDataSO data, int classType)
        {
            HeroSaveData hero = new HeroSaveData { characterClass = classType };
            if (data == null) return hero;
            hero.currentLevel = data.CurrentLevel;
            hero.experience = data.Experience;
            hero.pendingLevelUps = data.PendingLevelUps;
            hero.hasTough = data.HasTough;
            hero.maxHPBonus = data.MaxHPBonus;
            hero.attributeBonusModifier = data.AttributeBonusModifier;
            hero.permanentWeaponDamageBonus = data.WeaponDamageBonus;
            hero.permanentArmorClassBonus = data.ArmorClassBonus;
            hero.upgradedAbilityIndices = new List<int>(data.UpgradedAbilityIndices);
            hero.currentHP = data.CurrentHP;
            hero.downed = data.LifeState == HeroLifeState.Downed;
            hero.dead = data.LifeState == HeroLifeState.Dead;
            return hero;
        }

        /// <summary>The saved life state of this hero.</summary>
        public HeroLifeState LifeState => dead ? HeroLifeState.Dead : downed ? HeroLifeState.Downed : HeroLifeState.Up;

        /// <summary>Writes this entry into a progression store (gold and scrap are not touched).</summary>
        public void ApplyTo(PlayerDataSO data)
        {
            if (data == null) return;
            int gold = data.Gold;
            int scrap = data.ScrapMetal;
            data.ResetData();
            data.Gold = gold;
            data.ScrapMetal = scrap;
            data.CurrentLevel = currentLevel;
            data.Experience = experience;
            data.PendingLevelUps = pendingLevelUps;
            data.HasTough = hasTough;
            data.MaxHPBonus = maxHPBonus;
            data.AttributeBonusModifier = attributeBonusModifier;
            data.WeaponDamageBonus = permanentWeaponDamageBonus;
            data.ArmorClassBonus = permanentArmorClassBonus;
            data.CurrentHP = currentHP;
            data.LifeState = LifeState;
            if (upgradedAbilityIndices != null)
            {
                foreach (int slot in upgradedAbilityIndices) data.RegisterUpgradedAbility(slot);
            }
        }
    }

    /// <summary>
    /// Save data DTO serialized to JSON and persisted in PlayerPrefs for WebGL compatibility.
    /// </summary>
    [Serializable]
    public class PlayerSaveData
    {
        /// <summary>Current save format. Version 1 saves (no field) load with defaults for new fields.</summary>
        public const int CurrentVersion = 7;

        public int saveVersion = CurrentVersion;
        public int currentLevel = 1;
        public int maxHPBonus = 0;
        public int attributeBonusModifier = 0;
        public int permanentWeaponDamageBonus = 0;
        public int permanentArmorClassBonus = 0;
        public List<int> upgradedAbilityIndices = new List<int>();
        public int gold = 0;
        public int scrapMetal = 0;
        public int rerollScrolls = 1;
        /// <summary>Chosen hero class (-1 = not recorded, e.g. version 1 saves).</summary>
        public int characterClass = -1;

        // Version 3: inventory items, quests, campaign progress and location
        public List<string> itemIds = new List<string>();
        public List<int> itemCounts = new List<int>();
        public List<string> questIds = new List<string>();
        public List<int> questStates = new List<int>();
        public List<int> questProgress = new List<int>();
        public List<string> defeatedBosses = new List<string>();
        public List<int> clearedWings = new List<int>();
        /// <summary>Zone scene the save was made in (empty = unknown).</summary>
        public string sceneName = "";
        /// <summary>One-time world rewards already taken (chests, Giant's Elixir). Missing in older v3 saves.</summary>
        public List<string> claimedRewards = new List<string>();
        /// <summary>Quests whose giver agreed to a bonus reward in dialogue. Missing in older v3 saves.</summary>
        public List<string> questBonuses = new List<string>();
        /// <summary>Adventure tallies for the ending's stats screen. Missing (0) in older v3 saves.</summary>
        public int statTurnsTaken = 0;
        public int statNaturalTwenties = 0;
        public int statDeaths = 0;

        // Version 4: hero health, where in the zone the hero stood, story flags and difficulty
        /// <summary>Hero HP when saved (-1 = full health or unknown).</summary>
        public int currentHP = -1;
        /// <summary>True when the hero's position in <see cref="sceneName"/> was recorded.</summary>
        public bool hasPosition = false;
        public float posX;
        public float posY;
        public float posZ;
        public float rotY;
        /// <summary>Dialogue bonuses and story choices (<see cref="StoryFlags"/>).</summary>
        public List<string> storyFlags = new List<string>();
        /// <summary>Adventure difficulty (<see cref="DifficultyLevel"/>; 1 = Normal for older saves).</summary>
        public int difficulty = (int)DifficultyLevel.Normal;

        // Version 5: experience points and the Tough feat (Vili, 2026-10-12)
        /// <summary>XP earned; older saves get the total their level needs.</summary>
        public int experience = 0;
        /// <summary>The Tough feat (+2 Max HP per level).</summary>
        public bool hasTough = false;

        // Version 6: the party (Vili, 2026-11-29). The version 5 hero fields above keep holding the leader, so
        // older code keeps reading them; party[leaderIndex] matches them.
        /// <summary>Every hero of the adventure, the leader included.</summary>
        public List<HeroSaveData> party = new List<HeroSaveData>();

        // Version 7 (BG3 rules, 2026-11-30): the leader's life state (0 up, 1 downed, 2 dead). Older saves: up.
        public int lifeState = 0;
        /// <summary>The leader's level-up picks still to be made (party XP, 2026-12-01). Older saves: 0.</summary>
        public int pendingLevelUps = 0;
        /// <summary>Index of the leader (the controlled hero) in <see cref="party"/>.</summary>
        public int leaderIndex = 0;

        /// <summary>The leader's entry, or null when the party list is empty.</summary>
        public HeroSaveData Leader => party != null && leaderIndex >= 0 && leaderIndex < party.Count ? party[leaderIndex] : null;
    }

    /// <summary>
    /// Persistent Save System utilizing PlayerPrefs JSON serialization.
    /// Zero file-system IO ensures complete reliability across WebGL, Windows Standalone, and Editor.
    /// Progression is stored as bonuses relative to the class baseline and applied absolutely,
    /// so saving and loading repeatedly never stacks upgrades.
    /// </summary>
    public static class SaveSystem
    {
        private const string DefaultSaveKey = "CastleOfDice_SaveData";

#if UNITY_EDITOR
        /// <summary>
        /// Editor Test Start: while set, every save and load uses this PlayerPrefs key instead of the
        /// player's real slot. Editor only; builds always use the real key.
        /// </summary>
        public static string EditorSaveKeyOverride;

        /// <summary>
        /// Test runs: the slot used whenever <see cref="EditorSaveKeyOverride"/> is empty, so code that resets the
        /// override to null (Editor Test Start's End and Boot) still never reaches the player's real save during
        /// tests. Set and cleared by the test assemblies' TestSaveIsolation fixture only.
        /// </summary>
        public static string EditorTestRunSaveKey;

        private static string SaveKey =>
            !string.IsNullOrEmpty(EditorSaveKeyOverride) ? EditorSaveKeyOverride :
            !string.IsNullOrEmpty(EditorTestRunSaveKey) ? EditorTestRunSaveKey : DefaultSaveKey;
#else
        private const string SaveKey = DefaultSaveKey;
#endif

        /// <summary>
        /// The automatic save's slot (BG3, 2026-11-30): written before every fight and on zone changes, loaded by the
        /// Game Over screen's Load Autosave. Next to the player's own save, never over it.
        /// </summary>
        public static string AutosaveKey => SaveKey + "_Autosave";

        /// <summary>The player's own save slot (Save Game, shrines).</summary>
        public static string ManualSaveKey => SaveKey;

        /// <summary>Whether an automatic save exists.</summary>
        public static bool HasAutosave => PlayerPrefs.HasKey(AutosaveKey);

        /// <summary>Raised after an automatic save was written: (reason).</summary>
        public static event Action<string> OnAutosaved;

        /// <summary>
        /// Writes the automatic save (before a fight, on entering a zone, before a scripted danger such as the
        /// Founder's Vault): the same content as Save Game, into <see cref="AutosaveKey"/>. The player's own save is
        /// not touched. Returns false when there is no hero to save.
        /// </summary>
        public static bool Autosave(string reason = null)
        {
            PlayerUnit hero = Party.Leader;
            if (hero == null) return false;
            SaveGame(PlayerDataSO.Session, hero, AutosaveKey);
            Debug.Log($"[SaveSystem] Autosaved ({(string.IsNullOrEmpty(reason) ? "no reason given" : reason)}).");
            OnAutosaved?.Invoke(reason);
            return true;
        }

        // Where to put the hero once the saved zone has loaded (Continue)
        private static bool hasPendingPosition;
        private static string pendingScene;
        private static Vector3 pendingPosition;
        private static float pendingRotationY;

        /// <summary>True while a loaded save still waits to put the hero back where they stood.</summary>
        public static bool HasPendingPosition => hasPendingPosition;

        /// <summary>
        /// Saves current hero state, inventory, and progression.
        /// </summary>
        public static void SaveGame(PlayerDataSO dataSO = null, PlayerUnit player = null)
        {
            SaveGame(dataSO, player, SaveKey);
        }

        /// <summary>Saves into the PlayerPrefs slot <paramref name="key"/> (the player's save or the autosave).</summary>
        public static void SaveGame(PlayerDataSO dataSO, PlayerUnit player, string key)
        {
            if (string.IsNullOrEmpty(key)) key = SaveKey;
            if (dataSO == null)
            {
                dataSO = PlayerUnit.ProgressionData;
            }

            // The live hero is the source of truth; refresh the data store from it first
            if (dataSO != null && player != null)
            {
                dataSO.SyncFromPlayer(player);
            }

            PlayerSaveData save = new PlayerSaveData();

            if (dataSO != null)
            {
                save.currentLevel = dataSO.CurrentLevel;
                save.experience = dataSO.Experience;
                save.pendingLevelUps = dataSO.PendingLevelUps;
                save.hasTough = dataSO.HasTough;
                save.maxHPBonus = dataSO.MaxHPBonus;
                save.attributeBonusModifier = dataSO.AttributeBonusModifier;
                save.permanentWeaponDamageBonus = dataSO.WeaponDamageBonus;
                save.permanentArmorClassBonus = dataSO.ArmorClassBonus;
                save.upgradedAbilityIndices = new List<int>(dataSO.UpgradedAbilityIndices);
                save.lifeState = (int)dataSO.LifeState;
            }
            else if (player != null)
            {
                save.currentLevel = player.Level;
                save.experience = ExperienceTable.XpForLevel(player.Level);
                save.hasTough = player.HasTough;
                save.maxHPBonus = player.MaxHPBonus;
                save.attributeBonusModifier = player.AttributeBonusModifier;
                save.permanentWeaponDamageBonus = player.WeaponDamageBonus;
                save.permanentArmorClassBonus = player.ArmorClassBonus;
                player.GetUpgradedAbilitySlots(save.upgradedAbilityIndices);
            }

            if (player != null && player.CharacterClass != null)
            {
                save.characterClass = (int)player.CharacterClass.ClassType;
            }
            else if (dataSO != null && dataSO.HeroClassType.HasValue)
            {
                // No hero in the scene (an ending screen): the leader's class from the session store
                save.characterClass = (int)dataSO.HeroClassType.Value;
            }

            if (InventoryManager.Instance != null)
            {
                save.gold = InventoryManager.Instance.CurrentGold;
                save.scrapMetal = InventoryManager.Instance.ScrapMetalCount;
                save.rerollScrolls = InventoryManager.Instance.RerollScrollCount;
                InventoryManager.Instance.CaptureItems(save.itemIds, save.itemCounts);
            }

            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.CaptureState(save.questIds, save.questStates, save.questProgress);
                QuestManager.Instance.CaptureBonuses(save.questBonuses);
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.CaptureCampaignProgress(save.defeatedBosses, save.clearedWings, save.claimedRewards);
            }

            save.sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            // Health and position: the live hero when there is one, otherwise the carried values
            if (player != null)
            {
                save.currentHP = player.IsAlive && player.CurrentHP < player.MaxHP ? player.CurrentHP : -1;

                bool exploring = GameManager.Instance == null || GameManager.Instance.CurrentMode != GamePlayMode.Combat;
                if (exploring)
                {
                    Vector3 pos = player.transform.position;
                    save.hasPosition = true;
                    save.posX = pos.x;
                    save.posY = pos.y;
                    save.posZ = pos.z;
                    save.rotY = player.transform.eulerAngles.y;
                }
            }
            else if (dataSO != null)
            {
                save.currentHP = dataSO.CurrentHP;
            }

            CaptureParty(save);

            StoryFlags.CaptureTo(save.storyFlags);
            save.difficulty = (int)DifficultySettings.Current;
            save.statTurnsTaken = AdventureStats.TurnsTaken;
            save.statNaturalTwenties = AdventureStats.NaturalTwenties;
            save.statDeaths = AdventureStats.Deaths;

            string json = JsonUtility.ToJson(save, true);
            PlayerPrefs.SetString(key, json);
            PlayerPrefs.Save();
            Debug.Log($"[SaveSystem] Game saved successfully! Level: {save.currentLevel}, Gold: {save.gold}, Scrap: {save.scrapMetal}");
        }

        /// <summary>
        /// Loads saved progression into the PlayerDataSO and applies it (absolutely) to the hero and inventory.
        /// Returns null when no save exists.
        /// </summary>
        public static PlayerSaveData LoadGame(PlayerDataSO targetSO = null, PlayerUnit targetPlayer = null)
        {
            return LoadGame(targetSO, targetPlayer, SaveKey);
        }

        /// <summary>Loads the save in PlayerPrefs slot <paramref name="key"/> (the player's save or the autosave).</summary>
        public static PlayerSaveData LoadGame(PlayerDataSO targetSO, PlayerUnit targetPlayer, string key)
        {
            PlayerSaveData save = PeekSave(key);
            if (save == null)
            {
                Debug.Log("[SaveSystem] No existing save data found.");
                return null;
            }

            if (targetSO == null)
            {
                targetSO = PlayerUnit.ProgressionData;
            }

            if (targetSO != null)
            {
                targetSO.ResetData();
                targetSO.CurrentLevel = save.currentLevel;
                targetSO.Experience = save.experience;
                targetSO.PendingLevelUps = save.pendingLevelUps;
                targetSO.HasTough = save.hasTough;
                targetSO.MaxHPBonus = save.maxHPBonus;
                targetSO.AttributeBonusModifier = save.attributeBonusModifier;
                targetSO.WeaponDamageBonus = save.permanentWeaponDamageBonus;
                targetSO.ArmorClassBonus = save.permanentArmorClassBonus;
                targetSO.Gold = save.gold;
                targetSO.ScrapMetal = save.scrapMetal;
                targetSO.CurrentHP = save.currentHP;
                targetSO.LifeState = (HeroLifeState)Mathf.Clamp(save.lifeState, 0, 2);

                foreach (int slot in save.upgradedAbilityIndices)
                {
                    targetSO.RegisterUpgradedAbility(slot);
                }

                if (targetPlayer != null)
                {
                    targetSO.ApplyToPlayer(targetPlayer);
                }
            }
            else if (targetPlayer != null)
            {
                targetPlayer.ApplyProgression(save.currentLevel, save.maxHPBonus, save.attributeBonusModifier,
                    save.permanentWeaponDamageBonus, save.permanentArmorClassBonus, save.upgradedAbilityIndices, save.hasTough);
            }

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.RestoreFromSave(save.gold, save.scrapMetal, save.rerollScrolls);
                InventoryManager.Instance.RestoreItems(save.itemIds, save.itemCounts);
            }

            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.RestoreState(save.questIds, save.questStates, save.questProgress);
                QuestManager.Instance.RestoreBonuses(save.questBonuses);
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RestoreCampaignProgress(save.defeatedBosses, save.clearedWings, save.claimedRewards);
            }

            RestoreCompanions(save);

            AdventureStats.Restore(save.statTurnsTaken, save.statNaturalTwenties, save.statDeaths);
            StoryFlags.Restore(save.storyFlags);
            DifficultySettings.Restore(save.difficulty);

            hasPendingPosition = save.hasPosition && !string.IsNullOrEmpty(save.sceneName);
            pendingScene = save.sceneName;
            pendingPosition = new Vector3(save.posX, save.posY, save.posZ);
            pendingRotationY = save.rotY;

            Debug.Log($"[SaveSystem] Game loaded successfully! Level: {save.currentLevel}");
            return save;
        }

        /// <summary>
        /// Reads and migrates the stored save without applying it. Returns null if none exists or it is corrupt.
        /// </summary>
        public static PlayerSaveData PeekSave()
        {
            return PeekSave(SaveKey);
        }

        /// <summary>Reads and migrates the save in slot <paramref name="key"/> without applying it.</summary>
        public static PlayerSaveData PeekSave(string key)
        {
            if (string.IsNullOrEmpty(key)) key = SaveKey;
            if (!PlayerPrefs.HasKey(key)) return null;

            string json = PlayerPrefs.GetString(key);
            if (string.IsNullOrEmpty(json)) return null;

            PlayerSaveData save;
            try
            {
                save = JsonUtility.FromJson<PlayerSaveData>(json);
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"[SaveSystem] Save data is corrupt and was ignored: {e.Message}");
                return null;
            }
            if (save == null) return null;

            if (save.saveVersion < 2 || json.IndexOf("\"saveVersion\"", StringComparison.Ordinal) < 0)
            {
                // Version 1 saves predate the reroll scroll / class fields
                save.saveVersion = 1;
                save.rerollScrolls = Mathf.Max(save.rerollScrolls, 1);
                save.characterClass = -1;
            }

            // Version 1-2 saves have no v3 lists; JsonUtility leaves them null or empty
            if (save.itemIds == null) save.itemIds = new List<string>();
            if (save.itemCounts == null) save.itemCounts = new List<int>();
            if (save.questIds == null) save.questIds = new List<string>();
            if (save.questStates == null) save.questStates = new List<int>();
            if (save.questProgress == null) save.questProgress = new List<int>();
            if (save.defeatedBosses == null) save.defeatedBosses = new List<string>();
            if (save.clearedWings == null) save.clearedWings = new List<int>();
            if (save.sceneName == null) save.sceneName = "";
            if (save.claimedRewards == null) save.claimedRewards = new List<string>();
            if (save.questBonuses == null) save.questBonuses = new List<string>();

            // Version 1-3 saves: full health, no position, no flags, Normal difficulty
            if (save.storyFlags == null) save.storyFlags = new List<string>();
            if (json.IndexOf("\"difficulty\"", StringComparison.Ordinal) < 0) save.difficulty = (int)DifficultyLevel.Normal;
            if (json.IndexOf("\"currentHP\"", StringComparison.Ordinal) < 0) save.currentHP = -1;

            // Version 1-4 saves levelled by milestones: they start with the XP their level needs
            if (json.IndexOf("\"experience\"", StringComparison.Ordinal) < 0)
            {
                save.experience = ExperienceTable.XpForLevel(save.currentLevel);
            }
            save.experience = Mathf.Max(save.experience, ExperienceTable.XpForLevel(save.currentLevel));

            MigrateParty(save);

            return save;
        }

        /// <summary>The three heroes the adventure starts with.</summary>
        private static readonly CharacterClassType[] OriginalHeroes =
        {
            CharacterClassType.Warrior, CharacterClassType.Mage, CharacterClassType.Rogue
        };

        /// <summary>The party of an adventure begun as the pirate (same as PartySpawner.PirateCrew).</summary>
        private static readonly CharacterClassType[] PirateCrew =
        {
            CharacterClassType.Pirate, CharacterClassType.Warrior, CharacterClassType.Mage
        };

        /// <summary>
        /// Version 1-5 saves hold one hero. In version 6 that hero leads the party and the other two original heroes
        /// join at the same level and XP. Baldur's upgrades, the class quest's +1 damage, picked level-up bonuses and
        /// the HP carried belong to the original hero only. Also repairs a damaged party list.
        /// </summary>
        public static void MigrateParty(PlayerSaveData save)
        {
            if (save == null) return;
            if (save.party == null) save.party = new List<HeroSaveData>();
            for (int i = save.party.Count - 1; i >= 0; i--)
            {
                if (save.party[i] == null) save.party.RemoveAt(i);
            }

            if (save.party.Count == 0)
            {
                save.party.Add(LeaderEntryFromRoot(save));
                save.leaderIndex = 0;

                // Captain Bram's adventure: his crew is Sir Roland and Elisa (2026-11-30)
                CharacterClassType[] members = save.characterClass == (int)CharacterClassType.Pirate ? PirateCrew : OriginalHeroes;
                if (save.characterClass >= 0 && System.Array.IndexOf(members, (CharacterClassType)save.characterClass) >= 0)
                {
                    for (int i = 0; i < members.Length; i++)
                    {
                        if ((int)members[i] == save.characterClass) continue;
                        save.party.Add(new HeroSaveData
                        {
                            characterClass = (int)members[i],
                            currentLevel = save.currentLevel,
                            experience = save.experience,
                        });
                    }
                }
            }

            if (save.leaderIndex < 0 || save.leaderIndex >= save.party.Count) save.leaderIndex = 0;

            foreach (HeroSaveData hero in save.party)
            {
                if (hero.upgradedAbilityIndices == null) hero.upgradedAbilityIndices = new List<int>();
                hero.currentLevel = Mathf.Clamp(hero.currentLevel, 1, PlayerUnit.MaxLevel);
                hero.experience = Mathf.Max(hero.experience, ExperienceTable.XpForLevel(hero.currentLevel));
            }
        }

        private static HeroSaveData LeaderEntryFromRoot(PlayerSaveData save)
        {
            return new HeroSaveData
            {
                characterClass = save.characterClass,
                currentLevel = save.currentLevel,
                experience = save.experience,
                pendingLevelUps = save.pendingLevelUps,
                hasTough = save.hasTough,
                maxHPBonus = save.maxHPBonus,
                attributeBonusModifier = save.attributeBonusModifier,
                permanentWeaponDamageBonus = save.permanentWeaponDamageBonus,
                permanentArmorClassBonus = save.permanentArmorClassBonus,
                upgradedAbilityIndices = new List<int>(save.upgradedAbilityIndices ?? new List<int>()),
                currentHP = save.currentHP,
                downed = save.lifeState == (int)HeroLifeState.Downed,
                dead = save.lifeState == (int)HeroLifeState.Dead,
            };
        }

        /// <summary>Writes the leader (from the root fields) and every companion store into the party list.</summary>
        private static void CaptureParty(PlayerSaveData save)
        {
            save.party.Clear();
            save.party.Add(LeaderEntryFromRoot(save));
            save.leaderIndex = 0;

            List<PlayerDataSO> companions = new List<PlayerDataSO>(4);
            PlayerDataSO.GetCompanionData(companions);
            foreach (PlayerDataSO companion in companions)
            {
                CharacterClassType? type = companion.HeroClassType;
                if (!type.HasValue || (int)type.Value == save.characterClass) continue;
                save.party.Add(HeroSaveData.From(companion, (int)type.Value));
            }
        }

        /// <summary>Fills the companion stores from every party entry except the leader's.</summary>
        private static void RestoreCompanions(PlayerSaveData save)
        {
            PlayerDataSO.ClearCompanionData();
            if (save.party == null) return;
            for (int i = 0; i < save.party.Count; i++)
            {
                HeroSaveData hero = save.party[i];
                if (i == save.leaderIndex || hero == null || hero.characterClass < 0) continue;
                if (hero.characterClass == save.characterClass) continue;
                hero.ApplyTo(PlayerDataSO.CompanionData((CharacterClassType)hero.characterClass));
            }
        }

        /// <summary>
        /// Puts the hero back where the loaded save was made, once that zone is the active scene.
        /// Returns true when the hero was moved. Called by Continue (same zone) and by SceneLoader.
        /// </summary>
        public static bool ApplyPendingPosition(string activeSceneName)
        {
            if (!hasPendingPosition || activeSceneName != pendingScene) return false;
            hasPendingPosition = false;

            Quaternion rotation = Quaternion.Euler(0f, pendingRotationY, 0f);
            World.PlayerExplorationMovement movement = Party.LeaderMovement;
            if (movement != null)
            {
                movement.TeleportTo(pendingPosition, rotation);
            }
            else
            {
                PlayerUnit hero = Party.Leader;
                if (hero == null) return false;

                CharacterController cc = hero.GetComponent<CharacterController>();
                bool ccWasEnabled = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                hero.transform.SetPositionAndRotation(pendingPosition, rotation);
                Physics.SyncTransforms();
                if (cc != null && ccWasEnabled) cc.enabled = true;
            }

            World.CameraFollow cam = UnityEngine.Object.FindAnyObjectByType<World.CameraFollow>();
            if (cam != null) cam.SnapToTarget();
            Debug.Log($"[SaveSystem] Hero returned to the saved spot {pendingPosition} in '{activeSceneName}'.");
            return true;
        }

        /// <summary>Forgets a waiting saved position (new adventure, tests).</summary>
        public static void ClearPendingPosition()
        {
            hasPendingPosition = false;
        }

        /// <summary>
        /// Returns true if valid save data exists in PlayerPrefs.
        /// </summary>
        public static bool HasSavedGame()
        {
            return PlayerPrefs.HasKey(SaveKey);
        }

        /// <summary>
        /// Clears saved game data from PlayerPrefs.
        /// </summary>
        public static void ClearSave()
        {
            hasPendingPosition = false;
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey(AutosaveKey);
            PlayerPrefs.Save();
            Debug.Log("[SaveSystem] Save data cleared.");
        }
    }
}
