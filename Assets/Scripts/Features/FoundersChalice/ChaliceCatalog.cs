using System.Collections.Generic;
using UnityEngine;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>The five chalice assets in <c>Resources/FoundersChalice</c>, in altar order (loaded once).</summary>
    public static class ChaliceCatalog
    {
        public const string ResourcesFolder = "FoundersChalice";

        private static readonly List<ChaliceDefinitionSO> chalices = new List<ChaliceDefinitionSO>(5);
        private static bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            chalices.Clear();
            loaded = false;
        }

        /// <summary>Every chalice, left to right on the altar.</summary>
        public static IReadOnlyList<ChaliceDefinitionSO> All
        {
            get
            {
                if (!loaded) Load();
                return chalices;
            }
        }

        /// <summary>The chalice with this id, or null.</summary>
        public static ChaliceDefinitionSO Find(string chaliceId)
        {
            IReadOnlyList<ChaliceDefinitionSO> all = All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].ChaliceId == chaliceId) return all[i];
            }
            return null;
        }

        /// <summary>The chalice that saves, or null.</summary>
        public static ChaliceDefinitionSO Correct
        {
            get
            {
                IReadOnlyList<ChaliceDefinitionSO> all = All;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i] != null && all[i].IsCorrect) return all[i];
                }
                return null;
            }
        }

        private static void Load()
        {
            loaded = true;
            chalices.Clear();
            chalices.AddRange(Resources.LoadAll<ChaliceDefinitionSO>(ResourcesFolder));
            chalices.Sort((a, b) => a.AltarSlot.CompareTo(b.AltarSlot));
        }
    }
}
