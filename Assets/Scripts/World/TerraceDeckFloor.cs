using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The tavern terrace deck (Vili, 2026-10-09) is boards only, without a collider, so a brawl grid on the terrace
    /// lay on the ground under the boards and could not be seen (Vili, 2026-10-11). When the village loads this
    /// lays one flat box collider over the boards' top, in the tavern's frame: grid tiles step up onto it, and the
    /// hero walks and clicks on the deck itself. The village scene is never edited by tools, so it is made here.
    /// </summary>
    public static class TerraceDeckFloor
    {
        public const string DeckPath = "Area_Tavern/Patio_Deck";
        private const string BuildingPath = "Area_Tavern/Tavern";
        public const string FloorName = "Patio_Deck_Floor";

        private const float Thickness = 0.1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != TavernEntrance.VillageSceneName) return;
            Build();
        }

        /// <summary>Adds the deck's floor collider (once); returns it, or null when the village has no terrace deck.</summary>
        public static BoxCollider Build()
        {
            GameObject deckObj = GameObject.Find(DeckPath);
            if (deckObj == null) return null;

            Transform existing = deckObj.transform.Find(FloorName);
            if (existing != null) return existing.GetComponent<BoxCollider>();

            // The boards line up with the tavern, so their bounds are taken in its yaw frame
            GameObject buildingObj = GameObject.Find(BuildingPath);
            float yaw = buildingObj != null ? buildingObj.transform.eulerAngles.y : deckObj.transform.eulerAngles.y;
            Quaternion frame = Quaternion.Euler(0f, yaw, 0f);
            Quaternion toFrame = Quaternion.Inverse(frame);

            bool any = false;
            Bounds bounds = default;
            foreach (MeshFilter mf in deckObj.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds local = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = toFrame * m.MultiplyPoint3x4(corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            if (!any) return null;

            var floor = new GameObject(FloorName);
            floor.transform.SetParent(deckObj.transform, false);
            Vector3 top = new Vector3(bounds.center.x, bounds.max.y - Thickness * 0.5f, bounds.center.z);
            floor.transform.SetPositionAndRotation(frame * top, frame);
            floor.transform.localScale = Vector3.one;
            Vector3 lossy = floor.transform.lossyScale;

            var box = floor.AddComponent<BoxCollider>();
            box.size = new Vector3(bounds.size.x / lossy.x, Thickness / lossy.y, bounds.size.z / lossy.z);
            Debug.Log($"[TerraceDeckFloor] Deck floor {bounds.size.x:F1} x {bounds.size.z:F1} m, top at {bounds.max.y:F2}.");
            return box;
        }
    }
}
