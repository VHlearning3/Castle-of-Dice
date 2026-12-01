using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Core
{
    /// <summary>
    /// Loads a save in the middle of play (BG3, Vili 2026-11-30): Game Over's Load Autosave and Load Game. The save
    /// goes into the session (progression, party, items, quests, flags), then its zone is loaded again from scratch,
    /// so a lost fight starts over exactly as it stood when the save was written.
    /// </summary>
    public static class GameLoader
    {
        /// <summary>Loads the automatic save. Returns false when there is none.</summary>
        public static bool LoadAutosave() => LoadAndResume(SaveSystem.AutosaveKey);

        /// <summary>Loads the player's own save. Returns false when there is none.</summary>
        public static bool LoadManualSave() => LoadAndResume(SaveSystem.ManualSaveKey);

        /// <summary>
        /// Loads the save in PlayerPrefs slot <paramref name="key"/> and travels to the zone it was made in.
        /// Returns false when the slot is empty or corrupt.
        /// </summary>
        public static bool LoadAndResume(string key)
        {
            PlayerSaveData peek = SaveSystem.PeekSave(key);
            if (peek == null) return false;

            PlayerDataSO session = PlayerDataSO.Session;
            int fallsSoFar = AdventureStats.Deaths;
            PlayerSaveData save = SaveSystem.LoadGame(session, null, key);
            if (save == null) return false;

            // The save predates the fight just lost: its falls still count on the ending's stats screen
            AdventureStats.KeepFallsThroughLoad(fallsSoFar);

            if (save.characterClass >= 0)
            {
                CharacterClassSO cls = HeroRosterSO.Find((CharacterClassType)save.characterClass);
                if (cls != null) session.SelectedClass = cls;
            }
            if (PlayerProgressionManager.Instance != null) PlayerProgressionManager.Instance.RefreshLevelFromSession();

            if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) TurnManager.Instance.EndCombat(false);
            if (GameManager.Instance != null) GameManager.Instance.SetMode(GamePlayMode.Exploration);
            Time.timeScale = 1f;

            string scene = !string.IsNullOrEmpty(save.sceneName) && Application.CanStreamedLevelBeLoaded(save.sceneName)
                ? save.sceneName
                : SceneManager.GetActiveScene().name;

            Debug.Log($"[GameLoader] Loading '{key}' into '{scene}'.");
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.SkipNextPlayerSync = true;
                SceneLoader.Instance.LoadScene(scene, string.Empty);
            }
            else
            {
                SceneManager.LoadScene(scene);
            }
            return true;
        }
    }
}
