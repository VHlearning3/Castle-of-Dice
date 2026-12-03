using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The pieces of "A Rose for Vargrave" that live in scenes Vili edits by hand, made in code when they load (like the
    /// tavern door): the gate to Blackfen Marsh in the Whispering Woods' west wall, and Mirabel's sleeping apprentice
    /// Tilda beside her in Oakhaven. Neither scene file is touched.
    /// </summary>
    public static class VargraveRuntime
    {
        public const string MarshGateName = "Door_Forest_Marsh";
        public const string TildaName = "NPC_Tilda";
        public const string MarshTrailName = "Marsh_Trail";

        // The Forest's west wall runs along x -40; the open ground in front of it at z -40 is clear of trees
        private static readonly Vector3 MarshGatePos = new Vector3(-38.6f, 0f, -40f);
        private const float SpawnDistance = 4.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == VargraveZones.ForestScene) BuildMarshGate();
            else if (scene.name == TavernEntrance.VillageSceneName) BuildTilda();
            if (VargraveZones.TryGetLocation(scene.name, out _) && Object.FindAnyObjectByType<FallRescue>() == null)
            {
                new GameObject("Fall_Rescue").AddComponent<FallRescue>();
            }
        }

        /// <summary>The wooden gate in the Forest's west wall that leads to Blackfen Marsh, and the spot in front of it.</summary>
        public static GameObject BuildMarshGate()
        {
            GameObject existing = GameObject.Find(MarshGateName);
            if (existing != null)
            {
                // Since the map expansion (2026-12-03) the gate and its arrival point are saved in the Forest scene
                // (root "Marsh_Gate"); only the trail, signpost and lanterns are still dressed here
                if (Application.isPlaying && GameObject.Find(MarshTrailName) == null) BuildMarshTrail(existing.transform.position);
                return existing;
            }

            Vector3 basePos = MarshGatePos;
            basePos.y = GroundHeight(basePos + Vector3.right * 1.5f, 0f);
            // the group faces into the wall (west); ZoneExitSign hangs the sign facing out of it
            var group = new GameObject(MarshGateName);
            group.transform.SetPositionAndRotation(basePos, Quaternion.LookRotation(Vector3.left, Vector3.up));

            Material wood = VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Wood, "MarshGate_Wood", new Color(0.36f, 0.25f, 0.17f));
            Material moss = VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Plaster, "MarshGate_Moss", new Color(0.24f, 0.33f, 0.14f));
            Post(group.transform, wood, new Vector3(-1.9f, 2.2f, 0f), new Vector3(0.45f, 4.4f, 0.45f));
            Post(group.transform, wood, new Vector3(1.9f, 2.2f, 0f), new Vector3(0.45f, 4.4f, 0.45f));
            Post(group.transform, wood, new Vector3(0f, 4.5f, 0f), new Vector3(4.6f, 0.4f, 0.55f));
            Post(group.transform, moss, new Vector3(-0.8f, 4.25f, 0.05f), new Vector3(1.4f, 0.5f, 0.12f));
            Post(group.transform, moss, new Vector3(1.3f, 4.2f, -0.05f), new Vector3(0.9f, 0.6f, 0.12f));

            var anchor = new GameObject(ZoneExitSign.SignAnchorName);
            anchor.transform.SetParent(group.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 5.2f, -0.3f);

            var trigger = new GameObject(MarshGateName + "_Trigger");
            trigger.layer = 2;
            trigger.transform.SetParent(group.transform, false);
            trigger.transform.localPosition = new Vector3(0f, 2f, -0.4f);
            var box = trigger.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3.6f, 4f, 2.4f);
            var door = trigger.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromForest, "Swamp",
                "Enter " + VargraveZones.SwampName, 4.5f, true);

            BuildMarshTrail(basePos);

            var spawn = new GameObject(VargraveZones.SpawnForestFromMarsh);
            Vector3 spawnPos = basePos + Vector3.right * SpawnDistance;
            spawnPos.y = GroundHeight(spawnPos, basePos.y) + 0.5f;
            spawn.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(Vector3.right, Vector3.up));
            return group;
        }

        // The forest road the marsh trail branches off, and where its signpost stands
        private const float RoadX = -3.5f;

        /// <summary>
        /// A dirt trail from the forest road to the marsh gate, a signpost where it leaves the road and two lanterns at the
        /// gate, so the way west is easy to find (Vili 2026-10-27: "the entrance is too hidden").
        /// </summary>
        private static void BuildMarshTrail(Vector3 gateBase)
        {
            var root = new GameObject(MarshTrailName);
            Material dirt = FindPathMaterial() ?? VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Floor, "MarshTrail_Dirt", new Color(0.55f, 0.42f, 0.3f));
            float startX = gateBase.x + 1.2f;
            const float step = 1.8f;
            for (float x = startX; x < RoadX; x += step)
            {
                var p = new Vector3(x + step * 0.5f, 0f, gateBase.z + Mathf.Sin(x * 0.35f) * 0.6f);
                p.y = GroundHeight(p, gateBase.y) + 0.03f;
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = "Trail";
                Object.Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(root.transform, false);
                seg.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Mathf.Sin(x) * 6f, 0f));
                seg.transform.localScale = new Vector3(step + 0.5f, 0.04f, 3.2f);
                if (dirt != null) seg.GetComponent<Renderer>().sharedMaterial = dirt;
            }

            Material wood = VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Wood, "MarshSign_Wood", new Color(0.4f, 0.28f, 0.18f));
            var sign = new GameObject("Marsh_Signpost");
            sign.layer = 2;
            sign.transform.SetParent(root.transform, false);
            Vector3 signPos = new Vector3(RoadX + 0.5f, 0f, gateBase.z + 2.6f);
            signPos.y = GroundHeight(signPos, gateBase.y);
            sign.transform.SetPositionAndRotation(signPos, Quaternion.identity);
            Post(sign.transform, wood, new Vector3(0f, 1.6f, 0f), new Vector3(0.25f, 3.2f, 0.25f));
            Post(sign.transform, wood, new Vector3(-1.1f, 2.7f, 0f), new Vector3(2.4f, 0.7f, 0.12f));
            Post(sign.transform, wood, new Vector3(-2.45f, 2.7f, 0f), new Vector3(0.5f, 0.5f, 0.12f)).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            foreach (Collider c in sign.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            for (int side = -1; side <= 1; side += 2)
            {
                var textGo = new GameObject("Sign_Text");
                textGo.layer = 2;
                textGo.transform.SetParent(sign.transform, false);
                textGo.transform.localPosition = new Vector3(-1.2f, 2.7f, side * 0.08f);
                textGo.transform.localRotation = Quaternion.Euler(0f, side < 0 ? 0f : 180f, 0f);
                var tmp = textGo.AddComponent<TMPro.TextMeshPro>();
                tmp.text = VargraveZones.SwampName;
                tmp.fontSize = 3f;
                tmp.fontStyle = TMPro.FontStyles.Bold;
                tmp.alignment = TMPro.TextAlignmentOptions.Center;
                tmp.color = new Color(1f, 0.9f, 0.62f);
                tmp.rectTransform.sizeDelta = new Vector2(2.3f, 0.6f);
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.5f;
                tmp.fontSizeMax = 3f;
            }

            // two marsh lanterns flank the gate, glowing a sickly green against the forest's daylight
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 lp = gateBase + new Vector3(1.6f, 0f, side * 3.0f);
                lp.y = GroundHeight(lp, gateBase.y);
                var lantern = new GameObject("Marsh_Lantern");
                lantern.layer = 2;
                lantern.transform.SetParent(root.transform, false);
                lantern.transform.position = lp;
                Post(lantern.transform, wood, new Vector3(0f, 1.3f, 0f), new Vector3(0.18f, 2.6f, 0.18f));
                GameObject glass = Post(lantern.transform, VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Plaster, "MarshLantern_Glow", new Color(0.7f, 1f, 0.45f)),
                    new Vector3(0f, 2.75f, 0f), new Vector3(0.38f, 0.45f, 0.38f));
                Renderer gr = glass.GetComponent<Renderer>();
                if (gr != null && gr.sharedMaterial != null && gr.sharedMaterial.HasProperty("_Glow")) gr.sharedMaterial.SetFloat("_Glow", 2.5f);
                foreach (Collider c in lantern.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(lantern.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 2.75f, 0f);
                Light l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.65f, 1f, 0.4f);
                l.range = 7f;
                l.intensity = 2.2f;
                lightGo.AddComponent<LightFlicker>().Amount = 0.12f;
            }
        }

        /// <summary>The material of the Forest's own dirt road, so the trail matches it.</summary>
        private static Material FindPathMaterial()
        {
            GameObject paths = GameObject.Find("Paths");
            Renderer r = paths != null ? paths.GetComponentInChildren<Renderer>() : null;
            return r != null ? r.sharedMaterial : null;
        }

        /// <summary>Tilda, asleep on a straw mat beside Mirabel until her lantern is broken in the Undercroft.</summary>
        public static GameObject BuildTilda()
        {
            GameObject existing = GameObject.Find(TildaName);
            if (existing != null) return existing;
            Transform mirabel = FindMirabel();
            if (mirabel == null) return null;

            Vector3 pos = mirabel.position + mirabel.right * 4.8f + mirabel.forward * 0.6f; // past her cauldron, on open grass
            pos.y = GroundHeight(pos, mirabel.position.y);
            var go = new GameObject(TildaName);
            go.transform.SetPositionAndRotation(pos, mirabel.rotation);
            GameObject model = Resources.Load<GameObject>(VargraveNpc.ResourcesVisualPath + "Tilda");
            if (model != null)
            {
                // her low-poly model (BlenderSources/NewZones_npcs_build.py); the name floats over the spot, not the body
                Object.Instantiate(model, go.transform, false).name = "Visuals";
                var label = new GameObject("Name_Label");
                label.layer = 2;
                label.transform.SetParent(go.transform, false);
                label.transform.localPosition = new Vector3(0f, 2.7f, 0f);
                label.AddComponent<NameLabel>().SetText("Tilda (asleep)");
            }
            else VargraveNpc.BuildPlaceholder(go.transform, "Tilda (asleep)", new Color(0.55f, 0.66f, 0.42f), new Color(0.9f, 0.82f, 0.6f), 2.2f);
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.1f, 0f);
            col.height = 2.2f;
            col.radius = 0.6f;
            VargraveNpc npc = go.AddComponent<VargraveNpc>();
            npc.NpcKind = VargraveNpc.Kind.Tilda;
            npc.DisplayName = "Tilda";
            npc.PromptMessage = VargraveNpc.Prompt(VargraveNpc.Kind.Tilda, "Tilda");
            return go;
        }

        private static Transform FindMirabel()
        {
            GameObject byName = GameObject.Find("NPC_Mirabel");
            if (byName != null) return byName.transform;
            foreach (VillageNPC npc in Object.FindObjectsByType<VillageNPC>(FindObjectsSortMode.None))
            {
                if (npc.name.IndexOf("Mirabel", System.StringComparison.OrdinalIgnoreCase) >= 0) return npc.transform;
            }
            return null;
        }

        private static GameObject Post(Transform parent, Material mat, Vector3 local, Vector3 scale)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = local;
            p.transform.localScale = scale;
            if (mat != null) p.GetComponent<Renderer>().sharedMaterial = mat;
            return p;
        }

        private static float GroundHeight(Vector3 at, float fallback)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(at.x, at.y + 30f, at.z), Vector3.down, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            foreach (RaycastHit h in hits)
            {
                // tree and stump hulls are not ground
                if (h.collider.name.StartsWith("UCX") || h.collider.GetComponentInParent<CombatUnit>() != null) continue;
                if (h.point.y > best && h.point.y < at.y + 3f) best = h.point.y;
            }
            return best > float.MinValue ? best : fallback;
        }
    }

    /// <summary>
    /// A safety net in the subplot's zones: if the hero ever drops through the ground (a gap in Vili's Blender terrain),
    /// she is put back where she last stood on firm ground instead of falling forever into the dark.
    /// </summary>
    public class FallRescue : MonoBehaviour
    {
        private const float DropBelowSafe = 10f;
        private const float RecordEvery = 0.25f;

        private CharacterController controller;
        private Transform hero;
        private Vector3 lastSafe;
        private bool hasSafe;
        private float nextRecord;
        private float lastRescue = -100f;

        private void Update()
        {
            if (hero == null)
            {
                PlayerUnit p = Party.Leader;
                if (p == null) return;
                hero = p.transform;
                controller = p.GetComponent<CharacterController>();
            }
            Vector3 pos = hero.position;
            if (controller != null && controller.enabled && controller.isGrounded && Time.time >= nextRecord)
            {
                lastSafe = pos;
                hasSafe = true;
                nextRecord = Time.time + RecordEvery;
            }
            if (!hasSafe || pos.y > lastSafe.y - DropBelowSafe) return;

            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            if (move != null) move.StopMoving();
            // falling again straight after a rescue: the last firm spot was not firm, so go back to the zone's arrival
            Vector3 target = lastSafe + Vector3.up * 0.3f;
            if (Time.time - lastRescue < 3f)
            {
                StartSpawnPoint start = FindAnyObjectByType<StartSpawnPoint>();
                if (start != null) target = start.transform.position;
            }
            lastRescue = Time.time;
            lastSafe = target;
            bool was = controller != null && controller.enabled;
            if (was) controller.enabled = false;
            hero.position = target;
            Physics.SyncTransforms();
            if (was) controller.enabled = true;
            Debug.LogWarning($"[FallRescue] The hero fell to {pos}; back to {lastSafe}.");
            CastleOfTheD20.UI.LockpickMinigameUI.ShowToast("You haul yourself back out of the black water.");
        }
    }

    /// <summary>
    /// Elowen's Tower has two floors: while the hero is downstairs inside, the upper floor is hidden from the camera and
    /// its colliders let clicks through to the ground floor; upstairs, or anywhere outside, it comes back.
    /// The outside dressing (the shingle roof and the half-timbering, Vili 2026-11-30) shows only while the tower does not
    /// stand between the hero and the camera: never from inside, and not while the hero walks behind the tower (the
    /// camera then cuts the walls away and the roof would hide the hero). With <c>towerRadius</c> 0 it never shows.
    /// </summary>
    public class StoreyCutaway : MonoBehaviour
    {
        [SerializeField] private Renderer[] upperRenderers = new Renderer[0];
        [SerializeField] private Collider[] upperColliders = new Collider[0];
        [Tooltip("World height above which the hero counts as upstairs.")]
        [SerializeField] private float upstairsHeight = 4.5f;
        [Tooltip("Roof and outer timbering: shown only while the tower does not block the hero, otherwise shadows only.")]
        [SerializeField] private Renderer[] exteriorRenderers = new Renderer[0];
        [SerializeField] private Vector3 towerCenter = Vector3.zero;
        [Tooltip("Horizontal radius of the tower walls; inside it the hero counts as indoors (0 = always indoors).")]
        [SerializeField] private float towerRadius;
        [SerializeField] private float wallTop = 12f;
        [SerializeField] private float roofBase = 11f;
        [SerializeField] private float roofTop = 29f;
        [SerializeField] private float roofRadius = 13f;

        private Transform hero;
        private Transform cam;
        private int state = -1;

        public Renderer[] ExteriorRenderers => exteriorRenderers;
        public float TowerRadius => towerRadius;

        public void Configure(Renderer[] renderers, Collider[] colliders, float threshold)
        {
            upperRenderers = renderers;
            upperColliders = colliders;
            upstairsHeight = threshold;
        }

        public void ConfigureExterior(Renderer[] exterior, Vector3 center, float radius, float wallTopY, float roofBaseY, float roofTopY, float roofEaveRadius)
        {
            exteriorRenderers = exterior;
            towerCenter = center;
            towerRadius = radius;
            wallTop = wallTopY;
            roofBase = roofBaseY;
            roofTop = roofTopY;
            roofRadius = roofEaveRadius;
        }

        /// <summary>
        /// What shows for a hero at <paramref name="heroPos"/> seen from <paramref name="cameraPos"/>: the upper floor
        /// (bit 1) and the outside dressing (bit 2).
        /// </summary>
        public int VisibleParts(Vector3 heroPos, Vector3 cameraPos)
        {
            bool inside = towerRadius <= 0f || Flat(heroPos) < towerRadius;
            bool upstairs = heroPos.y > upstairsHeight;
            bool blocked = inside || TowerBlocks(heroPos + Vector3.up * 1.2f, cameraPos);
            return (upstairs || !inside ? 1 : 0) | (blocked ? 0 : 2);
        }

        private float Flat(Vector3 p)
        {
            float dx = p.x - towerCenter.x, dz = p.z - towerCenter.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // Samples the sight line against the wall cylinder and the roof cone (a straight cone is a little wider than the
        // flared roof, so it errs on the side of hiding).
        private bool TowerBlocks(Vector3 from, Vector3 to)
        {
            const int Samples = 32;
            for (int i = 1; i <= Samples; i++)
            {
                Vector3 q = Vector3.Lerp(from, to, i / (float)Samples);
                float d = Flat(q);
                if (q.y <= wallTop && d < towerRadius) return true;
                if (q.y > roofBase && q.y < roofTop && d < roofRadius * (1f - (q.y - roofBase) / (roofTop - roofBase))) return true;
            }
            return false;
        }

        private void Update()
        {
            if (hero == null)
            {
                PlayerUnit p = Party.Leader;
                if (p == null) return;
                hero = p.transform;
            }
            if (cam == null)
            {
                Camera c = Camera.main;
                if (c != null) cam = c.transform;
            }
            int now = VisibleParts(hero.position, cam != null ? cam.position : hero.position + new Vector3(0f, 20f, -20f));
            if (now == state) return;
            state = now;
            bool show = (now & 1) != 0;
            foreach (Renderer r in upperRenderers)
            {
                if (r != null) r.shadowCastingMode = show ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            foreach (Collider c in upperColliders)
            {
                if (c != null) c.enabled = show;
            }
            bool outside = (now & 2) != 0;
            foreach (Renderer r in exteriorRenderers)
            {
                if (r != null) r.shadowCastingMode = outside ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }
    }
}
