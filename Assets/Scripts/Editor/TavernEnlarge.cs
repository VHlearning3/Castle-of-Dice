using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Vili 2026-12-01: the tavern grew from 24 x 18 to 30 x 22.5 (BlenderSources/Tavern_Interior_build.py, SX = SZ = 1.25)
    /// so the hero-height guests fit. The interior FBX moved its own pieces and spots; this moves the scene's own objects
    /// to match, in place (no rebuild): props, lights, door, arrival, NPCs and the camera. Seated guests follow their
    /// table, so they stay on their chairs. Runs once: it does nothing when the door already stands at the new spot.
    /// Batch: -executeMethod CastleOfTheD20.Editor.TavernEnlarge.Apply
    /// </summary>
    public static class TavernEnlarge
    {
        public const float SX = 1.25f, SZ = 1.25f;
        public const string ScenePath = "Assets/Scenes/Zone_Tavern.unity";

        static Vector3 Spread(Vector3 p) => new Vector3(p.x * SX, p.y, p.z * SZ);

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject interior = GameObject.Find("Tavern_Interior");
            Transform Spot(string n) => interior.GetComponentsInChildren<Transform>(true).First(t => t.name == n);

            GameObject door = GameObject.Find("Door_Tavern_Village");
            Vector3 newDoor = Spot("Spot_Door").position;
            if (Vector3.Distance(door.transform.position, newDoor) < 0.05f)
            {
                Debug.Log("[TavernEnlarge] already applied");
                return;
            }
            Vector3 arrival = Spot("Spot_Arrival").position;
            FitColliders(interior);

            door.transform.position = newDoor;
            Move("Spawn_From_Village", arrival + Vector3.up * 0.5f);
            Move("PlayerHero", arrival);

            foreach (Transform t in GameObject.Find("Tavern_Props").transform) t.position = Spread(t.position);
            foreach (Transform t in GameObject.Find("Tavern_Lights").transform) t.position = Spot(t.name).position;

            Move("NPC_Elf_Waitress", Spot("Spot_Waitress_1").position);
            Spread("NPC_Blonde_Elf");
            Spread("Main Camera");

            // seated guests keep their place at the table; the others spread with the room
            foreach (TavernPatron p in Object.FindObjectsByType<TavernPatron>(FindObjectsSortMode.None))
            {
                if (p.State.StartsWith("Sit"))
                {
                    Transform table = Nearest(interior, p.transform.position);
                    Vector3 c = TableCentre(table);
                    Vector3 oldC = new Vector3(c.x / SX, c.y, c.z / SZ);
                    p.transform.position += new Vector3(c.x - oldC.x, 0f, c.z - oldC.z);
                }
                else p.transform.position = Spread(p.transform.position);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[TavernEnlarge] applied");
        }

        static void Move(string name, Vector3 to) { GameObject go = GameObject.Find(name); if (go) go.transform.position = to; }
        static void Spread(string name) { GameObject go = GameObject.Find(name); if (go) go.transform.position = Spread(go.transform.position); }

        /// <summary>The ground-floor table (Table_1..7) whose old-room centre is nearest to an old-room point.</summary>
        static Transform Nearest(GameObject interior, Vector3 oldPos)
        {
            Transform best = null; float bd = float.MaxValue;
            foreach (Transform t in interior.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Table_") || t.name.StartsWith("Table_Upper")) continue;
                Vector3 c = TableCentre(t);
                Vector3 oldC = new Vector3(c.x / SX, 0f, c.z / SZ);
                float d = Vector2.Distance(new Vector2(oldC.x, oldC.z), new Vector2(oldPos.x, oldPos.z));
                if (d < bd) { bd = d; best = t; }
            }
            return best;
        }

/// <summary>Centre of a table: its mesh holds the chairs too, set evenly round it, so the bounds centre is the table's.</summary>
        public static Vector3 TableCentre(Transform table) => table.GetComponent<Renderer>().bounds.center;

        /// <summary>The scene's box colliders were fitted to the old meshes when the tavern was built (TavernSceneBuilder):
        /// refit them the same way. MeshColliders follow the new meshes by themselves.</summary>
        public static void FitColliders(GameObject interior)
        {
            foreach (BoxCollider box in interior.GetComponentsInChildren<BoxCollider>(true))
            {
                Transform t = box.transform;
                if (t.name.StartsWith("Post_") && t.name.EndsWith("_Collider"))
                {
                    Bounds pb = t.parent.GetComponent<Renderer>().bounds;     // the post (holder sits at its centre)
                    t.SetPositionAndRotation(pb.center, Quaternion.identity);
                    box.center = Vector3.zero;
                    box.size = new Vector3(0.6f, pb.size.y, 0.6f);
                }
                else if (t.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null)
                {
                    Bounds lb = mf.sharedMesh.bounds;
                    box.center = lb.center;
                    box.size = lb.size;
                }
            }
        }
    }
}
