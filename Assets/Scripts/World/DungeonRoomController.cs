using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Lifecycle states of a dungeon room or boss chamber.
    /// </summary>
    public enum RoomState
    {
        /// <summary>Room has not been engaged yet.</summary>
        Unexplored,

        /// <summary>Hostiles are active; room barriers locked.</summary>
        CombatActive,

        /// <summary>Hostiles vanquished; exits unlocked and secrets revealed.</summary>
        Cleared
    }

    /// <summary>
    /// DungeonRoomController acts as an Encounter Manager that isolates a specific room or area.
    /// Handles triggering combat when the player enters, locking exit barriers, activating hostile units,
    /// and rewarding the player with loot/passages when the encounter is resolved.
    /// </summary>
    [SelectionBase]
    [RequireComponent(typeof(BoxCollider))]
    public class DungeonRoomController : MonoBehaviour
    {
        /// <summary>Largest grid side length an encounter may request.</summary>
        public const int MaxGridSize = 32;

        /// <summary>Tiles kept between the hero and the grid edge when the grid slides to fit them.</summary>
        private const int PlayerEdgeMarginTiles = 2;

        #region Inspector Variables

        [Header("Room Identity")]
        [Tooltip("The location or area name (e.g., 'Village', 'Courtyard', 'Library', 'Cellar').")]
        public string roomLocation = "Village";

        [Tooltip("Leave empty for normal encounters; specifies boss ID for major chambers (e.g., 'CursedCommander', 'ShadowMageMalakor', 'GargoyleKing').")]
        public string bossIdentifier = "";

        [Tooltip("Optional own save key for a second encounter in a zone (e.g. 'ForestAmbush'). When set, this room " +
                 "remembers being cleared on its own instead of through its zone's wing.")]
        public string roomKey = "";

        /// <summary>Reward key under which a keyed room records being cleared.</summary>
        public string ClearedKey => string.IsNullOrEmpty(roomKey) ? string.Empty : "room:" + roomKey;

        [Header("Encounter Boundaries & Barriers")]
        [Tooltip("Exit doors or iron gates enabled during combat to lock the player in.")]
        public List<GameObject> exitBarriers = new List<GameObject>();

        [Header("Encounter Hostiles")]
        [Tooltip("Enemies stationed in this room, each containing an EnemyUnit script. Inactive by default.")]
        public List<GameObject> roomEnemies = new List<GameObject>();

        [Tooltip("If true, the hostiles stand in the world before the fight, so the hero sees them coming (the Forest Path zombie). Otherwise they appear when it starts.")]
        public bool showEnemiesBeforeFight = false;

        [Tooltip("How many of the hostiles may fight at once. 0 keeps the usual pacing (2, or 1 with an elite); the Courtyard graveyard sets 3 for its two zombies and skeleton (Vili, 2026-10-11).")]
        public int maxEnemiesInFight = 0;

        [Header("Encounter Rewards & Secrets")]
        [Tooltip("Reward chest or hidden passageway revealed upon defeating all enemies. Inactive by default.")]
        public GameObject secretPassageOrChest;

        [Header("Boss Dialogue")]
        [Tooltip("Boss whose intro dialogue plays when the hero walks into this trigger; combat starts when it ends. It cannot be talked to before.")]
        public VillageNPC bossDialogueNpc;

        [Tooltip("If true, the dialogue NPC waits where the boss will stand instead of its authored spot.")]
        public bool stageDialogueNpcAtBoss = true;

        [Header("Tactical Grid Generation")]
        [Tooltip("If true, automatically generates a combat grid in this room when the encounter begins.")]
        public bool generateGridOnCombat = true;

        [Tooltip("Optional custom grid center offset relative to this room or cellar root.")]
        public Vector3 gridCenterOffset = Vector3.zero;

        [Tooltip("Grid column count (1-32).")]
        [Range(1, MaxGridSize)]
        public int gridWidth = 12;

        [Tooltip("Grid row count (1-32).")]
        [Range(1, MaxGridSize)]
        public int gridHeight = 12;

        [Tooltip("If true, the grid slides toward the hero so they start on it instead of being teleported, staying inside the grid area.")]
        public bool fitGridAroundPlayer = true;

        [Tooltip("Walkable floor rectangle (world X/Z) the grid must stay inside. Zero size = use this room's trigger box.")]
        public Rect gridAreaXZ = new Rect(0f, 0f, 0f, 0f);

        [Tooltip("Size of each grid tile in world units.")]
        public float gridTileSize = 1.6f;

        [Tooltip("If true, clears the generated grid tiles once the encounter is cleared.")]
        public bool clearGridOnCombatResolved = true;

        #endregion

        #region Private State

        private RoomState currentState = RoomState.Unexplored;
        private BoxCollider triggerCollider;
        private bool isEncounterTriggered = false;
        private bool isAwaitingBossDialogue = false;

        // Where the hero was before this room's fight switched the location to roomLocation (the village above
        // the Cellar); put back when the fight ends so music, banner and map follow the hero again
        private bool hasLocationBeforeCombat;
        private GameLocation locationBeforeCombat;

        private readonly List<Pose> enemyStartPoses = new List<Pose>();

        // The hostiles that actually stepped onto the grid in this fight: they decide the XP of the win
        private readonly List<EnemyUnit> encounterEnemies = new List<EnemyUnit>();
        private Pose bossDialogueNpcStartPose;

        #endregion

        #region Public Properties & Events

        /// <summary>Current lifecycle state of this room.</summary>
        public RoomState CurrentState => currentState;

        /// <summary>Whether all hostiles in this room have been defeated and rewards unlocked.</summary>
        public bool IsCleared => currentState == RoomState.Cleared;

        /// <summary>Fired when room combat begins: (roomController).</summary>
        public static event Action<DungeonRoomController> OnRoomCombatStarted;

        /// <summary>Fired when a lost fight has been put back for another try: (roomController).</summary>
        public static event Action<DungeonRoomController> OnRoomReset;

        /// <summary>Fired when room is cleared of all hostiles: (roomController).</summary>
        public static event Action<DungeonRoomController> OnRoomCleared;

        /// <summary>
        /// XP this room's win is worth (Vili, 2026-10-12): the enemies that fought in it (a boss's reserves it
        /// never called in add nothing). Before a fight has started, every listed enemy counts.
        /// </summary>
        public int ExperienceReward
        {
            get
            {
                int total = 0;
                if (encounterEnemies.Count > 0)
                {
                    for (int i = 0; i < encounterEnemies.Count; i++)
                    {
                        if (encounterEnemies[i] != null) total += Mathf.Max(0, encounterEnemies[i].ExperienceValue);
                    }
                    return total;
                }

                if (roomEnemies == null) return 0;
                for (int i = 0; i < roomEnemies.Count; i++)
                {
                    EnemyUnit enemy = roomEnemies[i] != null ? roomEnemies[i].GetComponent<EnemyUnit>() : null;
                    if (enemy != null) total += Mathf.Max(0, enemy.ExperienceValue);
                }
                return total;
            }
        }

        /// <summary>
        /// Counts an enemy that joined after the fight began (a wave, a boss's summon) towards this room's XP.
        /// </summary>
        public void RegisterReinforcement(EnemyUnit enemy)
        {
            if (enemy != null && !encounterEnemies.Contains(enemy)) encounterEnemies.Add(enemy);
        }

        /// <summary>The room whose fight is running right now (null outside a room fight).</summary>
        public static DungeonRoomController ActiveRoom { get; private set; }

        #endregion

        #region Unity Lifecycle

        private void Reset()
        {
            // Auto-configure the required BoxCollider as a trigger in the Editor
            BoxCollider col = GetComponent<BoxCollider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Awake()
        {
            triggerCollider = GetComponent<BoxCollider>();
            if (triggerCollider != null && !triggerCollider.isTrigger)
            {
                triggerCollider.isTrigger = true;
            }
        }

        private void Start()
        {
            RecordStartPoses();

            // 1. Ensure exit barriers are unlocked (disabled) initially
            SetBarriersLocked(false);

            // 2. Ensure room enemies are inactive by default (or waiting in plain sight, until the room is cleared)
            if (roomEnemies != null)
            {
                bool show = showEnemiesBeforeFight && !WasClearedBefore();
                foreach (var enemy in roomEnemies)
                {
                    if (enemy != null)
                    {
                        enemy.SetActive(show);
                    }
                }
            }

            // 3. Ensure rewards/secrets are hidden by default
            if (secretPassageOrChest != null)
            {
                secretPassageOrChest.SetActive(false);
            }

            // 4. Hook into TurnManager combat end events to auto-resolve upon victory
            TurnManager.OnCombatEnded += HandleCombatEnded;

            // 5. Zone scenes reload on every visit: a room cleared earlier (this session or in the save)
            // stays cleared instead of re-running its fight, boss milestone and chest reward.
            if (WasClearedBefore())
            {
                RestoreClearedState();
            }

            // 6. The boss speaks only when the hero walks into this trigger, never before
            PrepareBossDialogueNpc();
        }

        /// <summary>Remembers where the hostiles and the boss's dialogue stand-in wait, for an encounter reset.</summary>
        private void RecordStartPoses()
        {
            enemyStartPoses.Clear();
            if (roomEnemies != null)
            {
                foreach (GameObject enemy in roomEnemies)
                {
                    enemyStartPoses.Add(enemy != null ? new Pose(enemy.transform.position, enemy.transform.rotation) : Pose.identity);
                }
            }

            if (bossDialogueNpc != null)
            {
                bossDialogueNpcStartPose = new Pose(bossDialogueNpc.transform.position, bossDialogueNpc.transform.rotation);
            }
        }

        private void PrepareBossDialogueNpc()
        {
            if (bossDialogueNpc == null) return;

            if (currentState == RoomState.Cleared)
            {
                bossDialogueNpc.gameObject.SetActive(false);
                return;
            }

            bossDialogueNpc.IsInteractable = false;

            if (stageDialogueNpcAtBoss)
            {
                GameObject boss = FindBossObject();
                if (boss != null)
                {
                    Vector3 spot = boss.transform.position;
                    bossDialogueNpc.transform.position = new Vector3(spot.x, bossDialogueNpc.transform.position.y, spot.z);
                    bossDialogueNpc.transform.rotation = boss.transform.rotation;
                }
            }
        }

        /// <summary>The boss among the room's hostiles: the one named "Boss_...", else the last listed.</summary>
        private GameObject FindBossObject()
        {
            if (roomEnemies == null) return null;

            GameObject last = null;
            foreach (GameObject enemy in roomEnemies)
            {
                if (enemy == null) continue;
                if (enemy.name.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)) return enemy;
                last = enemy;
            }
            return last;
        }

        /// <summary>
        /// True when the campaign already records this room's boss as defeated or its wing as cleared.
        /// </summary>
        private bool WasClearedBefore()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return false;

            if (!string.IsNullOrEmpty(bossIdentifier))
            {
                return gm.IsBossDefeated(bossIdentifier);
            }

            if (!string.IsNullOrEmpty(roomKey))
            {
                return gm.IsRewardClaimed(ClearedKey);
            }

            return Enum.TryParse<GameLocation>(roomLocation, true, out GameLocation location) && gm.IsWingCleared(location);
        }

        private void RestoreClearedState()
        {
            currentState = RoomState.Cleared;
            isEncounterTriggered = true;

            if (triggerCollider != null) triggerCollider.enabled = false;

            // The reward chest stays reachable; it remembers on its own whether it was already looted
            if (secretPassageOrChest != null)
            {
                RevealRewardChest();
            }

            Debug.Log($"[DungeonRoomController] '{roomLocation}' was already cleared; encounter skipped.");
        }

        private void OnDestroy()
        {
            TurnManager.OnCombatEnded -= HandleCombatEnded;
            DialogueController.OnDialogueEnded -= HandleBossDialogueEnded;
        }

        #endregion

        #region Trigger Logic

        /// <summary>
        /// Detects when the player crosses the room boundary trigger.
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            TryStartFor(other);
        }

        /// <summary>
        /// A hero who takes the Shadow Cloak off while standing in the room is noticed then; one who was already
        /// standing in it when the zone finished loading is noticed once the load settles.
        /// </summary>
        private void OnTriggerStay(Collider other)
        {
            if ((unseenNoticeShown && !Economy.MagicItems.IsUnseen) || (enteredWhileLoading && Time.timeSinceLevelLoad >= LoadSettleSeconds)) TryStartFor(other);
        }

        /// <summary>
        /// A freshly loaded zone parks the hero on each of its spawn points in turn before the loader puts them on the
        /// right one: a trigger they only flash through then starts no fight (the Castle Hall's Throne Room guards stand
        /// on the spawn from the Throne Room, 2026-10-11).
        /// </summary>
        private const float LoadSettleSeconds = 0.75f;

        private bool enteredWhileLoading;

        /// <summary>The Gargoyle King's room: the only foe who sees through the Shadow Cloak.</summary>
        public bool IsKingRoom => string.Equals(bossIdentifier, "GargoyleKing", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Whether the hero walks through unnoticed: the Shadow Cloak hides them from everyone but the Gargoyle
        /// King (Vili, 2026-10-06).
        /// </summary>
        public bool HeroGoesUnnoticed => Economy.MagicItems.IsUnseen && !IsKingRoom;

        private bool unseenNoticeShown;

        private void TryStartFor(Collider other)
        {
            if (isEncounterTriggered || currentState != RoomState.Unexplored) return;

            // A companion trailing behind does not start a fight; the leader does (party, 2026-11-29)
            PlayerUnit enteringHero = other.GetComponent<PlayerUnit>();
            if (enteringHero != null && enteringHero.IsCompanion) return;

            // Check if the entering object is tagged "Player"
            if (other.CompareTag("Player") || other.GetComponent<PlayerUnit>() != null)
            {
                if (Time.timeSinceLevelLoad < LoadSettleSeconds)
                {
                    enteredWhileLoading = true;
                    return;
                }

                if (HeroGoesUnnoticed)
                {
                    if (!unseenNoticeShown)
                    {
                        unseenNoticeShown = true;
                        UI.LockpickMinigameUI.ShowToast("Wrapped in the Shadow Cloak, you slip past unseen. (Take it off in the bag to fight.)");
                    }
                    return;
                }

                // Disable the trigger collider immediately so this event only fires once
                if (triggerCollider != null)
                {
                    triggerCollider.enabled = false;
                }
                else
                {
                    Collider anyCol = GetComponent<Collider>();
                    if (anyCol != null) anyCol.enabled = false;
                }

                BeginEncounter(other.GetComponentInParent<PlayerUnit>());
            }
        }

        /// <summary>
        /// Starts this room's encounter for a hero who walked in: the boss's intro dialogue first when the
        /// room has one (combat follows when it ends), otherwise combat right away.
        /// </summary>
        public void BeginEncounter(PlayerUnit player)
        {
            if (isEncounterTriggered || isAwaitingBossDialogue || currentState != RoomState.Unexplored) return;

            if (!TryStartBossDialogue(player))
            {
                TriggerEncounter();
            }
        }

        /// <summary>Whether the boss's intro dialogue is playing and combat waits for it to end.</summary>
        public bool IsAwaitingBossDialogue => isAwaitingBossDialogue;

        private bool TryStartBossDialogue(PlayerUnit player)
        {
            if (bossDialogueNpc == null || bossDialogueNpc.StartingDialogueNode == null) return false;

            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null) return false;
            if (dialogue.IsInDialogue) dialogue.EndDialogue();

            isAwaitingBossDialogue = true;
            DialogueController.OnDialogueEnded += HandleBossDialogueEnded;
            dialogue.StartDialogue(BossChoices.BuildIntro(bossIdentifier, bossDialogueNpc.StartingDialogueNode, player), player);

            // A one-line intro may already have ended (and started combat) inside StartDialogue
            if (dialogue.IsInDialogue || isEncounterTriggered) return true;

            DialogueController.OnDialogueEnded -= HandleBossDialogueEnded;
            isAwaitingBossDialogue = false;
            return false;
        }

        private void HandleBossDialogueEnded()
        {
            DialogueController.OnDialogueEnded -= HandleBossDialogueEnded;
            if (!isAwaitingBossDialogue) return;

            isAwaitingBossDialogue = false;

            // Released from his oath, or spared: the boss leaves without a fight (critical review C9)
            if (BossChoices.ResolvedPeacefully(bossIdentifier))
            {
                ResolvePeacefully();
                return;
            }
            TriggerEncounter();
        }

        /// <summary>
        /// An elite enemy fights alone in a regular encounter (solo-hero pacing): 25+ HP or a typical hit of 5+.
        /// </summary>
        public static bool IsElite(EnemyUnit enemy)
        {
            return enemy != null && (enemy.MaxHP >= 25 || enemy.AttackDamage >= 5);
        }

        /// <summary>
        /// How many of this regular room's enemies join the fight: all of them up to 2, or 1 when one is elite.
        /// Boss rooms have no cap.
        /// </summary>
        public int CountEnemiesThatJoin()
        {
            if (roomEnemies == null) return 0;
            int listed = 0;
            bool elite = false;
            foreach (GameObject enemyObj in roomEnemies)
            {
                if (enemyObj == null) continue;
                EnemyUnit unit = enemyObj.GetComponent<EnemyUnit>();
                if (unit == null) continue;
                listed++;
                if (IsElite(unit)) elite = true;
            }
            if (!string.IsNullOrEmpty(bossIdentifier)) return listed;
            return Mathf.Min(listed, elite ? 1 : 2);
        }

        /// <summary>
        /// Ends the boss encounter without combat: the boss and his dialogue stand-in leave, the doors stay
        /// open, the boss counts as overcome for the campaign, and the reward chest holds half its gold.
        /// </summary>
        public void ResolvePeacefully()
        {
            if (currentState == RoomState.Cleared) return;
            isEncounterTriggered = true;

            if (bossDialogueNpc != null) bossDialogueNpc.gameObject.SetActive(false);
            if (roomEnemies != null)
            {
                foreach (GameObject enemy in roomEnemies)
                {
                    if (enemy != null) enemy.SetActive(false);
                }
            }
            if (triggerCollider != null) triggerCollider.enabled = false;

            if (secretPassageOrChest != null)
            {
                ChestRewardInteraction chest = secretPassageOrChest.GetComponent<ChestRewardInteraction>();
                if (chest != null) chest.GoldReward = Mathf.Max(0, chest.GoldReward / 2);
            }

            Debug.Log($"[DungeonRoomController] '{roomLocation}' resolved without a fight.");
            OnCombatResolved();
        }

        #endregion

        #region Encounter Execution

        /// <summary>
        /// Initiates the room encounter: locks exit barriers, spawns/activates enemies,
        /// sets game mode to Combat, and launches turn-based combat.
        /// </summary>
        public void TriggerEncounter()
        {
            if (isEncounterTriggered || currentState == RoomState.Cleared) return;

            isEncounterTriggered = true;
            currentState = RoomState.CombatActive;
            Debug.Log($"[DungeonRoomController] Encounter triggered in '{roomLocation}'! Locking chamber doors.");

            // The fighting boss unit takes the place of its dialogue stand-in
            if (bossDialogueNpc != null) bossDialogueNpc.gameObject.SetActive(false);

            // Disable encounter trigger collider so it does not intercept camera raycasts during combat
            if (triggerCollider != null) triggerCollider.enabled = false;
            Collider directCol = GetComponent<Collider>();
            if (directCol != null && directCol.isTrigger) directCol.enabled = false;

            // 1. Locate or generate combat grid
            GridManager grid = FindOrCreateGrid();

            if (grid != null)
            {
                GridManager.Instance = grid;
            }

            PlayerUnit player = Party.Leader;

            if (generateGridOnCombat && grid != null)
            {
                int width = Mathf.Clamp(gridWidth, 1, MaxGridSize);
                int height = Mathf.Clamp(gridHeight, 1, MaxGridSize);

                // Detect exact floor elevation dynamically via downward raycast from room center
                Vector3 rayOrigin = transform.position + Vector3.up * 2.0f;
                float floorY = transform.position.y;
                if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 20.0f))
                {
                    floorY = hit.point.y + 0.05f;
                }
                else if (transform.parent != null)
                {
                    floorY = transform.parent.position.y + 0.05f;
                }

                Vector3 center = new Vector3(transform.position.x, floorY, transform.position.z) + gridCenterOffset;
                if (fitGridAroundPlayer && player != null)
                {
                    float tile = gridTileSize > 0.1f ? gridTileSize : 1.6f;
                    center = ComputeGridCenter(center, player.transform.position, width, height, tile, GetGridArea());
                }
                grid.GenerateGridAt(center, width, height, gridTileSize);
                Debug.Log($"[DungeonRoomController] Generated {width}x{height} combat grid centered at {center} for '{roomLocation}'.");
            }

            // 2. Enable all GameObjects in the exitBarriers list (locking the doors)
            SetBarriersLocked(true);

            // 3. Enable all GameObjects in the roomEnemies list and gather combatants
            List<CombatUnit> activeParticipants = new List<CombatUnit>();

            if (player != null && player.IsAlive)
            {
                activeParticipants.Add(player);

                // Snap player to nearest valid walkable grid tile (ensuring not on/overlapping exit barriers)
                if (grid != null)
                {
                    Vector2Int playerTilePos = grid.GetGridPosition(player.transform.position);
                    GridTile pTile = grid.GetTileAt(playerTilePos);
                    if (pTile == null || !pTile.IsWalkable || pTile.IsOccupied || IsTileOverlappingBarrier(pTile))
                    {
                        pTile = FindClosestWalkableTile(grid, player.transform.position);
                    }
                    if (pTile != null)
                    {
                        player.MoveToTile(pTile);
                        Debug.Log($"[DungeonRoomController] Snapped player to tile {pTile.GridPosition}.");
                    }
                }
            }

            // Party (Vili, 2026-11-29): the companions walking with the leader fight too, on the free tiles nearest them
            if (player != null && player.IsAlive)
            {
                AddCompanionFighters(grid, player, activeParticipants);
            }

            if (roomEnemies != null)
            {
                bool isRegularEncounter = string.IsNullOrEmpty(bossIdentifier);
                int maxAllowedEnemies = isRegularEncounter ? 2 : int.MaxValue;

                if (maxEnemiesInFight > 0)
                {
                    maxAllowedEnemies = maxEnemiesInFight;
                }
                else if (isRegularEncounter)
                {
                    // Check if any enemy is elite (MaxHP >= 25 or AttackDamage >= 5)
                    foreach (var enemyObj in roomEnemies)
                    {
                        if (enemyObj != null)
                        {
                            EnemyUnit eu = enemyObj.GetComponent<EnemyUnit>();
                            if (IsElite(eu))
                            {
                                maxAllowedEnemies = 1; // Solo hero pacing: 1 elite max
                                break;
                            }
                        }
                    }
                }

                // A boss such as the Cursed Commander keeps his room allies in reserve until he calls them in
                // (or the room itself holds part of its enemies back as a later wave: EncounterWaves)
                IReinforcementSummoner summoner = GetComponent<IReinforcementSummoner>();
                foreach (var enemyObj in roomEnemies)
                {
                    if (enemyObj == null || summoner != null) continue;
                    summoner = enemyObj.GetComponent<IReinforcementSummoner>();
                }

                int activeEnemyCount = 0;
                foreach (var enemyObj in roomEnemies)
                {
                    if (enemyObj != null)
                    {
                        EnemyUnit reserve = summoner != null ? enemyObj.GetComponent<EnemyUnit>() : null;
                        if (reserve != null && !ReferenceEquals(reserve, summoner) && summoner.HoldsBackAtStart(reserve))
                        {
                            enemyObj.SetActive(false);
                            summoner.AddReserve(reserve);
                            continue;
                        }

                        if (activeEnemyCount < maxAllowedEnemies)
                        {
                            enemyObj.SetActive(true);

                            EnemyUnit enemyUnit = enemyObj.GetComponent<EnemyUnit>();
                            if (enemyUnit != null && enemyUnit.IsAlive)
                            {
                                activeParticipants.Add(enemyUnit);
                                activeEnemyCount++;

                                // Snap enemy to its nearest newly generated grid tile
                                if (grid != null)
                                {
                                    Vector2Int enemyTilePos = grid.GetGridPosition(enemyUnit.transform.position);
                                    GridTile tile = grid.GetTileAt(enemyTilePos);
                                    if (tile == null || !tile.IsWalkable || tile.IsOccupied)
                                    {
                                        tile = FindClosestWalkableTile(grid, enemyUnit.transform.position);
                                    }
                                    if (tile != null)
                                    {
                                        enemyUnit.MoveToTile(tile);
                                    }
                                }
                            }
                        }
                        else
                        {
                            enemyObj.SetActive(false);
                        }
                    }
                }
            }

            encounterEnemies.Clear();
            for (int i = 0; i < activeParticipants.Count; i++)
            {
                if (activeParticipants[i] is EnemyUnit fighter) encounterEnemies.Add(fighter);
            }

            // 3. Change the game state to Combat via GameManager
            if (GameManager.Instance != null)
            {
                if (Enum.TryParse<GameLocation>(roomLocation, true, out GameLocation parsedLocation))
                {
                    hasLocationBeforeCombat = true;
                    locationBeforeCombat = GameManager.Instance.CurrentLocation;
                    GameManager.Instance.SetLocation(parsedLocation);
                }
                GameManager.Instance.SetState(GamePlayMode.Combat);
            }

            // Guarantee Combat UI is active and displaying
            CastleOfTheD20.UI.CombatUIController.Instance?.EnsureActiveAndReady(true);

            // 4. Initialize the turn-based combat via TurnManager (created on demand)
            TurnManager turnManager = TurnManager.EnsureInstance();
            if (turnManager != null)
            {
                if (activeParticipants.Count > 0)
                {
                    // Sneaking up on the enemies, or walking into an ambush, decides who is surprised
                    List<CombatUnit> surprised = ResolveAwareness(player, activeParticipants, out string awareness);
                    turnManager.SetSurprisedForNextFight(surprised, awareness);
                    turnManager.StartCombat(activeParticipants);
                }
                else
                {
                    turnManager.StartCombat();
                }
            }

            // Hostiles square up to the hero instead of keeping their authored facing
            if (player != null)
            {
                foreach (CombatUnit unit in activeParticipants)
                {
                    if (unit is EnemyUnit) unit.FaceTowards(player.transform.position);
                }
            }

            ActiveRoom = this;
            OnRoomCombatStarted?.Invoke(this);
        }

        private readonly List<PlayerUnit> partyBuffer = new List<PlayerUnit>(4);

        /// <summary>
        /// Puts every living companion in the leader's scene and on the leader's floor onto the nearest free tile and
        /// adds them to the fight.
        /// </summary>
        private void AddCompanionFighters(GridManager grid, PlayerUnit leader, List<CombatUnit> participants)
        {
            Party.GetRegistered(partyBuffer);
            for (int i = 0; i < partyBuffer.Count; i++)
            {
                PlayerUnit companion = partyBuffer[i];
                if (companion == null || companion == leader || !companion.IsCompanion || !companion.IsAlive) continue;
                if (!companion.gameObject.activeInHierarchy || companion.gameObject.scene != leader.gameObject.scene) continue;
                if (participants.Contains(companion)) continue;

                // A door inside the scene (the village cellar hatch) moves only the leader, and a fight right behind it
                // starts before the followers catch up: a companion left on another floor or far behind steps in
                // beside the leader first (Vili, 2026-11-30: the cellar rats fought the leader alone)
                BringAlongIfLeftBehind(companion, leader);

                if (grid != null)
                {
                    if (Mathf.Abs(companion.transform.position.y - grid.transform.position.y) > 3.5f) continue;
                    GridTile tile = FindClosestWalkableTile(grid, companion.transform.position);
                    if (tile == null) continue;
                    companion.MoveToTile(tile);
                }
                participants.Add(companion);
                Debug.Log($"[DungeonRoomController] {companion.UnitName} joins the fight.");
            }
        }

        /// <summary>
        /// Puts <paramref name="companion"/> beside <paramref name="leader"/> when it stands on another floor or farther
        /// than a companion may trail (<see cref="CompanionFollower.TeleportDistance"/>). Returns whether it was moved.
        /// </summary>
        public static bool BringAlongIfLeftBehind(PlayerUnit companion, PlayerUnit leader)
        {
            if (companion == null || leader == null || companion == leader) return false;

            Vector3 pos = companion.transform.position;
            Vector3 leaderPos = leader.transform.position;
            float dx = pos.x - leaderPos.x, dz = pos.z - leaderPos.z;
            bool otherFloor = Mathf.Abs(pos.y - leaderPos.y) > CompanionFollower.FloorDifference;
            bool farBehind = dx * dx + dz * dz > CompanionFollower.TeleportDistance * CompanionFollower.TeleportDistance;
            if (!otherFloor && !farBehind) return false;

            CompanionFollower follower = companion.GetComponent<CompanionFollower>();
            if (follower != null)
            {
                follower.PlaceBeside(leader);
            }
            else
            {
                companion.transform.position = leaderPos - leader.transform.forward * 0.9f;
            }
            return true;
        }

        #region Surprise

        /// <summary>DC of the Perception check that spots an ambush.</summary>
        public const int AmbushPerceptionDC = 13;

        /// <summary>An ambush room: its key or name says so (the Forest Path's skeleton archer and cultist).</summary>
        public bool IsAmbush =>
            (!string.IsNullOrEmpty(roomKey) && roomKey.IndexOf("Ambush", StringComparison.OrdinalIgnoreCase) >= 0)
            || name.IndexOf("Ambush", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// D&D surprise (Vili, 2026-10-06), for regular fights only (bosses are waiting for the hero):
        /// - a hero sneaking (V) makes a Stealth check against the enemies' best passive Perception; on a success
        ///   every enemy is surprised and loses its first turn (the Shadow Cloak gives Advantage);
        /// - walking into an ambush without sneaking, the hero makes a Perception check (DC 13) or is surprised.
        /// Returns the units that will be surprised; <paramref name="message"/> tells how it went (for the combat log).
        /// </summary>
        public List<CombatUnit> ResolveAwareness(PlayerUnit hero, List<CombatUnit> participants, out string message)
        {
            List<CombatUnit> surprised = new List<CombatUnit>();
            message = null;
            bool sneaking = PlayerExplorationMovement.IsSneaking || Economy.MagicItems.IsUnseen;
            PlayerExplorationMovement.SetSneaking(false); // the fight is on: everyone sees everyone now
            if (hero == null || participants == null || !string.IsNullOrEmpty(bossIdentifier)) return surprised;

            if (sneaking)
            {
                int dc = 0;
                for (int i = 0; i < participants.Count; i++)
                {
                    if (participants[i] is EnemyUnit enemy && enemy.IsAlive) dc = Mathf.Max(dc, enemy.PassivePerception);
                }
                if (dc <= 0) return surprised;

                AdvantageType advantage = Economy.MagicItems.HasStealthAdvantage ? AdvantageType.Advantage : AdvantageType.None;
                // Party (2026-11-29): the noisiest hero gives the party away, so the lowest Stealth rolls
                hero = PickHero(hero, participants, HeroSkill.Stealth, lowest: true);
                DiceResult stealth = RollAwareness(hero, HeroSkill.Stealth, dc, advantage, "Stealth");
                if (stealth.isSuccess)
                {
                    for (int i = 0; i < participants.Count; i++)
                    {
                        if (participants[i] is EnemyUnit enemy && enemy.IsAlive) surprised.Add(enemy);
                    }
                    message = ($"{hero.UnitName} creeps up unseen (Stealth {stealth.finalTotal} vs {dc}): the enemies are surprised!");
                }
                else
                {
                    message = ($"A twig snaps (Stealth {stealth.finalTotal} vs {dc}): the enemies hear {hero.UnitName} coming.");
                }
                return surprised;
            }

            if (IsAmbush)
            {
                // Party (2026-11-29): the sharpest eyes in the party look out; a miss catches everyone off guard
                hero = PickHero(hero, participants, HeroSkill.Perception, lowest: false);
                DiceResult perception = RollAwareness(hero, HeroSkill.Perception, AmbushPerceptionDC, AdvantageType.None, "Perception");
                if (perception.isSuccess)
                {
                    message = ($"{hero.UnitName} spots the ambush in time (Perception {perception.finalTotal} vs {AmbushPerceptionDC}).");
                }
                else
                {
                    int heroes = 0;
                    for (int i = 0; i < participants.Count; i++)
                    {
                        if (participants[i] is PlayerUnit member && member.IsAlive) { surprised.Add(member); heroes++; }
                    }
                    if (heroes == 0) surprised.Add(hero);
                    message = heroes > 1
                        ? ($"Ambush! The party is caught off guard (Perception {perception.finalTotal} vs {AmbushPerceptionDC}).")
                        : ($"Ambush! {hero.UnitName} is caught off guard (Perception {perception.finalTotal} vs {AmbushPerceptionDC}).");
                }
            }
            return surprised;
        }

        /// <summary>
        /// The hero in the fight with the lowest (or highest) bonus in <paramref name="skill"/>; <paramref name="fallback"/>
        /// when no hero fights. Ties keep the first (the leader).
        /// </summary>
        public static PlayerUnit PickHero(PlayerUnit fallback, List<CombatUnit> participants, HeroSkill skill, bool lowest)
        {
            PlayerUnit best = fallback;
            int bestBonus = fallback != null ? HeroAttributes.GetSkillBonus(fallback, skill) : 0;
            for (int i = 0; participants != null && i < participants.Count; i++)
            {
                if (!(participants[i] is PlayerUnit member) || member == null || !member.IsAlive) continue;
                int bonus = HeroAttributes.GetSkillBonus(member, skill);
                if (best == null || (lowest ? bonus < bestBonus : bonus > bestBonus))
                {
                    best = member;
                    bestBonus = bonus;
                }
            }
            return best;
        }

        private static DiceResult RollAwareness(PlayerUnit hero, HeroSkill skill, int dc, AdvantageType advantage, string title)
        {
            DiceResult roll = DiceSystem.RollD20(HeroAttributes.GetSkillBonus(hero, skill), dc, advantage);
            if (Application.isPlaying && UI.DiceUIController.Instance != null)
            {
                UI.DiceUIController.Instance.ShowDiceRoll(roll, title);
            }
            return roll;
        }

        #endregion

        /// <summary>
        /// Public method called when all room enemies are defeated.
        /// Unlocks exit barriers, reveals reward chest/passage, and restores exploration mode.
        /// </summary>
        public void OnCombatResolved()
        {
            if (currentState == RoomState.Cleared) return;

            currentState = RoomState.Cleared;
            Debug.Log($"[DungeonRoomController] Encounter resolved in '{roomLocation}'! Unlocking exits and revealing rewards.");

            // 1. Disable all exitBarriers (unlocking the doors)
            SetBarriersLocked(false);

            // 2. Enable the secretPassageOrChest to reward the player
            if (secretPassageOrChest != null)
            {
                ChestRewardInteraction chestReward = RevealRewardChest();
                // The chest has a fixed spot: a hero who ended the fight there would be stuck inside it
                chestReward.MoveHeroClear();
                Debug.Log($"[DungeonRoomController] Secret passage or reward chest revealed in '{roomLocation}' with {chestReward.GoldReward} gold reward.");
            }

            // 3. Revert the game state back to Exploration
            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetState(GamePlayMode.Exploration);

                if (!string.IsNullOrEmpty(roomKey))
                {
                    // A second encounter in a zone keeps its own record, so it never marks the zone's main fight done
                    GameManager.Instance.MarkRewardClaimed(ClearedKey);
                }
                else if (Enum.TryParse<GameLocation>(roomLocation, true, out GameLocation parsedLocation))
                {
                    GameManager.Instance.NotifyRoomCleared(parsedLocation);
                }

                if (!string.IsNullOrEmpty(bossIdentifier))
                {
                    GameManager.Instance.NotifyBossDefeated(bossIdentifier);
                }
            }

            RestoreLocationBeforeCombat();

            // 4. Clear the combat grid once exploration resumes
            if (clearGridOnCombatResolved && GridManager.Instance != null)
            {
                GridManager.Instance.ClearGrid();
                Debug.Log($"[DungeonRoomController] Cleared combat grid after resolving '{roomLocation}'.");
            }

            OnRoomCleared?.Invoke(this);
            if (ActiveRoom == this) ActiveRoom = null;
        }

        private ChestRewardInteraction RevealRewardChest()
        {
            secretPassageOrChest.SetActive(true);
            ChestRewardInteraction chestReward = secretPassageOrChest.GetComponent<ChestRewardInteraction>();
            if (chestReward == null)
            {
                chestReward = secretPassageOrChest.AddComponent<ChestRewardInteraction>();
                chestReward.GoldReward = 30;
            }
            chestReward.EnsureChestCollider();
            return chestReward;
        }

        /// <summary>
        /// Puts a room whose fight the hero lost back to how it was before they walked in: doors open,
        /// hostiles revived at full strength on their starting spots (hidden, unless they wait in plain sight), the grid cleared and
        /// the trigger (and the boss's intro dialogue) ready to start the fight again.
        /// Does nothing for a room that was never entered or is already cleared.
        /// </summary>
        public void ResetEncounter()
        {
            if (currentState != RoomState.CombatActive && !isAwaitingBossDialogue) return;

            if (isAwaitingBossDialogue)
            {
                DialogueController.OnDialogueEnded -= HandleBossDialogueEnded;
                isAwaitingBossDialogue = false;
            }

            currentState = RoomState.Unexplored;
            isEncounterTriggered = false;
            RestoreLocationBeforeCombat();
            if (ActiveRoom == this) ActiveRoom = null;

            SetBarriersLocked(false);

            if (roomEnemies != null)
            {
                for (int i = 0; i < roomEnemies.Count; i++)
                {
                    GameObject enemyObj = roomEnemies[i];
                    if (enemyObj == null) continue;

                    EnemyUnit enemy = enemyObj.GetComponent<EnemyUnit>();
                    if (enemy != null)
                    {
                        enemy.Revive();
                        enemy.ClearTile();
                    }

                    if (i < enemyStartPoses.Count)
                    {
                        enemyObj.transform.SetPositionAndRotation(enemyStartPoses[i].position, enemyStartPoses[i].rotation);
                    }
                    enemyObj.SetActive(showEnemiesBeforeFight);
                }
            }

            if (generateGridOnCombat && GridManager.Instance != null)
            {
                GridManager.Instance.ClearGrid();
            }

            if (bossDialogueNpc != null)
            {
                bossDialogueNpc.transform.SetPositionAndRotation(bossDialogueNpcStartPose.position, bossDialogueNpcStartPose.rotation);
                bossDialogueNpc.gameObject.SetActive(true);
                PrepareBossDialogueNpc();
            }

            if (triggerCollider != null) triggerCollider.enabled = true;

            Debug.Log($"[DungeonRoomController] Encounter in '{roomLocation}' reset after a defeat; the fight starts again when the hero walks in.");
            OnRoomReset?.Invoke(this);
        }

        /// <summary>
        /// Legacy alias for OnCombatResolved for backwards compatibility.
        /// </summary>
        public void ClearRoom()
        {
            OnCombatResolved();
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// The combat grid for this fight: one in the room or beside it, the zone's own, or (in a zone built without
        /// one, such as Blackfen Marsh: Vili 2026-11-29 "the grid does not show and the game does not go on") a new
        /// grid made here in the room's scene, so it unloads with the zone. Unity's null check is used throughout,
        /// since a grid from the zone just left may still be referenced after it was destroyed.
        /// </summary>
        public GridManager FindOrCreateGrid()
        {
            GridManager grid = GetComponentInChildren<GridManager>();
            if (grid == null && transform.parent != null) grid = transform.parent.GetComponentInChildren<GridManager>();
            if (grid == null)
            {
                GridManager registered = GridManager.Instance;
                if (registered != null && registered.isActiveAndEnabled) grid = registered;
            }
            if (grid == null)
            {
                foreach (GridManager candidate in FindObjectsByType<GridManager>(FindObjectsSortMode.None))
                {
                    if (candidate.isActiveAndEnabled && candidate.gameObject.scene == gameObject.scene) { grid = candidate; break; }
                }
            }
            if (grid == null && generateGridOnCombat)
            {
                // a registered grid that is inactive would make the new one destroy itself in Awake
                GridManager.Instance = null;
                var gridObject = new GameObject(RuntimeGridName);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gridObject, gameObject.scene);
                grid = gridObject.AddComponent<GridManager>();
                Debug.Log($"[DungeonRoomController] '{roomLocation}' has no combat grid in its zone: made one.");
            }
            return grid;
        }

        /// <summary>Name of the grid a room makes when its zone has none.</summary>
        public const string RuntimeGridName = "CombatGrid_Runtime";

        /// <summary>
        /// Floor rectangle (world X/Z) the combat grid must stay inside: the authored gridAreaXZ,
        /// or this room's trigger box when none is set. Read from the collider's shape, so it also
        /// works after the trigger has been disabled.
        /// </summary>
        public Rect GetGridArea()
        {
            if (gridAreaXZ.width > 0f && gridAreaXZ.height > 0f) return gridAreaXZ;

            BoxCollider box = triggerCollider != null ? triggerCollider : GetComponent<BoxCollider>();
            if (box == null) return new Rect(0f, 0f, 0f, 0f);

            Vector3 c = transform.TransformPoint(box.center);
            Vector3 lossy = transform.lossyScale;
            float sizeX = Mathf.Abs(box.size.x * lossy.x);
            float sizeZ = Mathf.Abs(box.size.z * lossy.z);
            return new Rect(c.x - sizeX * 0.5f, c.z - sizeZ * 0.5f, sizeX, sizeZ);
        }

        /// <summary>
        /// Picks a grid center that keeps the hero at least two tiles inside the grid, so large rooms do
        /// not teleport them to a far edge, while the grid stays inside <paramref name="area"/>.
        /// An axis on which the grid is already as large as the area keeps its authored center.
        /// </summary>
        public static Vector3 ComputeGridCenter(Vector3 desiredCenter, Vector3 playerPos, int width, int height, float tileSize, Rect area)
        {
            bool hasArea = area.width > 0f && area.height > 0f;
            float x = FitAxis(desiredCenter.x, playerPos.x, (width - 1) * 0.5f * tileSize, tileSize,
                hasArea, area.xMin, area.xMax);
            float z = FitAxis(desiredCenter.z, playerPos.z, (height - 1) * 0.5f * tileSize, tileSize,
                hasArea, area.yMin, area.yMax);
            return new Vector3(x, desiredCenter.y, z);
        }

        private static float FitAxis(float center, float player, float halfSpan, float tileSize, bool hasArea, float areaMin, float areaMax)
        {
            // Outer tile edges must stay within the area: tile centers sit half a tile inside it
            float minCenter = areaMin + halfSpan + tileSize * 0.5f;
            float maxCenter = areaMax - halfSpan - tileSize * 0.5f;
            if (hasArea && minCenter > maxCenter) return center; // grid already spans the whole area

            float margin = Mathf.Min(PlayerEdgeMarginTiles * tileSize, halfSpan);
            if (player > center + halfSpan - margin) center = player - halfSpan + margin;
            else if (player < center - halfSpan + margin) center = player + halfSpan - margin;

            return hasArea ? Mathf.Clamp(center, minCenter, maxCenter) : center;
        }

        /// <summary>
        /// Puts the location back to where the hero stood before the fight (audit 2026-10-06: after the cellar
        /// rats it stayed "Cellar", so the castle song and the cellar banner followed the hero into the village).
        /// </summary>
        private void RestoreLocationBeforeCombat()
        {
            if (!hasLocationBeforeCombat) return;
            hasLocationBeforeCombat = false;
            GameManager.Instance?.SetLocation(locationBeforeCombat);
        }

        private void SetBarriersLocked(bool locked)
        {
            if (exitBarriers == null) return;

            foreach (var barrier in exitBarriers)
            {
                if (barrier != null)
                {
                    barrier.SetActive(locked);
                }
            }

            // Update walkability of tiles overlapping the barrier
            UpdateBarrierTilesWalkability(locked);
        }

        private bool IsTileOverlappingBarrier(GridTile tile)
        {
            if (tile == null || exitBarriers == null) return false;
            foreach (var barrier in exitBarriers)
            {
                if (barrier == null) continue;
                Collider col = barrier.GetComponent<Collider>();
                if (col != null)
                {
                    Vector3 tileCenter = tile.transform.position + Vector3.up * 0.5f;
                    Bounds b = col.bounds;
                    b.Expand(new Vector3(0.6f, 1.0f, 0.6f));
                    if (b.Contains(tileCenter) || b.Contains(tile.transform.position))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void UpdateBarrierTilesWalkability(bool locked)
        {
            GridManager grid = GridManager.Instance;
            if (grid == null || exitBarriers == null) return;

            foreach (var kvp in grid.Tiles)
            {
                GridTile tile = kvp.Value;
                if (tile != null && IsTileOverlappingBarrier(tile))
                {
                    tile.IsWalkable = !locked;
                    if (locked)
                    {
                        tile.IsOccupied = true;
                    }
                }
            }
        }

        private void HandleCombatEnded(bool isVictory)
        {
            // If combat was active in this room and ended in player victory, resolve the encounter
            if (currentState == RoomState.CombatActive && isVictory)
            {
                OnCombatResolved();
            }
        }

        private GridTile FindClosestWalkableTile(GridManager grid, Vector3 worldPos)
        {
            if (grid == null) return null;
            GridTile best = null;
            float bestDist = float.MaxValue;
            foreach (var kvp in grid.Tiles)
            {
                if (kvp.Value != null && kvp.Value.IsWalkable && !kvp.Value.IsOccupied && !IsTileOverlappingBarrier(kvp.Value))
                {
                    float d = Vector3.Distance(worldPos, kvp.Value.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = kvp.Value;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// Context menu action to snap all child components of the cellar room into exact alignment.
        /// Fixes any detached geometry, trigger, barrier, chest, or ladder.
        /// </summary>
        [ContextMenu("Align Cellar Components")]
        public void AlignCellarComponents()
        {
            Transform root = transform.parent != null ? transform.parent : transform;

            Transform geo = root.Find("Cellar_Geometry");
            if (geo != null)
            {
                geo.localPosition = Vector3.zero;

                // Ensure camera-blocking ceiling is removed for top-down isometric view
                Transform ceiling = geo.Find("Cellar_Ceiling");
                if (ceiling != null)
                {
                    DestroyImmediate(ceiling.gameObject);
                }

                // Ensure South wall is a cutaway half-wall without camera-blocking colliders
                Transform wallSouth = geo.Find("Wall_South");
                if (wallSouth != null)
                {
                    wallSouth.localPosition = new Vector3(0f, 0.6f, -9f);
                    wallSouth.localScale = new Vector3(18f, 1.2f, 1f);
                    Collider wsCol = wallSouth.GetComponent<Collider>();
                    if (wsCol != null) DestroyImmediate(wsCol);
                }
            }

            Transform lighting = root.Find("Cellar_Lighting");
            if (lighting != null) lighting.localPosition = Vector3.zero;

            Transform ladder = root.Find("Cellar_Exit_Ladder");
            if (ladder != null) ladder.localPosition = new Vector3(0f, 0f, -8.4f);

            Transform spawn = root.Find("Cellar_PlayerSpawnPoint");
            if (spawn != null) spawn.localPosition = new Vector3(0f, 0.2f, -5.0f);

            Transform barrier = root.Find("Cellar_Exit_Barrier");
            if (barrier != null) barrier.localPosition = new Vector3(0f, 0.6f, -7.5f); // low sill: keeps the ladder blocked without hiding the hero from the camera

            Transform chest = root.Find("Cellar_Reward_Chest");
            if (chest != null)
            {
                chest.localPosition = new Vector3(0f, 0f, 7.2f);
                ChestRewardInteraction chestReward = chest.GetComponent<ChestRewardInteraction>();
                if (chestReward == null)
                {
                    chestReward = chest.gameObject.AddComponent<ChestRewardInteraction>();
                }
                chestReward.GoldReward = 30;
                chestReward.EnsureChestCollider();
            }

            Transform enemies = root.Find("Cellar_Enemies");
            if (enemies != null) enemies.localPosition = Vector3.zero;

            Transform grid = root.Find("CombatGrid");
            if (grid != null) grid.localPosition = new Vector3(0f, 0.05f, 0f);

            transform.localPosition = new Vector3(0f, 2.0f, 0f);
            BoxCollider col = GetComponent<BoxCollider>();
            if (col != null)
            {
                col.center = Vector3.zero;
                col.size = new Vector3(15f, 4.5f, 13f);
            }
            Debug.Log($"[DungeonRoomController] Successfully aligned all components under root '{root.name}'.");
        }

        #endregion
    }
}
