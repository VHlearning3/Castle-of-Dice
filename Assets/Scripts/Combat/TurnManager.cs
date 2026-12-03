using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Central Turn-Based State Machine managing combat progression.
    /// Orchestrates turn transitions between PlayerTurn, EnemyTurn, ResolveAbilities, Victory, and Defeat.
    /// Coordinates initiative queues, AI execution delays, and win/loss evaluations.
    /// </summary>
    public class TurnManager : MonoBehaviour
    {
        #region Singleton

        public static TurnManager Instance { get; private set; }

        /// <summary>
        /// Returns the scene's TurnManager, creating the combat systems (TurnManager + AbilityExecutor)
        /// on demand. The zone scenes do not ship these components, so without this no encounter
        /// could ever start combat.
        /// </summary>
        public static TurnManager EnsureInstance()
        {
            if (Instance == null)
            {
                TurnManager existing = FindAnyObjectByType<TurnManager>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject systems = new GameObject("CombatSystems");
                    systems.AddComponent<TurnManager>(); // Awake registers Instance
                }
            }

            if (AbilityExecutor.Instance == null && FindAnyObjectByType<AbilityExecutor>() == null && Instance != null)
            {
                Instance.gameObject.AddComponent<AbilityExecutor>();
            }

            return Instance;
        }

        #endregion

        #region Serialized Fields

        [Header("State & Settings")]
        [SerializeField] private TurnState currentState = TurnState.PlayerTurn;
        [SerializeField] private float enemyTurnDelay = 0.6f;
        [Tooltip("If true, automatically discovers living units and starts combat immediately upon scene start. Keep false for exploration zones such as StartVillage.")]
        [SerializeField] private bool autoStartCombatOnStart = false;

        [Header("Combat Victory Loot")]
        [Tooltip("Minimum scrap metal dropped upon combat victory (MasterSpec §5.4).")]
        [Range(1, 20)]
        [SerializeField] private int minVictoryScrapDrop = 2;

        [Tooltip("Maximum scrap metal dropped upon combat victory (MasterSpec §5.4).")]
        [Range(1, 50)]
        [SerializeField] private int maxVictoryScrapDrop = 10;

        #endregion

        #region Private State

        private readonly List<CombatUnit> activeUnits = new List<CombatUnit>();
        private int currentUnitIndex = -1;
        private CombatUnit currentActiveUnit;
        private int turnCounter = 0;
        private bool isCombatActive = false;

        // Bumped whenever a fight starts or ends, so a delayed turn of a finished fight (Try Again pressed
        // while the last enemy turn was still waiting) can tell it is stale and never ends a turn of the next one
        private int combatGeneration;

        /// <summary>Changes every time a fight starts or ends.</summary>
        public int CombatGeneration => combatGeneration;
        private bool awardScrapOnVictory = true;

        #endregion

        #region Public Properties

        /// <summary>Current active combat state machine phase.</summary>
        public TurnState CurrentState => currentState;

        /// <summary>Current unit whose turn is actively being processed.</summary>
        public CombatUnit CurrentActiveUnit => currentActiveUnit;

        /// <summary>All enrolled combatants participating in this battle.</summary>
        public IReadOnlyList<CombatUnit> ActiveUnits => activeUnits;

        /// <summary>Round number of the ongoing battle.</summary>
        public int TurnCounter => turnCounter;

        /// <summary>Whether combat is currently in progress.</summary>
        public bool IsCombatActive => isCombatActive;

        /// <summary>False for the running (or last) fight when it pays no scrap, e.g. a village brawl.</summary>
        public bool AwardsVictoryScrap => awardScrapOnVictory;

        #endregion

        #region Events

        /// <summary>Fired when the combat state changes (PlayerTurn, EnemyTurn, Victory, Defeat).</summary>
        public static event Action<TurnState> OnTurnStateChanged;

        /// <summary>Fired when a specific unit begins its turn.</summary>
        public static event Action<CombatUnit> OnUnitTurnStarted;

        /// <summary>Fired when combat concludes: true for Victory, false for Defeat.</summary>
        public static event Action<bool> OnCombatEnded;

        /// <summary>Fired upon combat victory when scrap metal is awarded: (scrapAmount).</summary>
        public static event Action<int> OnCombatVictoryScrapAwarded;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            // Auto-enroll scene units only if explicitly enabled (e.g. standalone combat test scenes)
            if (autoStartCombatOnStart && !isCombatActive)
            {
                AutoEnrollSceneUnits();
            }
            else if (!isCombatActive)
            {
                if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration)
                {
                    GameManager.Instance.SetMode(GamePlayMode.Exploration);
                }
            }
        }

        private void OnDestroy()
        {
            UnsubscribeFromUnitDeaths();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        #endregion

        #region Combat Initialization

        /// <summary>
        /// Whether a real fight writes the automatic save first (on by default; tests that do not want a save turn
        /// it off).
        /// </summary>
        public static bool AutosaveBeforeFights { get; set; } = true;

        /// <summary>
        /// Automatically discovers all living PlayerUnit and EnemyUnit components in the scene.
        /// Starts combat only if both living players and enemies exist; otherwise keeps exploration mode active.
        /// </summary>
        public void AutoEnrollSceneUnits()
        {
            List<PlayerUnit> players = new List<PlayerUnit>(FindObjectsByType<PlayerUnit>(FindObjectsSortMode.None));
            List<EnemyUnit> enemies = new List<EnemyUnit>(FindObjectsByType<EnemyUnit>(FindObjectsSortMode.None));

            // Prune dead, uninitialized, or inactive units
            // Companions sit fights out until the whole party fights (party phase 4)
            players.RemoveAll(p => p == null || !p.IsAlive || !p.gameObject.activeInHierarchy || p.IsCompanion);
            enemies.RemoveAll(e => e == null || !e.IsAlive || !e.gameObject.activeInHierarchy);

            if (players.Count > 0 && enemies.Count > 0)
            {
                // Solo Hero pacing: Limit regular encounters to 1 elite or max 2 weaker enemies
                if (players.Count == 1 && enemies.Count > 2)
                {
                    bool hasBoss = enemies.Exists(e => e is Bosses.CursedCommanderBoss ||
                                                       e is Bosses.ShadowMageMalakorBoss ||
                                                       e is Bosses.GargoyleKingBoss ||
                                                       (e.name.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0));
                    if (!hasBoss)
                    {
                        bool hasElite = enemies.Exists(e => e.MaxHP >= 25 || e.AttackDamage >= 5);
                        int maxAllowed = hasElite ? 1 : 2;

                        PlayerUnit p = players[0];
                        enemies.Sort((a, b) => Vector3.Distance(a.transform.position, p.transform.position)
                            .CompareTo(Vector3.Distance(b.transform.position, p.transform.position)));

                        for (int i = maxAllowed; i < enemies.Count; i++)
                        {
                            enemies[i].gameObject.SetActive(false);
                        }
                        enemies.RemoveRange(maxAllowed, enemies.Count - maxAllowed);
                    }
                }

                List<CombatUnit> allUnits = new List<CombatUnit>();
                allUnits.AddRange(players);
                allUnits.AddRange(enemies);
                StartCombat(allUnits);
            }
            else
            {
                isCombatActive = false;
                GridManager.Instance?.ClearAllHighlights();
                GameManager.Instance?.SetMode(GamePlayMode.Exploration);
                Debug.Log("[TurnManager] Safe area detected (no living active enemies found in scene). Safe exploration mode active.");
            }
        }

        /// <summary>
        /// Starts combat by auto-enrolling all living players and enemies in the scene.
        /// </summary>
        public void StartCombat()
        {
            AutoEnrollSceneUnits();
        }

        /// <summary>
        /// Starts combat for a specific room encounter.
        /// </summary>
        public void StartCombatEncounter(PlayerUnit player, string location = "", string bossId = "")
        {
            StartCombat();
        }

        /// <summary>
        /// Concludes combat cleanly and resets highlights and game play mode.
        /// </summary>
        public void EndCombat(bool isVictory)
        {
            // Combat may already have been concluded by CheckCombatEndConditions (e.g. the Defeat modal
            // calling EndCombat(false) afterwards). Only restore exploration mode in that case so the
            // Victory/Defeat events, loot and modals do not fire twice.
            if (isCombatActive)
            {
                ConcludeCombat(isVictory);
            }
            GameManager.Instance?.SetMode(GamePlayMode.Exploration);
        }

        /// <summary>
        /// Adds a unit (e.g. a boss summon) to the running battle without restarting the turn order.
        /// The new unit acts when the queue reaches it.
        /// </summary>
        public void AddCombatant(CombatUnit unit)
        {
            if (!isCombatActive || unit == null || !unit.IsAlive || activeUnits.Contains(unit)) return;

            EnsureEnemyInitialized(unit);
            activeUnits.Add(unit);
            unit.OnUnitDied += HandleUnitDied;
            Debug.Log($"[TurnManager] {unit.UnitName} joined the battle.");
        }

        /// <summary>
        /// An enemy shown only as its fight begins (a mimic in its chest, the King, the Mirror Twin) has not run its
        /// own Start yet: set its name and stats now, before initiative and the turn banner use them.
        /// </summary>
        private static void EnsureEnemyInitialized(CombatUnit unit)
        {
            if (unit is EnemyUnit) unit.EnsureInitialized();
        }

        /// <summary>
        /// Initializes the combat state machine with a specified list of combatants.
        /// </summary>
        /// <param name="units">Combatants enrolled in this battle.</param>
        /// <param name="awardVictoryScrap">False for fights that pay no scrap on victory (e.g. a repeatable village brawl).</param>
        public void StartCombat(List<CombatUnit> units, bool awardVictoryScrap = true)
        {
            // BG3 (2026-11-30): an automatic save just before every real fight, so Game Over's Load Autosave starts
            // the fight again with the health the party walked in with. A village brawl is no danger and saves nothing.
            if (awardVictoryScrap && AutosaveBeforeFights && !isCombatActive && Application.isPlaying)
            {
                SaveSystem.Autosave("before a fight");
            }

            UnsubscribeFromUnitDeaths();
            activeUnits.Clear();
            foreach (var unit in units)
            {
                if (unit != null && unit.IsAlive && !activeUnits.Contains(unit))
                {
                    EnsureEnemyInitialized(unit);
                    activeUnits.Add(unit);
                    unit.OnUnitDied += HandleUnitDied;
                }
            }

            if (activeUnits.Count == 0)
            {
                Debug.LogWarning("[TurnManager] Cannot start combat: No active combat units provided.");
                return;
            }

            // A new fight starts a fresh combat log
            CombatUIController.Instance?.ClearLog();

            // Turn order (critical review B7): everyone rolls initiative, d20 + DEX, so an enemy can strike first
            RollInitiative();

            // Ensure tactical grid is generated around combatants if no tiles exist
            if (GridManager.Instance != null && GridManager.Instance.Tiles.Count == 0 && activeUnits.Count > 0)
            {
                Vector3 combatCenter = Vector3.zero;
                foreach (var u in activeUnits) combatCenter += u.transform.position;
                combatCenter /= activeUnits.Count;

                GridManager.Instance.GenerateGridAt(combatCenter, 12, 12, 1.6f);
                Debug.Log($"[TurnManager] Auto-generated 12x12 combat grid around combatants centered at {combatCenter}.");

                foreach (var u in activeUnits)
                {
                    if (u != null && GridManager.Instance != null && Mathf.Abs(u.transform.position.y - GridManager.Instance.transform.position.y) <= 3.5f)
                    {
                        Vector2Int pos = GridManager.Instance.GetGridPosition(u.transform.position);
                        GridTile tile = GridManager.Instance.GetTileAt(pos);
                        if (tile != null)
                        {
                            u.MoveToTile(tile);
                        }
                    }
                }
            }

            isCombatActive = true;
            combatGeneration++;
            awardScrapOnVictory = awardVictoryScrap;
            turnCounter = 0; // becomes 1 when the first unit in the queue starts its turn
            currentUnitIndex = -1;

            // Ensure all units are synchronized to their grid positions if on the same floor
            foreach (var u in activeUnits)
            {
                if (u != null)
                {
                    if (GridManager.Instance != null && Mathf.Abs(u.transform.position.y - GridManager.Instance.transform.position.y) <= 3.5f)
                    {
                        u.EnsureTilePosition();
                    }
                    if (u is PlayerUnit p)
                    {
                        p.ResetForNewFight();
                        p.ResetCooldowns();
                    }
                }
            }

            // Easy difficulty's free reroll comes back every fight
            DifficultySettings.OnCombatStarted();

            // A real fight gets an explosive barrel on the grid (B6); village brawls stay plain
            if (awardVictoryScrap)
            {
                CombatTerrain.PrepareBattlefield(GridManager.Instance, activeUnits);
            }

            // Poison Vials and Pip's scrolls are no longer used up automatically: the hero picks them from the
            // combat item buttons when they want (Vili, 2026-10-06)

            // Who is caught off guard this fight (sneaking up on enemies, or walking into an ambush)
            unitsThatTookATurn.Clear();
            surprisedUnits.Clear();
            for (int i = 0; i < pendingSurprised.Count; i++)
            {
                if (pendingSurprised[i] != null && activeUnits.Contains(pendingSurprised[i])) surprisedUnits.Add(pendingSurprised[i]);
            }
            pendingSurprised.Clear();
            if (!string.IsNullOrEmpty(pendingAwarenessMessage))
            {
                Debug.Log("[TurnManager] " + pendingAwarenessMessage);
                CombatUIController.Instance?.LogCombatMessage(pendingAwarenessMessage);
            }
            pendingAwarenessMessage = null;

            // Ensure CombatUIController is awake and active
            CombatUIController.Instance?.EnsureActiveAndReady(true);

            Debug.Log($"[TurnManager] Combat initiated with {activeUnits.Count} combatants.");
            NextTurn();
        }

        /// <summary>Last initiative totals, by unit (shown in the combat log).</summary>
        private readonly Dictionary<CombatUnit, int> initiativeRolls = new Dictionary<CombatUnit, int>();

        #region Surprise

        // Units that lose their first turn in the next fight / the running fight (Vili, 2026-10-06)
        private readonly List<CombatUnit> pendingSurprised = new List<CombatUnit>(4);
        private readonly List<CombatUnit> surprisedUnits = new List<CombatUnit>(4);
        private string pendingAwarenessMessage;

        /// <summary>
        /// Marks units that will be surprised in the next <see cref="StartCombat(List{CombatUnit}, bool)"/>: they
        /// lose their turn in the first round.
        /// </summary>
        public void SetSurprisedForNextFight(IEnumerable<CombatUnit> units, string message = null)
        {
            pendingSurprised.Clear();
            pendingAwarenessMessage = message;
            if (units == null) return;
            foreach (CombatUnit unit in units)
            {
                if (unit != null && !pendingSurprised.Contains(unit)) pendingSurprised.Add(unit);
            }
        }

        /// <summary>Whether <paramref name="unit"/> is still surprised (it has not had its first turn yet).</summary>
        public bool IsSurprised(CombatUnit unit) => unit != null && surprisedUnits.Contains(unit);

        // Units whose turn has come round at least once this fight (Assassinate)
        private readonly HashSet<CombatUnit> unitsThatTookATurn = new HashSet<CombatUnit>();

        /// <summary>Whether <paramref name="unit"/> has had a turn in this fight (a surprised unit's lost turn counts).</summary>
        public bool HasTakenTurn(CombatUnit unit) => unit != null && unitsThatTookATurn.Contains(unit);

        #endregion

        /// <summary>Initiative total a unit rolled for the running fight (0 when not rolled).</summary>
        public int GetInitiative(CombatUnit unit)
        {
            return unit != null && initiativeRolls.TryGetValue(unit, out int total) ? total : 0;
        }

        /// <summary>Initiative modifier: the hero's DEX, an enemy's own initiative bonus.</summary>
        public static int GetInitiativeBonus(CombatUnit unit)
        {
            if (unit is PlayerUnit hero) return HeroAttributes.GetModifier(hero, HeroAttribute.Dexterity);
            if (unit is EnemyUnit enemy) return enemy.InitiativeBonus;
            return 0;
        }

        private void RollInitiative()
        {
            initiativeRolls.Clear();
            for (int i = 0; i < activeUnits.Count; i++)
            {
                CombatUnit unit = activeUnits[i];
                initiativeRolls[unit] = DiceSystem.RollDice(20) + GetInitiativeBonus(unit);
            }

            // Highest first; the hero wins ties
            activeUnits.Sort((a, b) =>
            {
                int byRoll = initiativeRolls[b].CompareTo(initiativeRolls[a]);
                if (byRoll != 0) return byRoll;
                if (a is PlayerUnit && b is not PlayerUnit) return -1;
                if (b is PlayerUnit && a is not PlayerUnit) return 1;
                return 0;
            });

            if (CombatUIController.Instance != null)
            {
                System.Text.StringBuilder order = new System.Text.StringBuilder("Initiative: ");
                for (int i = 0; i < activeUnits.Count; i++)
                {
                    if (i > 0) order.Append(", ");
                    order.Append(activeUnits[i].UnitName).Append(' ').Append(initiativeRolls[activeUnits[i]]);
                }
                CombatUIController.Instance.LogCombatMessage(order.ToString());
            }
        }

        #endregion

        #region Turn Progression

        /// <summary>
        /// Advances to the next living combatant in the turn queue.
        /// </summary>
        public void NextTurn()
        {
            if (CheckCombatEndConditions()) return;

            // Find next living unit
            int searchCount = 0;
            do
            {
                currentUnitIndex = (currentUnitIndex + 1) % activeUnits.Count;
                if (currentUnitIndex == 0)
                {
                    turnCounter++;

                    // Flames and ice burn out round by round
                    if (turnCounter > 1)
                    {
                        GridManager.Instance?.TickTerrain();
                    }
                }

                currentActiveUnit = activeUnits[currentUnitIndex];
                searchCount++;

                // A downed hero's turn is a death save (BG3); a natural 20 gets them up to take the turn
                if (currentActiveUnit is PlayerUnit downedHero && downedHero != null && downedHero.IsDowned)
                {
                    downedHero.RollDeathSave();
                }
            } while ((currentActiveUnit == null || !currentActiveUnit.IsAlive) && searchCount <= activeUnits.Count * 2);

            if (currentActiveUnit == null || !currentActiveUnit.IsAlive)
            {
                CheckCombatEndConditions();
                return;
            }

            StartTurnForActiveUnit();
        }

        private void StartTurnForActiveUnit()
        {
            Debug.Log($"[TurnManager] Round {turnCounter} - Starting turn for: {currentActiveUnit.UnitName}");
            unitsThatTookATurn.Add(currentActiveUnit);
            OnUnitTurnStarted?.Invoke(currentActiveUnit);
            // a listener may have ended the fight (the marsh: Casimir's bats scatter the cult as a round begins)
            if (!isCombatActive) return;

            // 1. Process turn start status effects (e.g. Poison d6 damage ticks) and the ground underfoot
            currentActiveUnit.StatusEffects?.ProcessTurnStartEffects();
            CombatTerrain.ApplyTurnStart(currentActiveUnit, GridManager.Instance);

            // Verify unit survived turn start effects
            if (!currentActiveUnit.IsAlive)
            {
                if (!CheckCombatEndConditions())
                {
                    NextTurn();
                }
                return;
            }

            // A surprised unit loses its first turn (D&D surprise, Vili 2026-10-06)
            if (surprisedUnits.Remove(currentActiveUnit))
            {
                SkipSurprisedTurn(currentActiveUnit);
                return;
            }

            // Asleep (Mother Hollow's Sleep Gaze): the turn is lost unless a blow woke the sleeper first
            if (currentActiveUnit.StatusEffects != null && currentActiveUnit.StatusEffects.HasEffect(StatusEffectType.Asleep))
            {
                SkipSurprisedTurn(currentActiveUnit, $"{currentActiveUnit.UnitName} is fast asleep and loses this turn!", "ASLEEP!");
                return;
            }

            // 2. Dispatch turn state based on unit type
            if (currentActiveUnit is PlayerUnit player)
            {
                CombatUIController.Instance?.EnsureActiveAndReady(true);
                player.EnsureTilePosition();
                player.BeginOwnTurn();
                player.TickCooldowns();
                SetTurnState(TurnState.PlayerTurn);

                // Highlight valid movement cells
                HighlightPlayerReachableTiles(player);
            }
            else if (currentActiveUnit is EnemyUnit enemy)
            {
                SetTurnState(TurnState.EnemyTurn);
                GridManager.Instance?.ClearAllHighlights();

                StartCoroutine(ExecuteEnemyTurnDelayed(enemy, combatGeneration));
            }
        }

        private void SkipSurprisedTurn(CombatUnit unit, string customMessage = null, string floatingText = "SURPRISED!")
        {
            string message = customMessage ?? (unit is PlayerUnit
                ? $"{unit.UnitName} is caught off guard by the ambush and loses this turn!"
                : $"{unit.UnitName} is caught off guard and loses this turn!");
            Debug.Log("[TurnManager] " + message);
            CombatUIController.Instance?.LogCombatMessage(message);
            if (Application.isPlaying)
            {
                World.FloatingCombatText.Instance?.ShowText(unit.transform.position + Vector3.up * 2.2f, floatingText, new Color(1f, 0.85f, 0.45f));
            }

            if (unit is PlayerUnit hero) hero.BeginOwnTurn();
            SetTurnState(TurnState.ResolveAbilities);
            GridManager.Instance?.ClearAllHighlights();

            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(EndSurprisedTurnLater(combatGeneration));
            else EndActiveUnitTurn();
        }

        private IEnumerator EndSurprisedTurnLater(int generation)
        {
            yield return new WaitForSeconds(enemyTurnDelay + 0.6f);
            if (IsCurrentFight(generation)) EndActiveUnitTurn();
        }

        /// <summary>Whether a delayed turn started in fight <paramref name="generation"/> may still act.</summary>
        private bool IsCurrentFight(int generation) => isCombatActive && generation == combatGeneration;

        private IEnumerator ExecuteEnemyTurnDelayed(EnemyUnit enemy, int generation)
        {
            yield return new WaitForSeconds(enemyTurnDelay);

            // Let a hero who ended the turn mid-walk finish walking first
            while (IsAnyUnitWalking()) yield return null;
            if (!IsCurrentFight(generation)) yield break;

            if (enemy != null && enemy.IsAlive)
            {
                enemy.ExecuteTurnAction(GridManager.Instance, AbilityExecutor.Instance);

                // The enemy walks tile by tile and attacks when it arrives
                while (enemy != null && enemy.IsWalking) yield return null;
            }

            // A hero's saving throw against this enemy may wait on the Rune of Reroll choice
            while (RerollableRoll.IsAwaitingDecision) yield return null;

            yield return new WaitForSeconds(0.3f);

            // The fight may have ended (and a retry begun) while this turn was waiting
            if (!IsCurrentFight(generation)) yield break;

            // Conclude enemy turn
            EndActiveUnitTurn();
        }

        private bool IsAnyUnitWalking()
        {
            for (int i = 0; i < activeUnits.Count; i++)
            {
                CombatUnit unit = activeUnits[i];
                if (unit != null && unit.IsWalking) return true;
            }
            return false;
        }

        /// <summary>
        /// Public API invoked by the player via "End Turn" button or upon exhausting actions.
        /// </summary>
        public void EndPlayerTurn()
        {
            if (currentState != TurnState.PlayerTurn)
            {
                Debug.Log("[TurnManager] Cannot end player turn: Not currently in PlayerTurn state.");
                return;
            }

            // The hit roll waits on the Rune of Reroll choice; the turn ends once it is made
            if (RerollableRoll.IsAwaitingDecision)
            {
                Debug.Log("[TurnManager] Cannot end player turn while the reroll choice is open.");
                return;
            }

            GridManager.Instance?.ClearAllHighlights();
            EndActiveUnitTurn();
        }

        private void EndActiveUnitTurn()
        {
            // Process end of turn status effect countdowns
            currentActiveUnit?.StatusEffects?.ProcessTurnEndEffects();

            if (!CheckCombatEndConditions())
            {
                NextTurn();
            }
        }

        #endregion

        #region Victory & Defeat Checks

        /// <summary>
        /// Evaluates battlefield state for victory (all enemies defeated) or defeat (all players defeated).
        /// </summary>
        /// <returns>True if combat ended, false if battle continues.</returns>
        public bool CheckCombatEndConditions()
        {
            if (!isCombatActive) return true;

            int livingPlayers = 0;
            int livingEnemies = 0;

            foreach (var unit in activeUnits)
            {
                if (unit != null && unit.IsAlive)
                {
                    if (unit is PlayerUnit) livingPlayers++;
                    else if (unit is EnemyUnit) livingEnemies++;
                }
            }

            if (livingPlayers == 0)
            {
                Debug.Log("[TurnManager] DEFEAT! All party members have fallen.");
                ConcludeCombat(false);
                return true;
            }

            if (livingEnemies == 0)
            {
                // A reinforcement wave still on its way keeps the fight going (World.EncounterWaves brings it in at once)
                if (AnyVictoryHold()) return false;
                Debug.Log("[TurnManager] VICTORY! All enemies have been vanquished.");
                ConcludeCombat(true);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks asked when the last enemy on the field falls: while one of them returns true (a wave of
        /// reinforcements has not arrived yet) the fight is not won.
        /// </summary>
        public static readonly List<Func<bool>> VictoryHolds = new List<Func<bool>>();

        private static bool AnyVictoryHold()
        {
            for (int i = 0; i < VictoryHolds.Count; i++)
            {
                if (VictoryHolds[i] != null && VictoryHolds[i]()) return true;
            }
            return false;
        }

        private void ConcludeCombat(bool isVictory)
        {
            isCombatActive = false;
            combatGeneration++;
            UnsubscribeFromUnitDeaths();
            SetTurnState(isVictory ? TurnState.Victory : TurnState.Defeat);
            GridManager.Instance?.ClearAllHighlights();
            CombatTerrain.Cleanup(GridManager.Instance);
            foreach (var unit in activeUnits)
            {
                if (unit == null) continue;
                if (unit is PlayerUnit hero)
                {
                    hero.ClearPoisonCoating();
                    hero.ResetCooldowns();
                }

                // Combat buffs and debuffs (and their auras) end with the fight
                unit.StatusEffects?.ClearAllEffects();
            }
            if (isVictory)
            {
                // BG3 (2026-11-30): a hero downed in a won fight stays down, stable, until an ally helps them up
                foreach (var unit in activeUnits)
                {
                    if (unit is PlayerUnit downed && downed != null && downed.IsDowned) downed.Stabilize();
                }

                if (awardScrapOnVictory)
                {
                    AwardCombatVictoryScrap();
                }
                foreach (var unit in activeUnits)
                {
                    if (unit is PlayerUnit player && player.IsAlive && player.UnitAnimator != null)
                    {
                        player.UnitAnimator.SetTrigger("Victory");
                    }
                }
            }
            OnCombatEnded?.Invoke(isVictory);
        }

        /// <summary>
        /// Resolves victory/defeat the moment a combatant falls, instead of waiting for End Turn.
        /// </summary>
        private void HandleUnitDied(CombatUnit unit)
        {
            if (unit != null)
            {
                unit.OnUnitDied -= HandleUnitDied;
            }

            if (isCombatActive)
            {
                // Party (2026-11-29): a hero who falls on their own turn (a free attack, burning ground) while friends
                // fight on hands the turn over instead of leaving the bar waiting on them
                if (!CheckCombatEndConditions() && ReferenceEquals(unit, currentActiveUnit)
                    && unit is PlayerUnit && currentState == TurnState.PlayerTurn)
                {
                    GridManager.Instance?.ClearAllHighlights();
                    EndActiveUnitTurn();
                }
            }
        }

        /// <summary>
        /// Listens again for <paramref name="unit"/> falling (a downed hero who got back up can fall again).
        /// </summary>
        public void WatchForDeath(CombatUnit unit)
        {
            if (unit == null || !isCombatActive || !activeUnits.Contains(unit)) return;
            unit.OnUnitDied -= HandleUnitDied;
            unit.OnUnitDied += HandleUnitDied;
        }

        private void UnsubscribeFromUnitDeaths()
        {
            for (int i = 0; i < activeUnits.Count; i++)
            {
                if (activeUnits[i] != null)
                {
                    activeUnits[i].OnUnitDied -= HandleUnitDied;
                }
            }
        }

        /// <summary>
        /// Awards 2–10 pieces of scrap metal upon combat victory as specified in MasterSpec §5.4.
        /// </summary>
        public int AwardCombatVictoryScrap()
        {
            int minScrap = Mathf.Max(1, minVictoryScrapDrop);
            int maxScrap = Mathf.Max(minScrap, maxVictoryScrapDrop);
            int scrapReward = UnityEngine.Random.Range(minScrap, maxScrap + 1); // min to max inclusive (e.g. 2 to 10)

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.AddScrapMetal(scrapReward);
                Debug.Log($"[TurnManager] Combat Victory Loot: +{scrapReward} Scrap Metal dropped (MasterSpec §5.4, 2–10 range)!");
            }
            else
            {
                Debug.LogWarning($"[TurnManager] InventoryManager not found; could not persist {scrapReward} scrap metal drop.");
            }

            OnCombatVictoryScrapAwarded?.Invoke(scrapReward);
            return scrapReward;
        }

        #endregion

        #region State Management & UI Helpers

        private void SetTurnState(TurnState newState)
        {
            currentState = newState;
            OnTurnStateChanged?.Invoke(newState);
        }

        private void HighlightPlayerReachableTiles(PlayerUnit player)
        {
            if (GridManager.Instance == null || player == null) return;

            player.EnsureTilePosition();
            GridManager.Instance.ClearAllHighlights();
            var reachable = GridManager.Instance.GetReachableTiles(player.GridPosition, player.MovementRange);
            GridManager.Instance.HighlightTiles(reachable, TileHighlightType.Reachable);

            // Highlight enemies that are currently within direct primary attack range
            CastleOfTheD20.Data.AbilitySO primaryAbility = player.GetAbility(0);
            int primaryRange = primaryAbility != null ? primaryAbility.Range : 1;
            List<GridTile> attackableTiles = GridManager.Instance.GetTilesInRadius(player.GridPosition, primaryRange);
            foreach (var tile in attackableTiles)
            {
                CombatUnit targetUnit = tile.OccupyingUnit;
                if (targetUnit == null)
                {
                    foreach (var u in activeUnits)
                    {
                        if (u != null && u.IsAlive && u is EnemyUnit && u.GridPosition == tile.GridPosition)
                        {
                            // Let the unit re-register its own tile instead of patching occupancy here
                            u.EnsureTilePosition();
                            targetUnit = u;
                            break;
                        }
                    }
                }
                if (targetUnit != null && targetUnit is EnemyUnit)
                {
                    tile.ApplyHighlight(TileHighlightType.EnemyTarget);
                }
            }
        }

        #endregion
    }
}
