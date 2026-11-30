using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Help a downed ally up outside a fight (BG3, Vili 2026-11-30): a click target over a hero lying at 0 HP.
    /// The leader walks over and the ally gets up with 1 HP. Built at runtime as a child of the downed hero (on the
    /// Default layer, because companions themselves ignore clicks) and removed when they get up.
    /// </summary>
    public class DownedHelpInteractable : Interactable
    {
        private const string ChildName = "HelpUp_Target";

        private PlayerUnit downed;

        /// <summary>The hero this target helps up.</summary>
        public PlayerUnit Downed => downed;

        /// <summary>
        /// Adds the help target to <paramref name="hero"/> while they lie downed outside a fight, removes it
        /// otherwise. Safe to call any time.
        /// </summary>
        public static void Refresh(PlayerUnit hero)
        {
            if (hero == null) return;
            Transform existing = hero.transform.Find(ChildName);
            bool want = hero.IsDowned && hero.gameObject.activeInHierarchy && Application.isPlaying
                && (TurnManager.Instance == null || !TurnManager.Instance.IsCombatActive);
            if (!want)
            {
                if (existing != null) Destroy(existing.gameObject);
                return;
            }
            if (existing != null) return;

            GameObject go = new GameObject(ChildName);
            go.layer = 0;
            go.transform.SetParent(hero.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.9f;
            DownedHelpInteractable help = go.AddComponent<DownedHelpInteractable>();
            help.downed = hero;
            help.PromptMessage = "Help " + hero.UnitName + " up";
            help.InteractionRadius = 2.2f;
        }

        public override bool CanInteract(PlayerUnit player)
        {
            if (downed == null || !downed.IsDowned || player == null || player == downed) return false;
            if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) return false;
            return base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (downed == null || !downed.IsDowned) return;
            if (player != null) player.FaceTowards(downed.transform.position);
            PlayerUnit ally = downed;
            ally.GetUpFromDowned(PlayerUnit.HelpUpHP);
            if (Application.isPlaying)
            {
                FloatingCombatText.Instance?.ShowText(ally.transform.position + Vector3.up * 2.2f, "HELPED UP", new Color(0.55f, 0.9f, 0.55f));
                UI.LockpickMinigameUI.ShowToast((player != null ? player.UnitName : "A friend") + " helps " + ally.UnitName + " up.");
            }
        }
    }
}
