namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>How a wrong chalice kills the hero who drinks from it (Founder's Chalice, Vili 2026-11-30).</summary>
    public enum ChaliceDeathType
    {
        /// <summary>The right chalice: no death.</summary>
        None,

        /// <summary>Necrotic wards burn the drinker to a heap of ash.</summary>
        TurnToAsh,

        /// <summary>A poison that stops the heart.</summary>
        LethalPoison,

        /// <summary>The drinker turns to stone where they stand.</summary>
        Petrify,

        /// <summary>The rebels' runes set the drinker alight from within.</summary>
        InternalFire
    }
}
