using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// The heroes the player controls (BG3-style party, Vili 2026-11-29). Every hero registers itself here when it
    /// wakes, and gameplay code asks <see cref="Leader"/> for "the hero" instead of searching the scene.
    /// With a single hero this behaves exactly like <c>FindAnyObjectByType&lt;PlayerUnit&gt;()</c> did: when no hero
    /// has registered yet (edit-mode tests, a script whose Awake runs before the hero's), the scene search is the
    /// fallback.
    /// </summary>
    public static class Party
    {
        /// <summary>Most heroes that travel together.</summary>
        public const int MaxSize = 3;

        private static readonly List<PlayerUnit> registered = new List<PlayerUnit>(MaxSize + 1);
        private static readonly List<PlayerUnit> activeBuffer = new List<PlayerUnit>(MaxSize + 1);
        private static PlayerUnit leader;

        /// <summary>Raised when the controlled hero changes: (previous, current). Either can be null.</summary>
        public static event Action<PlayerUnit, PlayerUnit> OnLeaderChanged;

        /// <summary>Raised when a hero joins or leaves the registry.</summary>
        public static event Action OnMembersChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            registered.Clear();
            activeBuffer.Clear();
            leader = null;
            OnLeaderChanged = null;
            OnMembersChanged = null;
        }

        /// <summary>
        /// The hero the player controls now: the chosen leader while it is active, otherwise the first active
        /// registered hero that is not a companion (the scene's own hero). A companion leads only when chosen
        /// with <see cref="SetLeader"/>. When no hero has registered at all, any active hero in the loaded scenes.
        /// </summary>
        public static PlayerUnit Leader
        {
            get
            {
                if (IsActive(leader)) return leader;
                bool anyRegistered = false;
                for (int i = 0; i < registered.Count; i++)
                {
                    PlayerUnit hero = registered[i];
                    if (hero == null) continue;
                    anyRegistered = true;
                    if (!hero.IsCompanion && hero.gameObject.activeInHierarchy) return hero;
                }
                return anyRegistered ? null : UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();
            }
        }

        /// <summary>
        /// The hero the player is controlling this moment: in a fight, the hero whose turn it is; otherwise the
        /// <see cref="Leader"/>. The combat bar, the hero orb, potions and combat items act for this hero.
        /// </summary>
        public static PlayerUnit Acting
        {
            get
            {
                TurnManager tm = TurnManager.Instance;
                if (tm != null && tm.IsCombatActive && tm.CurrentActiveUnit is PlayerUnit turnHero && turnHero != null)
                {
                    return turnHero;
                }
                return Leader;
            }
        }

        /// <summary>Living heroes fighting in the running fight (the party's members on the grid).</summary>
        public static void GetFighters(List<PlayerUnit> buffer)
        {
            buffer.Clear();
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive) return;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is PlayerUnit hero && hero != null && hero.IsAlive) buffer.Add(hero);
            }
        }

        /// <summary>
        /// Brings every hero of the party back at full health (a lost fight's Try Again or Return to the village):
        /// the fallen leader and the downed companions alike.
        /// </summary>
        public static void ReviveAll()
        {
            for (int i = registered.Count - 1; i >= 0; i--)
            {
                PlayerUnit hero = registered[i];
                if (hero == null) continue;
                if (!hero.IsAlive || hero.IsDowned) hero.Revive();
                hero.HasActedThisTurn = false;
                hero.HasMovedThisTurn = false;
            }
        }

        /// <summary>
        /// The first registered hero on their feet who is not <paramref name="except"/> (the leader first, then the
        /// companions), or null when nobody else stands.
        /// </summary>
        public static PlayerUnit FirstStandingOtherThan(PlayerUnit except)
        {
            for (int i = 0; i < registered.Count; i++)
            {
                PlayerUnit hero = registered[i];
                if (hero == null || ReferenceEquals(hero, except)) continue;
                if (hero.gameObject.activeInHierarchy && hero.IsAlive && !hero.IsDowned && !hero.IsDead) return hero;
            }
            return null;
        }

        /// <summary>The first registered hero lying downed (hidden ones excluded), or null.</summary>
        public static PlayerUnit FirstDowned()
        {
            for (int i = 0; i < registered.Count; i++)
            {
                PlayerUnit hero = registered[i];
                if (hero != null && hero.gameObject.activeInHierarchy && hero.IsDowned) return hero;
            }
            return null;
        }

        /// <summary>Whether any registered hero is dead for good.</summary>
        public static bool AnyDead()
        {
            for (int i = 0; i < registered.Count; i++)
            {
                if (registered[i] != null && registered[i].IsDead) return true;
            }
            return false;
        }

        /// <summary>The leader's exploration movement (walks, teleports), or null.</summary>
        public static World.PlayerExplorationMovement LeaderMovement
        {
            get
            {
                PlayerUnit hero = Leader;
                return hero != null ? hero.GetComponent<World.PlayerExplorationMovement>() : null;
            }
        }

        /// <summary>Fills <paramref name="buffer"/> with every registered hero, hidden ones included.</summary>
        public static void GetRegistered(List<PlayerUnit> buffer)
        {
            buffer.Clear();
            for (int i = 0; i < registered.Count; i++)
            {
                if (registered[i] != null) buffer.Add(registered[i]);
            }
        }

        /// <summary>
        /// Like <see cref="Leader"/>, but also finds a hero whose GameObject is inactive (defeat screen, HUD that
        /// binds before the hero shows), as <c>FindAnyObjectByType&lt;PlayerUnit&gt;(FindObjectsInactive.Include)</c>.
        /// </summary>
        public static PlayerUnit LeaderIncludingInactive
        {
            get
            {
                PlayerUnit active = Leader;
                if (active != null) return active;
                if (leader != null) return leader;
                bool anyRegistered = false;
                for (int i = 0; i < registered.Count; i++)
                {
                    PlayerUnit hero = registered[i];
                    if (hero == null) continue;
                    anyRegistered = true;
                    if (!hero.IsCompanion) return hero;
                }
                return anyRegistered ? null : UnityEngine.Object.FindAnyObjectByType<PlayerUnit>(FindObjectsInactive.Include);
            }
        }

        /// <summary>
        /// Active heroes in registration order, the leader included. The list is reused: copy it to keep it.
        /// When no hero has registered, the active heroes in the loaded scenes.
        /// </summary>
        public static IReadOnlyList<PlayerUnit> Members
        {
            get
            {
                activeBuffer.Clear();
                for (int i = 0; i < registered.Count; i++)
                {
                    if (IsActive(registered[i])) activeBuffer.Add(registered[i]);
                }
                if (activeBuffer.Count == 0)
                {
                    activeBuffer.AddRange(UnityEngine.Object.FindObjectsByType<PlayerUnit>(FindObjectsSortMode.None));
                }
                return activeBuffer;
            }
        }

        /// <summary>Number of active heroes.</summary>
        public static int Count => Members.Count;

        /// <summary>Whether an active hero of this class is in the party.</summary>
        public static bool Contains(CharacterClassType classType)
        {
            return Find(classType) != null;
        }

        /// <summary>The active hero of this class, or null.</summary>
        public static PlayerUnit Find(CharacterClassType classType)
        {
            IReadOnlyList<PlayerUnit> members = Members;
            for (int i = 0; i < members.Count; i++)
            {
                PlayerUnit hero = members[i];
                if (hero.CharacterClass != null && hero.CharacterClass.ClassType == classType) return hero;
            }
            return null;
        }

        /// <summary>Whether this hero is the one the player controls.</summary>
        public static bool IsLeader(PlayerUnit hero)
        {
            return hero != null && hero == Leader;
        }

        /// <summary>Makes <paramref name="hero"/> the controlled hero. Registers it if needed.</summary>
        public static void SetLeader(PlayerUnit hero)
        {
            PlayerUnit previous = Leader;
            if (hero != null) Register(hero);
            leader = hero;
            PlayerUnit current = Leader;
            if (previous != current)
            {
                OnLeaderChanged?.Invoke(previous, current);
            }
        }

        /// <summary>Called by <see cref="PlayerUnit"/> when it wakes.</summary>
        public static void Register(PlayerUnit hero)
        {
            if (hero == null) return;
            PruneDestroyed();
            if (registered.Contains(hero)) return;
            registered.Add(hero);
            OnMembersChanged?.Invoke();
        }

        /// <summary>Called by <see cref="PlayerUnit"/> when it is destroyed.</summary>
        public static void Unregister(PlayerUnit hero)
        {
            bool removed = false;
            for (int i = registered.Count - 1; i >= 0; i--)
            {
                if (registered[i] == null || ReferenceEquals(registered[i], hero))
                {
                    registered.RemoveAt(i);
                    removed = true;
                }
            }
            if (ReferenceEquals(leader, hero) || leader == null)
            {
                leader = null;
            }
            if (removed) OnMembersChanged?.Invoke();
        }

        /// <summary>Forgets every hero (tests).</summary>
        public static void Clear()
        {
            registered.Clear();
            activeBuffer.Clear();
            leader = null;
        }

        private static void PruneDestroyed()
        {
            for (int i = registered.Count - 1; i >= 0; i--)
            {
                if (registered[i] == null) registered.RemoveAt(i);
            }
        }

        private static bool IsActive(PlayerUnit hero)
        {
            return hero != null && hero.gameObject.activeInHierarchy;
        }
    }
}
