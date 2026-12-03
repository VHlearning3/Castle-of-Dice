using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Waves in a fight of the Vargrave story (script v2, sections 5 and 9), attached to the fight's room when its zone
    /// loads (<see cref="VargraveEncounters.Prepare"/>), so the scene files stay as they are:
    /// <list type="bullet">
    /// <item>Marsh pumpkin field: on round 2 two more Gourdlings come out of the fog. On round 4, or as soon as the
    /// leader is below half health after that wave, Casimir's bats sweep the field and every enemy left flees: the fight is won.</item>
    /// <item>Elowen's Tower: the Bomb Gourd waits upstairs and bounces down the spiral stairs on round 2.</item>
    /// <item>Undercroft barracks: the Lantern Acolyte runs in from the back bunks on round 2 (2 + 1).</item>
    /// <item>Undercroft kitchen: from round 3 a carved pumpkin on the tables lights and wakes as a Gourdling each round (2 in all).</item>
    /// </list>
    /// A wave that has not come yet keeps the fight going: if the last enemy on the field falls first, it arrives at once.
    /// </summary>
    public class EncounterWaves : MonoBehaviour, IReinforcementSummoner
    {
        public enum Plan { None, MarshField, TowerStairs, Barracks, Kitchen }

        public const int MarshWaveRound = 2;
        public const int MarshWaveSize = 2;
        public const int MarshInterruptRound = 4;
        public const int ReserveRound = 2;
        public const int KitchenFirstRound = 3;
        public const int KitchenPumpkins = 2;

        [SerializeField] private Plan plan = Plan.None;

        private DungeonRoomController room;
        private readonly List<EnemyUnit> reserves = new List<EnemyUnit>();
        private readonly List<EnemyUnit> spawned = new List<EnemyUnit>();
        private bool fighting;
        private int lastRound;
        private bool waveArrived;
        private bool interrupted;
        private int kitchenWoken;

        public Plan WavePlan => plan;
        public bool WaveArrived => waveArrived;
        public bool Interrupted => interrupted;
        public int SpawnedCount => spawned.Count;
        public int ReserveCount => reserves.Count;
        public int KitchenWoken => kitchenWoken;

        public static Plan PlanFor(string roomKey)
        {
            switch (roomKey)
            {
                case VargraveQuest.MarshRoomKey: return Plan.MarshField;
                case VargraveQuest.TowerRoomKey: return Plan.TowerStairs;
                case VargraveQuest.BarracksRoomKey: return Plan.Barracks;
                case VargraveQuest.KitchenRoomKey: return Plan.Kitchen;
                default: return Plan.None;
            }
        }

        /// <summary>Adds the waves to a room that has some (by its roomKey). Returns null for other rooms.</summary>
        public static EncounterWaves Attach(DungeonRoomController room)
        {
            if (room == null) return null;
            Plan p = PlanFor(room.roomKey);
            if (p == Plan.None) return null;
            EncounterWaves waves = room.GetComponent<EncounterWaves>();
            if (waves == null) waves = room.gameObject.AddComponent<EncounterWaves>();
            waves.plan = p;
            waves.room = room;
            waves.Subscribe();
            waves.HideReservesBeforeFight();
            return waves;
        }

        private bool subscribed;

        private void OnEnable() => Subscribe();

        private void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            if (room == null) room = GetComponent<DungeonRoomController>();
            DungeonRoomController.OnRoomCombatStarted += HandleCombatStarted;
            DungeonRoomController.OnRoomReset += HandleRoomReset;
            TurnManager.OnUnitTurnStarted += HandleTurnStarted;
            TurnManager.OnCombatEnded += HandleCombatEnded;
            CombatUnit.OnAnyUnitDied += HandleUnitDied;
            if (!TurnManager.VictoryHolds.Contains(HasPendingWave)) TurnManager.VictoryHolds.Add(HasPendingWave);
        }

        private void OnDisable() => Unsubscribe();

        /// <summary>Stops listening to fights (tests in Edit Mode, where Unity sends no OnDestroy).</summary>
        public void Release() => Unsubscribe();

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            DungeonRoomController.OnRoomCombatStarted -= HandleCombatStarted;
            DungeonRoomController.OnRoomReset -= HandleRoomReset;
            TurnManager.OnUnitTurnStarted -= HandleTurnStarted;
            TurnManager.OnCombatEnded -= HandleCombatEnded;
            CombatUnit.OnAnyUnitDied -= HandleUnitDied;
            TurnManager.VictoryHolds.Remove(HasPendingWave);
        }

        #region Reserves (enemies of the room that come in later)

        /// <summary>The room's own enemies that wait for round 2: the tower's Bomb Gourd, the barracks' Acolyte.</summary>
        public bool HoldsBackAtStart(EnemyUnit ally)
        {
            if (ally == null) return false;
            switch (plan)
            {
                case Plan.TowerStairs: return ally is BombGourdUnit || (ally.UnitName ?? string.Empty).IndexOf("Bomb Gourd", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case Plan.Barracks: return ally is CultistCaster;
                default: return false;
            }
        }

        public void AddReserve(EnemyUnit ally)
        {
            if (ally != null && !reserves.Contains(ally)) reserves.Add(ally);
        }

        // A reserve must not stand in plain sight before the fight (the room shows its enemies): it comes from elsewhere
        private void HideReservesBeforeFight()
        {
            if (room == null || room.roomEnemies == null || room.CurrentState != RoomState.Unexplored) return;
            if (plan != Plan.TowerStairs && plan != Plan.Barracks) return;
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(HideReservesNextFrame());
            else HideReservesNow();
        }

        private IEnumerator HideReservesNextFrame()
        {
            yield return null; // after the room's own Start has shown its enemies
            HideReservesNow();
        }

        private void HideReservesNow()
        {
            if (room == null || room.CurrentState != RoomState.Unexplored) return;
            foreach (GameObject go in room.roomEnemies)
            {
                EnemyUnit unit = go != null ? go.GetComponent<EnemyUnit>() : null;
                if (unit != null && HoldsBackAtStart(unit)) go.SetActive(false);
            }
        }

        #endregion

        private void HandleCombatStarted(DungeonRoomController started)
        {
            if (started != room || room == null) return;
            DismissSpawned();
            fighting = true;
            lastRound = 0;
            waveArrived = false;
            interrupted = false;
            kitchenWoken = 0;
        }

        private void HandleRoomReset(DungeonRoomController reset)
        {
            if (reset != room) return;
            fighting = false;
            DismissSpawned();
            reserves.Clear();
            HideReservesBeforeFight();
        }

        private void DismissSpawned()
        {
            for (int i = 0; i < spawned.Count; i++) EnemyTactics.Dismiss(spawned[i]);
            spawned.Clear();
        }

        private void HandleCombatEnded(bool victory)
        {
            fighting = false;
        }

        /// <summary>True while this fight still owes a wave (the fight cannot be won before it has come).</summary>
        public bool HasPendingWave()
        {
            if (!fighting || interrupted) return false;
            switch (plan)
            {
                case Plan.MarshField: return !waveArrived;
                case Plan.TowerStairs:
                case Plan.Barracks: return !waveArrived && reserves.Count > 0;
                default: return false;
            }
        }

        private void HandleUnitDied(CombatUnit unit)
        {
            if (!fighting || !(unit is EnemyUnit) || !HasPendingWave()) return;
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive) return;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is EnemyUnit e && e.IsAlive) return;
            }
            // the field is empty but a wave is owed: it comes now
            BringWave();
        }

        private void HandleTurnStarted(CombatUnit unit)
        {
            TurnManager tm = TurnManager.Instance;
            if (!fighting || tm == null || !tm.IsCombatActive) return;
            int round = tm.TurnCounter;
            if (round != lastRound)
            {
                lastRound = round;
                OnRound(round);
            }
            if (plan == Plan.MarshField && waveArrived && !interrupted && LeaderBelowHalf()) Interrupt();
        }

        /// <summary>What a new round brings in this fight.</summary>
        public void OnRound(int round)
        {
            switch (plan)
            {
                case Plan.MarshField:
                    if (round >= MarshWaveRound && !waveArrived) BringWave();
                    if (round >= MarshInterruptRound && !interrupted) Interrupt();
                    break;
                case Plan.TowerStairs:
                case Plan.Barracks:
                    if (round >= ReserveRound && !waveArrived) BringWave();
                    break;
                case Plan.Kitchen:
                    if (round >= KitchenFirstRound && kitchenWoken < KitchenPumpkins) WakeKitchenPumpkin();
                    break;
            }
        }

        private static bool LeaderBelowHalf()
        {
            PlayerUnit hero = Party.Leader;
            return hero != null && hero.IsAlive && hero.CurrentHP * 2 < hero.MaxHP;
        }

        /// <summary>Brings this fight's wave in: the marsh's Gourdlings, or the room's reserves.</summary>
        public void BringWave()
        {
            if (waveArrived) return;
            waveArrived = true;
            GridManager grid = GridManager.Instance;
            if (grid == null) return;

            if (plan == Plan.MarshField)
            {
                int came = 0;
                for (int i = 0; i < MarshWaveSize; i++)
                {
                    if (SpawnGourdling(grid, 4, 8) != null) came++;
                }
                if (came > 0) EnemyTactics.Log($"The fog stirs: {came} more Gourdling{(came == 1 ? "" : "s")} scuttle out of it!");
                return;
            }

            for (int i = 0; i < reserves.Count; i++)
            {
                EnemyUnit unit = reserves[i];
                if (unit == null || unit.gameObject.activeSelf) continue;
                unit.gameObject.SetActive(true);
                if (!unit.IsAlive) unit.Revive();
                unit.EnsureInitialized();
                GridTile tile = grid.FindClosestWalkableTile(unit.transform.position);
                if (tile == null || tile.IsOccupied) tile = FarTile(grid, 3, 8);
                if (tile == null)
                {
                    unit.gameObject.SetActive(false);
                    continue;
                }
                unit.MoveToTile(tile);
                PlayerUnit hero = Party.Leader;
                if (hero != null) unit.FaceTowards(hero.transform.position);
                TurnManager.Instance?.AddCombatant(unit);
                if (room != null) room.RegisterReinforcement(unit);
                EnemyTactics.Log(plan == Plan.TowerStairs
                    ? $"Something round and orange bounces down the spiral stairs: a {unit.UnitName}!"
                    : $"A {unit.UnitName} bursts in from the back bunks, lantern swinging!");
            }
        }

        private void WakeKitchenPumpkin()
        {
            GridManager grid = GridManager.Instance;
            if (grid == null) return;
            EnemyUnit gourd = SpawnGourdling(grid, 2, 6);
            if (gourd == null) return;
            kitchenWoken++;
            EnemyTactics.Log("A candle flares inside a carved pumpkin on the table. It opens its eyes and drops to the floor: a Gourdling!");
        }

        private EnemyUnit SpawnGourdling(GridManager grid, int minFromHero, int maxFromHero)
        {
            GridTile tile = FarTile(grid, minFromHero, maxFromHero);
            if (tile == null) return null;
            PlayerUnit hero = Party.Leader;
            Vector3 look = hero != null ? hero.transform.position : transform.position;
            EnemyUnit gourd = EnemyTactics.Summon<EnemyUnit>(EnemyTactics.Gourdling, tile, look,
                u => { if (u.UnitName == "Combatant") { u.ConfigureStats("Gourdling", 12, 11, 3, 3); u.ConfigureDamageDice(1, 6, 0); } });
            if (gourd == null) return null;
            spawned.Add(gourd);
            if (room != null) room.RegisterReinforcement(gourd);
            return gourd;
        }

        // A free tile some way from the leader, on the enemies' side when one of them still stands
        private GridTile FarTile(GridManager grid, int min, int max)
        {
            PlayerUnit hero = Party.Leader;
            Vector2Int heroPos = hero != null ? hero.GridPosition : Vector2Int.zero;
            Vector2Int prefer = grid.GetGridPosition(transform.position);
            TurnManager tm = TurnManager.Instance;
            if (tm != null)
            {
                IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] is EnemyUnit e && e.IsAlive) { prefer = e.GridPosition; break; }
                }
            }
            return EnemyTactics.FreeTile(grid, heroPos, min, max, prefer) ?? EnemyTactics.FreeTile(grid, heroPos, 2, 99, prefer);
        }

        /// <summary>
        /// The marsh: a storm of bats crosses the field, the cult and its pumpkins run, and the fight is won. Casimir
        /// steps out of the fog (the story continues from the room being cleared).
        /// </summary>
        public void Interrupt()
        {
            if (interrupted) return;
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive) return;
            interrupted = true;
            StoryFlags.Set(VargraveQuest.MarshInterruptedFlag);
            EnemyTactics.Log("A storm of bats tears across the pumpkin field! The cultists drop their sickles and run for the fog.");

            PlayerUnit hero = Party.Leader;
            if (hero != null && Application.isPlaying)
            {
                Vector3 right = Vector3.right * 14f;
                VargraveEncounters.BatFlyover(hero.transform.position - right, hero.transform.position + right);
            }

            CombatUnit[] units = new CombatUnit[tm.ActiveUnits.Count];
            for (int i = 0; i < units.Length; i++) units[i] = tm.ActiveUnits[i];
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] is EnemyUnit e && e.IsAlive) e.Flee($"{e.UnitName} flees into the fog.");
            }
        }
    }
}
