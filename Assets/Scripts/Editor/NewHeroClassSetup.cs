using System.Collections.Generic;
using System.Linq;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Makes the six UBC heroes of 2026-11-30 playable (Sister Maren, Kestrel Thornwood, Grisa Stonejaw, Fennick
    /// Larkspur, Wren of the Blackfen, Vesper Hale): one class asset each with the abilities of claude/hero-abilities,
    /// their place in Resources/HeroRoster and their model (with its weapon, as on Hero_&lt;Class&gt;_&lt;Name&gt;) under
    /// PlayerHero's Visuals, wired into HeroClassModels' extra models.
    /// Run in batch: -executeMethod CastleOfTheD20.Editor.NewHeroClassSetup.SetupAll. Only touches the six class
    /// assets, the roster list and the six *_Model children of PlayerHero.prefab.
    /// </summary>
    public static class NewHeroClassSetup
    {
        public struct Hero
        {
            public CharacterClassType type;
            public string assetName;      // Assets/Data/<assetName>.asset
            public string displayName;
            public string lore;
            public int hp, ac, move, primary;
            public string abilityPrefix;  // Ability_<prefix>_<name>
            public string[] abilities;    // four starting abilities, then the level 4 ability
            public string heroPrefab;     // Assets/PREFABS/Players/...
            public string fbx;
        }

        public static readonly Hero[] Heroes =
        {
            new Hero
            {
                type = CharacterClassType.Cleric, assetName = "Character_Cleric_Maren", displayName = "Sister Maren",
                lore = "A cleric of the dawn from the village chapel. She carries a flanged mace and a prayer for every wound, and she has sworn to see the castle's dead laid to rest.",
                hp = 26, ac = 15, move = 3, primary = 3, abilityPrefix = "Cleric",
                abilities = new[] { "MaceOfDawn", "SacredFlame", "HealingWord", "ShieldOfFaith", "RadiantBurst" },
                heroPrefab = "Assets/PREFABS/Players/Hero_Cleric_Maren.prefab", fbx = "Assets/Characters/Heroes/Cleric_Maren/Cleric_Maren.fbx",
            },
            new Hero
            {
                type = CharacterClassType.Ranger, assetName = "Character_Ranger_Kestrel", displayName = "Kestrel Thornwood",
                lore = "A ranger of the Whispering Woods who has tracked the castle's beasts for years. Her longbow rarely misses and the forest hides her when she asks.",
                hp = 24, ac = 13, move = 5, primary = 3, abilityPrefix = "Ranger",
                abilities = new[] { "AimedShot", "EnsnaringArrow", "Volley", "Camouflage", "PiercingShot" },
                heroPrefab = "Assets/PREFABS/Players/Hero_Ranger_Kestrel.prefab", fbx = "Assets/Characters/Heroes/Ranger_Kestrel/Ranger_Kestrel.fbx",
            },
            new Hero
            {
                type = CharacterClassType.Barbarian, assetName = "Character_Barbarian_Grisa", displayName = "Grisa Stonejaw",
                lore = "A mountain barbarian with a bearded axe and a temper to match. She came down from the peaks to break the stone king who took her clan's hall.",
                hp = 32, ac = 13, move = 4, primary = 3, abilityPrefix = "Barbarian",
                abilities = new[] { "CleavingAxe", "Rage", "GroundSlam", "RecklessAttack", "SkullSplitter" },
                heroPrefab = "Assets/PREFABS/Players/Hero_Barbarian_Grisa.prefab", fbx = "Assets/Characters/Heroes/Barbarian_Grisa/Barbarian_Grisa.fbx",
            },
            new Hero
            {
                type = CharacterClassType.Bard, assetName = "Character_Bard_Fennick", displayName = "Fennick Larkspur",
                lore = "A travelling bard who plays the Foaming Tankard for his supper. His lute heals friends and his tongue cuts foes, and he wants the castle's story for his next song.",
                hp = 22, ac = 12, move = 4, primary = 3, abilityPrefix = "Bard",
                abilities = new[] { "ViciousMockery", "SongOfHealing", "BardicInspiration", "Thunderwave", "HypnoticLullaby" },
                heroPrefab = "Assets/PREFABS/Players/Hero_Bard_Fennick.prefab", fbx = "Assets/Characters/Heroes/Bard_Fennick/Bard_Fennick.fbx",
            },
            new Hero
            {
                type = CharacterClassType.Druid, assetName = "Character_Druid_Wren", displayName = "Wren of the Blackfen",
                lore = "A druid raised in the Blackfen marsh. Thorns and vines answer her antler staff, and the storm comes when she calls it.",
                hp = 22, ac = 12, move = 3, primary = 3, abilityPrefix = "Druid",
                abilities = new[] { "ThornWhip", "Entangle", "SwampMend", "Barkskin", "CallLightning" },
                heroPrefab = "Assets/PREFABS/Players/Hero_Druid_Wren.prefab", fbx = "Assets/Characters/Heroes/Druid_Wren/Druid_Wren.fbx",
            },
            new Hero
            {
                type = CharacterClassType.Warlock, assetName = "Character_Warlock_Vesper", displayName = "Vesper Hale",
                lore = "A warlock bound to a patron she will not name. Her arcane tome burns with eldritch fire, and she wants what the King keeps in his tower.",
                hp = 22, ac = 12, move = 3, primary = 3, abilityPrefix = "Warlock",
                abilities = new[] { "EldritchBlast", "Hex", "ArmorOfShadows", "MistyStep", "HungerOfHadar" },
                heroPrefab = "Assets/PREFABS/Players/Hero_Warlock_Vesper.prefab", fbx = "Assets/Characters/Heroes/Warlock_Vesper/Warlock_Vesper.fbx",
            },
        };

        /// <summary>Name of a hero's model under PlayerHero's Visuals, e.g. Cleric_Model.</summary>
        public static string ModelName(CharacterClassType type) => type + "_Model";

        public static void SetupAll()
        {
            foreach (Hero hero in Heroes)
            {
                CharacterClassSO cls = CreateClass(hero);
                PirateClassSetup.AddToRoster(cls);
            }
            AddModelsToPlayerHero();
            AssetDatabase.SaveAssets();
            Debug.Log("[NewHeroClassSetup] Maren, Kestrel, Grisa, Fennick, Wren and Vesper are playable.");
        }

        public static CharacterClassSO CreateClass(Hero hero)
        {
            var abilities = new List<AbilitySO>();
            foreach (string name in hero.abilities)
            {
                string path = $"Assets/Data/Ability_{hero.abilityPrefix}_{name}.asset";
                AbilitySO a = AssetDatabase.LoadAssetAtPath<AbilitySO>(path);
                if (a == null) throw new System.Exception("[NewHeroClassSetup] Missing " + path);
                abilities.Add(a);
            }
            AbilitySO level4 = abilities[4];
            abilities.RemoveAt(4);

            string classPath = "Assets/Data/" + hero.assetName + ".asset";
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>(classPath);
            bool created = cls == null;
            if (created) cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            Sprite portrait = Resources.Load<Sprite>("HeroPortraits/" + hero.type);
            cls.Initialize(hero.type, hero.displayName, hero.lore, hero.hp, hero.ac, hero.move, hero.primary, abilities, portrait, null);
            cls.Level4Ability = level4;
            if (created) AssetDatabase.CreateAsset(cls, classPath);
            EditorUtility.SetDirty(cls);
            return cls;
        }

        /// <summary>
        /// Puts each hero's model under PlayerHero's Visuals, hidden, with the weapon of their Hero_ prefab on the same
        /// bone. All UBC heroes get the scale Captain Bram's model has there, so their heights stay true to each other.
        /// </summary>
        public static void AddModelsToPlayerHero()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PirateClassSetup.PlayerHeroPrefab);
            try
            {
                HeroClassModels models = root.GetComponent<HeroClassModels>();
                Transform visuals = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Visuals");
                var so = new SerializedObject(models);
                GameObject knight = (GameObject)so.FindProperty("warriorModel").objectReferenceValue;
                GameObject pirate = (GameObject)so.FindProperty("pirateModel").objectReferenceValue;
                float scale = pirate != null ? pirate.transform.localScale.x : 1f;
                Vector3 position = knight != null ? knight.transform.localPosition : Vector3.zero;

                SerializedProperty extra = so.FindProperty("extraModels");
                extra.ClearArray();

                foreach (Hero hero in Heroes)
                {
                    string modelName = ModelName(hero.type);
                    Transform old = visuals.Find(modelName);
                    if (old != null) Object.DestroyImmediate(old.gameObject);

                    GameObject model = BuildModel(hero, visuals, modelName);
                    model.transform.localPosition = position;
                    model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // UBC heroes face -Z as imported
                    model.transform.localScale = Vector3.one * scale;
                    model.SetActive(false);

                    extra.InsertArrayElementAtIndex(extra.arraySize);
                    SerializedProperty entry = extra.GetArrayElementAtIndex(extra.arraySize - 1);
                    entry.FindPropertyRelative("classType").intValue = (int)hero.type;
                    entry.FindPropertyRelative("model").objectReferenceValue = model;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PirateClassSetup.PlayerHeroPrefab);
                Debug.Log($"[NewHeroClassSetup] Six models added to PlayerHero, scale {scale:F3}.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static GameObject BuildModel(Hero hero, Transform parent, string modelName)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(hero.fbx);
            if (fbx == null) throw new System.Exception("[NewHeroClassSetup] Missing " + hero.fbx);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, parent);
            model.name = modelName;

            GameObject src = PrefabUtility.LoadPrefabContents(hero.heroPrefab);
            try
            {
                Animator srcAnim = src.GetComponentsInChildren<Animator>(true).First();
                Animator anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                anim.avatar = srcAnim.avatar;
                anim.runtimeAnimatorController = srcAnim.runtimeAnimatorController;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                // Weapons: the prefab instances under the source model's bones (mace, bow, axe, lute, staff, tome)
                Transform srcModel = srcAnim.transform;
                foreach (Transform t in srcModel.GetComponentsInChildren<Transform>(true))
                {
                    if (t == srcModel || !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                    GameObject weaponAsset = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    Transform bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(b => b.name == t.parent.name);
                    if (weaponAsset == null || bone == null) { Debug.LogWarning($"[NewHeroClassSetup] {hero.type}: weapon {t.name} not copied"); continue; }
                    var weapon = (GameObject)PrefabUtility.InstantiatePrefab(weaponAsset, bone);
                    weapon.name = t.name;
                    weapon.transform.localPosition = t.localPosition;
                    weapon.transform.localRotation = t.localRotation;
                    weapon.transform.localScale = t.localScale;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(src); }
            return model;
        }
    }
}
