using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Rules of the druid's quest, The Wolf in the Withered Grove (2026-12-03): three checks in order (Animal Handling 12,
    /// Nature 12, Medicine 13). A success saves the step's flag and moves on; a failure repeats the step. The third
    /// success heals the grove (<see cref="HealedFlag"/>). Plain C# so the EditMode tests can read it.
    /// </summary>
    public static class DruidWolfSteps
    {
        /// <summary>One step: the check, its prompt and what the wolf does when it works.</summary>
        public readonly struct Step
        {
            public readonly HeroSkill Skill;
            public readonly int DC;
            public readonly string SkillName;
            public readonly string Action;
            public readonly string Situation;
            public readonly string SuccessLine;

            public Step(HeroSkill skill, int dc, string skillName, string action, string situation, string successLine)
            {
                Skill = skill;
                DC = dc;
                SkillName = skillName;
                Action = action;
                Situation = situation;
                SuccessLine = successLine;
            }

            /// <summary>"[Animal Handling DC 12] Speak softly".</summary>
            public string Prompt => "[" + SkillName + " DC " + DC + "] " + Action;
        }

        /// <summary>Set once the wolf is mended and the grove regrows.</summary>
        public const string HealedFlag = "DruidGroveHealed";

        /// <summary>Said when a step fails (the step repeats).</summary>
        public const string SnarlLine = "It snarls and backs away. Try again more gently.";

        /// <summary>The three steps in order.</summary>
        public static readonly Step[] Steps =
        {
            new Step(HeroSkill.AnimalHandling, 12, "Animal Handling", "Speak softly",
                "A grey wolf lies tangled in the thorns, a crossbow bolt deep in its flank. Its hackles rise as you come near, and a low growl rolls out of its chest.",
                "The growl fades to a whine. The wolf watches you, ears flat, but it lets you kneel beside it."),
            new Step(HeroSkill.Nature, 12, "Nature", "Offer herbs",
                "The wolf pants, eyes glassy with pain. The withered grove around it holds a few hardy leaves: willow bark, yarrow, a sprig of feverfew.",
                "It sniffs the willow bark, then chews it slowly. Its breathing eases."),
            new Step(HeroSkill.Medicine, 13, "Medicine", "Draw the bolt and mend the wound",
                "The wolf lays its head on the ground and lets you see the wound. The bolt is barbed; pulled wrong, it will tear.",
                "One clean pull, a pad of moss, a strip of cloth. The wolf shudders and goes still, then licks your hand.")
        };

        /// <summary>Story flag of a passed step (<paramref name="step"/> 1..3).</summary>
        public static string StepFlag(int step) => "DruidWolfStep_" + step;

        /// <summary>XP key of a step's check (<paramref name="step"/> 1..3).</summary>
        public static string XpKey(int step) => "UQ:Druid:" + step;

        /// <summary>Index (0..2) of the step to do next, or <see cref="Steps"/>.Length once all are done.</summary>
        public static int CurrentStep()
        {
            for (int i = 0; i < Steps.Length; i++)
            {
                if (!StoryFlags.Has(StepFlag(i + 1))) return i;
            }
            return Steps.Length;
        }

        /// <summary>Whether all three steps are done.</summary>
        public static bool AllDone => CurrentStep() >= Steps.Length;

        /// <summary>
        /// Applies a check's outcome to step <paramref name="index"/> (0..2): a success saves its flag (and the healed flag
        /// after the last), a failure changes nothing. Returns the step to do next.
        /// </summary>
        public static int Resolve(int index, bool success)
        {
            if (index < 0 || index >= Steps.Length || index != CurrentStep()) return CurrentStep();
            if (success)
            {
                StoryFlags.Set(StepFlag(index + 1));
                if (index == Steps.Length - 1) StoryFlags.Set(HealedFlag);
            }
            return CurrentStep();
        }
    }
}
