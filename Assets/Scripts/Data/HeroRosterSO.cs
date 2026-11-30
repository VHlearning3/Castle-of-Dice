using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Data
{
    /// <summary>
    /// Every hero class of the game, so the party can build a companion of any class in any zone
    /// (Vili, 2026-11-29). Loaded from Resources/HeroRoster.
    /// </summary>
    [CreateAssetMenu(fileName = "HeroRoster", menuName = "CastleOfDice/Data/Hero Roster", order = 16)]
    public class HeroRosterSO : ScriptableObject
    {
        [Tooltip("One class asset per hero, in CharacterClassType order.")]
        [SerializeField] private List<CharacterClassSO> heroes = new List<CharacterClassSO>();

        private static HeroRosterSO s_instance;

        /// <summary>The roster in Resources (null when missing).</summary>
        public static HeroRosterSO Instance
        {
            get
            {
                if (s_instance == null) s_instance = Resources.Load<HeroRosterSO>("HeroRoster");
                return s_instance;
            }
        }

        /// <summary>All hero classes.</summary>
        public IReadOnlyList<CharacterClassSO> Heroes => heroes;

        /// <summary>The class asset of <paramref name="classType"/>, or null.</summary>
        public CharacterClassSO ClassFor(CharacterClassType classType)
        {
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i] != null && heroes[i].ClassType == classType) return heroes[i];
            }
            return null;
        }

        /// <summary>Shortcut: the roster's class asset of <paramref name="classType"/>, or null without a roster.</summary>
        public static CharacterClassSO Find(CharacterClassType classType)
        {
            HeroRosterSO roster = Instance;
            return roster != null ? roster.ClassFor(classType) : null;
        }

#if UNITY_EDITOR
        /// <summary>Tests: replaces the list.</summary>
        public void SetHeroesForTests(List<CharacterClassSO> list)
        {
            heroes = list;
        }
#endif
    }
}
