namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A hero's life state (BG3 rules, Vili 2026-11-30). Saved with each hero, so it lasts past the fight, the zone
    /// change and a reload.
    /// </summary>
    public enum HeroLifeState
    {
        /// <summary>On their feet (HP above 0).</summary>
        Up = 0,

        /// <summary>At 0 HP and lying down: death saves in a fight, Help or healing gets them up.</summary>
        Downed = 1,

        /// <summary>Dead for good: only a Scroll of Revivify or the shrine's offering brings them back.</summary>
        Dead = 2,
    }
}
