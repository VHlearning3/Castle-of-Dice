using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.Bosses
{
    /// <summary>
    /// Library & Arcane Wing Boss: Shadow Witch.
    /// A real caster (critical review B5): he fires a 4-tile shadow bolt (2d4+3) from a distance and teleports away
    /// from a hero who closes in; she never walks, every move is a teleport of at most 4 tiles (Vili, 2026-10-07).
    /// When hit she teleports away too, but at most every other turn.
    /// Spawns one illusionary decoy (Mirror Image) that also fires weaker shadow bolts.
    /// Pre-combat hook: If the player passed the DC 14 Arcane Heresy check, the true Malakor is revealed immediately.
    /// Scholar Elisa (the mage) always sees through her glamour (Vili, 2026-10-06): the true Witch is shown, and every
    /// mirror image is visible but shatters as soon as a turn begins.
    /// </summary>
    public class ShadowMageMalakorBoss : EnemyUnit, IReinforcementSummoner
    {
        #region Serialized Fields

        [Header("Illusion & Teleportation")]
        [Tooltip("Prefab instantiated for decoy illusions.")]
        [SerializeField] private GameObject illusionPrefab;

        [Tooltip("Number of illusion decoys summoned (reduced to 1 for solo hero pacing).")]
        [SerializeField] private int decoyCount = 1;

        [Header("Dialogue Hook")]
        [Tooltip("Tag identifying successful Arcane Heresy dialogue check.")]
        [SerializeField] private string arcaneHeresyTag = "ArcaneHeresy";

        #endregion

        #region Private State

        private bool isRealMalakorRevealed = false;
        private bool hasSpawnedIllusions = false;

        // Turns before the next teleport-on-hit (he can blink away at most every other turn)
        private int teleportCooldown;

        /// <summary>Range of Malakor's and his mirror image's shadow bolt.</summary>
        public const int ShadowBoltRange = 4;
        private readonly List<EnemyUnit> activeDecoys = new List<EnemyUnit>();
        private readonly List<EnemyUnit> conjuredDecoys = new List<EnemyUnit>();

        // The mage sees through the glamour: mirror images shatter as soon as a turn begins
        private bool seesThrough;

        #endregion

        #region Public Properties

        /// <summary>Whether the genuine Malakor is revealed through arcane insight.</summary>
        public bool IsRealMalakorRevealed => isRealMalakorRevealed;

        /// <summary>Active mirror image decoys on the grid.</summary>
        public IReadOnlyList<EnemyUnit> ActiveDecoys => activeDecoys;

        #endregion

        #region Events

        /// <summary>Fired when Malakor teleports: (boss, fromPos, toPos).</summary>
        public static event Action<ShadowMageMalakorBoss, Vector2Int, Vector2Int> OnBossTeleported;

        /// <summary>Fired when mirror illusions are conjured.</summary>
        public static event Action<ShadowMageMalakorBoss, int> OnIllusionsSpawned;

        #endregion

        #region Initialization

        public override void InitializeUnit()
        {
            unitName = "Shadow Witch";
            maxHP = 44;
            currentHP = maxHP;
            armorClass = 13;
            attackDamage = 8;
            attackBonus = 5;
            movementRange = 3;
            ConfigureDamageDice(2, 4, 3); // shadow bolt, average 8 like the old flat hit
            ConfigureAttackRange(ShadowBoltRange);
            ConfigureInitiative(2);

            // A retry after the hero falls starts the fight over: the first hit casts Mirror Image again
            hasSpawnedIllusions = false;
            teleportCooldown = 0;
            activeDecoys.Clear();

            base.InitializeUnit();

            seesThrough = HeroSeesThroughGlamour(FindAnyObjectByType<PlayerUnit>());
            CheckArcaneHeresyDebuff();
            AdoptStandingDecoys();

            // Illusions conjured in an earlier attempt vanish; decoys placed in the room are revived with it
            for (int i = 0; i < conjuredDecoys.Count; i++)
            {
                if (conjuredDecoys[i] == null) continue;
                conjuredDecoys[i].gameObject.SetActive(false); // leaves this frame's combat roll-call at once
                if (Application.isPlaying) Destroy(conjuredDecoys[i].gameObject);
                else DestroyImmediate(conjuredDecoys[i].gameObject);
            }
            conjuredDecoys.Clear();
        }

        /// <summary>Name an illusion shows: Malakor's own unless Arcane Heresy exposed the trick.</summary>
        private string DecoyDisplayName => isRealMalakorRevealed ? "[Decoy] Shadow Illusion" : "Shadow Witch";

        /// <summary>
        /// A decoy placed in the Library with the boss is his mirror image: it wears Malakor's name
        /// (so only Arcane Heresy tells them apart) and counts towards the one-clone cap.
        /// </summary>
        private void AdoptStandingDecoys()
        {
            // Inactive ones too: the room may wake the decoy after the boss, or revive it after him on a retry
            EnemyUnit[] enemies = FindObjectsByType<EnemyUnit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyUnit unit = enemies[i];
                if (unit == null || unit == this || unit is ShadowMageMalakorBoss || conjuredDecoys.Contains(unit)) continue;
                if (unit.name.IndexOf("Decoy", StringComparison.OrdinalIgnoreCase) < 0) continue;

                unit.SetDisplayName(DecoyDisplayName);
                ArmDecoy(unit);
                if (!activeDecoys.Contains(unit)) activeDecoys.Add(unit);
            }
        }

        private int CountLivingDecoys()
        {
            int count = 0;
            for (int i = 0; i < activeDecoys.Count; i++)
            {
                if (activeDecoys[i] != null && activeDecoys[i].IsAlive) count++;
            }
            return count;
        }

        private void CheckArcaneHeresyDebuff()
        {
            DialogueController dialogue = DialogueController.Instance;
            // The mage's arcane debate (critical review C8) pierces the glamour too
            if (seesThrough || StoryFlags.Has(BossChoices.MalakorShakenFlag)) isRealMalakorRevealed = true;

            if (dialogue != null && (dialogue.HasCombatDebuff(arcaneHeresyTag) || dialogue.HasCombatDebuff("MalakorRevealed")))
            {
                isRealMalakorRevealed = true;
                dialogue.ConsumeCombatDebuff(arcaneHeresyTag);
                dialogue.ConsumeCombatDebuff("MalakorRevealed");
            }

            // Once pierced, the glamour stays pierced on a retry
            if (isRealMalakorRevealed)
            {
                unitName = "[True] Shadow Witch";
                Debug.Log("[ShadowMageMalakor] Arcane Heresy check succeeded! Malakor's true form is pierced through his glamour!");
            }
        }

        #endregion

        #region Combat Lifecycle

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            // Facing Queen Isolde's ring she always yields instead of dying: a killing blow leaves her on her knees
            if (IsAlive && !MoraleTested && amount >= currentHP && TurnManager.Instance != null && TurnManager.Instance.IsCombatActive
                && UI.CombatUIController.HeroHasQueensRing())
            {
                amount = currentHP - 1;
            }

            base.TakeDamage(amount, isCritical);

            // At a fifth of her health she may yield; a hero carrying Queen Isolde's ring makes her yield for sure
            // (Vili, 2026-10-06)
            if (IsAlive && TryYield()) return;

            if (IsAlive)
            {
                // First hit spawns illusions if not yet created
                if (!hasSpawnedIllusions)
                {
                    SpawnIllusionDecoys();
                }

                // Teleport to a safe grid coordinate upon sustaining damage, at most every other turn
                if (teleportCooldown <= 0)
                {
                    TeleportToRandomTile();
                    teleportCooldown = 2;
                }
            }
        }

        protected override void OnTurnActionFinished()
        {
            base.OnTurnActionFinished();
            if (teleportCooldown > 0) teleportCooldown--;
        }

        #region Surrender

        /// <summary>Health fraction at which the Witch thinks of yielding.</summary>
        public const float YieldThreshold = 0.2f;

        /// <summary>Story flag: the Witch yielded to the Queen's ring.</summary>
        public const string YieldedToRingFlag = BossChoices.MalakorYieldedToRingFlag;

        /// <summary>Story flag: the Witch yielded in the fight (to the ring or losing her nerve).</summary>
        public const string YieldedFlag = "MalakorYielded";

        // STR, DEX, CON, INT, WIS, CHA: a frail body, a sharp mind
        private static readonly int[] WitchSaves = { -1, 2, 1, 4, 3, 2 };

        /// <summary>The Witch's saving throws.</summary>
        protected override int[] SaveProfile => WitchSaves;

        /// <summary>XP for beating this enemy (Vili, 2026-10-12).</summary>
        public override int ExperienceValue => ExperienceTable.WitchXP;

        /// <summary>The Shadow Witch can surrender (Vili, 2026-10-06).</summary>
        public override bool CanSurrender => true;

        private bool TryYield()
        {
            bool ring = UI.CombatUIController.HeroHasQueensRing();
            string message = ring
                ? "The Shadow Witch sees Queen Isolde's ring and lowers her hands: \"Enough. I yield.\""
                : "The Shadow Witch staggers: \"Enough! I yield!\"";
            if (!CheckMorale(YieldThreshold, ring, message)) return false;

            StoryFlags.Set(YieldedFlag);
            if (ring) StoryFlags.Set(YieldedToRingFlag);

            // Her mirror images fade with her will to fight
            for (int i = 0; i < activeDecoys.Count; i++)
            {
                EnemyUnit decoy = activeDecoys[i];
                if (decoy != null && decoy.IsAlive && decoy.gameObject.activeInHierarchy) decoy.Die();
            }
            return true;
        }

        #endregion

        /// <summary>
        /// After the mage's debate his standing mirror image never joins the fight (it waits hidden).
        /// </summary>
        public bool HoldsBackAtStart(EnemyUnit ally)
        {
            return ally != null && ally != this && !seesThrough && StoryFlags.Has(BossChoices.MalakorShakenFlag)
                && ally.name.IndexOf("Decoy", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Held-back mirror images are simply left out.</summary>
        public void AddReserve(EnemyUnit ally)
        {
            activeDecoys.Remove(ally);
        }

        /// <summary>Turns before Malakor can teleport away from a hit again (0 = he will).</summary>
        public int TeleportCooldown => teleportCooldown;

        /// <summary>The mirror image fights too: a weaker 4-tile shadow bolt.</summary>
        private static void ArmDecoy(EnemyUnit decoy)
        {
            if (decoy == null) return;
            decoy.ConfigureAttackRange(ShadowBoltRange);
            decoy.ConfigureDamageDice(1, 6, 0);
        }

        #endregion

        #region The Mage Sees Through

        /// <summary>Scholar Elisa (the mage) always sees through the Witch's glamour.</summary>
        public static bool HeroSeesThroughGlamour(PlayerUnit hero)
        {
            return hero != null && hero.CharacterClass != null && hero.CharacterClass.ClassType == CharacterClassType.Mage;
        }

        /// <summary>Whether this fight's hero sees through the glamour.</summary>
        public bool SeesThrough => seesThrough;

        private void OnEnable()
        {
            TurnManager.OnUnitTurnStarted += HandleTurnStarted;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            TurnManager.OnUnitTurnStarted -= HandleTurnStarted;
        }

        private void HandleTurnStarted(CombatUnit unit)
        {
            if (seesThrough && IsAlive) ShatterMirrorImages();
        }

        /// <summary>
        /// The mage sees the mirror images for what they are: each living one shatters. Called as every turn
        /// begins, so the images are seen on the battlefield but never get to act. Returns how many shattered.
        /// </summary>
        public int ShatterMirrorImages()
        {
            int shattered = 0;
            for (int i = 0; i < activeDecoys.Count; i++)
            {
                EnemyUnit decoy = activeDecoys[i];
                if (decoy == null || !decoy.IsAlive || !decoy.gameObject.activeInHierarchy) continue;

                World.FloatingCombatText.Instance?.ShowText(decoy.transform.position + Vector3.up * 2f, "SHATTERED!", new Color(0.75f, 0.6f, 1f));
                decoy.Die();
                shattered++;
            }
            if (shattered > 0)
            {
                string message = "Elisa sees through the illusion: the mirror image shatters!";
                Debug.Log("[ShadowMageMalakor] " + message);
                UI.CombatUIController.Instance?.LogCombatMessage(message);
            }
            return shattered;
        }

        #endregion

        #region Teleportation

        /// <summary>How far the Witch teleports, on her turn and when she escapes a hit (Vili, 2026-10-07).</summary>
        public const int TeleportRange = 4;

        // Seconds her turn waits for the vanish/appear effect before she casts
        private const float TeleportSettleSeconds = 0.55f;

        /// <summary>
        /// The Witch never walks: every move her AI picks is a teleport to that tile, at most
        /// <see cref="TeleportRange"/> tiles away (the nearest open tile to it when it is further). Teleporting
        /// gives the hero no reaction attack.
        /// </summary>
        public override void WalkToTile(GridTile tile, Action onArrived = null)
        {
            GridManager grid = GridManager.Instance;
            if (tile == null || grid == null)
            {
                base.WalkToTile(tile, onArrived);
                return;
            }

            GridTile destination = ClampToTeleportRange(tile, grid);
            if (destination == null || destination == CurrentTile)
            {
                onArrived?.Invoke();
                return;
            }

            TeleportTo(destination, "teleports through the shadows");
            HoldAsWalking(TeleportSettleSeconds, onArrived);
        }

        /// <summary>
        /// <paramref name="wanted"/> when it is within teleport range, otherwise the free tile within range closest to it.
        /// </summary>
        public GridTile ClampToTeleportRange(GridTile wanted, GridManager grid)
        {
            if (wanted == null || grid == null) return null;
            if (grid.GetDistance(gridPosition, wanted.GridPosition) <= TeleportRange) return wanted;

            GridTile best = null;
            int bestDistance = int.MaxValue;
            foreach (var kvp in grid.Tiles)
            {
                GridTile tile = kvp.Value;
                if (tile == null || !tile.IsWalkable || tile.IsOccupied) continue;
                if (grid.GetDistance(gridPosition, tile.GridPosition) > TeleportRange) continue;

                int toWanted = grid.GetDistance(tile.GridPosition, wanted.GridPosition);
                if (toWanted < bestDistance)
                {
                    bestDistance = toWanted;
                    best = tile;
                }
            }
            return best;
        }

        /// <summary>
        /// Teleports the Witch away from a hit to a random free tile 2 to <see cref="TeleportRange"/> tiles away.
        /// </summary>
        public void TeleportToRandomTile()
        {
            GridManager grid = GridManager.Instance;
            if (grid == null) return;

            List<GridTile> candidateTiles = new List<GridTile>();
            foreach (var kvp in grid.Tiles)
            {
                GridTile tile = kvp.Value;
                if (tile != null && tile.IsWalkable && !tile.IsOccupied)
                {
                    int dist = grid.GetDistance(gridPosition, tile.GridPosition);
                    if (dist >= 2 && dist <= TeleportRange)
                    {
                        candidateTiles.Add(tile);
                    }
                }
            }

            if (candidateTiles.Count > 0)
            {
                TeleportTo(candidateTiles[UnityEngine.Random.Range(0, candidateTiles.Count)], "slips away through the shadows");
            }
        }

        private void TeleportTo(GridTile tile, string verb)
        {
            Vector2Int previousPos = gridPosition;
            Vector3 previousWorldPos = transform.position;
            MoveToTile(tile);
            AbilityVfx.PlayMalakorTeleport(this, previousWorldPos);

            int tiles = GridManager.Instance != null ? GridManager.Instance.GetDistance(previousPos, tile.GridPosition) : 0;
            string message = $"The Shadow Witch {verb} ({tiles} {(tiles == 1 ? "tile" : "tiles")}).";
            Debug.Log($"[ShadowMageMalakor] {message} {previousPos} -> {tile.GridPosition}");
            UI.CombatUIController.Instance?.LogCombatMessage(message);
            OnBossTeleported?.Invoke(this, previousPos, tile.GridPosition);
        }

        #endregion

        #region Illusion Decoys

        /// <summary>
        /// Spawns mirror illusion clones across the battlefield.
        /// </summary>
        public void SpawnIllusionDecoys()
        {
            hasSpawnedIllusions = true;

            // Shaken by the mage's debate, he cannot hold the mirror spell
            if (!seesThrough && StoryFlags.Has(BossChoices.MalakorShakenFlag))
            {
                Debug.Log("[ShadowMageMalakor] Shaken, Malakor's mirror spell fizzles.");
                return;
            }

            // Only one mirror image at a time (solo hero pacing); a standing decoy already fills the slot
            int toSpawn = decoyCount - CountLivingDecoys();
            if (toSpawn <= 0) return;

            GridManager grid = GridManager.Instance;
            if (grid == null) return;

            Debug.Log("[ShadowMageMalakor] \"Which of us is real, mortal?\" Malakor casts Mirror Image!");

            int spawned = 0;
            foreach (var kvp in grid.Tiles)
            {
                GridTile tile = kvp.Value;
                if (tile != null && tile.IsWalkable && !tile.IsOccupied && tile.GridPosition != gridPosition)
                {
                    int dist = grid.GetDistance(gridPosition, tile.GridPosition);
                    if (dist >= 2 && dist <= 5)
                    {
                        CreateDecoyUnit(tile);
                        spawned++;
                        if (spawned >= toSpawn) break;
                    }
                }
            }

            OnIllusionsSpawned?.Invoke(this, spawned);
        }

        private void CreateDecoyUnit(GridTile tile)
        {
            GameObject decoyObj;
            if (illusionPrefab != null)
            {
                decoyObj = Instantiate(illusionPrefab, tile.transform.position, Quaternion.identity);
            }
            else
            {
                decoyObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                decoyObj.transform.position = tile.transform.position;
            }

            decoyObj.name = isRealMalakorRevealed ? "[Decoy] Shadow Illusion" : "Shadow Witch";

            EnemyUnit decoyUnit = decoyObj.GetComponent<EnemyUnit>();
            if (decoyUnit == null)
            {
                decoyUnit = decoyObj.AddComponent<EnemyUnit>();
            }

            if (illusionPrefab == null)
            {
                // Same profile as the Library's standing Shadow Decoy (ZoneSceneBuilder)
                decoyUnit.ConfigureStats(DecoyDisplayName, hp: 18, ac: 12, damage: 4, bonus: 2);
            }
            else
            {
                decoyUnit.SetDisplayName(DecoyDisplayName);
            }

            decoyUnit.DropsLoot = false; // illusions leave no gold behind
            ArmDecoy(decoyUnit);
            decoyUnit.InitializeUnit();
            decoyUnit.MoveToTile(tile);
            activeDecoys.Add(decoyUnit);
            conjuredDecoys.Add(decoyUnit);

            TurnManager.Instance?.AddCombatant(decoyUnit);
        }

        #endregion
    }
}
