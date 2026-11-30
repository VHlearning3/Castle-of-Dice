using System;
using System.Collections.Generic;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>One hero's passive check against a chalice.</summary>
    public struct ChaliceCheckResult
    {
        public CharacterClassType Hero;
        public string HeroName;
        public HeroSkill Skill;
        public int RawRoll;
        public int Total;
        public int DC;
        public bool Success;
    }

    /// <summary>
    /// The passive checks of the first [Inspect Closer] (spec C): every living hero rolls once per chalice, quietly,
    /// with no dice window and no Rune of Fate. A success reveals the clue for good. Each hero's roll is remembered
    /// by class in the save, so closing and reopening the prompt never rerolls.
    /// </summary>
    public static class ChalicePassiveChecks
    {
        /// <summary>Debug override of every passive check.</summary>
        public enum ForcedOutcome { None, Pass, Fail }

        /// <summary>Set by the debug tools: force every check to pass or fail.</summary>
        public static ForcedOutcome Forced = ForcedOutcome.None;

        /// <summary>Raw d20 source; null = <see cref="DiceSystem.RollD20Raw"/>. Tests set it.</summary>
        public static Func<int> RawRoller;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Forced = ForcedOutcome.None;
            RawRoller = null;
        }

        /// <summary>The hero's best bonus among the chalice's skills.</summary>
        public static int BestBonus(PlayerUnit hero, ChaliceDefinitionSO chalice, out HeroSkill skill)
        {
            HeroSkill[] skills = chalice.CheckSkills;
            skill = skills != null && skills.Length > 0 ? skills[0] : HeroSkill.Perception;
            int best = HeroAttributes.GetSkillBonus(hero, skill);
            for (int i = 1; skills != null && i < skills.Length; i++)
            {
                int bonus = HeroAttributes.GetSkillBonus(hero, skills[i]);
                if (bonus > best)
                {
                    best = bonus;
                    skill = skills[i];
                }
            }
            return best;
        }

        /// <summary>
        /// Rolls for every living hero in <paramref name="heroes"/> who has not rolled against this chalice yet.
        /// Fills <paramref name="results"/> with the new rolls and returns the index of the first success, or -1.
        /// The clue is revealed on any success.
        /// </summary>
        public static int RollAll(ChaliceDefinitionSO chalice, IReadOnlyList<PlayerUnit> heroes, List<ChaliceCheckResult> results)
        {
            results.Clear();
            if (chalice == null || heroes == null) return -1;

            int firstSuccess = -1;
            for (int i = 0; i < heroes.Count; i++)
            {
                PlayerUnit hero = heroes[i];
                if (hero == null || !hero.IsAlive || hero.CharacterClass == null) continue;
                CharacterClassType type = hero.CharacterClass.ClassType;
                if (ChaliceVaultState.HasRolled(chalice.ChaliceId, type)) continue;

                int bonus = BestBonus(hero, chalice, out HeroSkill skill);
                int raw = Forced == ForcedOutcome.Pass ? 20
                    : Forced == ForcedOutcome.Fail ? 1
                    : RawRoller != null ? RawRoller() : DiceSystem.RollD20Raw();
                DiceResult roll = DiceSystem.EvaluateRoll(raw, bonus, chalice.CheckDC, AdvantageType.None, triggerEvent: false);

                ChaliceVaultState.MarkRolled(chalice.ChaliceId, type);
                results.Add(new ChaliceCheckResult
                {
                    Hero = type,
                    HeroName = hero.UnitName,
                    Skill = skill,
                    RawRoll = roll.rawRoll,
                    Total = roll.finalTotal,
                    DC = chalice.CheckDC,
                    Success = roll.isSuccess
                });
                if (roll.isSuccess && firstSuccess < 0) firstSuccess = results.Count - 1;
            }

            if (firstSuccess >= 0) ChaliceVaultState.RevealClue(chalice.ChaliceId);
            return firstSuccess;
        }
    }
}
