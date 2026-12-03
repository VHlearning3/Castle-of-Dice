using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    public static partial class UniqueQuestsWiring
    {
        private const string DruidWolfPrefabPath = "Assets/PREFABS/Characters/Visual_Enemy_Wolf.prefab";

        /// <summary>
        /// The druid's withered grove (2026-12-03): DruidWolf on the Wolf anchor (a visual wolf is placed when the anchor
        /// has none), wired to the Regrowth and DeadProps groups, an optional cover on the HollowOak, and the reward chest at ChestSpot.
        /// </summary>
        static partial void Druid(Transform station)
        {
            Transform wolfAnchor = TalkQuestWiringKit.Find(station, "Wolf");
            if (wolfAnchor == null) return;

            Transform visual = DruidWolfVisual(station, wolfAnchor);

            wolfAnchor.gameObject.layer = 8;
            TalkQuestWiringKit.EnsureClickCollider(wolfAnchor, new Vector3(0f, 0.5f, 0f), new Vector3(1.2f, 1f, 1.8f));

            DruidWolf wolf = TalkQuestWiringKit.Replace<DruidWolf>(wolfAnchor.gameObject);
            wolf.WolfVisual = visual;
            wolf.Regrowth = TalkQuestWiringKit.Find(station, "Regrowth");
            wolf.DeadProps = TalkQuestWiringKit.Find(station, "DeadProps");

            Transform oak = TalkQuestWiringKit.Find(station, "HollowOak");
            if (oak != null)
            {
                string[] covers = { "Cover", "Door", "Brambles", "Bark" };
                for (int i = 0; i < covers.Length && wolf.OakCover == null; i++) wolf.OakCover = oak.Find(covers[i]);
            }

            wolf.Chest = TalkQuestWiringKit.Chest(station, TalkQuestWiringKit.Find(station, "ChestSpot"), "Druid_HollowOak_Chest", CharacterClassType.Druid);
            EditorUtility.SetDirty(wolf);
            Debug.Log("[UniqueQuestsWiring] Druid grove wired.");
        }

        /// <summary>The wolf model under the anchor; places Visual_Enemy_Wolf (facing the entrance) when there is none.</summary>
        private static Transform DruidWolfVisual(Transform station, Transform anchor)
        {
            Renderer existing = anchor.GetComponentInChildren<Renderer>();
            if (existing != null)
            {
                Transform t = existing.transform;
                while (t.parent != null && t.parent != anchor) t = t.parent;
                return t == anchor ? null : t;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DruidWolfPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[UniqueQuestsWiring] Wolf prefab missing: " + DruidWolfPrefabPath);
                return null;
            }

            GameObject wolf = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            wolf.name = "Wolf_Visual";
            wolf.transform.localPosition = Vector3.zero;
            wolf.transform.rotation = Quaternion.LookRotation(-station.forward, Vector3.up);
            TalkQuestWiringKit.StripColliders(wolf);
            TalkQuestWiringKit.SetLayer(wolf, 8);
            return wolf.transform;
        }
    }
}
