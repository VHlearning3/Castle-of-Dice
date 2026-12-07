using CastleOfTheD20.Combat;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Vili 2026-12-07: the barbarian hero (Grisa's slot) plays as the new big male Orc Barbarian.
    /// Replaces PlayerHero's Barbarian_Model with Orc_Barbarian.fbx (its own axe in hand_r, posed as in Visual_Orc_Barbarian),
    /// drives it with the barbarian hero controller and points HeroClassModels at it. Not a builder: it edits
    /// only that one child of PlayerHero.prefab. Run once: a second run sees the orc and stops.
    /// Batch: -executeMethod CastleOfTheD20.Editor.OrcHeroSwap.Apply
    /// </summary>
    public static class OrcHeroSwap
    {
        private const string PlayerHeroPath = "Assets/PREFABS/Players/PlayerHero.prefab";
        private const string OrcPrefabPath = "Assets/PREFABS/Characters/Visual_Orc_Barbarian.prefab";
        private const string OrcModelPath = "Assets/Characters/Orc_Barbarian/Orc_Barbarian.fbx";
        private const string AxePrefabPath = "Assets/Characters/Orc_Barbarian/Orc_Axe.prefab";
        private const string ChildName = "Barbarian_Model";

        /// <summary>The orc stands this much taller than Grisa did ("iso örkki").</summary>
        public const float HeightOverGrisa = 1.12f;

        public static void Apply()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHeroPath);
            try
            {
                Transform old = FindDeep(root.transform, ChildName);
                if (old == null) { Debug.LogError("[OrcHeroSwap] No " + ChildName); return; }
                Animator oldAnim = old.GetComponentInChildren<Animator>(true);
                RuntimeAnimatorController heroController = oldAnim != null ? oldAnim.runtimeAnimatorController : null;
                if (PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) is GameObject src &&
                    AssetDatabase.GetAssetPath(src) == OrcModelPath)
                {
                    Debug.Log("[OrcHeroSwap] Barbarian_Model is already the orc, nothing to do.");
                    return;
                }

                float oldHeight = Height(old);
                Transform parent = old.parent;
                int index = old.GetSiblingIndex();
                bool active = old.gameObject.activeSelf;

                // Like the other heroes: the model FBX itself is the class child (Animator on its root),
                // with the orc's own axe hung from hand_r exactly as in Visual_Orc_Barbarian
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(OrcPrefabPath));
                Animator visualAnim = visual.GetComponentInChildren<Animator>(true);
                Transform visualHand = FindDeep(visualAnim.transform, "hand_r");
                Transform visualAxe = null;
                // Only the pose comes from the visual's hand: its other children are finger bones, and the source of a
                // nested object is the visual prefab itself, so the axe is instantiated from its own prefab below
                for (int i = 0; visualHand != null && i < visualHand.childCount; i++)
                    if (PrefabUtility.GetCorrespondingObjectFromOriginalSource(visualHand.GetChild(i).gameObject) ==
                        AssetDatabase.LoadAssetAtPath<GameObject>(AxePrefabPath)) visualAxe = visualHand.GetChild(i);

                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(OrcModelPath);
                GameObject orc = (GameObject)PrefabUtility.InstantiatePrefab(fbx, parent);
                orc.name = ChildName;
                orc.transform.SetSiblingIndex(index);
                orc.transform.localPosition = old.localPosition;
                orc.transform.localRotation = Quaternion.identity;
                orc.transform.localScale = Vector3.one;
                Animator orcAnim = orc.GetComponent<Animator>();
                if (orcAnim == null) orcAnim = orc.AddComponent<Animator>();
                orcAnim.avatar = visualAnim.avatar;

                // Same facing as Grisa
                Vector3 grisaFwd = oldAnim != null ? oldAnim.transform.forward : old.forward;
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(orc.transform.forward, Vector3.up), Vector3.ProjectOnPlane(grisaFwd, Vector3.up), Vector3.up);
                orc.transform.localRotation = Quaternion.Euler(0f, Mathf.Round(yaw / 90f) * 90f, 0f);

                if (visualAxe != null)
                {
                    Transform hand = FindDeep(orc.transform, "hand_r");
                    GameObject axe = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AxePrefabPath), hand);
                    axe.name = visualAxe.name;
                    axe.transform.localPosition = visualAxe.localPosition;
                    axe.transform.localRotation = visualAxe.localRotation;
                    axe.transform.localScale = visualAxe.localScale;
                }
                else Debug.LogWarning("[OrcHeroSwap] No axe found under the orc's hand_r.");
                Object.DestroyImmediate(visual);

                float orcHeight = Height(orc.transform);
                float s = orcHeight > 0.01f && oldHeight > 0.01f ? oldHeight * HeightOverGrisa / orcHeight : 1f;
                orc.transform.localScale = Vector3.one * s;

                if (orcAnim != null && heroController != null)
                {
                    orcAnim.runtimeAnimatorController = heroController;
                    orcAnim.applyRootMotion = oldAnim.applyRootMotion;
                    orcAnim.cullingMode = oldAnim.cullingMode;
                }

                // HeroClassModels keeps a reference to the model object
                foreach (HeroClassModels hcm in root.GetComponentsInChildren<HeroClassModels>(true))
                {
                    SerializedObject so = new SerializedObject(hcm);
                    SerializedProperty it = so.GetIterator();
                    int swapped = 0;
                    while (it.Next(true))
                        if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == old.gameObject)
                        {
                            it.objectReferenceValue = orc;
                            swapped++;
                        }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log($"[OrcHeroSwap] HeroClassModels references swapped: {swapped}");
                }

                orc.SetActive(active);
                Object.DestroyImmediate(old.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerHeroPath);
                Debug.Log($"[OrcHeroSwap] Grisa height {oldHeight:F2} -> orc {orcHeight * s:F2} (scale {s:F3}, yaw {orc.transform.localEulerAngles.y:F0}), controller {(heroController != null ? heroController.name : "none")}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Height from the feet to the head bone, so weapons and hair do not count.</summary>
        private static float Height(Transform model)
        {
            Animator a = model.GetComponentInChildren<Animator>(true);
            Transform head = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Head) : FindDeep(model, "head");
            if (head == null) return 0f;
            return head.position.y - model.position.y;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
