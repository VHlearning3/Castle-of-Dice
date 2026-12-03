using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The bard's own quest, "The Song of the Singing Stones" (2026-12-03): five crystal stones ring around an
    /// echo stone. The bard (or a bard in the party) touches the echo stone and the lute panel opens
    /// (<see cref="MelodyMinigameUI"/>); the stones sing phrases of 3, 4 and 5 notes and light up as they sing.
    /// Sing all three back and the vault door sinks into the ground on the reward chest. The answered state is
    /// a story flag, so the door stays open on every later visit.
    /// </summary>
    public class SingingStones : Interactable
    {
        /// <summary>Story flag set once the stones have been answered.</summary>
        public const string AnsweredFlag = "BardStonesAnswered";

        /// <summary>Shown when no bard is in the party.</summary>
        public const string NotBardMessage = "The stones hum, waiting for an answer.\nOnly a bard could sing it back.";

        /// <summary>DC of the "Feel the rhythm" Performance check before each round.</summary>
        public const int RhythmDc = 12;

        /// <summary>Colour of each stone (and its string on the lute panel).</summary>
        public static readonly Color[] NoteColors =
        {
            new Color(0.90f, 0.30f, 0.28f, 1f), // C: red
            new Color(0.95f, 0.62f, 0.20f, 1f), // D: amber
            new Color(0.95f, 0.88f, 0.35f, 1f), // E: yellow
            new Color(0.35f, 0.80f, 0.45f, 1f), // G: green
            new Color(0.38f, 0.55f, 0.95f, 1f)  // A: blue
        };

        private const string Prompt = "Touch the echo stone";
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("The five singing stones, in note order (Stone_1..5).")]
        [SerializeField] private Transform[] stones = new Transform[0];

        [Tooltip("The door in the vault arch; it sinks into the ground when the song is answered.")]
        [SerializeField] private Transform vaultDoor;

        [Tooltip("The reward chest behind the door (hidden until the door is open).")]
        [SerializeField] private GameObject rewardChest;

        [Tooltip("How far the door sinks; 0 = its own height.")]
        [SerializeField] private float sinkDepth;

        [Tooltip("Seed of the three phrases.")]
        [SerializeField] private int seed = StoneMelody.DefaultSeed;

        private StoneMelody melody;
        private bool answered;
        private Renderer[][] stoneRenderers = new Renderer[0][];
        private float[] glow = new float[0];
        private float[] fade = new float[0];
        private bool anyGlow;
        private MaterialPropertyBlock block;

        public Transform[] Stones { get => stones; set => stones = value ?? new Transform[0]; }
        public Transform VaultDoor { get => vaultDoor; set => vaultDoor = value; }
        public GameObject RewardChest { get => rewardChest; set => rewardChest = value; }
        public float SinkDepth { get => sinkDepth; set => sinkDepth = value; }
        public int Seed { get => seed; set => seed = value; }

        /// <summary>Whether the song has been sung back.</summary>
        public bool IsAnswered => answered;

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 3f);
            CacheStones();
            if (StoryFlags.Has(AnsweredFlag)) SetAnswered();
            else
            {
                promptMessage = Prompt;
                if (rewardChest != null) rewardChest.SetActive(false);
            }
        }

        private void Start()
        {
            if (!answered && Application.isPlaying) PickupBeacon.Attach(transform, PickupBeacon.NoteColor, () => !answered);
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !answered && !MelodyMinigameUI.IsOpen && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (answered || MelodyMinigameUI.IsOpen) return;
            PlayerUnit bard = ClassQuestActor.Find(player, CharacterClassType.Bard);
            if (bard == null)
            {
                LockpickMinigameUI.ShowToast(NotBardMessage);
                for (int i = 0; i < stones.Length; i++) Light(i, 0.35f, 0.8f);
                return;
            }
            ClassQuestActor.AnnounceIfCompanion(player, bard);
            if (melody == null) melody = new StoneMelody(seed);
            melody.RestartRound();
            MelodyMinigameUI.Open(melody, bard, PlayNote, sung =>
            {
                if (sung) Answer(bard);
            });
        }

        /// <summary>A stone sings: its note through the SFX pool and a glow that fades over <paramref name="hold"/> seconds.</summary>
        public void PlayNote(int note, float hold)
        {
            if (note < 0 || note >= StoneMelody.NoteCount) return;
            Vector3 at = note < stones.Length && stones[note] != null ? stones[note].position : transform.position;
            SFXManager.Instance?.PlaySFX(StoneNotes.Get(note), at, 1f, false);
            Light(note, 1f, hold);
        }

        /// <summary>Lights a stone to <paramref name="amount"/> (0..1), fading out over <paramref name="seconds"/>.</summary>
        public void Light(int note, float amount, float seconds)
        {
            if (note < 0 || note >= glow.Length) return;
            glow[note] = Mathf.Max(glow[note], amount);
            fade[note] = 1f / Mathf.Max(0.1f, seconds);
            anyGlow = true;
        }

        /// <summary>The song was sung back: the stones ring together and the vault door sinks.</summary>
        public void Answer(PlayerUnit bard)
        {
            if (answered) return;
            StoryFlags.Set(AnsweredFlag);
            if (bard != null && !bard.TrySetAnimatorTrigger("Victory")) bard.TrySetAnimatorTrigger("CastSpell");
            SFXManager.Instance?.PlaySFX(SFXClipType.QuestComplete, transform.position);
            LockpickMinigameUI.ShowToast("The stones sing as one.\nThe vault door sinks into the earth...");
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Finale());
            else SetAnswered();
        }

        private void Update()
        {
            if (!anyGlow) return;
            bool still = false;
            float dt = Time.deltaTime;
            for (int i = 0; i < glow.Length; i++)
            {
                if (glow[i] <= 0f) continue;
                glow[i] = Mathf.Max(0f, glow[i] - fade[i] * dt);
                Apply(i);
                if (glow[i] > 0f) still = true;
            }
            anyGlow = still;
        }

        private IEnumerator Finale()
        {
            answered = true;
            isInteractable = false;
            promptMessage = string.Empty;

            // The stones ring in a cascade, then all together
            for (int i = 0; i < stones.Length; i++)
            {
                PlayNote(i, 1.2f);
                yield return new WaitForSeconds(0.18f);
            }
            for (int i = 0; i < stones.Length; i++) Light(i, 1f, 2.5f);

            if (vaultDoor != null)
            {
                SFXManager.Instance?.PlaySFX(SFXClipType.DoorOpen, vaultDoor.position);
                AbilityVfx.PlayCameraShake(2.2f, 0.06f);
                Vector3 start = vaultDoor.position;
                float depth = sinkDepth > 0f ? sinkDepth : DoorHeight() + 0.1f;
                const float duration = 2.4f;
                for (float t = 0f; t < duration; t += Time.deltaTime)
                {
                    vaultDoor.position = start + Vector3.down * (depth * Mathf.SmoothStep(0f, 1f, t / duration));
                    yield return null;
                }
                vaultDoor.position = start + Vector3.down * depth;
            }
            SetAnswered();
            if (Party.Leader != null) RuntimeNavMesh.RefreshAsync(Party.Leader.transform);
        }

        private void SetAnswered()
        {
            answered = true;
            isInteractable = false;
            promptMessage = string.Empty;
            if (vaultDoor != null) vaultDoor.gameObject.SetActive(false);
            if (rewardChest != null) rewardChest.SetActive(true);
        }

        private float DoorHeight()
        {
            Renderer[] renderers = vaultDoor.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return 3f;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b.size.y;
        }

        private void CacheStones()
        {
            int n = stones != null ? stones.Length : 0;
            stoneRenderers = new Renderer[n][];
            glow = new float[n];
            fade = new float[n];
            for (int i = 0; i < n; i++)
            {
                stoneRenderers[i] = stones[i] != null ? stones[i].GetComponentsInChildren<Renderer>() : new Renderer[0];
            }
        }

        private void Apply(int i)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Color c = i < NoteColors.Length ? NoteColors[i] : Color.white;
            Color emission = c * (glow[i] * 2.5f);
            emission.a = 1f;
            Renderer[] renderers = stoneRenderers[i];
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null) continue;
                renderers[r].GetPropertyBlock(block);
                block.SetColor(EmissionId, emission);
                renderers[r].SetPropertyBlock(block);
            }
        }
    }
}
