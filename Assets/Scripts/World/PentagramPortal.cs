using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The Grand Archives' two pentagrams are linked (Vili, 2026-10-11): stepping into one carries the hero to the
    /// other. Arriving inside the partner does not bounce them back; they have to step out and in again. No
    /// teleporting during a fight or a conversation. The upper pentagram's way down leads straight into the Shadow
    /// Witch's fight (<see cref="fightOnArrival"/>) while she is still waiting.
    /// Allocation-free: one distance check per frame, the hero is looked up once.
    /// </summary>
    public class PentagramPortal : MonoBehaviour
    {
        [Tooltip("The pentagram this one leads to.")]
        public PentagramPortal partner;

        [Tooltip("Flat distance from the centre at which the hero steps into the pentagram (metres).")]
        public float radius = 2.5f;

        [Tooltip("Encounter that starts when the hero arrives at the partner through this portal (the Witch, going down).")]
        public DungeonRoomController fightOnArrival;

        /// <summary>How far past the radius the hero must walk before the pentagram works again.</summary>
        public const float RearmMargin = 0.8f;

        /// <summary>Seconds between the arrival and the start of the fight it leads into.</summary>
        public const float FightDelay = 0.4f;

        private bool armed = true;
        private Transform hero;
        private PlayerUnit heroUnit;
        private PlayerExplorationMovement heroMove;
        private float nextLookup;
        private Light flash;
        private float flashUntil;

        /// <summary>Fired after a jump: (from, to).</summary>
        public static event System.Action<PentagramPortal, PentagramPortal> OnTeleported;

        /// <summary>Whether stepping in would carry the hero away now (false right after arriving, until they step out).</summary>
        public bool IsArmed => armed;

        private void Start()
        {
            FindHero();
            // A hero who starts the scene standing in the circle must step out first
            if (hero != null && IsInside(hero.position)) armed = false;
        }

        private void Update()
        {
            UpdateFlash();
            if (partner == null) return;
            if (hero == null)
            {
                if (Time.unscaledTime < nextLookup) return;
                nextLookup = Time.unscaledTime + 1f;
                FindHero();
                if (hero == null) return;
            }

            Vector3 d = hero.position - transform.position;
            float flat = d.x * d.x + d.z * d.z;
            bool level = Mathf.Abs(d.y) < 2f;
            if (!armed)
            {
                float rearm = radius + RearmMargin;
                if (!level || flat > rearm * rearm) armed = true;
                return;
            }
            if (!level || flat > radius * radius) return;
            if (IsBusy()) return;

            Teleport();
        }

        /// <summary>No jumps during a fight, a conversation or while the hero is down.</summary>
        public static bool IsBusy()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentMode == GamePlayMode.Combat) return true;
            TurnManager tm = TurnManager.Instance;
            if (tm != null && tm.IsCombatActive) return true;
            DialogueController dc = DialogueController.Instance;
            if (dc != null && dc.IsInDialogue) return true;
            return false;
        }

        private bool IsInside(Vector3 p)
        {
            Vector3 d = p - transform.position;
            return Mathf.Abs(d.y) < 2f && d.x * d.x + d.z * d.z <= radius * radius;
        }

        private void FindHero()
        {
            heroUnit = FindAnyObjectByType<PlayerUnit>();
            if (heroUnit == null) return;
            hero = heroUnit.transform;
            heroMove = heroUnit.GetComponent<PlayerExplorationMovement>();
        }

        private void Teleport()
        {
            if (heroUnit != null && !heroUnit.IsAlive) return;
            partner.armed = false;
            Vector3 to = partner.transform.position + Vector3.up * 0.1f;
            if (heroMove != null) heroMove.TeleportTo(to, hero.rotation);
            else hero.position = to;

            Flash();
            partner.Flash();
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.SpellCast, to);
            OnTeleported?.Invoke(this, partner);

            if (fightOnArrival != null && fightOnArrival.isActiveAndEnabled && fightOnArrival.CurrentState == RoomState.Unexplored
                && !fightOnArrival.IsAwaitingBossDialogue && !fightOnArrival.HeroGoesUnnoticed)
            {
                partner.StartCoroutine(partner.BeginFightSoon(fightOnArrival, heroUnit));
            }
        }

        private IEnumerator BeginFightSoon(DungeonRoomController room, PlayerUnit player)
        {
            yield return new WaitForSeconds(FightDelay);
            if (room != null && player != null && room.CurrentState == RoomState.Unexplored) room.BeginEncounter(player);
        }

        private void Flash()
        {
            if (flash == null)
            {
                var go = new GameObject("Portal_Flash");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * 1.5f;
                flash = go.AddComponent<Light>();
                flash.type = LightType.Point;
                flash.color = new Color(0.75f, 0.55f, 1f);
                flash.range = 9f;
                flash.shadows = LightShadows.None;
            }
            flash.enabled = true;
            flash.intensity = 6f;
            flashUntil = Time.time + 0.6f;
        }

        private void UpdateFlash()
        {
            if (flash == null || !flash.enabled) return;
            float left = flashUntil - Time.time;
            if (left <= 0f) { flash.enabled = false; return; }
            flash.intensity = 6f * (left / 0.6f);
        }
    }
}
