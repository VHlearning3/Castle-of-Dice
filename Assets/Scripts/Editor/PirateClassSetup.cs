using System.Collections.Generic;
using System.Linq;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Makes Captain Bram "Powderbeard" Vance playable (2026-11-30): his five abilities, the class asset, his place
    /// in Resources/HeroRoster, the ability triggers of his animator and his model under PlayerHero's Visuals.
    /// Run in batch: -executeMethod CastleOfTheD20.Editor.PirateClassSetup.SetupAll. Only touches pirate assets,
    /// the roster list and the Pirate_Model child of PlayerHero.prefab.
    /// </summary>
    public static class PirateClassSetup
    {
        public const string ClassAsset = "Assets/Data/Character_Pirate_Bram.asset";
        public const string RosterAsset = "Assets/Resources/HeroRoster.asset";
        public const string PlayerHeroPrefab = "Assets/PREFABS/Players/PlayerHero.prefab";
        public const string ModelName = "Pirate_Model";
        private const string IconDir = "Assets/UI/Sprites/";

        public static void SetupAll()
        {
            PirateImportSetup.Setup();
            AddAbilityStates();
            List<AbilitySO> abilities = CreateAbilities(out AbilitySO level4);
            CharacterClassSO cls = CreateClass(abilities, level4);
            AddToRoster(cls);
            AddModelToPlayerHero();
            AssetDatabase.SaveAssets();
            Debug.Log("[PirateClassSetup] Captain Bram is playable.");
        }

        /// <summary>After a new portrait render: imports the portraits, then runs <see cref="SetupAll"/>.</summary>
        public static void ImportPortraitAndSetupAll()
        {
            HeroPortraitExport.ImportPortraits();
            SetupAll();
        }

        private static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(IconDir + "UI_Icon_" + name + ".png");

        private static AbilitySO Ability(string file, string id, string name, string desc, AbilityTargetType target, int range, int radius,
            int value, bool check, StatusEffectType effect, int duration, string trigger, string icon, int dice, int sides, bool addAttr)
        {
            string path = "Assets/Data/" + file + ".asset";
            AbilitySO a = AssetDatabase.LoadAssetAtPath<AbilitySO>(path);
            bool created = a == null;
            if (created) a = ScriptableObject.CreateInstance<AbilitySO>();
            a.Initialize(id, name, desc, target, range, radius, value, check, effect, duration, trigger, Icon(icon), dice, sides, addAttr);
            if (created) AssetDatabase.CreateAsset(a, path);
            EditorUtility.SetDirty(a);
            return a;
        }

        public static List<AbilitySO> CreateAbilities(out AbilitySO level4)
        {
            var list = new List<AbilitySO>
            {
                Ability("Ability_Pirate_BlunderbussBlast", "pirate_blunderbuss_blast", "Blunderbuss Blast",
                    "Fire the blunderbuss at a foe up to 5 tiles away: 2d6 + DEX piercing damage on a hit.",
                    AbilityTargetType.SingleTarget, 5, 0, 0, true, StatusEffectType.None, 0, "Attack", "BlunderbussBlast", 2, 6, true),
                Ability("Ability_Pirate_Grapeshot", "pirate_grapeshot", "Grapeshot",
                    "Load a fistful of lead and spray a 3x3 area up to 3 tiles away: every enemy makes a DEX save against your DC, taking 1d8 + DEX on a failure and half on a success.",
                    AbilityTargetType.Area3x3, 3, 1, 0, true, StatusEffectType.None, 0, "Attack", "Grapeshot", 1, 8, true),
                Ability("Ability_Pirate_DirtyTrick", "pirate_dirty_trick", "Dirty Trick",
                    "Fling sand in an adjacent foe's eyes and punch: 1d4 + DEX damage and the foe is Blinded until its next turn.",
                    AbilityTargetType.SingleTarget, 1, 0, 0, true, StatusEffectType.Blind, 1, "CastSpell", "DirtyTrick", 1, 4, true),
                Ability("Ability_Pirate_RumSwig", "pirate_rum_swig", "Swig of Rum",
                    "Bonus action: a long pull from the bottle. Heal 6 HP, and attacks against you have Disadvantage until your next turn.",
                    AbilityTargetType.Self, 0, 0, 6, false, StatusEffectType.Dodging, 1, "DrinkPotion", "RumSwig", 0, 0, false),
            };
            level4 = Ability("Ability_Pirate_PowderKeg", "pirate_powder_keg", "Powder Keg",
                "Hurl a lit keg up to 4 tiles: every enemy in the 3x3 blast makes a DEX save against your DC, taking 3d6 + DEX fire damage on a failure and half on a success.",
                AbilityTargetType.Area3x3, 4, 1, 0, true, StatusEffectType.None, 0, "Attack", "PowderKeg", 3, 6, true);
            return list;
        }

        public static CharacterClassSO CreateClass(List<AbilitySO> abilities, AbilitySO level4)
        {
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>(ClassAsset);
            bool created = cls == null;
            if (created) cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            Sprite portrait = Resources.Load<Sprite>("HeroPortraits/Pirate");
            cls.Initialize(CharacterClassType.Pirate, "Captain Bram \"Powderbeard\" Vance",
                "A red-bearded privateer whose ship went down off the marsh coast. He came ashore with a blunderbuss, a keg of powder and a debt to settle in the castle.",
                26, 13, 4, 3, abilities, portrait, null);
            cls.Level4Ability = level4;
            if (created) AssetDatabase.CreateAsset(cls, ClassAsset);
            EditorUtility.SetDirty(cls);
            return cls;
        }

        public static void AddToRoster(CharacterClassSO cls)
        {
            HeroRosterSO roster = AssetDatabase.LoadAssetAtPath<HeroRosterSO>(RosterAsset);
            if (roster == null) { Debug.LogError("[PirateClassSetup] No hero roster at " + RosterAsset); return; }
            var so = new SerializedObject(roster);
            SerializedProperty heroes = so.FindProperty("heroes");
            for (int i = 0; i < heroes.arraySize; i++)
            {
                if (heroes.GetArrayElementAtIndex(i).objectReferenceValue == cls) return;
            }
            heroes.InsertArrayElementAtIndex(heroes.arraySize);
            heroes.GetArrayElementAtIndex(heroes.arraySize - 1).objectReferenceValue = cls;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(roster);
        }

        /// <summary>Ability triggers the executor tries first (AbilitySO.BaseAbilityID): the keg is thrown, the rum drunk.</summary>
        public static void AddAbilityStates()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(PirateImportSetup.Ctrl);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = sm.states.First(s => s.state.name == "Idle").state;
            AnimationClip Clip(string name) => AssetDatabase.LoadAllAssetsAtPath("Assets/Characters/Animations/UAL/UAL2_Standard.fbx")
                .Concat(AssetDatabase.LoadAllAssetsAtPath("Assets/Characters/Animations/UAL/UAL1_Standard.fbx"))
                .OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
            AnimatorState Existing(string name) => sm.states.Select(s => s.state).First(s => s.name == name);

            void Add(string trigger, AnimatorState state)
            {
                if (!ctrl.parameters.Any(p => p.name == trigger)) ctrl.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
                AnimatorStateTransition t = sm.AddAnyStateTransition(state);
                t.hasExitTime = false; t.duration = 0.08f; t.canTransitionToSelf = false;
                t.AddCondition(AnimatorConditionMode.If, 0, trigger);
            }

            AnimatorState keg = sm.AddState("PowderKeg");
            keg.motion = Clip("OverhandThrow") ?? Existing("Attack").motion;
            AnimatorStateTransition back = keg.AddTransition(idle);
            back.hasExitTime = true; back.exitTime = 0.9f; back.duration = 0.12f;

            Add("pirate_powder_keg", keg);
            Add("pirate_dirty_trick", Existing("CastSpell"));
            Add("pirate_rum_swig", Existing("DrinkPotion"));
            EditorUtility.SetDirty(ctrl);
        }

        /// <summary>
        /// Puts Bram's model (with his blunderbuss, as in Hero_Pirate_Bram) under PlayerHero's Visuals, hidden, sized
        /// to Sir Roland's height and wired into HeroClassModels.
        /// </summary>
        public static void AddModelToPlayerHero()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHeroPrefab);
            try
            {
                HeroClassModels models = root.GetComponent<HeroClassModels>();
                Transform visuals = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Visuals");
                Transform old = visuals.Find(ModelName);
                if (old != null) Object.DestroyImmediate(old.gameObject);

                // Source: the model inside Hero_Pirate_Bram (it carries the avatar, controller and the mounted gun)
                GameObject heroPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PirateImportSetup.Prefab);
                Transform srcModel = heroPrefab.transform.Find("Visuals/Pirate_Bram");
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(PirateImportSetup.Fbx);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, visuals);
                model.name = ModelName;
                model.transform.localPosition = Vector3.zero;
                // UBC heroes face -Z as imported: turned like on Hero_Pirate_Bram, facing PlayerHero's +Z
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                Animator src = srcModel.GetComponent<Animator>();
                Animator anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                anim.avatar = src.avatar;
                anim.runtimeAnimatorController = src.runtimeAnimatorController;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                // Same height as Sir Roland's model
                GameObject knight = models != null ? (GameObject)new SerializedObject(models).FindProperty("warriorModel").objectReferenceValue : null;
                float scale = 1f;
                if (knight != null)
                {
                    float kh = Height(knight), ph = Height(model);
                    if (kh > 0.01f && ph > 0.01f) scale = kh / ph;
                    model.transform.localPosition = knight.transform.localPosition;
                }
                model.transform.localScale = Vector3.one * scale;

                // Gun: same pose in the hand as on Hero_Pirate_Bram
                Transform srcGun = srcModel.GetComponentsInChildren<Transform>(true).First(t => t.name == "Pirate_Blunderbuss");
                Transform hand = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_r");
                var gunAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PirateImportSetup.GunPrefab);
                var gun = (GameObject)PrefabUtility.InstantiatePrefab(gunAsset, hand);
                gun.name = "Pirate_Blunderbuss";
                gun.transform.localPosition = srcGun.localPosition;
                gun.transform.localRotation = srcGun.localRotation;
                gun.transform.localScale = srcGun.localScale;

                model.SetActive(false);

                if (models != null)
                {
                    var so = new SerializedObject(models);
                    so.FindProperty("pirateModel").objectReferenceValue = model;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, PlayerHeroPrefab);
                Debug.Log($"[PirateClassSetup] {ModelName} added to PlayerHero, scale {scale:F3}.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Head bone height above the model's origin in its bind pose (hidden models too).</summary>
        private static float Height(GameObject go)
        {
            Transform head = go.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name.Equals("head", System.StringComparison.OrdinalIgnoreCase) || t.name.EndsWith(":Head"));
            return head != null ? head.position.y - go.transform.position.y : 0f;
        }
    }
}
