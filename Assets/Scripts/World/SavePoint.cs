using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Ancient Runestone Shrine: a waypoint, Baldur's Gate 3 style (Vili, 2026-11-30). Walking near one discovers it.
    /// At a shrine the party saves the game, travels to any other shrine it has found, and can make the offering
    /// that brings a dead hero back (BG3's Withers). Shrines no longer heal: health comes back by resting
    /// (<see cref="PartyRest"/>). Saving goes through SaveSystem.SaveGame() into PlayerPrefs JSON.
    /// </summary>
    [SelectionBase]
    public class SavePoint : Interactable
    {
        #region Serialized Fields

        [Header("Shrine Identity")]
        [Tooltip("Display name of this sacred resting place.")]
        [SerializeField] private string shrineName = "Ancient Runestone Shrine";

        [Header("Restoration & Visuals")]
        [Tooltip("Particle system pulsed upon communion with the shrine.")]
        [SerializeField] private ParticleSystem communeParticles;

        [Tooltip("Audio clip played upon communing and saving.")]
        [SerializeField] private AudioClip communeSound;

        [Header("Feedback Messages")]
        [Tooltip("Notification message displayed upon saving.")]
        [SerializeField] private string successMessage = "Adventure progress saved!";

        #endregion

        #region Constants

        /// <summary>Story flag prefix of a discovered shrine; the scene name follows.</summary>
        public const string DiscoveredFlagPrefix = "Shrine:";

        /// <summary>Metres from a shrine at which walking past discovers it.</summary>
        public const float DiscoverRadius = 9f;

        /// <summary>Metres in front of a shrine where travellers arrive.</summary>
        public const float ArrivalDistance = 2.6f;

        #endregion

        #region Events

        /// <summary>Fired when the party saves at a shrine.</summary>
        public static event Action<SavePoint, PlayerUnit> OnGameSavedAtShrine;

        /// <summary>Display name of the shrine, shown on its floating label.</summary>
        public string ShrineName => shrineName;

        /// <summary>The floating name and "Game Saved" text over the shrine (built at runtime).</summary>
        public SavePointLabel Label { get; private set; }

        #endregion

        private static string s_pendingArrivalScene;
        private float nextDiscoverCheck;
        private readonly List<DialogueNodeSO> nodes = new List<DialogueNodeSO>();
        private readonly List<DialogueOption> travelOptions = new List<DialogueOption>();
        private readonly List<string> travelScenes = new List<string>();
        private DialogueOption saveOption, offeringOption;
        private PlayerUnit offeringTarget;
        private bool listening;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_pendingArrivalScene = null;
            OnGameSavedAtShrine = null;
        }

        #region Unity Lifecycle

        /// <summary>The shrine's prompt (scenes still carry the old "Restore HP" text, so it is set in code).</summary>
        public const string ShrinePrompt = "Runestone Shrine (Save & Travel)";

        private void Start()
        {
            promptMessage = ShrinePrompt;
            Label = SavePointLabel.Attach(this);
            SceneLoader.OnSceneLoadCompleted -= HandleSceneLoaded;
            SceneLoader.OnSceneLoadCompleted += HandleSceneLoaded;
            if (s_pendingArrivalScene == gameObject.scene.name) ArriveHere();
        }

        private void OnDestroy()
        {
            SceneLoader.OnSceneLoadCompleted -= HandleSceneLoaded;
            StopListening();
            ClearNodes();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextDiscoverCheck) return;
            nextDiscoverCheck = Time.unscaledTime + 0.5f;
            if (IsDiscovered(SceneName)) return;
            PlayerUnit leader = Party.Leader;
            if (leader != null && DistanceTo(leader.transform.position) <= DiscoverRadius) Discover();
        }

        private void Reset()
        {
            promptMessage = ShrinePrompt;
            interactionRadius = 3.0f;
        }

        #endregion

        #region Waypoints

        /// <summary>The scene this shrine stands in (its waypoint name).</summary>
        public string SceneName => gameObject.scene.IsValid() ? gameObject.scene.name : string.Empty;

        /// <summary>Whether the shrine in <paramref name="sceneName"/> has been found.</summary>
        public static bool IsDiscovered(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName) && StoryFlags.Has(DiscoveredFlagPrefix + sceneName);
        }

        /// <summary>Marks this shrine found (walking near it, or using it).</summary>
        public void Discover()
        {
            string scene = SceneName;
            if (string.IsNullOrEmpty(scene) || IsDiscovered(scene)) return;
            StoryFlags.Set(DiscoveredFlagPrefix + scene);
            if (Application.isPlaying) LockpickMinigameUI.ShowToast("Shrine discovered: " + ZoneName(scene) + ". Shrines carry you to one another.");
        }

        /// <summary>The scenes of every discovered shrine, in Build Settings order.</summary>
        public static void GetDiscovered(List<string> buffer)
        {
            buffer.Clear();
            var flags = new List<string>();
            StoryFlags.CaptureTo(flags);
            for (int i = 0; i < flags.Count; i++)
            {
                if (flags[i].StartsWith(DiscoveredFlagPrefix, StringComparison.Ordinal))
                {
                    buffer.Add(flags[i].Substring(DiscoveredFlagPrefix.Length));
                }
            }
            buffer.Sort(CompareBuildOrder);
        }

        private static int CompareBuildOrder(string a, string b)
        {
            int ia = UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/" + a + ".unity");
            int ib = UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/" + b + ".unity");
            return ia != ib ? ia.CompareTo(ib) : string.CompareOrdinal(a, b);
        }

        /// <summary>The zone name a shrine travels under ("Whispering Woods").</summary>
        public static string ZoneName(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return "Unknown";
            return DungeonMapUIController.GetZoneDisplayName(SceneLoader.ParseLocationFromSceneName(sceneName));
        }

        /// <summary>
        /// Travels to the discovered shrine in <paramref name="sceneName"/>: the zone loads and the party arrives in
        /// front of its shrine. Nobody may be left lying downed. Returns false (with a reason) when the trip cannot
        /// start.
        /// </summary>
        public static bool TravelTo(string sceneName, out string reason)
        {
            reason = null;
            if (!IsDiscovered(sceneName)) { reason = "You have not found that shrine yet."; return false; }
            PlayerUnit downed = Party.FirstDowned();
            if (downed != null) { reason = DoorTeleporter.DownedAllyMessage(downed); return false; }
            if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) { reason = "Not during a fight."; return false; }
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) { reason = "Already travelling."; return false; }
            if (!Application.CanStreamedLevelBeLoaded(sceneName)) { reason = "That shrine cannot be reached."; return false; }

            s_pendingArrivalScene = sceneName;
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScene(sceneName, string.Empty);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            return true;
        }

        private void HandleSceneLoaded(string sceneName)
        {
            if (s_pendingArrivalScene == sceneName && sceneName == SceneName) ArriveHere();
        }

        /// <summary>Puts the leader (and the companions with them) in front of this shrine after fast travel.</summary>
        public void ArriveHere()
        {
            s_pendingArrivalScene = null;
            PlayerUnit leader = Party.Leader;
            if (leader == null) return;
            Vector3 spot = transform.position + transform.forward * ArrivalDistance;
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 3f, NavMesh.AllAreas)) spot = hit.position;
            Quaternion facing = Quaternion.LookRotation(Flat(transform.position - spot), Vector3.up);
            PlayerExplorationMovement movement = leader.GetComponent<PlayerExplorationMovement>();
            if (movement != null) movement.TeleportTo(spot, facing);
            else leader.transform.SetPositionAndRotation(spot, facing);
            CameraFollow cam = FindAnyObjectByType<CameraFollow>();
            if (cam != null) cam.SnapToTarget();
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        #endregion

        #region Interactable Overrides

        public override void Interact(PlayerUnit player)
        {
            if (player == null) player = Party.Leader;
            if (player == null)
            {
                Debug.LogWarning("[SavePoint] Cannot commune with shrine: no PlayerUnit found.");
                return;
            }

            Discover();
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null || !Application.isPlaying)
            {
                CommuneAndSave(player);
                return;
            }
            OpenMenu(dialogue, player);
        }

        private void OpenMenu(DialogueController dialogue, PlayerUnit player)
        {
            ClearNodes();
            travelOptions.Clear();
            travelScenes.Clear();

            string here = SceneName;
            DialogueNodeSO start = NewNode(ZoneName(here) + " runestone. The shrines you have found carry you to one another.\n" +
                                           "<color=#9FB4C8>Resting restores health: press R or use the REST button.</color>");
            var options = new List<DialogueOption>();
            saveOption = new DialogueOption("[Save] Save the game here.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]");
            options.Add(saveOption);

            var discovered = new List<string>();
            GetDiscovered(discovered);
            for (int i = 0; i < discovered.Count; i++)
            {
                if (discovered[i] == here) continue;
                var option = new DialogueOption("[Travel] " + ZoneName(discovered[i]), null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]");
                travelOptions.Add(option);
                travelScenes.Add(discovered[i]);
                options.Add(option);
            }

            offeringTarget = PartyRest.FirstDead();
            offeringOption = null;
            if (offeringTarget != null)
            {
                offeringOption = new DialogueOption($"[Offering] Give {PartyRest.OfferingGold} gold to bring {offeringTarget.UnitName} back.",
                    null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]");
                options.Add(offeringOption);
            }

            options.Add(new DialogueOption("[Leave] Step back from the stone.", null, false, 10, "", null, "[ACTION_CLOSE_DIALOGUE]"));
            start.SetOptions(options);

            StopListening();
            listening = true;
            DialogueController.OnOptionSelected += HandleOptionSelected;
            DialogueController.OnDialogueEnded += HandleDialogueEnded;
            dialogue.StartDialogue(start, player);
        }

        private string pendingTravel;

        private void HandleOptionSelected(DialogueOption option)
        {
            if (option == null) return;
            if (option == saveOption)
            {
                CommuneAndSave(Party.Leader);
                return;
            }
            if (offeringOption != null && option == offeringOption)
            {
                PartyRest.MakeOffering(offeringTarget, out string message);
                if (!string.IsNullOrEmpty(message)) LockpickMinigameUI.ShowToast(message);
                if (offeringTarget != null && !offeringTarget.IsDead) AbilityVfx.PlaySaveShrine(transform);
                return;
            }
            int index = travelOptions.IndexOf(option);
            if (index >= 0) pendingTravel = travelScenes[index];
        }

        private void HandleDialogueEnded()
        {
            StopListening();
            if (string.IsNullOrEmpty(pendingTravel)) return;
            string scene = pendingTravel;
            pendingTravel = null;
            // Travel once the conversation has fully closed and handed the controls back
            StartCoroutine(TravelNextFrame(scene));
        }

        private System.Collections.IEnumerator TravelNextFrame(string scene)
        {
            yield return null;
            if (!TravelTo(scene, out string reason) && !string.IsNullOrEmpty(reason)) LockpickMinigameUI.ShowToast(reason);
        }

        private void StopListening()
        {
            if (!listening) return;
            listening = false;
            DialogueController.OnOptionSelected -= HandleOptionSelected;
            DialogueController.OnDialogueEnded -= HandleDialogueEnded;
        }

        private DialogueNodeSO NewNode(string text)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(shrineName, text, null, false);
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

        #endregion

        #region Shrine Logic

        /// <summary>
        /// Saves the game at the shrine (BG3, 2026-11-30: no healing here any more; rest for that) and shows it.
        /// </summary>
        public void CommuneAndSave(PlayerUnit player)
        {
            if (player == null) return;
            Discover();

            PlayerDataSO dataSO = null;
            if (PlayerProgressionManager.Instance != null)
            {
                dataSO = PlayerProgressionManager.Instance.PlayerData;
                if (dataSO != null)
                {
                    dataSO.SyncFromPlayer(player);
                }
            }

            SaveSystem.SaveGame(dataSO, player);

            // The blue glow, rising sparkles and light pulse over the bowl
            AbilityVfx.PlaySaveShrine(transform);
            if (communeParticles != null)
            {
                communeParticles.Play();
            }

            if (communeSound != null)
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(communeSound, transform.position);
            }
            else if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(SFXClipType.SpellCast, transform.position);
            }

            if (Label == null) Label = SavePointLabel.Attach(this);
            if (Label != null) Label.ShowSaved();

            OnGameSavedAtShrine?.Invoke(this, player);
            Debug.Log($"<color=#00e676><b>[SavePoint] {successMessage}</b></color>");
        }

        #endregion
    }
}
