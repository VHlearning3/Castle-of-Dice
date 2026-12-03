using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Audio
{
    /// <summary>
    /// A quiet looping background for each zone (wind, birds, drips, the tavern's murmur), under the music.
    /// Loops live in <c>Resources/Audio/Ambience/Amb_&lt;name&gt;</c>; a zone without a loop is silent. Follows
    /// <see cref="GameManager.OnLocationChanged"/>, fades between zones and steps back during a fight.
    /// </summary>
    public class AmbiencePlayer : MonoBehaviour
    {
        /// <summary>Loudness of the ambience against the SFX volume.</summary>
        public static float Volume = 0.3f;

        public const float FadeSeconds = 1.5f;
        public const float CombatDuck = 0.55f;

        private static AmbiencePlayer host;

        private AudioSource source;
        private AudioClip wanted;
        private float level;

        /// <summary>The loop name for a zone, or null.</summary>
        public static string LoopFor(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Village: return "Amb_Village";
                case GameLocation.Cellar: return "Amb_Cellar";
                case GameLocation.Forest: return "Amb_Forest";
                case GameLocation.Courtyard: return "Amb_Courtyard";
                case GameLocation.Library: return "Amb_Library";
                case GameLocation.CastleHall: return "Amb_CastleHall";
                case GameLocation.Tower: return "Amb_Tower";
                case GameLocation.CrownHall: return "Amb_Throne";
                case GameLocation.Tavern: return "Amb_Tavern";
                case GameLocation.Swamp: return "Amb_Marsh";
                case GameLocation.Manor: return "Amb_CastleHall";
                case GameLocation.AlchemistTower: return "Amb_Tower";
                case GameLocation.SkullCave: return "Amb_Crypt";
                case GameLocation.Undercroft: return "Amb_Crypt";
                case GameLocation.FoundersVault: return "Amb_Crypt";
                // Map expansion (2026-12-03): old forest at night, dripping mine, crypt-quiet cellars, sea cave
                case GameLocation.Elderwood: return "Amb_Forest";
                case GameLocation.IronridgeMine: return "Amb_Cellar";
                case GameLocation.ArchiveCellars: return "Amb_Crypt";
                case GameLocation.SmugglersGrotto: return "Amb_Cellar";
                default: return null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            host = null;
            GameManager.OnLocationChanged -= HandleLocation;
            GameManager.OnLocationChanged += HandleLocation;
            SceneManager.sceneLoaded -= HandleScene;
            SceneManager.sceneLoaded += HandleScene;
        }

        private static void HandleScene(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying) return;
            // Only the zones have a soundscape; the menu and test scenes stay quiet
            if (!CastleOfTheD20.World.VargraveZones.IsZoneScene(scene.name))
            {
                if (host != null) host.wanted = null;
                return;
            }
            if (GameManager.Instance != null) HandleLocation(GameManager.Instance.CurrentLocation);
        }

        private static void HandleLocation(GameLocation location)
        {
            if (!Application.isPlaying) return;
            string loop = LoopFor(location);
            AudioClip clip = loop != null ? Resources.Load<AudioClip>(AudioLibrary.AmbienceRoot + loop) : null;
            if (clip == null && host == null) return;

            if (host == null)
            {
                GameObject go = new GameObject("AmbiencePlayer");
                DontDestroyOnLoad(go);
                host = go.AddComponent<AmbiencePlayer>();
                host.source = go.AddComponent<AudioSource>();
                host.source.playOnAwake = false;
                host.source.loop = true;
                host.source.spatialBlend = 0f;
                host.source.volume = 0f;
            }
            host.wanted = clip;
        }

        private void Update()
        {
            bool swap = source.clip != wanted;
            float target = swap || wanted == null ? 0f : 1f;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime / FadeSeconds);

            if (swap && level <= 0f)
            {
                source.Stop();
                source.clip = wanted;
                if (wanted != null) source.Play();
            }

            float sfx = SFXManager.Instance != null ? SFXManager.Instance.SFXVolume : 0.9f;
            bool fighting = TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;
            source.volume = level * Volume * sfx * (fighting ? CombatDuck : 1f);
        }

        private void OnDestroy()
        {
            if (host == this) host = null;
        }
    }
}
