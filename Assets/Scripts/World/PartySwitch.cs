using System;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Taking control of another party member while exploring (Vili, 2026-11-29; BG3: F1-F3 or a portrait click).
    /// Every system follows the scene's own hero (camera, clicks, HUD, dialogue, saves), so control moves by trading
    /// identities: the scene's hero becomes the chosen companion (class, model, level, HP) where that companion
    /// stood, and the companion becomes the old leader where the leader stood. Nothing else needs to know.
    /// </summary>
    public static class PartySwitch
    {
        /// <summary>Raised after a switch: (previous leader's class, new leader's class).</summary>
        public static event Action<CharacterClassType, CharacterClassType> OnSwitched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnSwitched = null;
        }

        /// <summary>The hero answering to a portrait slot (0 = F1): the party in fixed roster order.</summary>
        public static CharacterClassType SlotClass(int slot)
        {
            CharacterClassType[] members = CurrentMembers();
            return members[Mathf.Clamp(slot, 0, members.Length - 1)];
        }

        /// <summary>
        /// The party that travels now, in portrait order: the same heroes <see cref="PartySpawner"/> builds. A leader
        /// who is not in the stored party (no party picked, an older save) travels with their own default crew.
        /// Read live, so the portraits and the hero sheet follow a party picked after they were built (2026-11-30).
        /// </summary>
        public static CharacterClassType[] CurrentMembers()
        {
            CharacterClassType[] members = PartySpawner.Members;
            PlayerUnit leader = Party.Leader;
            if (leader != null && !leader.IsCompanion && leader.CharacterClass != null)
            {
                CharacterClassType leaderType = leader.CharacterClass.ClassType;
                if (Array.IndexOf(members, leaderType) < 0) members = PartySpawner.MembersFor(leaderType);
            }
            return members;
        }

        /// <summary>
        /// Whether control can move now: exploring, no window or conversation open, a leader on screen.
        /// <paramref name="reason"/> says why not.
        /// </summary>
        public static bool CanSwitch(out string reason)
        {
            reason = null;
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration)
            {
                reason = "You can change heroes while exploring.";
                return false;
            }
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) { reason = "Not while travelling."; return false; }
            if (!GameInput.IsExplorationInputEnabled) { reason = "Not right now."; return false; }
            if (LevelUpUIController.Instance != null && LevelUpUIController.Instance.IsModalOpen) { reason = "Finish the level-up first."; return false; }
            if (ShopUIController.Instance != null && ShopUIController.Instance.IsShopOpen) { reason = "Not while trading."; return false; }
            if (StoryPanelUI.IsOpen || LockpickMinigameUI.IsOpen || TomeShelfMinigameUI.IsOpen || ClassQuestMinigames.AnyOpen) { reason = "Not right now."; return false; }
            PlayerUnit leader = Party.Leader;
            if (leader == null || leader.IsCompanion || leader.CharacterClass == null) { reason = "No hero to switch from."; return false; }
            return true;
        }

        /// <summary>
        /// Puts the player in control of <paramref name="classType"/>. Returns false (and shows why) when that hero
        /// already leads, is not in the party or control cannot move now. <paramref name="force"/> skips the checks
        /// on what the player is doing (a scripted death moves control away from a dying leader mid-scene).
        /// A hero who is downed or dead cannot take control.
        /// </summary>
        public static bool SwitchTo(CharacterClassType classType, bool showMessage = true, bool force = false)
        {
            string reason = null;
            if (!force && !CanSwitch(out reason))
            {
                if (showMessage && reason != null) LockpickMinigameUI.ShowToast(reason);
                return false;
            }

            PlayerUnit leader = Party.Leader;
            if (leader == null || leader.IsCompanion || leader.CharacterClass == null) return false;
            CharacterClassType leaderType = leader.CharacterClass.ClassType;
            if (leaderType == classType) return false;

            PlayerUnit companion = PartySpawner.Instance != null ? PartySpawner.Instance.FindCompanion(classType) : null;
            if (companion == null || !companion.gameObject.activeInHierarchy || companion.CharacterClass == null)
            {
                if (showMessage) LockpickMinigameUI.ShowToast("That hero is not with you.");
                return false;
            }
            if (companion.IsDowned || companion.IsDead || !companion.IsAlive)
            {
                if (showMessage) LockpickMinigameUI.ShowToast(companion.UnitName + " is down and cannot lead.");
                return false;
            }

            // 1. The live heroes are the truth: store both before trading
            PlayerDataSO session = PlayerDataSO.Session;
            if (session == null) return false;
            session.SyncFromPlayer(leader);
            PlayerDataSO companionStore = companion.OwnProgression;
            if (companionStore == null || companionStore != PlayerDataSO.CompanionData(classType)) return false;
            companionStore.SyncFromPlayer(companion);

            CharacterClassSO leaderClass = leader.CharacterClass;
            CharacterClassSO companionClass = companion.CharacterClass;
            if (session.SelectedClass == null) session.SelectedClass = leaderClass;

            // 2. Trade the progression stores
            PlayerDataSO oldLeaderStore = PlayerDataSO.SwapLeaderWith(classType);
            if (oldLeaderStore == null) return false;

            // 3. Trade places, then identities
            Vector3 leaderPos = leader.transform.position;
            Quaternion leaderRot = leader.transform.rotation;
            Vector3 companionPos = companion.transform.position;
            Quaternion companionRot = companion.transform.rotation;

            PlayerExplorationMovement leaderMove = leader.GetComponent<PlayerExplorationMovement>();
            PlayerExplorationMovement companionMove = companion.GetComponent<PlayerExplorationMovement>();
            if (leaderMove != null) leaderMove.TeleportTo(companionPos, companionRot);
            else leader.transform.SetPositionAndRotation(companionPos, companionRot);
            if (companionMove != null) companionMove.TeleportTo(leaderPos, leaderRot);
            else companion.transform.SetPositionAndRotation(leaderPos, leaderRot);

            leader.SetCharacterClass(companionClass);
            companion.MakeCompanion(oldLeaderStore);
            companion.InitializeUnit();
            companion.name = "Companion_" + leaderType;

            if (PlayerProgressionManager.Instance != null) PlayerProgressionManager.Instance.RefreshLevelFromSession();
            if (CombatUIController.Instance != null) CombatUIController.Instance.RefreshAbilityBar();

            Debug.Log($"[PartySwitch] {leaderClass.CharacterName} -> {companionClass.CharacterName}");
            if (showMessage) LockpickMinigameUI.ShowToast("You now lead as " + companionClass.CharacterName + ".");
            OnSwitched?.Invoke(leaderType, classType);
            return true;
        }
    }
}
