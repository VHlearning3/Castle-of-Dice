using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// How a wrong chalice looks when it kills (spec D hooks): a burst of colour, a floating word, and remains left
    /// where the hero stood (a heap of ash, a grey statue of the hero, scorch marks, a pale body-shaped mist).
    /// <see cref="OnDeathVfx"/> lets a later VFX pass replace the simple effects. The remains go when the right
    /// chalice brings the hero back.
    /// </summary>
    public static class ChaliceDeathPresenter
    {
        /// <summary>Raised for every chalice death: (hero, death type, where). A VFX system can add its own effects.</summary>
        public static event Action<PlayerUnit, ChaliceDeathType, Vector3> OnDeathVfx;

        private static readonly Dictionary<CharacterClassType, GameObject> remains = new Dictionary<CharacterClassType, GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnDeathVfx = null;
            remains.Clear();
        }

        public static Color ColourOf(ChaliceDeathType type)
        {
            switch (type)
            {
                case ChaliceDeathType.TurnToAsh: return new Color(0.55f, 0.53f, 0.50f);
                case ChaliceDeathType.LethalPoison: return new Color(0.45f, 0.85f, 0.30f);
                case ChaliceDeathType.Petrify: return new Color(0.70f, 0.70f, 0.72f);
                case ChaliceDeathType.InternalFire: return new Color(1f, 0.45f, 0.10f);
                default: return Color.white;
            }
        }

        public static string WordOf(ChaliceDeathType type)
        {
            switch (type)
            {
                case ChaliceDeathType.TurnToAsh: return "ASH";
                case ChaliceDeathType.LethalPoison: return "POISONED";
                case ChaliceDeathType.Petrify: return "STONE";
                case ChaliceDeathType.InternalFire: return "BURNED";
                default: return "DEAD";
            }
        }

        /// <summary>Plays the death and leaves the remains (call before the hero's body leaves the world).</summary>
        public static void Play(PlayerUnit hero, ChaliceDeathType type)
        {
            if (hero == null || !Application.isPlaying) return;
            Vector3 at = hero.transform.position;
            Color colour = ColourOf(type);
            FloatingCombatText.Instance?.ShowText(at + Vector3.up * 2.4f, WordOf(type), colour);
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(type == ChaliceDeathType.InternalFire ? SFXClipType.SpellCast : SFXClipType.DamageTaken, at);
            if (type == ChaliceDeathType.Petrify || type == ChaliceDeathType.InternalFire) AbilityVfx.PlayCameraShake(0.35f, 0.12f);

            CharacterClassType cls = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
            ClearRemains(cls);
            GameObject left = type == ChaliceDeathType.Petrify ? Statue(hero) : Heap(at, colour, type);
            if (left != null)
            {
                left.name = "Chalice_Remains_" + cls;
                SetLayer(left, 2);
                remains[cls] = left;
            }
            OnDeathVfx?.Invoke(hero, type, at);
        }

        /// <summary>Removes the remains left by this hero's death.</summary>
        public static void ClearRemains(CharacterClassType cls)
        {
            if (remains.TryGetValue(cls, out GameObject left) && left != null) UnityEngine.Object.Destroy(left);
            remains.Remove(cls);
        }

        // A grey copy of the hero's meshes as they stand: the petrified statue
        private static GameObject Statue(PlayerUnit hero)
        {
            var root = new GameObject("Statue");
            root.transform.SetPositionAndRotation(hero.transform.position, hero.transform.rotation);
            Material stone = Mat("Chalice_Petrified", new Color(0.62f, 0.62f, 0.64f), 0.05f);
            foreach (SkinnedMeshRenderer skin in hero.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!skin.enabled) continue;
                var baked = new Mesh();
                skin.BakeMesh(baked);
                var part = new GameObject(skin.name);
                part.transform.SetParent(root.transform, false);
                part.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
                part.transform.localScale = Vector3.one; // BakeMesh leaves the renderer's scale out
                part.AddComponent<MeshFilter>().sharedMesh = baked;
                var mr = part.AddComponent<MeshRenderer>();
                Material[] mats = new Material[Mathf.Max(1, baked.subMeshCount)];
                for (int i = 0; i < mats.Length; i++) mats[i] = stone;
                mr.sharedMaterials = mats;
            }
            foreach (MeshRenderer rigid in hero.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter mf = rigid.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !rigid.enabled) continue;
                var part = new GameObject(rigid.name);
                part.transform.SetParent(root.transform, true);
                part.transform.SetPositionAndRotation(rigid.transform.position, rigid.transform.rotation);
                part.transform.localScale = rigid.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = stone;
            }
            return root;
        }

        // A low heap: ash, a poison puddle, scorch with embers
        private static GameObject Heap(Vector3 at, Color colour, ChaliceDeathType type)
        {
            var root = new GameObject("Heap");
            root.transform.position = at;
            Material mat = Mat("Chalice_Remains_" + type, colour, type == ChaliceDeathType.LethalPoison ? 0.5f : 0.05f);
            int pieces = type == ChaliceDeathType.TurnToAsh ? 5 : 3;
            for (int i = 0; i < pieces; i++)
            {
                GameObject lump = GameObject.CreatePrimitive(type == ChaliceDeathType.LethalPoison ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
                UnityEngine.Object.Destroy(lump.GetComponent<Collider>());
                lump.transform.SetParent(root.transform, false);
                float a = i * 2.4f;
                float r = i == 0 ? 0f : 0.35f;
                lump.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r);
                float s = i == 0 ? 0.9f : 0.5f;
                lump.transform.localScale = type == ChaliceDeathType.LethalPoison ? new Vector3(s * 1.4f, 0.02f, s * 1.4f) : new Vector3(s, s * 0.35f, s);
                if (mat != null) lump.GetComponent<Renderer>().sharedMaterial = mat;
            }
            if (type == ChaliceDeathType.InternalFire)
            {
                var glow = new GameObject("Embers");
                glow.transform.SetParent(root.transform, false);
                glow.transform.localPosition = Vector3.up * 0.4f;
                Light l = glow.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = colour;
                l.range = 3f;
                l.intensity = 1.6f;
                glow.AddComponent<LightFlicker>();
            }
            return root;
        }

        private static Material Mat(string name, Color colour, float smoothness)
        {
            Material m = VillageStyleMaterials.Make(VillageStyleMaterials.Kind.Plaster, name, colour, smoothness);
            if (m != null) return m;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return null;
            m = new Material(lit) { name = name };
            m.SetColor("_BaseColor", colour);
            return m;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
