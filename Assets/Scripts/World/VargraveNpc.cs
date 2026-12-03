using System.Collections.Generic;
using TMPro;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// A person or story object of "A Rose for Vargrave" whose conversation is written in code (VargraveDialogues).
    /// Characters without a model yet (Casimir, Elowen, Granny Bramble, Mother Hollow, Tilda, the prisoners) stand in as
    /// painted placeholder figures with their name over the head, as Vili asked; the mummy uses his Blender model.
    /// Each kind shows only while its part of the story is on (<see cref="IsActiveNow"/>), re-checked when a story
    /// flag changes and when a conversation ends.
    /// </summary>
    public class VargraveNpc : Interactable
    {
        public enum Kind
        {
            CasimirMarsh,
            GrannyBramble,
            CasimirManor,
            Elowen,
            CultNote,
            Aldous,
            LanternShelf,
            CasimirCage,
            Prisoner,
            MotherHollow,
            Tilda,
            StairsUp,
            StairsDown,
        }

        [SerializeField] private Kind kind = Kind.GrannyBramble;
        [SerializeField] private string displayName = "";
        [Tooltip("The fight this character starts from their conversation (the mummy, Mother Hollow).")]
        [SerializeField] private DungeonRoomController fightRoom;
        [Tooltip("Where the stairs take the hero (StairsUp / StairsDown).")]
        [SerializeField] private Transform destination;

        /// <summary>Visuals needed by characters built at runtime (Tilda in the village), loaded from Resources.</summary>
        public const string ResourcesVisualFolder = "Assets/Resources/VargraveCharacters";
        public const string ResourcesVisualPath = "VargraveCharacters/Visual_";

        private static readonly List<VargraveNpc> active = new List<VargraveNpc>();
        private GameObject body;
        private PickupBeacon beacon;
        private bool started;
        private bool wasOn;

        /// <summary>Soft glow on the stairs while they are the way on (Elowen's Tower).</summary>
        public static readonly Color StairsGlowColor = new Color(0.62f, 0.82f, 1f, 1f);

        /// <summary>Shown once when the cult's note appears downstairs while the hero is upstairs with Elowen.</summary>
        public const string NoteAppearsToast = "A door bangs downstairs and quick steps fade away.\nSomeone left something on the table below.";

        public Kind NpcKind { get => kind; set => kind = value; }
        public string DisplayName { get => displayName; set => displayName = value; }
        public DungeonRoomController FightRoom { get => fightRoom; set => fightRoom = value; }
        public Transform Destination { get => destination; set => destination = value; }

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 3.5f);
            promptMessage = Prompt(kind, displayName);
            body = transform.childCount > 0 ? transform.GetChild(0).gameObject : null;
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        private void OnDestroy()
        {
            active.Remove(this);
        }

        private void Start()
        {
            Refresh();
            started = true;
        }

        /// <summary>
        /// Whether this story object should glow right now (Vili 2026-12-01: things to find must glow): the cult's note
        /// until it is read, the lantern shelves until Tilda's lantern is broken, and the tower stairs while they are
        /// the way on.
        /// </summary>
        public static bool ShouldGlow(Kind kind)
        {
            if (!VargraveQuest.IsAccepted || !IsActiveNow(kind)) return false;
            switch (kind)
            {
                case Kind.CultNote:
                    return !StoryFlags.Has(VargraveQuest.CasimirTakenFlag);
                case Kind.LanternShelf:
                    return !StoryFlags.Has(VargraveQuest.LanternBrokenFlag);
                case Kind.StairsUp:
                    return StoryFlags.Has(VargraveQuest.SupperFlag) && !StoryFlags.Has(VargraveQuest.FormulaHalfTowerFlag);
                case Kind.StairsDown:
                    return StoryFlags.Has(VargraveQuest.FormulaHalfTowerFlag) && !StoryFlags.Has(VargraveQuest.CasimirTakenFlag);
                default:
                    return false;
            }
        }

        /// <summary>The glow on this object, or null when it has none (yet).</summary>
        public PickupBeacon Beacon => beacon;

        private void UpdateGlow()
        {
            bool glow = ShouldGlow(kind);
            if (glow && beacon == null)
            {
                Color tint = kind == Kind.CultNote ? PickupBeacon.NoteColor
                    : kind == Kind.LanternShelf ? PickupBeacon.TreasureColor
                    : StairsGlowColor;
                // the beacon only hides itself when given a check, so the story (this method) switches it on and off
                beacon = PickupBeacon.Attach(transform, tint, null, kind == Kind.LanternShelf ? 1.3f : 1f);
            }
            if (beacon != null && beacon.gameObject.activeSelf != glow) beacon.gameObject.SetActive(glow);
        }

        public static string Prompt(Kind kind, string name)
        {
            switch (kind)
            {
                case Kind.CultNote: return "Read the note pinned with a black rose";
                case Kind.LanternShelf: return "Search the lantern shelves";
                case Kind.StairsUp: return "Climb the spiral stairs";
                case Kind.StairsDown: return "Go down the stairs";
                case Kind.Prisoner: return "Talk to the prisoner";
                default: return "Talk to " + name;
            }
        }

        public override void Interact(PlayerUnit player)
        {
            if (!IsActiveNow(kind)) return;
            if (kind == Kind.StairsUp || kind == Kind.StairsDown)
            {
                if (destination != null && player != null) Teleport(player.gameObject, destination);
                return;
            }
            DialogueNodeSO start = VargraveDialogues.Build(this, player);
            if (start != null) DialogueController.Instance?.StartDialogue(start, player);
        }

        /// <summary>Whether a kind is part of the story right now (it hides otherwise).</summary>
        public static bool IsActiveNow(Kind kind)
        {
            // while their own fight runs, the enemy unit stands in their place
            DungeonRoomController fight = DungeonRoomController.ActiveRoom;
            if (fight != null && fight.roomKey == FightKeyOf(kind)) return false;
            bool slain = StoryFlags.Has(VargraveQuest.CasimirSlainFlag);
            switch (kind)
            {
                case Kind.CasimirMarsh:
                    return StoryFlags.Has(VargraveQuest.MarshFightWonFlag) && !StoryFlags.Has(VargraveQuest.MetCasimirFlag);
                case Kind.CasimirManor:
                    if (StoryFlags.Has(VargraveQuest.FateStakedFlag)) return false;
                    return (StoryFlags.Has(VargraveQuest.MetCasimirFlag) && !StoryFlags.Has(VargraveQuest.CasimirTakenFlag))
                        || StoryFlags.Has(VargraveQuest.HollowDefeatedFlag);
                case Kind.CultNote:
                    return StoryFlags.Has(VargraveQuest.FormulaHalfTowerFlag);
                case Kind.Aldous:
                    return !StoryFlags.Has(VargraveQuest.FamilyKeyFlag) && !StoryFlags.Has(VargraveQuest.AldousDefeatedFlag);
                case Kind.CasimirCage:
                    return !slain && !StoryFlags.Has(VargraveQuest.CasimirFreedFlag) && !StoryFlags.Has(VargraveQuest.HollowDefeatedFlag);
                case Kind.Prisoner:
                    return !StoryFlags.Has(VargraveQuest.CasimirFreedFlag) && !StoryFlags.Has(VargraveQuest.HollowDefeatedFlag)
                        && !(slain && StoryFlags.Has(VargraveQuest.PrisonersFreedFlag));
                case Kind.MotherHollow:
                    return !StoryFlags.Has(VargraveQuest.HollowDefeatedFlag);
                default:
                    return true;
            }
        }

        /// <summary>The fight (roomKey) in which an enemy unit takes this character's place, or null.</summary>
        public static string FightKeyOf(Kind kind)
        {
            switch (kind)
            {
                case Kind.CasimirMarsh: return VargraveQuest.MarshDuelRoomKey;
                case Kind.CasimirManor: return VargraveQuest.ManorCasimirRoomKey;
                case Kind.Aldous: return VargraveQuest.AldousRoomKey;
                case Kind.MotherHollow: return VargraveQuest.HollowRoomKey;
                default: return null;
            }
        }

        /// <summary>The character of <paramref name="kind"/> in the loaded scene (null when there is none).</summary>
        public static VargraveNpc Find(Kind kind)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && active[i].kind == kind) return active[i];
            }
            return null;
        }

        /// <summary>Shows or hides this character for the current story state.</summary>
        public void Refresh()
        {
            bool on = IsActiveNow(kind);
            if (body != null && body.activeSelf != on) body.SetActive(on);
            foreach (Collider c in GetComponents<Collider>()) c.enabled = on;
            isInteractable = on;
            UpdateGlow();
            // the cult's note appears while the hero is upstairs: say so, so the way back down is not a guess
            if (kind == Kind.CultNote && started && on && !wasOn && !StoryFlags.Has(VargraveQuest.CasimirTakenFlag))
            {
                CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(NoteAppearsToast);
            }
            wasOn = on;
            // The Tilda in the village sleeps until her lantern is broken
            if (kind == Kind.Tilda && body != null)
            {
                bool awake = StoryFlags.Has(VargraveQuest.LanternBrokenFlag);
                // asleep she lies on her back on the ground, feet toward the hero
                body.transform.localRotation = awake ? Quaternion.identity : Quaternion.Euler(-90f, 0f, 0f);
                body.transform.localPosition = awake ? Vector3.zero : new Vector3(0f, 0.35f, 1.1f);
                NameLabel label = GetComponentInChildren<NameLabel>(true);
                if (label != null) label.SetText(awake ? "Tilda" : "Tilda (asleep)");
            }
        }

        public static void RefreshAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i] == null) active.RemoveAt(i);
                else active[i].Refresh();
            }
        }

        private static void Teleport(GameObject hero, Transform to)
        {
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            if (move != null) move.StopMoving();
            CharacterController cc = hero.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (was) cc.enabled = false;
            hero.transform.SetPositionAndRotation(to.position, to.rotation);
            Physics.SyncTransforms();
            if (was) cc.enabled = true;
        }

        /// <summary>
        /// Builds a placeholder figure (body, head, a sash in the character's colour) with the name over the head, for
        /// characters that have no model yet. <paramref name="height"/> is the top of the head in metres.
        /// </summary>
        public static GameObject BuildPlaceholder(Transform parent, string name, Color robe, Color accent, float height = 2.5f, bool ghost = false)
        {
            var root = new GameObject("Placeholder_" + name.Replace(' ', '_'));
            root.transform.SetParent(parent, false);
            Material robeMat = Paint("PH_Robe_" + name, robe, ghost);
            Material accentMat = Paint("PH_Accent_" + name, accent, ghost);
            Material skinMat = Paint("PH_Skin_" + name, ghost ? robe : new Color(0.86f, 0.74f, 0.64f), ghost);
            float bodyH = height * 0.72f;
            Part(root.transform, PrimitiveType.Cylinder, robeMat, new Vector3(0f, bodyH * 0.5f, 0f), new Vector3(height * 0.3f, bodyH * 0.5f, height * 0.26f));
            Part(root.transform, PrimitiveType.Cube, accentMat, new Vector3(0f, bodyH * 0.72f, 0f), new Vector3(height * 0.31f, height * 0.06f, height * 0.27f));
            Part(root.transform, PrimitiveType.Sphere, skinMat, new Vector3(0f, bodyH + height * 0.12f, 0f), Vector3.one * height * 0.2f);
            var label = new GameObject("Name_Label");
            label.layer = 2;
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, height + 0.45f, 0f);
            label.AddComponent<NameLabel>().SetText(name);
            return root;
        }

        private static void Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            Collider c = p.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Material Paint(string name, Color color, bool ghost)
        {
            Material m = ghost ? null : VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Plaster, name, color, 0.1f);
            if (m != null) return m;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            if (ghost)
            {
                // the ghost glows softly in her own colour, like Pip and Sir Aldric
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 0.9f);
            }
            return m;
        }
    }

    /// <summary>A name floating over a placeholder figure, turned to the camera (layer 2, never takes a click).</summary>
    public class NameLabel : MonoBehaviour
    {
        private TextMeshPro text;
        private static Camera s_camera;

        public void SetText(string value)
        {
            if (text == null)
            {
                text = gameObject.AddComponent<TextMeshPro>();
                text.fontSize = 3.2f;
                text.alignment = TextAlignmentOptions.Center;
                text.fontStyle = FontStyles.Bold;
                text.color = new Color(1f, 0.9f, 0.62f);
                text.outlineWidth = 0.25f;
                text.outlineColor = new Color32(20, 12, 6, 255);
                text.rectTransform.sizeDelta = new Vector2(8f, 1.2f);
            }
            text.text = value;
        }

        private void LateUpdate()
        {
            if (s_camera == null) s_camera = Camera.main;
            if (s_camera == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - s_camera.transform.position, Vector3.up);
        }
    }
}
