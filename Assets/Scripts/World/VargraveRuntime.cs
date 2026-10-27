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
        }

        /// <summary>The wooden gate in the Forest's west wall that leads to Blackfen Marsh, and the spot in front of it.</summary>
        public static GameObject BuildMarshGate()
        {
            GameObject existing = GameObject.Find(MarshGateName);
            if (existing != null) return existing;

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

            var spawn = new GameObject(VargraveZones.SpawnForestFromMarsh);
            Vector3 spawnPos = basePos + Vector3.right * SpawnDistance;
            spawnPos.y = GroundHeight(spawnPos, basePos.y) + 0.5f;
            spawn.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(Vector3.right, Vector3.up));
            return group;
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

        private static void Post(Transform parent, Material mat, Vector3 local, Vector3 scale)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = local;
            p.transform.localScale = scale;
            if (mat != null) p.GetComponent<Renderer>().sharedMaterial = mat;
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
    /// Elowen's Tower has two floors: while the hero is downstairs the upper floor (and always the roof) is hidden from the
    /// camera and its colliders let clicks through to the ground floor; upstairs it all comes back.
    /// </summary>
    public class StoreyCutaway : MonoBehaviour
    {
        [SerializeField] private Renderer[] upperRenderers = new Renderer[0];
        [SerializeField] private Collider[] upperColliders = new Collider[0];
        [Tooltip("World height above which the hero counts as upstairs.")]
        [SerializeField] private float upstairsHeight = 4.5f;

        private Transform hero;
        private int state = -1;

        public void Configure(Renderer[] renderers, Collider[] colliders, float threshold)
        {
            upperRenderers = renderers;
            upperColliders = colliders;
            upstairsHeight = threshold;
        }

        private void Update()
        {
            if (hero == null)
            {
                PlayerUnit p = FindAnyObjectByType<PlayerUnit>();
                if (p == null) return;
                hero = p.transform;
            }
            int now = hero.position.y > upstairsHeight ? 1 : 0;
            if (now == state) return;
            state = now;
            bool show = now == 1;
            foreach (Renderer r in upperRenderers)
            {
                if (r != null) r.shadowCastingMode = show ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            foreach (Collider c in upperColliders)
            {
                if (c != null) c.enabled = show;
            }
        }
    }
}
