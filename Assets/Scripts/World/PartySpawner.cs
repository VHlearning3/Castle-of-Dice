using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Builds the party's companions at runtime (Vili, 2026-11-29). Every zone scene keeps its one hand-placed hero
    /// (the leader); this clones that hero once per companion, gives each clone its own class and progression store
    /// and a <see cref="CompanionFollower"/>. No scene or prefab is changed, so the village stays as Vili built it.
    /// Companions fight in the leader's encounters (phase 4), village brawls included (2026-11-30); a fight they are
    /// not part of they sit out hidden, and they come back beside the leader afterwards.
    /// </summary>
    public class PartySpawner : MonoBehaviour
    {
        /// <summary>Seconds between checks that the right companions stand in the scene.</summary>
        public const float ReconcileInterval = 0.5f;

        /// <summary>The heroes the adventure starts with; the two who do not lead travel with the leader.</summary>
        public static readonly CharacterClassType[] OriginalHeroes =
        {
            CharacterClassType.Warrior, CharacterClassType.Mage, CharacterClassType.Rogue
        };

        /// <summary>
        /// Story flag of an adventure begun as Captain Bram (2026-11-30): his crew is Bram, Sir Roland and Elisa.
        /// Kept in the save with the other story flags, so switching the leader does not change who travels.
        /// </summary>
        public const string PirateCaptainFlag = "Party:PirateCaptain";

        /// <summary>The party of an adventure begun as the pirate, in portrait order (F1-F3).</summary>
        public static readonly CharacterClassType[] PirateCrew =
        {
            CharacterClassType.Pirate, CharacterClassType.Warrior, CharacterClassType.Mage
        };

        /// <summary>Heroes in a party: the leader and two companions (F1-F3).</summary>
        public const int PartySize = 3;

        /// <summary>
        /// Prefix of the story flags that hold a party picked on the Choose Your Hero screen (Vili, 2026-11-30: any
        /// leader and two companions of the ten heroes). One flag per slot, "Party:Member&lt;slot&gt;:&lt;Class&gt;", so the
        /// party is saved with the other story flags.
        /// </summary>
        public const string MemberFlagPrefix = "Party:Member";

        private static readonly CharacterClassType[] AllClasses = (CharacterClassType[])System.Enum.GetValues(typeof(CharacterClassType));
        private static readonly string[,] MemberFlags = BuildMemberFlags();
        private static readonly CharacterClassType[] chosenCrew = new CharacterClassType[PartySize];
        private static readonly Dictionary<CharacterClassType, CharacterClassType[]> defaultCrews = new Dictionary<CharacterClassType, CharacterClassType[]>();

        private static string[,] BuildMemberFlags()
        {
            var table = new string[PartySize, AllClasses.Length];
            for (int slot = 0; slot < PartySize; slot++)
                for (int c = 0; c < AllClasses.Length; c++)
                    table[slot, c] = MemberFlagPrefix + slot + ":" + AllClasses[c];
            return table;
        }

        /// <summary>The story flag that puts <paramref name="classType"/> in portrait slot <paramref name="slot"/>.</summary>
        public static string MemberFlag(int slot, CharacterClassType classType)
        {
            int c = System.Array.IndexOf(AllClasses, classType);
            return slot >= 0 && slot < PartySize && c >= 0 ? MemberFlags[slot, c] : null;
        }

        /// <summary>The three heroes of this adventure in portrait order (a picked party, Bram's crew or the original three).</summary>
        public static CharacterClassType[] Members
        {
            get
            {
                if (TryReadChosenCrew()) return chosenCrew;
                return StoryFlags.Has(PirateCaptainFlag) ? PirateCrew : OriginalHeroes;
            }
        }

        /// <summary>Whether this adventure's party was picked on the Choose Your Hero screen.</summary>
        public static bool HasChosenCrew => TryReadChosenCrew();

        private static bool TryReadChosenCrew()
        {
            for (int slot = 0; slot < PartySize; slot++)
            {
                bool found = false;
                for (int c = 0; c < AllClasses.Length && !found; c++)
                {
                    if (!StoryFlags.Has(MemberFlags[slot, c])) continue;
                    chosenCrew[slot] = AllClasses[c];
                    found = true;
                }
                if (!found) return false;
            }
            return true;
        }

        /// <summary>
        /// Stores the party picked on the Choose Your Hero screen: <paramref name="leader"/> first, then the companions
        /// in portrait order. Duplicates and the leader among the companions are skipped; a party short of three
        /// is filled with the default crew of the leader.
        /// </summary>
        public static void SetChosenCrew(CharacterClassType leader, IList<CharacterClassType> companions)
        {
            ClearChosenCrew();
            var crew = new List<CharacterClassType>(PartySize) { leader };
            if (companions != null)
            {
                for (int i = 0; i < companions.Count && crew.Count < PartySize; i++)
                {
                    if (!crew.Contains(companions[i])) crew.Add(companions[i]);
                }
            }
            CharacterClassType[] fallback = MembersFor(leader);
            for (int i = 0; i < fallback.Length && crew.Count < PartySize; i++)
            {
                if (!crew.Contains(fallback[i])) crew.Add(fallback[i]);
            }
            for (int slot = 0; slot < crew.Count; slot++) StoryFlags.Set(MemberFlag(slot, crew[slot]));
        }

        /// <summary>Removes a picked party (and Bram's crew flag): the adventure falls back to the default crew.</summary>
        public static void ClearChosenCrew()
        {
            StoryFlags.Remove(PirateCaptainFlag);
            for (int slot = 0; slot < PartySize; slot++)
                for (int c = 0; c < AllClasses.Length; c++)
                    StoryFlags.Remove(MemberFlags[slot, c]);
        }

        /// <summary>
        /// The heroes an adventure begun as <paramref name="founder"/> travels with when no party was picked: the
        /// original three, Bram's crew, or a new hero with Sir Roland and Elisa.
        /// </summary>
        public static CharacterClassType[] MembersFor(CharacterClassType founder)
        {
            if (founder == CharacterClassType.Pirate) return PirateCrew;
            if (System.Array.IndexOf(OriginalHeroes, founder) >= 0) return OriginalHeroes;
            if (!defaultCrews.TryGetValue(founder, out CharacterClassType[] crew))
            {
                crew = new[] { founder, CharacterClassType.Warrior, CharacterClassType.Mage };
                defaultCrews[founder] = crew;
            }
            return crew;
        }

        /// <summary>
        /// False keeps the game solo (no companions are built and the ones standing are removed). Tests that play
        /// the old one-hero game turn it off.
        /// </summary>
        public static bool Enabled { get; set; } = true;

        private static PartySpawner s_instance;
        private static bool s_warnedNoRoster;

        private readonly List<PlayerUnit> heroBuffer = new List<PlayerUnit>(8);
        private readonly List<CharacterClassType> wanted = new List<CharacterClassType>(4);
        private float nextReconcileTime;

        /// <summary>The running spawner, or null.</summary>
        public static PartySpawner Instance => s_instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            s_warnedNoRoster = false;
            Enabled = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        /// <summary>Creates the spawner (kept across scene loads) if it does not exist.</summary>
        public static PartySpawner EnsureInstance()
        {
            if (s_instance != null) return s_instance;
            GameObject go = new GameObject("PartySpawner");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<PartySpawner>();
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

        private void OnEnable()
        {
            GameManager.OnPlayModeChanged += HandlePlayModeChanged;
            TurnManager.OnUnitTurnStarted += HandleUnitTurnStarted;
        }

        private void OnDisable()
        {
            GameManager.OnPlayModeChanged -= HandlePlayModeChanged;
            TurnManager.OnUnitTurnStarted -= HandleUnitTurnStarted;
        }

        private void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextReconcileTime) return;
            nextReconcileTime = Time.unscaledTime + ReconcileInterval;
            Reconcile();

            // The portraits (F1-F3) live on the HUD, which every zone shares
            UI.PlayerHUD hud = UI.PlayerHUD.Instance;
            if (hud != null) UI.PartyFrameUI.Ensure(hud.transform);
        }

        /// <summary>The classes that should travel with a leader of <paramref name="leaderType"/>.</summary>
        public static void WantedCompanions(CharacterClassType leaderType, List<CharacterClassType> buffer)
        {
            buffer.Clear();
            CharacterClassType[] members = Members;
            if (System.Array.IndexOf(members, leaderType) < 0) members = MembersFor(leaderType);
            for (int i = 0; i < members.Length; i++)
            {
                if (members[i] != leaderType) buffer.Add(members[i]);
            }
        }

        /// <summary>
        /// Removes companions that no longer belong (another scene, the leader's own class, a replaced progression
        /// store, solo mode) and builds the missing ones. Only while exploring with a leader on screen.
        /// </summary>
        public void Reconcile()
        {
            Party.GetRegistered(heroBuffer);
            PlayerUnit leader = Party.Leader;
            bool canBuild = Enabled && leader != null && !leader.IsCompanion && leader.CharacterClass != null;
            CharacterClassType leaderType = canBuild ? leader.CharacterClass.ClassType : CharacterClassType.Warrior;
            if (canBuild) WantedCompanions(leaderType, wanted); else wanted.Clear();

            // 1. Remove the companions that should not be here
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                PlayerUnit hero = heroBuffer[i];
                if (hero == null || !hero.IsCompanion) continue;
                CharacterClassType? type = hero.CharacterClass != null ? hero.CharacterClass.ClassType : (CharacterClassType?)null;
                bool keep = Enabled && leader != null && type.HasValue && wanted.Contains(type.Value)
                    && hero.gameObject.scene == leader.gameObject.scene
                    && hero.OwnProgression != null
                    && hero.OwnProgression == PlayerDataSO.CompanionData(type.Value);
                if (!keep)
                {
                    Party.Unregister(hero);
                    Destroy(hero.gameObject);
                }
            }

            if (!canBuild || !leader.gameObject.activeInHierarchy) return;
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration) return;

            // BG3 (2026-11-30): a leader lying downed (or dead) after a fight or a load hands control to a hero
            // who stands, so the camera and clicks follow someone who can walk
            if (leader.IsDowned || leader.IsDead) HandOverFromFallenLeader(leader);

            // 2. Build the missing ones
            for (int w = 0; w < wanted.Count; w++)
            {
                if (FindCompanion(wanted[w]) != null) continue;
                SpawnCompanion(leader, wanted[w], w);
            }
        }

        private void HandOverFromFallenLeader(PlayerUnit leader)
        {
            PlayerUnit standing = Party.FirstStandingOtherThan(leader);
            if (standing == null || standing.CharacterClass == null) return;
            PartySwitch.SwitchTo(standing.CharacterClass.ClassType, false, true);
        }

        /// <summary>The registered companion of <paramref name="classType"/> (hidden ones too), or null.</summary>
        public PlayerUnit FindCompanion(CharacterClassType classType)
        {
            Party.GetRegistered(heroBuffer);
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                PlayerUnit hero = heroBuffer[i];
                if (hero != null && hero.IsCompanion && hero.CharacterClass != null && hero.CharacterClass.ClassType == classType)
                {
                    return hero;
                }
            }
            return null;
        }

        /// <summary>
        /// Clones <paramref name="leader"/> into a companion of <paramref name="classType"/> standing on its slot.
        /// Returns null when the class asset cannot be found.
        /// </summary>
        public static PlayerUnit SpawnCompanion(PlayerUnit leader, CharacterClassType classType, int slotIndex)
        {
            if (leader == null) return null;

            PlayerDataSO data = PlayerDataSO.CompanionData(classType);
            if (data.SelectedClass == null || data.SelectedClass.ClassType != classType)
            {
                CharacterClassSO cls = HeroRosterSO.Find(classType);
                if (cls == null)
                {
                    if (!s_warnedNoRoster)
                    {
                        s_warnedNoRoster = true;
                        Debug.LogWarning($"[PartySpawner] No class asset for {classType} in Resources/HeroRoster; the companion is not built.");
                    }
                    return null;
                }
                data.SelectedClass = cls;
            }

            // Clone under an inactive holder so nothing on the copy wakes up before it is made a companion
            GameObject holder = new GameObject("PartySpawner_Holder");
            holder.SetActive(false);
            GameObject clone = Instantiate(leader.gameObject, holder.transform);
            clone.name = "Companion_" + classType;
            clone.tag = "Untagged";
            clone.layer = 2; // Ignore Raycast: clicks pass through companions to the ground behind them

            // The leader's controls stay with the leader
            DestroyAll<PlayerInteractionRaycaster>(clone);
            DestroyAll<AudioListener>(clone);
            DestroyAll<CompanionFollower>(clone);

            PlayerUnit unit = clone.GetComponent<PlayerUnit>();
            unit.MakeCompanion(data);

            PlayerExplorationMovement movement = clone.GetComponent<PlayerExplorationMovement>();
            if (movement != null)
            {
                movement.IsCompanion = true;
                movement.SpeedMultiplier = 1f;
            }

            CompanionFollower follower = clone.AddComponent<CompanionFollower>();
            follower.SlotIndex = slotIndex;

            // Into the leader's scene, awake
            clone.transform.SetParent(null, true);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(clone, leader.gameObject.scene);
            Destroy(holder);

            unit.InitializeUnit();
            IgnorePartyCollisions();
            follower.PlaceBeside(leader);
            Debug.Log($"[PartySpawner] {unit.UnitName} joins {leader.UnitName} (level {unit.Level}).");
            return unit;
        }

        private static void DestroyAll<T>(GameObject root) where T : Component
        {
            T[] found = root.GetComponentsInChildren<T>(true);
            for (int i = 0; i < found.Length; i++) DestroyImmediate(found[i]);
        }

        /// <summary>Party members walk through each other instead of blocking doorways.</summary>
        public static void IgnorePartyCollisions()
        {
            var heroes = new List<PlayerUnit>(4);
            Party.GetRegistered(heroes);
            for (int a = 0; a < heroes.Count; a++)
            {
                CharacterController ca = heroes[a] != null ? heroes[a].GetComponent<CharacterController>() : null;
                if (ca == null) continue;
                for (int b = a + 1; b < heroes.Count; b++)
                {
                    CharacterController cb = heroes[b] != null ? heroes[b].GetComponent<CharacterController>() : null;
                    if (cb != null) Physics.IgnoreCollision(ca, cb, true);
                }
            }
        }

        /// <summary>After a fight the companions who sat it out come back beside the leader.</summary>
        private void HandlePlayModeChanged(GamePlayMode mode)
        {
            if (mode == GamePlayMode.Exploration) SetCompanionsShown(true);
        }

        private int hiddenForFight = -1;

        /// <summary>
        /// Once a fight is under way, a companion who is not one of its fighters (a village brawl is the leader's
        /// alone) steps out of it until it ends.
        /// </summary>
        private void HandleUnitTurnStarted(CombatUnit unit)
        {
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive || hiddenForFight == tm.CombatGeneration) return;
            hiddenForFight = tm.CombatGeneration;
            HideCompanionsOutsideTheFight(tm);
        }

        /// <summary>Hides every companion that is not fighting in <paramref name="tm"/>'s fight.</summary>
        public void HideCompanionsOutsideTheFight(TurnManager tm)
        {
            Party.GetRegistered(heroBuffer);
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                PlayerUnit hero = heroBuffer[i];
                if (hero == null || !hero.IsCompanion || !hero.gameObject.activeSelf) continue;
                bool fighting = false;
                IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
                for (int u = 0; u < units.Count; u++)
                {
                    if (ReferenceEquals(units[u], hero)) { fighting = true; break; }
                }
                if (!fighting) hero.gameObject.SetActive(false);
            }
        }

        /// <summary>Shows or hides every companion (shown ones appear beside the leader).</summary>
        public void SetCompanionsShown(bool shown)
        {
            Party.GetRegistered(heroBuffer);
            PlayerUnit leader = Party.Leader;
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                PlayerUnit hero = heroBuffer[i];
                if (hero == null || !hero.IsCompanion) continue;
                // BG3 (2026-11-30): the dead stay gone and the downed stay where they lie until helped up
                if (hero.IsDead)
                {
                    if (hero.gameObject.activeSelf) hero.gameObject.SetActive(false);
                    continue;
                }
                if (hero.gameObject.activeSelf == shown) continue;
                hero.gameObject.SetActive(shown);
                if (shown) DownedHelpInteractable.Refresh(hero);
                if (shown && leader != null && leader != hero && !hero.IsDowned)
                {
                    CompanionFollower follower = hero.GetComponent<CompanionFollower>();
                    if (follower != null) follower.PlaceBeside(leader);
                }
            }
            if (shown) IgnorePartyCollisions();
        }
    }
}
