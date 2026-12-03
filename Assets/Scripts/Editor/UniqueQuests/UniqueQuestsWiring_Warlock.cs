using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    public static partial class UniqueQuestsWiring
    {
        /// <summary>
        /// The warlock's sigil circle (2026-12-03): a WarlockSigil on each Sigil_1..3 with a floating crystal (dim until its
        /// pact is sealed, then violet), the WarlockCircle on the station and the reward chest at ChestSpot (hidden until it materialises).
        /// </summary>
        static partial void Warlock(Transform station)
        {
            Material dim = TalkQuestWiringKit.GlowMaterial("Warlock", "M_UQ_Warlock_SigilDim", new Color(0.32f, 0.34f, 0.46f, 1f));
            Material lit = TalkQuestWiringKit.GlowMaterial("Warlock", "M_UQ_Warlock_SigilLit", new Color(0.72f, 0.32f, 1f, 1f));

            WarlockCircle circle = TalkQuestWiringKit.Replace<WarlockCircle>(station.gameObject);
            circle.Chest = TalkQuestWiringKit.Chest(station, TalkQuestWiringKit.Find(station, "ChestSpot"), "Warlock_Circle_Chest", CharacterClassType.Warlock);
            EditorUtility.SetDirty(circle);

            for (int s = 1; s <= WarlockPacts.StoneCount; s++)
            {
                Transform anchor = TalkQuestWiringKit.Find(station, "Sigil_" + s);
                if (anchor == null) continue;

                anchor.gameObject.layer = 8;
                TalkQuestWiringKit.EnsureClickCollider(anchor, new Vector3(0f, 0.6f, 0f), new Vector3(1.2f, 1.2f, 1.2f));

                Transform crystal = WarlockCrystal(anchor, s, dim);
                WarlockSigil sigil = TalkQuestWiringKit.Replace<WarlockSigil>(anchor.gameObject);
                sigil.StoneNumber = s;
                sigil.Crystal = crystal;
                sigil.GlowRenderers = crystal != null ? crystal.GetComponentsInChildren<Renderer>() : new Renderer[0];
                sigil.LitMaterial = lit;
                sigil.Circle = circle;
                EditorUtility.SetDirty(sigil);
            }
            Debug.Log("[UniqueQuestsWiring] Warlock sigil circle wired.");
        }

        /// <summary>A Crystal_n prefab (or a primitive) about half a metre tall, floating over the stone, dim, on layer 2.</summary>
        private static Transform WarlockCrystal(Transform anchor, int stone, Material dim)
        {
            const string name = "Sigil_Crystal";
            Transform old = anchor.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // Top of the stone the builder made (or 1 m when there is nothing yet)
            float top = anchor.position.y + 1f;
            Renderer[] stoneRenderers = anchor.GetComponentsInChildren<Renderer>();
            if (stoneRenderers.Length > 0)
            {
                Bounds b = stoneRenderers[0].bounds;
                for (int i = 1; i < stoneRenderers.Length; i++) b.Encapsulate(stoneRenderers[i].bounds);
                top = b.max.y;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Crystal_" + stone + ".prefab");
            GameObject crystal;
            if (prefab != null)
            {
                crystal = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
                crystal.name = name;
                crystal.transform.localPosition = Vector3.zero;
                crystal.transform.localRotation = Quaternion.identity;
                TalkQuestWiringKit.StripColliders(crystal);

                Renderer[] rs = crystal.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds cb = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) cb.Encapsulate(rs[i].bounds);
                    if (cb.size.y > 0.01f) crystal.transform.localScale *= 0.55f / cb.size.y;
                }
                for (int i = 0; i < rs.Length; i++)
                {
                    Material[] slots = rs[i].sharedMaterials;
                    for (int m = 0; m < slots.Length; m++) slots[m] = dim;
                    rs[i].sharedMaterials = slots;
                    rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                crystal = TalkQuestWiringKit.Glow(anchor, name, PrimitiveType.Cube, Vector3.zero, new Vector3(0.25f, 0.45f, 0.25f), dim);
                crystal.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            }

            // Float its base 0.5 m above the stone
            Renderer[] placed = crystal.GetComponentsInChildren<Renderer>();
            float lift = top + 0.5f - crystal.transform.position.y;
            if (placed.Length > 0)
            {
                Bounds pb = placed[0].bounds;
                for (int i = 1; i < placed.Length; i++) pb.Encapsulate(placed[i].bounds);
                lift = top + 0.5f - pb.min.y;
            }
            crystal.transform.position += Vector3.up * lift;
            TalkQuestWiringKit.SetLayer(crystal, 2);
            return crystal.transform;
        }
    }
}
