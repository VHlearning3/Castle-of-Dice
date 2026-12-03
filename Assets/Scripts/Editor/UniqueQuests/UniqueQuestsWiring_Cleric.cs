using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    public static partial class UniqueQuestsWiring
    {
        /// <summary>
        /// The cleric's chapel yard (2026-12-03): a ClericGrave on each Grave_1..4 with a blue spirit flame, the
        /// ClericChapelYard on the station that slides CryptSlab aside, and the reward chest at ChestSpot (hidden until it rises).
        /// </summary>
        static partial void Cleric(Transform station)
        {
            Material flameMat = TalkQuestWiringKit.GlowMaterial("Cleric", "M_UQ_Cleric_SpiritFlame", new Color(0.35f, 0.62f, 1f, 1f));

            ClericChapelYard yard = TalkQuestWiringKit.Replace<ClericChapelYard>(station.gameObject);
            Transform slab = station.Find("Crypt/CryptSlab");
            if (slab == null) slab = TalkQuestWiringKit.Find(station, "CryptSlab");
            yard.CryptSlab = slab;
            yard.SlabOpenOffset = station.right * TalkQuestWiringKit.WidthAlong(slab, station.right, 1.6f);

            Transform spot = TalkQuestWiringKit.Find(station, "ChestSpot");
            GameObject chest = TalkQuestWiringKit.Chest(station, spot, "Cleric_Crypt_Chest", CharacterClassType.Cleric);
            yard.Chest = chest;
            EditorUtility.SetDirty(yard);

            for (int g = 1; g <= ClericRites.GraveCount; g++)
            {
                Transform anchor = TalkQuestWiringKit.Find(station, "Grave_" + g);
                if (anchor == null) continue;

                anchor.gameObject.layer = 8;
                TalkQuestWiringKit.EnsureClickCollider(anchor, new Vector3(0f, 0.6f, 0f), new Vector3(1.4f, 1.2f, 2.2f));
                GameObject flame = TalkQuestWiringKit.Glow(anchor, "Spirit_Flame", PrimitiveType.Sphere,
                    new Vector3(0f, 1.25f, 0f), new Vector3(0.22f, 0.42f, 0.22f), flameMat);

                ClericGrave grave = TalkQuestWiringKit.Replace<ClericGrave>(anchor.gameObject);
                grave.GraveNumber = g;
                grave.Flame = flame.GetComponent<Renderer>();
                grave.Yard = yard;
                EditorUtility.SetDirty(grave);
            }
            Debug.Log("[UniqueQuestsWiring] Cleric chapel yard wired.");
        }
    }

    /// <summary>
    /// Shared editor helpers of the talking quests' wiring (cleric, druid, warlock; 2026-12-03): the reward chest
    /// (a copy of ClassQuestBuilder.Chest), unlit glow materials, glow primitives and click colliders.
    /// </summary>
    internal static class TalkQuestWiringKit
    {
        private const string ChestPrefabPath = "Assets/PREFABS/Chest.prefab";
        private const string ChestLidPrefabPath = "Assets/PREFABS/Chest_cover.prefab";
        private const string MaterialRoot = "Assets/Materials/UniqueQuests";

        /// <summary>
        /// An anchor of the station: the direct child path first, then a child of that name at any depth; warns (through
        /// UniqueQuestsWiring.Anchor) when there is none.
        /// </summary>
        public static Transform Find(Transform station, string path)
        {
            if (station == null) return null;
            Transform t = station.Find(path);
            if (t != null) return t;
            string leaf = path.Substring(path.LastIndexOf('/') + 1);
            t = FindDeep(station, leaf);
            return t != null ? t : UniqueQuestsWiring.Anchor(station, path);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Adds <typeparamref name="T"/> to <paramref name="go"/>, replacing an earlier one.</summary>
        public static T Replace<T>(GameObject go) where T : Component
        {
            T old = go.GetComponent<T>();
            if (old != null) Object.DestroyImmediate(old);
            return go.AddComponent<T>();
        }

        /// <summary>
        /// The quest chest at <paramref name="spot"/>, facing the station's entrance, with ChestRewardInteraction and
        /// ClassQuestReward (like ClassQuestBuilder.Chest). Layer 8 like every interactable.
        /// </summary>
        public static GameObject Chest(Transform station, Transform spot, string name, CharacterClassType cls)
        {
            Transform parent = spot != null ? spot : station;
            Transform existing = parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            GameObject chest = new GameObject(name);
            chest.transform.SetParent(parent, false);
            chest.transform.position = parent.position;
            chest.transform.rotation = Quaternion.LookRotation(-station.forward, Vector3.up);

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath);
            Transform lid = null;
            if (prefab != null)
            {
                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chest.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;

                // Closed lid on top (both prefabs were saved from one scene, so their offset is the closed pose)
                GameObject lidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestLidPrefabPath);
                if (lidPrefab != null)
                {
                    GameObject lidObj = (GameObject)PrefabUtility.InstantiatePrefab(lidPrefab, chest.transform);
                    lidObj.name = "Chest_Lid";
                    lidObj.transform.localPosition = prefab.transform.InverseTransformPoint(lidPrefab.transform.position);
                    lidObj.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * lidPrefab.transform.rotation;
                    lidObj.transform.localScale = Vector3.one;
                    lid = lidObj.transform;
                }
            }
            else
            {
                Debug.LogWarning("[UniqueQuestsWiring] Chest prefab missing: " + ChestPrefabPath);
            }

            ChestRewardInteraction reward = chest.AddComponent<ChestRewardInteraction>();
            reward.GoldReward = 40;
            reward.InteractionRadius = 2.2f;
            if (lid != null)
            {
                SerializedObject so = new SerializedObject(reward);
                so.FindProperty("chestLid").objectReferenceValue = lid;
                so.FindProperty("openLidRotation").vector3Value = new Vector3(70f, 0f, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            chest.AddComponent<ClassQuestReward>().QuestClass = cls;
            SetLayer(chest, 8);
            return chest;
        }

        /// <summary>An unlit glow material under Assets/Materials/UniqueQuests/<paramref name="cls"/>/ (made once).</summary>
        public static Material GlowMaterial(string cls, string name, Color color)
        {
            string folder = MaterialRoot + "/" + cls;
            EnsureFolder(folder);
            string path = folder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.color = color;
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A collider-less glowing primitive on layer 2 (pure decor).</summary>
        public static GameObject Glow(Transform parent, string name, PrimitiveType shape, Vector3 localPos, Vector3 scale, Material mat)
        {
            Transform existing = parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            GameObject go = GameObject.CreatePrimitive(shape);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = 2;
            return go;
        }

        /// <summary>
        /// Gives an interactable anchor a click target: a trigger box on the anchor when nothing under it has a collider
        /// (a trigger on layer 8 never blocks the NavMesh).
        /// </summary>
        public static void EnsureClickCollider(Transform anchor, Vector3 centre, Vector3 size)
        {
            if (anchor.GetComponentInChildren<Collider>() != null) return;
            BoxCollider box = anchor.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = centre;
            box.size = size;
        }

        /// <summary>Width of <paramref name="t"/>'s renderers along <paramref name="axis"/> (at least <paramref name="min"/>), plus a margin.</summary>
        public static float WidthAlong(Transform t, Vector3 axis, float min)
        {
            if (t == null) return min;
            Renderer[] renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return min;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            Vector3 e = b.extents;
            float width = 2f * (Mathf.Abs(axis.x) * e.x + Mathf.Abs(axis.y) * e.y + Mathf.Abs(axis.z) * e.z);
            return Mathf.Max(min, width + 0.2f);
        }

        /// <summary>Puts <paramref name="go"/> and all its children on <paramref name="layer"/>.</summary>
        public static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayer(child.gameObject, layer);
        }

        /// <summary>Removes every collider under <paramref name="go"/> (decor only).</summary>
        public static void StripColliders(GameObject go)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            if (cols.Length == 0) return;
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Object.DestroyImmediate(cols[i]);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
