using System;
using System.Collections;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Exploration checks for the newer heroes' quests (2026-12-03). Goes through RerollableRoll like InvestigateSpot,
    /// so the d20 modal and the Rune of Fate pause show, and calls back only after the dice window has closed.
    /// A success pays the 10 XP skill-check award once per <c>xpKey</c>.
    /// </summary>
    public static class ClassQuestRoll
    {
        /// <summary>
        /// A skill check: d20 + HeroAttributes.GetSkillBonus, plus <paramref name="extraBonus"/> (e.g. the
        /// barbarian's Fury after failed heaves), which the dice title names.
        /// </summary>
        public static void Skill(PlayerUnit hero, HeroSkill skill, int dc, AdvantageType advantage, string xpKey, Action<DiceResult> done, int extraBonus = 0)
        {
            int bonus = HeroAttributes.GetSkillBonus(hero, skill) + extraBonus;
            string title = $"{HeroAttributes.GetSkillName(skill)} ({HeroAttributes.GetShortName(HeroAttributes.GetSkillAttribute(skill))})";
            if (extraBonus != 0) title += " " + Signed(extraBonus);
            Run(bonus, dc, advantage, title, xpKey, done);
        }

        /// <summary>An attribute check, adding the proficiency bonus when <paramref name="proficient"/> (e.g. the cleric's WIS rite).</summary>
        public static void Attribute(PlayerUnit hero, HeroAttribute attribute, bool proficient, string label, int dc, AdvantageType advantage, string xpKey, Action<DiceResult> done)
        {
            int bonus = HeroAttributes.GetModifier(hero, attribute) + (proficient ? HeroAttributes.GetProficiencyBonus(hero) : 0);
            string title = $"{label} ({HeroAttributes.GetShortName(attribute)})";
            Run(bonus, dc, advantage, title, xpKey, done);
        }

        /// <summary>An attack roll (d20 + HeroAttributes.GetAttackBonus), e.g. the ranger's shot.</summary>
        public static void Attack(PlayerUnit hero, string label, int dc, AdvantageType advantage, string xpKey, Action<DiceResult> done)
        {
            Run(HeroAttributes.GetAttackBonus(hero), dc, advantage, label, xpKey, done);
        }

        /// <summary>Bonus shown on a prompt ("+5").</summary>
        public static string Signed(int bonus) => bonus >= 0 ? "+" + bonus : bonus.ToString();

        private static void Run(int bonus, int dc, AdvantageType advantage, string title, string xpKey, Action<DiceResult> done)
        {
            RerollableRoll.Roll(bonus, dc, advantage, result =>
            {
                if (result.isSuccess && !string.IsNullOrEmpty(xpKey)) PlayerProgressionManager.AwardSkillCheck(xpKey);
                Runner.AfterDice(result, done);
            }, title);
        }

        /// <summary>Waits for the dice window to close before the outcome plays.</summary>
        private sealed class Runner : MonoBehaviour
        {
            private static Runner instance;

            public static void AfterDice(DiceResult result, Action<DiceResult> done)
            {
                if (done == null) return;
                if (!Application.isPlaying || DiceUIController.Instance == null || !DiceUIController.Instance.IsDisplaying)
                {
                    done(result);
                    return;
                }
                if (instance == null)
                {
                    GameObject go = new GameObject("ClassQuestRoll_Runner");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<Runner>();
                }
                instance.StartCoroutine(instance.Wait(result, done));
            }

            // A scene change drops checks still waiting on the dice window: their quest objects are gone
            private void OnEnable() => UnityEngine.SceneManagement.SceneManager.activeSceneChanged += DropPending;

            private void OnDisable() => UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= DropPending;

            private void DropPending(UnityEngine.SceneManagement.Scene from, UnityEngine.SceneManagement.Scene to) => StopAllCoroutines();

            private IEnumerator Wait(DiceResult result, Action<DiceResult> done)
            {
                float timeout = Time.unscaledTime + 10f;
                while (DiceUIController.Instance != null && DiceUIController.Instance.IsDisplaying && Time.unscaledTime < timeout) yield return null;
                done(result);
            }
        }
    }
}
