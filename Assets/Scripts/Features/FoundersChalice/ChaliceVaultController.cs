using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// The Founder's Chalice puzzle (Vili 2026-11-30, spec A-E): the entry with its autosave and Guardian intro, the
    /// inspect checks, the drinking sequence with its deaths, the control hand-over and Game Over, the revival on the
    /// right chalice and the Great Seal. All state is in <see cref="ChaliceVaultState"/> story flags; this component
    /// rebuilds the room from them when the scene loads.
    /// </summary>
    public class ChaliceVaultController : MonoBehaviour
    {
        [Header("Scene")]
        [SerializeField] private VaultGuardian guardian;
        [Tooltip("Stone slab that closes the stairs behind the party on the first visit.")]
        [SerializeField] private GameObject entrySlab;
        [Tooltip("Reward chest shown once the right chalice is drunk.")]
        [SerializeField] private GameObject rewardChest;
        [Tooltip("The founder's hidden passage shown once the right chalice is drunk.")]
        [SerializeField] private GameObject passage;
        [Tooltip("The Guardian's fight when the party keeps a chalice past the Great Seal.")]
        [SerializeField] private DungeonRoomController guardianFight;

        [Header("Timing")]
        [SerializeField] private float drinkSeconds = 2.2f;
        [SerializeField] private float deathPauseSeconds = 1.6f;

        /// <summary>The vault in the loaded scene, or null.</summary>
        public static ChaliceVaultController Active { get; private set; }

        /// <summary>VFX/SFX hooks: a hero starts to drink (hero, chalice).</summary>
        public static event Action<PlayerUnit, ChaliceDefinitionSO> OnDrinkStarted;

        /// <summary>A wrong chalice killed a hero (hero, chalice).</summary>
        public static event Action<PlayerUnit, ChaliceDefinitionSO> OnHeroKilled;

        /// <summary>The right chalice was drunk.</summary>
        public static event Action OnVaultResolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = null;
            OnDrinkStarted = null;
            OnHeroKilled = null;
            OnVaultResolved = null;
        }

        private readonly List<ChaliceInteractable> chalices = new List<ChaliceInteractable>(5);
        private readonly List<ChaliceCheckResult> checkResults = new List<ChaliceCheckResult>(3);
        private readonly List<CharacterClassType> fallenBuffer = new List<CharacterClassType>(3);
        private readonly List<PlayerUnit> heroBuffer = new List<PlayerUnit>(4);
        private bool busy;

        public VaultGuardian Guardian { get => guardian; set => guardian = value; }
        public GameObject EntrySlab { get => entrySlab; set => entrySlab = value; }
        public GameObject RewardChest { get => rewardChest; set => rewardChest = value; }
        public GameObject Passage { get => passage; set => passage = value; }
        public DungeonRoomController GuardianFight { get => guardianFight; set => guardianFight = value; }
        public float DrinkSeconds { get => drinkSeconds; set => drinkSeconds = value; }
        public float DeathPauseSeconds { get => deathPauseSeconds; set => deathPauseSeconds = value; }

        /// <summary>True while a drink (or another scripted beat) is playing.</summary>
        public bool IsBusy => busy;

        private void Awake()
        {
            Active = this;
            GetComponentsInChildren(true, chalices);
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (busy) GameInput.SetExplorationInputEnabled(true);
        }

        private void Start()
        {
            ApplyState();
            // A save made during the Guardian's fight: the fight starts again where the party stands
            if (ChaliceVaultState.Phase == VaultPhase.GuardianHostile) StartCoroutine(ResumeGuardianFight());
        }

        private IEnumerator ResumeGuardianFight()
        {
            yield return new WaitForSeconds(0.6f);
            if (guardianFight != null && !guardianFight.IsCleared)
            {
                guardianFight.ResetEncounter();
                guardianFight.TriggerEncounter();
            }
        }

        /// <summary>The chalice object for an id, or null.</summary>
        public ChaliceInteractable FindChalice(string chaliceId)
        {
            for (int i = 0; i < chalices.Count; i++)
            {
                if (chalices[i] != null && chalices[i].ChaliceId == chaliceId) return chalices[i];
            }
            return null;
        }

        /// <summary>Shows the room as the saved flags say: slab, chest, passage, taken chalices.</summary>
        public void ApplyState()
        {
            VaultPhase phase = ChaliceVaultState.Phase;
            bool solved = phase == VaultPhase.Resolved || phase == VaultPhase.GuardianDefeated;
            if (entrySlab != null) entrySlab.SetActive(phase == VaultPhase.Active || phase == VaultPhase.GuardianHostile);
            if (rewardChest != null) rewardChest.SetActive(solved);
            if (passage != null) passage.SetActive(solved);
            // The ghost stands by the altar until he draws his sword (then his fighting form takes his place)
            if (guardian != null) guardian.gameObject.SetActive(phase != VaultPhase.GuardianHostile && phase != VaultPhase.GuardianDefeated);
            for (int i = 0; i < chalices.Count; i++)
            {
                if (chalices[i] != null) chalices[i].RefreshVisual();
            }
        }

        #region Fallen heroes stay fallen

        private void Update()
        {
            // A hero who died in the vault stays down until the right chalice (the party code shows companions
            // again whenever exploring resumes); a save made mid-puzzle restores the deaths the same way.
            if (busy || ChaliceVaultState.Phase != VaultPhase.Active) return;
            ChaliceVaultState.GetFallen(fallenBuffer);
            for (int i = 0; i < fallenBuffer.Count; i++)
            {
                PlayerUnit body = FindHero(fallenBuffer[i]);
                if (body == null || body == Party.Leader) continue;
                if (body.IsAlive) ChaliceDeathBridge.KillOutright(body);
                else if (body.gameObject.activeSelf) body.gameObject.SetActive(false);
            }
        }

        /// <summary>The party member of this class (the leader or a companion, hidden ones too), or null.</summary>
        public static PlayerUnit FindHero(CharacterClassType type)
        {
            PlayerUnit leader = Party.LeaderIncludingInactive;
            if (leader != null && leader.CharacterClass != null && leader.CharacterClass.ClassType == type) return leader;
            return PartySpawner.Instance != null ? PartySpawner.Instance.FindCompanion(type) : null;
        }

        /// <summary>Living heroes on screen.</summary>
        public int AliveCount()
        {
            IReadOnlyList<PlayerUnit> members = Party.Members;
            int alive = 0;
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] != null && members[i].IsAlive) alive++;
            }
            return alive;
        }

        #endregion

        #region A. Entry

        /// <summary>First steps inside: seal the stairs, autosave, the Guardian's intro, chalices unlocked.</summary>
        public void HandleEntered(PlayerUnit hero)
        {
            if (ChaliceVaultState.Phase != VaultPhase.Sealed) return;
            ChaliceVaultState.MarkEntered(); // before the save, so loading it does not replay the intro
            ApplyState();
            LockpickMinigameUI.ShowToast(ChaliceVaultTexts.DoorSealedBehind);
            if (SFXManager.Instance != null && entrySlab != null) SFXManager.Instance.PlaySFX(SFXClipType.DoorOpen, entrySlab.transform.position);
            RequestAutosave();
            if (guardian != null) guardian.Say(ChaliceVaultTexts.GuardianIntro, hero);
        }

        /// <summary>Raised before the vault autosaves (another save system can do it instead and return true).</summary>
        public static Func<bool> AutosaveOverride;

        /// <summary>Saves through the game's one save slot (the same call as the shrine and the pause menu).</summary>
        public static void RequestAutosave()
        {
            if (AutosaveOverride != null && AutosaveOverride()) return;
            PlayerUnit leader = Party.Leader;
            if (leader == null || PlayerDataSO.Session == null) return;
            SaveSystem.SaveGame(PlayerDataSO.Session, leader);
            LockpickMinigameUI.ShowToast("Autosaved.");
        }

        #endregion

        #region C. Inspect

        /// <summary>
        /// [Inspect Closer]: rolls the passive check once for every living hero who has not rolled on this chalice,
        /// barks from the first hero who notices something, and returns the description to show.
        /// </summary>
        public string Inspect(ChaliceDefinitionSO chalice)
        {
            if (chalice == null) return string.Empty;
            heroBuffer.Clear();
            IReadOnlyList<PlayerUnit> members = Party.Members;
            for (int i = 0; i < members.Count; i++) heroBuffer.Add(members[i]);

            int first = ChalicePassiveChecks.RollAll(chalice, heroBuffer, checkResults);
            CombatUIController log = CombatUIController.Instance;
            for (int i = 0; i < checkResults.Count; i++)
            {
                ChaliceCheckResult r = checkResults[i];
                log?.LogCombatMessage(ChaliceVaultTexts.CheckLog(r.HeroName, HeroAttributes.GetSkillName(r.Skill), r.Total, r.DC, r.Success));
            }
            if (first >= 0)
            {
                PlayerProgressionManager.AwardSkillCheck("Chalice:" + chalice.ChaliceId);
                PlayerUnit finder = FindHero(checkResults[first].Hero);
                if (finder != null) BarkFrom(finder, chalice.BarkText);
            }

            string text = chalice.DescribeForPlayer(ChaliceVaultState.HasClue(chalice.ChaliceId));
            if (ChaliceVaultState.IsTested(chalice.ChaliceId)) text += ChaliceVaultTexts.TestedNote;
            return text;
        }

        /// <summary>A short line over a hero's head.</summary>
        public static void BarkFrom(PlayerUnit hero, string text)
        {
            if (hero == null || string.IsNullOrEmpty(text)) return;
            Transform anchor = hero.transform.Find("Chalice_Bark_Anchor");
            if (anchor == null)
            {
                anchor = new GameObject("Chalice_Bark_Anchor").transform;
                anchor.SetParent(hero.transform, false);
                anchor.localPosition = new Vector3(0f, 3.1f, 0f);
                anchor.gameObject.layer = 2;
            }
            SpeechBubble bubble = anchor.GetComponent<SpeechBubble>();
            if (bubble == null) bubble = anchor.gameObject.AddComponent<SpeechBubble>();
            bubble.Show(text, 4.5f);
        }

        #endregion

        #region D. Drinking

        /// <summary>Starts the drink of the confirmed chalice by the hero the player controls.</summary>
        public void Drink(ChaliceInteractable chalice)
        {
            if (busy || chalice == null || chalice.Definition == null || !ChaliceVaultState.CanDrink) return;
            PlayerUnit hero = Party.Leader;
            if (hero == null || !hero.IsAlive) return;
            StartCoroutine(DrinkRoutine(hero, chalice));
        }

        private IEnumerator DrinkRoutine(PlayerUnit hero, ChaliceInteractable chalice)
        {
            busy = true;
            ChaliceDefinitionSO def = chalice.Definition;
            CharacterClassType heroType = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;

            // 1. Lock input and bring the camera in on the drinker
            GameInput.SetExplorationInputEnabled(false);
            CameraFollow cam = FindAnyObjectByType<CameraFollow>();
            float zoomBefore = cam != null ? cam.Zoom : 0.5f;
            if (cam != null)
            {
                cam.Recentre();
                cam.SetZoom(0.12f);
            }
            hero.FaceTowards(chalice.transform.position);

            // 2. The drink (the heroes' animators share the potion trigger)
            OnDrinkStarted?.Invoke(hero, def);
            if (!hero.TrySetAnimatorTrigger("DrinkPotion")) hero.TrySetAnimatorTrigger("CastSpell");
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.PotionDrink, hero.transform.position);
            yield return new WaitForSeconds(drinkSeconds);

            ChaliceVaultState.MarkTested(def.ChaliceId);
            chalice.RefreshVisual();

            if (def.IsCorrect)
            {
                yield return ResolveCorrect(def);
            }
            else
            {
                yield return ResolveWrong(hero, heroType, def);
            }

            if (cam != null) cam.SetZoom(zoomBefore);
            busy = false;
        }

        private IEnumerator ResolveCorrect(ChaliceDefinitionSO def)
        {
            // Every fallen hero rises, every living one is whole again
            ChaliceVaultState.GetFallen(fallenBuffer);
            PlayerUnit leader = Party.Leader;
            for (int i = 0; i < fallenBuffer.Count; i++)
            {
                PlayerUnit body = FindHero(fallenBuffer[i]);
                if (body == null) continue;
                ChaliceDeathPresenter.ClearRemains(fallenBuffer[i]);
                ChaliceDeathBridge.Revive(body);
                CompanionFollower follower = body.GetComponent<CompanionFollower>();
                if (follower != null && leader != null) follower.PlaceBeside(leader);
            }
            ChaliceVaultState.ClearFallen();
            PartySpawner.IgnorePartyCollisions();

            IReadOnlyList<PlayerUnit> members = Party.Members;
            for (int i = 0; i < members.Count; i++)
            {
                ChaliceDeathBridge.HealToFull(members[i]);
                AbilityVfx.PlayPotionHeal(members[i]);
            }

            ChaliceVaultState.MarkResolved();
            ApplyState();
            OnVaultResolved?.Invoke();
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.QuestComplete);
            if (guardian != null) guardian.Bark(ChaliceVaultTexts.GuardianWisely, 6f);
            GameInput.SetExplorationInputEnabled(true);
            yield return null;
        }

        private IEnumerator ResolveWrong(PlayerUnit drinker, CharacterClassType drinkerType, ChaliceDefinitionSO def)
        {
            // Who takes over: the first living companion in portrait order
            CharacterClassType? next = null;
            CharacterClassType[] order = PartySpawner.Members;
            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == drinkerType) continue;
                PlayerUnit candidate = FindHero(order[i]);
                if (candidate != null && candidate.IsAlive && candidate.gameObject.activeInHierarchy) { next = order[i]; break; }
            }

            PlayerUnit body = drinker;
            if (next.HasValue)
            {
                // Control moves first, so the leader's camera, HUD and clicks never point at a corpse: PartySwitch trades
                // identities and places, which leaves the drinker's identity standing at the altar on a companion body
                GameInput.SetExplorationInputEnabled(true);
                if (PartySwitch.SwitchTo(next.Value, false))
                {
                    body = FindHero(drinkerType);
                }
                GameInput.SetExplorationInputEnabled(false);
            }

            if (body != null)
            {
                ChaliceDeathPresenter.Play(body, def.DeathType);
                ChaliceVaultState.MarkFallen(drinkerType);
                ChaliceDeathBridge.KillOutright(body);
                OnHeroKilled?.Invoke(body, def);
                CombatUIController.Instance?.LogCombatMessage("<color=#FF7B6B>" + ChaliceVaultTexts.DeathLine(body.UnitName, def.DeathType) + "</color>");
            }
            if (guardian != null) guardian.Bark(ChaliceVaultTexts.GuardianPoorly);
            yield return new WaitForSeconds(deathPauseSeconds);

            if (AliveCount() == 0)
            {
                // The vault keeps the run's deaths in its flags only; the Game Over flow decides what comes back
                ChaliceDeathBridge.GameOver(ChaliceVaultTexts.GameOverMessage);
                yield break;
            }

            if (next.HasValue)
            {
                PlayerUnit leader = Party.Leader;
                if (leader != null) LockpickMinigameUI.ShowToast("You now lead as " + leader.UnitName + ".");
            }
            GameInput.SetExplorationInputEnabled(true);
        }

        /// <summary>
        /// Clears a lost run: the deaths are forgotten and everyone stands again (a Game Over's Try Again before it
        /// reloads, the debug reset). Tested chalices and found clues stay unless <paramref name="resetPuzzle"/>.
        /// </summary>
        public void ForgetDeaths(bool resetPuzzle)
        {
            ChaliceVaultState.GetFallen(fallenBuffer);
            for (int i = 0; i < fallenBuffer.Count; i++) ChaliceDeathPresenter.ClearRemains(fallenBuffer[i]);
            ChaliceVaultState.ClearFallen();
            if (resetPuzzle) ChaliceVaultState.ResetAll();
            Party.ReviveAll();
            ApplyState();
        }

        #endregion

        #region Taking a chalice (after the puzzle)

        /// <summary>Takes a chalice from the altar into the bag (once the vault is resolved).</summary>
        public bool Take(ChaliceInteractable chalice)
        {
            if (chalice == null || chalice.Definition == null || !ChaliceVaultState.CanTake) return false;
            ChaliceDefinitionSO def = chalice.Definition;
            if (ChaliceVaultState.IsTaken(def.ChaliceId)) return false;
            if (def.Item != null && InventoryManager.Instance != null) InventoryManager.Instance.AddItem(def.Item);
            ChaliceVaultState.MarkTaken(def.ChaliceId);
            chalice.RefreshVisual();
            LockpickMinigameUI.ShowToast("Took the " + def.DisplayName + ".");
            return true;
        }

        /// <summary>Whether the party carries any chalice of the altar.</summary>
        public static bool CarriesAnyChalice()
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return false;
            IReadOnlyList<ChaliceDefinitionSO> all = ChaliceCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Item != null && inv.HasItem(all[i].Item)) return true;
            }
            return false;
        }

        /// <summary>Puts every carried chalice back on the altar.</summary>
        public void ReturnAllChalices()
        {
            InventoryManager inv = InventoryManager.Instance;
            IReadOnlyList<ChaliceDefinitionSO> all = ChaliceCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                ChaliceDefinitionSO def = all[i];
                if (def == null) continue;
                if (inv != null && def.Item != null)
                {
                    while (inv.HasItem(def.Item)) inv.RemoveItem(def.Item);
                }
                ChaliceVaultState.MarkReturned(def.ChaliceId);
            }
            ApplyState();
        }

        #endregion

        #region E. The Great Seal

        /// <summary>
        /// The party steps onto the Great Seal carrying a chalice: the Guardian warns once ([Return] / [Keep]); keeping
        /// them turns him hostile and starts the fight (Vili's choice 2026-11-30).
        /// </summary>
        public void HandleSealCrossed(PlayerUnit hero)
        {
            if (busy || !ChaliceVaultState.SealGuards || !CarriesAnyChalice()) return;
            if (guardian == null)
            {
                return;
            }
            busy = true;
            DialogueNodeSO warn = guardian.NewNode(ChaliceVaultTexts.GuardianSealWarning);
            DialogueNodeSO calm = guardian.NewNode(ChaliceVaultTexts.GuardianCalm);
            calm.SetOptions(new List<DialogueOption> { new DialogueOption("[Leave]", null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE) });
            var giveBack = new DialogueOption(ChaliceVaultTexts.OptionReturn, calm);
            var keep = new DialogueOption(ChaliceVaultTexts.OptionKeep, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE);
            warn.SetOptions(new List<DialogueOption> { giveBack, keep });

            bool keepIt = false;
            void OnSelected(DialogueOption option)
            {
                if (option == giveBack) ReturnAllChalices();
                else if (option == keep) keepIt = true;
            }
            void OnEnded()
            {
                DialogueController.OnOptionSelected -= OnSelected;
                DialogueController.OnDialogueEnded -= OnEnded;
                busy = false;
                if (keepIt) TurnGuardianHostile();
            }
            DialogueController.OnOptionSelected += OnSelected;
            DialogueController.OnDialogueEnded += OnEnded;
            DialogueController dialogue = DialogueController.Instance;
            if (dialogue == null)
            {
                OnEnded();
                return;
            }
            dialogue.StartDialogue(warn, hero);
        }

        /// <summary>The Guardian draws his sword: the door is sealed and the fight begins.</summary>
        public void TurnGuardianHostile()
        {
            ChaliceVaultState.MarkGuardianHostile();
            ApplyState();
            if (guardian != null) guardian.Bark(ChaliceVaultTexts.GuardianHostile);
            CombatUIController.Instance?.LogCombatMessage("<color=#FF7B6B>" + ChaliceVaultTexts.GuardianName + ": " + ChaliceVaultTexts.GuardianHostile + "</color>");
            if (guardianFight != null)
            {
                guardianFight.ResetEncounter();
                guardianFight.TriggerEncounter();
            }
        }

        private void OnEnable()
        {
            DungeonRoomController.OnRoomCleared += HandleRoomCleared;
        }

        private void OnDisable()
        {
            DungeonRoomController.OnRoomCleared -= HandleRoomCleared;
        }

        private void HandleRoomCleared(DungeonRoomController room)
        {
            if (room == null || room != guardianFight) return;
            ChaliceVaultState.MarkGuardianDefeated();
            ApplyState();
        }

        #endregion
    }
}
