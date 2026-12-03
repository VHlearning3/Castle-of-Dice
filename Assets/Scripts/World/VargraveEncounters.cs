using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The parts of the Vargrave fights that are added when a zone loads, so no scene file changes (2026-12-03):
    /// the waves of the script's fights (<see cref="EncounterWaves"/> on the marsh field, the tower, the barracks and the
    /// kitchen), the optional second marsh fight (2 Bog Wisps and a Gourdling in thick fog, sight 4 tiles) and the two
    /// fights of the hunter's path against Lord Casimir (the marsh duel he flies away from, and his own hall).
    /// Enemies come from the prefabs in Resources/Enemies.
    /// </summary>
    public static class VargraveEncounters
    {
        public const int FogSightTiles = 4;

        /// <summary>
        /// Where the wisps dance: open ground on the far (west) side of the lily pond, seen across the water from
        /// the road to the bridge (world units).
        /// </summary>
        public static readonly Vector3 WispFightCentre = new Vector3(-27.5f, 0f, 2f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            DungeonRoomController.OnRoomCombatStarted -= HandleCombatStarted;
            DungeonRoomController.OnRoomCombatStarted += HandleCombatStarted;
            TurnManager.OnCombatEnded -= HandleCombatEnded;
            TurnManager.OnCombatEnded += HandleCombatEnded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ClearFog();
            if (!VargraveZones.TryGetLocation(scene.name, out _)) return;
            Prepare(scene.name);
        }

        /// <summary>Adds the waves and runtime fights of a Vargrave zone (also called by tests after loading one).</summary>
        public static void Prepare(string sceneName)
        {
            foreach (DungeonRoomController room in Object.FindObjectsByType<DungeonRoomController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                EncounterWaves.Attach(room);
            }
            if (sceneName == VargraveZones.SwampScene)
            {
                BuildWispFight();
                BuildCasimirRoom(VargraveQuest.MarshDuelRoomKey, "Swamp", true);
            }
            else if (sceneName == VargraveZones.ManorScene)
            {
                BuildCasimirRoom(VargraveQuest.ManorCasimirRoomKey, "Manor", false);
            }
        }

        public static DungeonRoomController FindRoom(string roomKey)
        {
            foreach (DungeonRoomController room in Object.FindObjectsByType<DungeonRoomController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (room.roomKey == roomKey) return room;
            }
            return null;
        }

        #region Building fights

        /// <summary>A fight made in code: a trigger box with a DungeonRoomController and its enemies as children.</summary>
        public static DungeonRoomController BuildRoom(string roomKey, string location, Vector3 centre, Vector3 triggerSize, bool walkIn, bool showEnemies,
            List<GameObject> enemies, int grid = 12)
        {
            var go = new GameObject("Fight_" + roomKey);
            go.transform.position = centre + Vector3.up * triggerSize.y * 0.5f;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = triggerSize;
            box.enabled = walkIn;
            DungeonRoomController room = go.AddComponent<DungeonRoomController>();
            room.roomLocation = location;
            room.roomKey = roomKey;
            room.roomEnemies = enemies;
            room.exitBarriers = new List<GameObject>();
            room.showEnemiesBeforeFight = showEnemies;
            room.maxEnemiesInFight = Mathf.Max(1, enemies.Count);
            room.generateGridOnCombat = true;
            room.gridWidth = grid;
            room.gridHeight = grid;
            room.gridTileSize = 1.6f;
            room.fitGridAroundPlayer = true;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null) enemies[i].transform.SetParent(go.transform, true);
            }
            return room;
        }

        /// <summary>
        /// An enemy from Resources/Enemies standing on the ground at <paramref name="at"/> (its pivot is the middle of its
        /// collider), looking at <paramref name="lookAt"/>. Null when the prefab is missing.
        /// </summary>
        public static GameObject PlaceEnemy(string prefabName, Vector3 at, Vector3 lookAt, string objectName = null)
        {
            GameObject prefab = Resources.Load<GameObject>(EnemyTactics.PrefabFolder + prefabName);
            if (prefab == null)
            {
                Debug.LogWarning("[VargraveEncounters] Missing enemy prefab Resources/" + EnemyTactics.PrefabFolder + prefabName);
                return null;
            }
            GameObject go = Object.Instantiate(prefab);
            go.name = objectName ?? prefabName;
            at.y = GroundHeight(at);
            Vector3 dir = lookAt - at;
            dir.y = 0f;
            go.transform.SetPositionAndRotation(at + Vector3.up * HalfHeight(go),
                dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity);
            return go;
        }

        private static float HalfHeight(GameObject enemy)
        {
            CapsuleCollider capsule = enemy.GetComponent<CapsuleCollider>();
            return capsule != null ? capsule.height * 0.5f * enemy.transform.localScale.y : 1f;
        }

        /// <summary>The highest solid ground under a point (layer 2 and units ignored); the point's own height when nothing is hit.</summary>
        public static float GroundHeight(Vector3 at)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(at.x, at.y + 40f, at.z), Vector3.down, 90f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (RaycastHit h in hits)
            {
                if (h.collider.GetComponentInParent<CombatUnit>() != null) continue;
                if (h.point.y > best) best = h.point.y;
            }
            return best > float.MinValue ? best : at.y;
        }

        /// <summary>
        /// The optional second fight of the marsh (script section 9, fight 2): two Bog Wisps dance over the west bank
        /// with a Gourdling hiding under them. They glow in plain sight; walking up to them starts the fight in fog.
        /// </summary>
        public static DungeonRoomController BuildWispFight()
        {
            DungeonRoomController existing = FindRoom(VargraveQuest.WispRoomKey);
            if (existing != null) return existing;

            Vector3 c = WispFightCentre;
            c.y = GroundHeight(c);
            Vector3 from = c + new Vector3(8f, 0f, -4f); // the road side
            var enemies = new List<GameObject>();
            AddIfMade(enemies, PlaceEnemy(EnemyTactics.BogWisp, c + new Vector3(-2.4f, 0f, 1.6f), from, "Marsh_BogWisp_A"));
            AddIfMade(enemies, PlaceEnemy(EnemyTactics.BogWisp, c + new Vector3(2.2f, 0f, 2.4f), from, "Marsh_BogWisp_B"));
            AddIfMade(enemies, PlaceEnemy(EnemyTactics.Gourdling, c + new Vector3(0.2f, 0f, 3.6f), from, "Marsh_WispGourdling"));
            if (enemies.Count == 0) return null;
            return BuildRoom(VargraveQuest.WispRoomKey, "Swamp", c, new Vector3(9f, 6f, 9f), true, true, enemies);
        }

        private static void AddIfMade(List<GameObject> list, GameObject go)
        {
            if (go != null) list.Add(go);
        }

        /// <summary>The room of a fight against Casimir (hunter's path). It has no trigger: his conversation starts it.</summary>
        public static DungeonRoomController BuildCasimirRoom(string roomKey, string location, bool fleesAtHalf)
        {
            DungeonRoomController existing = FindRoom(roomKey);
            if (existing != null) return existing;
            GameObject boss = PlaceEnemy(EnemyTactics.Casimir, Vector3.zero, Vector3.forward, "Enemy_Casimir_" + roomKey);
            if (boss == null) return null;
            CasimirBoss unit = boss.GetComponent<CasimirBoss>();
            if (unit != null) unit.FleesAtHalfHealth = fleesAtHalf;
            boss.SetActive(false);
            return BuildRoom(roomKey, location, Vector3.zero, new Vector3(2f, 4f, 2f), false, false, new List<GameObject> { boss });
        }

        /// <summary>
        /// Moves a Casimir fight to where he stands right now (his conversation is about to start it): the boss takes the
        /// talking figure's place and the grid is laid between him and the hero. Returns the room, or null when the fight
        /// cannot be held (no prefab, already won).
        /// </summary>
        public static DungeonRoomController PrepareCasimirFight(string roomKey, VargraveNpc.Kind kind)
        {
            DungeonRoomController room = FindRoom(roomKey);
            VargraveNpc npc = VargraveNpc.Find(kind);
            if (room == null || npc == null || room.IsCleared || room.roomEnemies.Count == 0 || room.roomEnemies[0] == null) return null;

            Vector3 at = npc.transform.position;
            at.y = GroundHeight(at);
            PlayerUnit hero = Party.Leader;
            Vector3 heroPos = hero != null ? hero.transform.position : at + npc.transform.forward * 4f;
            GameObject boss = room.roomEnemies[0];
            Vector3 dir = heroPos - at;
            dir.y = 0f;
            boss.transform.SetParent(null, true);
            Vector3 mid = Vector3.Lerp(at, heroPos, 0.5f);
            mid.y = GroundHeight(mid) + 2f;
            room.transform.position = mid;
            boss.transform.SetPositionAndRotation(at + Vector3.up * HalfHeight(boss), dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : npc.transform.rotation);
            boss.transform.SetParent(room.transform, true);
            return room;
        }

        #endregion

        #region Fog, dawn and small effects

        private static bool fogOn;
        private static bool fogWasEnabled;
        private static float fogDensityBefore;
        private static FogMode fogModeBefore;
        private static Color fogColorBefore;

        private static void HandleCombatStarted(DungeonRoomController room)
        {
            if (room != null && room.roomKey == VargraveQuest.WispRoomKey) RaiseFog();
        }

        private static void HandleCombatEnded(bool victory)
        {
            ClearFog();
        }

        /// <summary>Thick fog for the wisp fight: nothing beyond 4 tiles can be seen or shot at.</summary>
        public static void RaiseFog()
        {
            GridManager.SightLimit = FogSightTiles;
            if (fogOn) return;
            fogOn = true;
            fogWasEnabled = RenderSettings.fog;
            fogDensityBefore = RenderSettings.fogDensity;
            fogModeBefore = RenderSettings.fogMode;
            fogColorBefore = RenderSettings.fogColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.42f, 0.5f, 0.44f);
            RenderSettings.fogDensity = Mathf.Max(0.035f, fogDensityBefore);
            EnemyTactics.Log($"Fog rolls in off the black water: nothing further than {FogSightTiles} tiles can be seen.");
        }

        public static void ClearFog()
        {
            GridManager.SightLimit = 0;
            if (!fogOn) return;
            fogOn = false;
            RenderSettings.fog = fogWasEnabled;
            RenderSettings.fogMode = fogModeBefore;
            RenderSettings.fogColor = fogColorBefore;
            RenderSettings.fogDensity = fogDensityBefore;
        }

        /// <summary>A warm shaft of morning light over the hall for the rest of the fight (Mother Hollow, round 8).</summary>
        public static void ShowDawnLight(Vector3 over)
        {
            var go = new GameObject("Dawn_Light");
            go.transform.position = over + new Vector3(0f, 9f, -3f);
            go.transform.rotation = Quaternion.Euler(70f, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.82f, 0.5f);
            l.range = 30f;
            l.spotAngle = 95f;
            l.intensity = 0f;
            go.AddComponent<DawnFade>();
        }

        /// <summary>A figure that only stands and watches (Casimir helping against Mother Hollow): an enemy prefab without its unit.</summary>
        public static GameObject SpawnFigure(string prefabName, Vector3 ground, Vector3 lookAt)
        {
            GameObject go = PlaceEnemy(prefabName, ground, lookAt, "Figure_" + prefabName);
            if (go == null) return null;
            go.tag = "Untagged";
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            StatusEffectController effects = go.GetComponent<StatusEffectController>();
            EnemyUnit unit = go.GetComponent<EnemyUnit>();
            if (unit != null)
            {
                unit.enabled = false;
                Object.Destroy(unit);
            }
            if (effects != null)
            {
                effects.enabled = false;
                Object.Destroy(effects, 0.05f); // after the unit that requires it
            }
            Puff(go.transform.position);
            return go;
        }

        public static void Puff(Vector3 at)
        {
            if (!Application.isPlaying) return;
            Audio.GameAudioHooks.Play("GhostWail", at, 0.4f);
        }

        /// <summary>Bats sweeping across the field (Casimir's entrance in the marsh): swarm prefabs flown over and removed.</summary>
        public static void BatFlyover(Vector3 from, Vector3 to)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < 3; i++)
            {
                Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized) * (i - 1) * 2.2f;
                GameObject go = SpawnFigure(EnemyTactics.BatSwarm, from + side, to + side);
                if (go == null) return;
                FlyBy fly = go.AddComponent<FlyBy>();
                fly.Begin(from + side + Vector3.up * 1.2f, to + side + Vector3.up * 1.6f, 1.6f + i * 0.15f);
            }
        }

        #endregion
    }
}
