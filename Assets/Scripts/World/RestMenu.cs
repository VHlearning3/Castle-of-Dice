using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The REST menu (key R or the HUD's REST button; Vili 2026-11-30, BG3 rests): a short rest on the spot, a long
    /// rest at camp for 40 camp supplies, and reading a Scroll of Revivify over a fallen friend. The camp is made
    /// where the party stands: a campfire, the party gathered round it, the night passing in a fade.
    /// Built at runtime and kept across zones, so no scene changes.
    /// </summary>
    public class RestMenu : MonoBehaviour
    {
        /// <summary>Speaker name on the rest dialogue.</summary>
        public const string SpeakerName = "Rest";

        /// <summary>Seconds the night takes in the camp fade.</summary>
        public const float NightSeconds = 2.2f;

        private static RestMenu s_instance;

        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>();
        private DialogueOption shortOption, longOption, revivifyOption;
        private PlayerUnit revivifyTarget;
        private bool listening;
        private bool camping;

        /// <summary>The running menu (created on first use).</summary>
        public static RestMenu Instance => EnsureInstance();

        /// <summary>Whether the camp's night is passing right now.</summary>
        public bool IsCamping => camping;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        /// <summary>Creates the menu (kept across scene loads) if it does not exist.</summary>
        public static RestMenu EnsureInstance()
        {
            if (s_instance != null) return s_instance;
            GameObject go = new GameObject("RestMenu");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<RestMenu>();
            return s_instance;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_instance = this;
        }

        private void OnDestroy()
        {
            StopListening();
            ClearNodes();
            if (s_instance == this) s_instance = null;
        }

        private void Update()
        {
            if (camping || !GameInput.IsExplorationInputEnabled) return;
            if (!GameInput.GetKeyDown(KeyCode.R)) return;
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) return;
            Toggle();
        }

        /// <summary>Opens the rest menu (the HUD button and the R key).</summary>
        public static void Toggle()
        {
            Instance.Open();
        }

        /// <summary>The rest menu's text: what each rest does and what the party has left.</summary>
        public static string Summary()
        {
            string text = $"Short rests left: <b>{PartyRest.ShortRestsLeft}/{PartyRest.MaxShortRests}</b>   " +
                          $"Camp supplies: <b>{PartyRest.CampSupplies}/{PartyRest.LongRestSupplyCost}</b>";
            PlayerUnit dead = PartyRest.FirstDead();
            if (dead != null) text += $"\n<color=#FF7B6B>{dead.UnitName} has fallen.</color> A Scroll of Revivify or a shrine's offering can bring them back.";
            PlayerUnit downed = Party.FirstDowned();
            if (downed != null) text += $"\n{downed.UnitName} is down. Any rest gets them up.";
            return text;
        }

        /// <summary>Shows the rest choices. Says why not when the party cannot rest now.</summary>
        public void Open()
        {
            if (!PartyRest.CanRestNow(out string reason))
            {
                LockpickMinigameUI.ShowToast(reason);
                return;
            }
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null) return;

            ClearNodes();
            DialogueNodeSO start = NewNode(Summary());
            var options = new List<DialogueOption>();

            int shortLeft = PartyRest.ShortRestsLeft;
            shortOption = new DialogueOption(shortLeft > 0
                    ? $"[Short Rest] Catch your breath: everyone heals half their health ({shortLeft} left)."
                    : "[Short Rest] None left until a long rest.",
                null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]");
            options.Add(shortOption);

            longOption = new DialogueOption(PartyRest.HasSuppliesForLongRest
                    ? $"[Long Rest] Make camp for the night ({PartyRest.LongRestSupplyCost} supplies)."
                    : $"[Long Rest] Not enough camp supplies ({PartyRest.CampSupplies}/{PartyRest.LongRestSupplyCost}).",
                null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]");
            options.Add(longOption);

            revivifyTarget = PartyRest.FirstDead();
            revivifyOption = null;
            if (revivifyTarget != null && PartyRest.RevivifyScrolls > 0)
            {
                revivifyOption = new DialogueOption($"[Revivify] Read a Scroll of Revivify over {revivifyTarget.UnitName} ({PartyRest.RevivifyScrolls}).",
                    null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]");
                options.Add(revivifyOption);
            }

            options.Add(new DialogueOption("[Leave] Not now.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]"));
            start.SetOptions(options);

            StopListening();
            listening = true;
            DialogueController.OnOptionSelected += HandleOptionSelected;
            DialogueController.OnDialogueEnded += HandleDialogueEnded;
            dialogue.StartDialogue(start, Party.Leader);
        }

        private void HandleOptionSelected(DialogueOption option)
        {
            if (option == null) return;
            if (option == shortOption)
            {
                PartyRest.ShortRest(out string message);
                if (!string.IsNullOrEmpty(message)) LockpickMinigameUI.ShowToast(message);
            }
            else if (option == longOption)
            {
                // The camp starts once the conversation has closed (closing it gives the controls back)
                if (PartyRest.HasSuppliesForLongRest) campWhenTalkEnds = true;
                else LockpickMinigameUI.ShowToast($"Not enough camp supplies ({PartyRest.CampSupplies}/{PartyRest.LongRestSupplyCost}). Buy Camp Rations from a merchant.");
            }
            else if (revivifyOption != null && option == revivifyOption)
            {
                PartyRest.ReadRevivify(revivifyTarget, out string message);
                if (!string.IsNullOrEmpty(message)) LockpickMinigameUI.ShowToast(message);
            }
        }

        private void HandleDialogueEnded()
        {
            StopListening();
            if (campWhenTalkEnds)
            {
                campWhenTalkEnds = false;
                StartCoroutine(CampRoutine());
            }
        }

        private bool campWhenTalkEnds;

        private void StopListening()
        {
            if (!listening) return;
            listening = false;
            DialogueController.OnOptionSelected -= HandleOptionSelected;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
        }

        /// <summary>
        /// The long rest at camp: a campfire at the leader's feet, the party gathered round it, a fade through the
        /// night, then the rest itself (<see cref="PartyRest.LongRest"/>).
        /// </summary>
        private IEnumerator CampRoutine()
        {
            camping = true;
            yield return null; // let the closing conversation hand the controls back first
            GameInput.SetExplorationInputEnabled(false);
            PlayerUnit leader = Party.Leader;
            GameObject fire = leader != null ? BuildCampfire(leader.transform.position + leader.transform.forward * 1.6f) : null;
            GatherRound(leader);

            CanvasGroup night = BuildNightOverlay(out TMP_Text caption);
            caption.text = "The party makes camp for the night...";
            yield return Fade(night, 0f, 1f, 0.8f);

            string message;
            bool rested = PartyRest.LongRest(out message);
            yield return new WaitForSecondsRealtime(NightSeconds);
            caption.text = rested ? "Morning." : message;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Fade(night, 1f, 0f, 0.8f);

            Destroy(night.gameObject);
            if (fire != null) Destroy(fire, 4f);
            GameInput.SetExplorationInputEnabled(true);
            camping = false;
            if (!string.IsNullOrEmpty(message)) LockpickMinigameUI.ShowToast(message);
        }

        private static void GatherRound(PlayerUnit leader)
        {
            if (leader == null) return;
            var heroes = new List<PlayerUnit>(4);
            Party.GetRegistered(heroes);
            for (int i = 0; i < heroes.Count; i++)
            {
                PlayerUnit hero = heroes[i];
                if (hero == null || hero == leader || hero.IsDead || !hero.gameObject.activeInHierarchy) continue;
                CompanionFollower follower = hero.GetComponent<CompanionFollower>();
                if (follower != null && !hero.IsDowned) follower.PlaceBeside(leader);
            }
        }

        /// <summary>A small campfire: crossed logs and a flickering orange light.</summary>
        public static GameObject BuildCampfire(Vector3 position)
        {
            GameObject root = new GameObject("Camp_Fire");
            root.layer = 2;
            root.transform.position = position;
            Material wood = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            wood.color = new Color(0.36f, 0.22f, 0.12f);
            for (int i = 0; i < 3; i++)
            {
                GameObject log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = "Log_" + i;
                log.layer = 2;
                Object.Destroy(log.GetComponent<Collider>());
                log.transform.SetParent(root.transform, false);
                log.transform.localScale = new Vector3(0.14f, 0.45f, 0.14f);
                log.transform.localRotation = Quaternion.Euler(80f, i * 60f, 0f);
                log.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                log.GetComponent<Renderer>().sharedMaterial = wood;
            }
            GameObject glow = new GameObject("Fire_Light");
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.range = 7f;
            light.intensity = 3f;
            LightFlicker flicker = glow.AddComponent<LightFlicker>();
            flicker.Amount = 0.25f;
            return root;
        }

        private static CanvasGroup BuildNightOverlay(out TMP_Text caption)
        {
            GameObject go = new GameObject("Camp_Night", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            GameObject black = new GameObject("Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            black.transform.SetParent(go.transform, false);
            RectTransform rect = (RectTransform)black.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            black.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.05f, 1f);
            GameObject textGo = new GameObject("Caption", typeof(RectTransform));
            textGo.transform.SetParent(go.transform, false);
            caption = textGo.AddComponent<TextMeshProUGUI>();
            caption.alignment = TextAlignmentOptions.Center;
            caption.fontSize = 34f;
            caption.color = UITheme.CreamText;
            RectTransform tr = (RectTransform)textGo.transform;
            tr.anchorMin = new Vector2(0f, 0.4f);
            tr.anchorMax = new Vector2(1f, 0.6f);
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = true;
            return group;
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                if (group != null) group.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            if (group != null) group.alpha = to;
        }

        private DialogueNodeSO NewNode(string text)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(SpeakerName, text, null, false);
            nodes.Add(node);
            return node;
        }

        private void ClearNodes()
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] == null) continue;
                if (Application.isPlaying) Destroy(nodes[i]);
                else DestroyImmediate(nodes[i]);
            }
            nodes.Clear();
        }
    }
}
