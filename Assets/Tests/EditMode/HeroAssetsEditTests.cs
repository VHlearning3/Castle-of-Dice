using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests
{
    [TestFixture]
    public class HeroAssetsEditTests
    {
        private static readonly string[] RequiredStates =
        {
            "Idle", "Walk", "Run", "Attack", "CastSpell", "TakeHit", "Die", "Victory"
        };

        private static readonly string[] RequiredParams =
        {
            "IsMoving", "IsWalking", "Attack", "CastSpell", "TakeHit", "Die", "Victory", "DrinkPotion"
        };

        [TestCase(
            "Assets/PREFABS/Players/Hero_Cleric_Maren.prefab",
            "Assets/Characters/Heroes/Cleric_Maren/Cleric_Maren.fbx",
            "Assets/Characters/Animators/Hero_Cleric_Maren_Animator.controller",
            "Hammer_04_FlangedMace")]
        [TestCase(
            "Assets/PREFABS/Players/Hero_Ranger_Kestrel.prefab",
            "Assets/Characters/Heroes/Ranger_Kestrel/Ranger_Kestrel.fbx",
            "Assets/Characters/Animators/Hero_Ranger_Kestrel_Animator.controller",
            "Bow_01_Longbow")]
        [TestCase(
            "Assets/PREFABS/Players/Hero_Barbarian_Grisa.prefab",
            "Assets/Characters/Heroes/Barbarian_Grisa/Barbarian_Grisa.fbx",
            "Assets/Characters/Animators/Hero_Barbarian_Grisa_Animator.controller",
            "Axe_01_Bearded")]
        [TestCase(
            "Assets/PREFABS/Players/Hero_Bard_Fennick.prefab",
            "Assets/Characters/Heroes/Bard_Fennick/Bard_Fennick.fbx",
            "Assets/Characters/Animators/Hero_Bard_Fennick_Animator.controller",
            "Bard_Lute")]
        [TestCase(
            "Assets/PREFABS/Players/Hero_Druid_Wren.prefab",
            "Assets/Characters/Heroes/Druid_Wren/Druid_Wren.fbx",
            "Assets/Characters/Animators/Hero_Druid_Wren_Animator.controller",
            "Staff_05_AntlerEmerald")]
        [TestCase(
            "Assets/PREFABS/Players/Hero_Warlock_Vesper.prefab",
            "Assets/Characters/Heroes/Warlock_Vesper/Warlock_Vesper.fbx",
            "Assets/Characters/Animators/Hero_Warlock_Vesper_Animator.controller",
            "Book_02_ArcaneTome")]
        [TestCase(
            "Assets/PREFABS/Players/Hero_Pirate_Bram.prefab",
            "Assets/Characters/Heroes/Pirate_Bram/Pirate_Bram.fbx",
            "Assets/Characters/Animators/Hero_Pirate_Bram_Animator.controller",
            "Pirate_Blunderbuss")]
        public void HeroPrefab_IsHumanoidWithValidMaterialsClipsAndBudget(
            string prefabPath, string fbxPath, string ctrlPath, string weaponName)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, "Missing prefab: " + prefabPath);

            var animator = prefab.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "Missing Animator on " + prefabPath);
            Assert.IsNotNull(animator.avatar, "Missing Avatar on " + prefabPath);
            Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, "Avatar not valid Humanoid: " + fbxPath);

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            Assert.IsNotNull(ctrl, "Missing controller: " + ctrlPath);
            Assert.AreSame(ctrl, animator.runtimeAnimatorController);

            var states = ctrl.layers[0].stateMachine.states.Select(s => s.state).ToDictionary(s => s.name);
            foreach (string st in RequiredStates)
            {
                Assert.IsTrue(states.ContainsKey(st), $"Missing state {st} in {ctrlPath}");
                Assert.IsNotNull(states[st].motion, $"Null motion on state {st} in {ctrlPath}");
            }

            foreach (string prm in RequiredParams)
                Assert.IsTrue(ctrl.parameters.Any(p => p.name == prm), $"Missing parameter {prm} in {ctrlPath}");

            // Check skinned meshes (hero character itself) triangle count <= 9,000 and valid URP material + texture
            int heroTris = 0;
            var smrs = prefab.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.IsNotEmpty(smrs, "Expected SkinnedMeshRenderers on " + prefabPath);
            foreach (var smr in smrs)
            {
                Assert.IsNotNull(smr.sharedMesh, "Null sharedMesh on " + smr.name);
                heroTris += smr.sharedMesh.triangles.Length / 3;
                Assert.IsNotEmpty(smr.sharedMaterials, "No materials on " + smr.name);
                foreach (var mat in smr.sharedMaterials)
                {
                    Assert.IsNotNull(mat, "Null material on " + smr.name);
                    Assert.IsNotNull(mat.GetTexture("_BaseMap"), "Missing _BaseMap on " + mat.name);
                }
            }
            Assert.LessOrEqual(heroTris, 9000, $"Hero tri count exceeded 9000: {heroTris}");

            // Check mounted weapon exists on prefab
            var weaponTf = prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == weaponName);
            Assert.IsNotNull(weaponTf, $"Missing mounted weapon {weaponName} on {prefabPath}");
        }
    }
}
