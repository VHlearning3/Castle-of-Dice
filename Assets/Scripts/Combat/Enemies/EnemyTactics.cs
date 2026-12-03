using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Shared pieces of the special enemies (2026-12-03): the 3x3 blast of Bomb Gourds and smugglers' bombs, picking
    /// free tiles for teleports and summons, and bringing a new enemy from a Resources prefab into the running fight.
    /// </summary>
    public static class EnemyTactics
    {
        /// <summary>Folder under Resources that holds one ready EnemyUnit prefab per enemy (built by EnemiesV2Setup).</summary>
        public const string PrefabFolder = "Enemies/";

        public const string Gourdling = "Enemy_Gourdling";
        public const string BombGourd = "Enemy_BombGourd";
        public const string HollowReaper = "Enemy_HollowReaper";
        public const string LanternAcolyte = "Enemy_LanternAcolyte";
        public const string BatSwarm = "Enemy_BatSwarm";
        public const string CaveBatSwarm = "Enemy_CaveBatSwarm";
        public const string BogWisp = "Enemy_BogWisp";
        public const string Casimir = "Enemy_Casimir";
        public const string CrownLantern = "Enemy_CrownLantern";
        public const string MoonfangWolf = "Enemy_MoonfangWolf";
        public const string Thornling = "Enemy_Thornling";
        public const string DeadMiner = "Enemy_DeadMiner";
        public const string PactAcolyte = "Enemy_PactAcolyte";
        public const string BoundTome = "Enemy_BoundTome";
        public const string SmugglerCutthroat = "Enemy_SmugglerCutthroat";
        public const string SmugglerPowderman = "Enemy_SmugglerPowderman";

        private static readonly List<CombatUnit> blastBuffer = new List<CombatUnit>(8);

        /// <summary>
        /// A blast over the 3x3 around <paramref name="center"/>: one damage roll of <paramref name="diceCount"/>d<paramref name="diceSides"/>
        /// for everyone in it but <paramref name="source"/>, friend or foe, halved by a DEX save against <paramref name="dexDC"/>.
        /// Counts as fire unless <paramref name="fire"/> is false. Returns the damage rolled (before saves).
        /// </summary>
        public static int Blast(Vector2Int center, CombatUnit source, int diceCount, int diceSides, int dexDC, string blastName, bool heroesOnly = false, bool fire = true)
        {
            GridManager grid = GridManager.Instance;
            TurnManager tm = TurnManager.Instance;
            int damage = DiceSystem.RollDamage(diceCount, diceSides);
            Debug.Log($"[EnemyTactics] {blastName} at {center}: {damage} damage in the 3x3 (DEX DC {dexDC} halves).");
            UI.CombatUIController.Instance?.LogCombatMessage($"{blastName}! {damage} damage to everyone next to it (DEX save, DC {dexDC}, halves).");
            if (grid == null || tm == null) return damage;
            if (Application.isPlaying && fire)
            {
                AbilityVfx.PlayExplosion(grid.GetWorldPosition(center));
                AbilityVfx.PlayCameraShake(0.25f, 0.12f);
            }

            blastBuffer.Clear();
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                if (u == null || u == source || !u.IsAlive) continue;
                if (heroesOnly && !(u is PlayerUnit)) continue;
                if (grid.GetDistance(center, u.GridPosition) <= 1) blastBuffer.Add(u);
            }

            // a copy: a hurt Bomb Gourd goes off itself and reuses the buffer
            CombatUnit[] caught = blastBuffer.ToArray();
            for (int i = 0; i < caught.Length; i++)
            {
                CombatUnit u = caught[i];
                if (u == null || !u.IsAlive) continue;
                if (u is PlayerUnit hero)
                {
                    CombatRules.RollHeroSave(hero, HeroAttribute.Dexterity, dexDC, blastName + " / Dexterity save", save =>
                    {
                        if (hero == null || !hero.IsAlive) return;
                        if (fire) CombatRules.BeginFire();
                        hero.TakeDamage(save.isSuccess ? damage / 2 : damage);
                        if (fire) CombatRules.EndFire();
                    });
                }
                else if (u is EnemyUnit enemy)
                {
                    DiceResult save = CombatRules.RollEnemySave(enemy, HeroAttribute.Dexterity, dexDC, blastName);
                    if (!enemy.IsAlive) continue;
                    if (fire) CombatRules.BeginFire();
                    enemy.TakeDamage(save.isSuccess ? damage / 2 : damage);
                    if (fire) CombatRules.EndFire();
                }
            }
            return damage;
        }

        /// <summary>
        /// A free walkable tile <paramref name="minDistance"/>..<paramref name="maxDistance"/> tiles from <paramref name="around"/>,
        /// the one nearest to <paramref name="preferNear"/> (or a random one when <paramref name="random"/>). Null when there is none.
        /// </summary>
        public static GridTile FreeTile(GridManager grid, Vector2Int around, int minDistance, int maxDistance, Vector2Int preferNear, bool random = false,
            Vector2Int? within = null, int withinRange = 0)
        {
            if (grid == null) return null;
            GridTile best = null;
            int bestScore = int.MaxValue;
            int seen = 0;
            foreach (var kvp in grid.Tiles)
            {
                GridTile t = kvp.Value;
                if (t == null || !t.IsWalkable || t.IsOccupied || t.Barrel != null) continue;
                int d = grid.GetDistance(around, t.GridPosition);
                if (d < minDistance || d > maxDistance) continue;
                if (within.HasValue && grid.GetDistance(within.Value, t.GridPosition) > withinRange) continue;
                if (random)
                {
                    seen++;
                    if (Random.Range(0, seen) == 0) best = t;
                    continue;
                }
                int score = grid.GetDistance(preferNear, t.GridPosition);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }
            return best;
        }

        /// <summary>
        /// Brings a new enemy into the running fight on <paramref name="tile"/>: the Resources prefab
        /// <paramref name="prefabName"/> when it exists, otherwise a bare unit of type <typeparamref name="T"/>. It joins the turn
        /// order and counts towards the room's XP. Returns null when the tile is taken.
        /// </summary>
        public static T Summon<T>(string prefabName, GridTile tile, Vector3 lookAt, System.Action<T> configure = null) where T : EnemyUnit
        {
            if (tile == null || tile.IsOccupied) return null;
            GameObject prefab = Resources.Load<GameObject>(PrefabFolder + prefabName);
            GameObject go;
            if (prefab != null && prefab.GetComponent<T>() != null)
            {
                go = Object.Instantiate(prefab);
            }
            else
            {
                go = new GameObject(prefabName) { tag = "Enemy" };
                CapsuleCollider col = go.AddComponent<CapsuleCollider>();
                col.height = 1.6f;
                col.radius = 0.45f;
                go.AddComponent<T>();
            }
            go.name = prefabName + "_Summoned";
            go.SetActive(true);
            T unit = go.GetComponent<T>();
            configure?.Invoke(unit);
            unit.EnsureInitialized();
            unit.MoveToTile(tile);
            unit.FaceTowards(lookAt);
            TurnManager.Instance?.AddCombatant(unit);
            World.DungeonRoomController.ActiveRoom?.RegisterReinforcement(unit);
            if (Application.isPlaying) AbilityVfx.PlayVanish(unit);
            return unit;
        }

        /// <summary>Removes a summoned unit for good (a retry of the fight, the end of a wave).</summary>
        public static void Dismiss(EnemyUnit unit)
        {
            if (unit == null) return;
            unit.ClearTile();
            if (Application.isPlaying) Object.Destroy(unit.gameObject);
            else Object.DestroyImmediate(unit.gameObject);
        }

        /// <summary>Whether a living ally of <paramref name="self"/> stands next to <paramref name="target"/>.</summary>
        public static bool AllyNextTo(EnemyUnit self, CombatUnit target)
        {
            GridManager grid = GridManager.Instance;
            TurnManager tm = TurnManager.Instance;
            if (grid == null || tm == null || target == null) return false;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is EnemyUnit ally && ally != self && ally.IsAlive && grid.GetDistance(ally.GridPosition, target.GridPosition) <= 1) return true;
            }
            return false;
        }

        /// <summary>Living enemies in the running fight whose name contains <paramref name="namePart"/>.</summary>
        public static int CountLiving(string namePart, EnemyUnit except = null)
        {
            TurnManager tm = TurnManager.Instance;
            if (tm == null) return 0;
            int n = 0;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is EnemyUnit e && e != except && e.IsAlive && e.UnitName.IndexOf(namePart, System.StringComparison.OrdinalIgnoreCase) >= 0) n++;
            }
            return n;
        }

        /// <summary>A pumpkin creature of the Hollow Harvest (Gourdling, Bomb Gourd, Pumpkin Brute).</summary>
        public static bool IsPumpkin(EnemyUnit unit)
        {
            if (unit == null) return false;
            string n = unit.UnitName ?? string.Empty;
            return n.IndexOf("Gourd", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Pumpkin", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static void Log(string message)
        {
            Debug.Log("[Enemy] " + message);
            UI.CombatUIController.Instance?.LogCombatMessage(message);
        }
    }
}
