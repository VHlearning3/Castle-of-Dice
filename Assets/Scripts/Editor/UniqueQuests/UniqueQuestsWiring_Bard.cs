using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Bard station wiring (2026-12-03), "The Song of the Singing Stones": tints Stone_1..5 in their note
    /// colours, puts <see cref="SingingStones"/> on the EchoStone (layer 8) with the stones, the VaultDoor and the
    /// reward chest at ChestSpot.
    /// </summary>
    public static partial class UniqueQuestsWiring
    {
        static partial void Bard(Transform station)
        {
            Transform echo = Anchor(station, "EchoStone");
            if (echo == null) return;

            Transform[] stones = new Transform[StoneMelody.NoteCount];
            for (int i = 0; i < stones.Length; i++) stones[i] = Anchor(station, "Stone_" + (i + 1));
            BardPirateKit.TintStones(stones);

            Transform door = station.Find("VaultArch/VaultDoor");
            if (door == null) door = BardPirateKit.FindDeep(station, "VaultDoor");
            if (door == null) Debug.LogWarning("[UniqueQuestsWiring] Bard station has no VaultDoor.");

            echo.gameObject.layer = 8;
            BardPirateKit.EnsureCollider(echo);
            SingingStones song = echo.GetComponent<SingingStones>();
            if (song == null) song = echo.gameObject.AddComponent<SingingStones>();
            song.Stones = stones;
            song.VaultDoor = door;

            Transform spot = Anchor(station, "ChestSpot");
            song.RewardChest = spot != null ? BardPirateKit.Chest(station, "Bard_Vault_Chest", spot, CharacterClassType.Bard, 40) : null;
            EditorUtility.SetDirty(song);
            Debug.Log($"[UniqueQuestsWiring] Bard: singing stones wired (door {(door != null ? door.name : "none")}).");
        }

        /// <summary>Helpers of the bard and pirate stations (own name so the partial class has no clashes).</summary>
        private static class BardPirateKit
        {
            private const string ShaderName = "CastleOfDice/Village Triplanar";
            private const string Folder = "Assets/Materials/UniqueQuests/Bard";
            private const string CrystalDetail = "Assets/Materials/VillageStyle/Textures/VS_Detail_Crystal.png";
            private const string ChestPrefabPath = "Assets/PREFABS/Chest.prefab";
            private const string ChestLidPrefabPath = "Assets/PREFABS/Chest_cover.prefab";

            /// <summary>One triplanar crystal material per note colour on every renderer of each stone.</summary>
            public static void TintStones(Transform[] stones)
            {
                Shader shader = Shader.Find(ShaderName);
                if (shader == null)
                {
                    Debug.LogWarning("[UniqueQuestsWiring] Bard: triplanar shader missing, stones left as built.");
                    return;
                }
                EnsureFolder(Folder);
                Texture2D detail = AssetDatabase.LoadAssetAtPath<Texture2D>(CrystalDetail);
                for (int i = 0; i < stones.Length; i++)
                {
                    if (stones[i] == null) continue;
                    string path = Folder + "/M_Bard_Stone_" + (i + 1) + ".mat";
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null)
                    {
                        mat = new Material(shader);
                        AssetDatabase.CreateAsset(mat, path);
                    }
                    mat.shader = shader;
                    Color c = SingingStones.NoteColors[i];
                    if (detail != null) mat.SetTexture("_BaseMap", detail);
                    mat.SetColor("_BaseColor", c);
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.SetFloat("_Glow", 0.25f);
                    mat.SetFloat("_TileSize", 0.35f);
                    mat.SetFloat("_Contrast", 0.6f);
                    mat.SetFloat("_Smoothness", 0.6f);
                    mat.SetFloat("_Shine", 1f);
                    mat.SetColor("_RimColor", (c * 0.5f + Color.white * 0.25f) * 0.6f);
                    EditorUtility.SetDirty(mat);

                    Renderer[] renderers = stones[i].GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material[] mats = renderers[r].sharedMaterials;
                        for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                        renderers[r].sharedMaterials = mats.Length > 0 ? mats : new[] { mat };
                    }
                }
                AssetDatabase.SaveAssets();
            }

            /// <summary>A box collider round the renderers when the object has none of its own (click target).</summary>
            public static void EnsureCollider(Transform t)
            {
                if (t.GetComponent<Collider>() != null) return;
                Vector3 s = t.lossyScale;
                if (s.x <= 0f || s.y <= 0f || s.z <= 0f)
                {
                    Debug.LogWarning($"[UniqueQuestsWiring] '{t.name}' has a negative scale; no box collider added.");
                    return;
                }
                Renderer[] renderers = t.GetComponentsInChildren<Renderer>();
                BoxCollider box = t.gameObject.AddComponent<BoxCollider>();
                if (renderers.Length == 0)
                {
                    box.center = new Vector3(0f, 1f, 0f);
                    box.size = new Vector3(1.2f, 2f, 1.2f);
                    return;
                }
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                box.center = t.InverseTransformPoint(b.center);
                Vector3 size = t.InverseTransformVector(b.size);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }

            /// <summary>First descendant named <paramref name="name"/>.</summary>
            public static Transform FindDeep(Transform root, string name)
            {
                for (int i = 0; i < root.childCount; i++)
                {
                    Transform c = root.GetChild(i);
                    if (c.name == name) return c;
                    Transform found = FindDeep(c, name);
                    if (found != null) return found;
                }
                return null;
            }

            /// <summary>The quest chest at <paramref name="spot"/> (as ClassQuestBuilder.Chest), replacing an older one.</summary>
            public static GameObject Chest(Transform station, string name, Transform spot, CharacterClassType cls, int gold)
            {
                Transform old = station.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);

                GameObject chest = new GameObject(name);
                chest.transform.SetParent(station, false);
                chest.transform.position = spot.position;
                chest.transform.rotation = Quaternion.Euler(0f, spot.eulerAngles.y, 0f);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath);
                Transform lid = null;
                if (prefab != null)
                {
                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chest.transform);
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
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
                ChestRewardInteraction reward = chest.AddComponent<ChestRewardInteraction>();
                reward.GoldReward = gold;
                reward.InteractionRadius = 2.2f;
                if (lid != null)
                {
                    SerializedObject so = new SerializedObject(reward);
                    so.FindProperty("chestLid").objectReferenceValue = lid;
                    so.FindProperty("openLidRotation").vector3Value = new Vector3(70f, 0f, 0f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                chest.AddComponent<ClassQuestReward>().QuestClass = cls;
                return chest;
            }

            private static void EnsureFolder(string path)
            {
                if (AssetDatabase.IsValidFolder(path)) return;
                string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
            }
        }
    }
}
