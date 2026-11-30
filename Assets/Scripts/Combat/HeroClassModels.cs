using System;
using System.Collections.Generic;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.World;
using UnityEngine;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Holds one rigged model per hero class under the hero's Visuals and shows the one matching the
    /// chosen class (Sir Roland, Elira, Corvo, Captain Bram and the six UBC heroes of 2026-11-30). The shown model's
    /// Animator becomes the unit's animator.
    /// </summary>
    public class HeroClassModels : MonoBehaviour
    {
        /// <summary>A hero model that carries its own weapon (the UBC heroes: Maren, Kestrel, Grisa, Fennick, Wren, Vesper).</summary>
        [Serializable]
        public struct ClassModel
        {
            public CharacterClassType classType;
            public GameObject model;
        }

        [SerializeField] private GameObject warriorModel;
        [SerializeField] private GameObject mageModel;
        [SerializeField] private GameObject rogueModel;
        [SerializeField] private GameObject pirateModel;
        [Tooltip("Models of the classes added after the pirate (NewHeroClassSetup).")]
        [SerializeField] private List<ClassModel> extraModels = new List<ClassModel>();

        /// <summary>The pirate's model (null until it is set up).</summary>
        public GameObject PirateModel => pirateModel;

        /// <summary>The model shown for <paramref name="classType"/> (Sir Roland's when the class has none).</summary>
        public GameObject ModelOf(CharacterClassType classType) => ModelFor(classType);

        /// <summary>Activates the model for <paramref name="classType"/> and rebinds the hero's animator to it.</summary>
        public void Apply(CharacterClassType classType)
        {
            GameObject chosen = ModelFor(classType);
            if (chosen == null) chosen = warriorModel;
            if (chosen == null) return;

            SetActive(warriorModel, warriorModel == chosen);
            SetActive(mageModel, mageModel == chosen);
            SetActive(rogueModel, rogueModel == chosen);
            SetActive(pirateModel, pirateModel == chosen);
            for (int i = 0; i < extraModels.Count; i++) SetActive(extraModels[i].model, extraModels[i].model == chosen);

            // Elira's staff and Corvo's daggers hang on their hand bones (the knight's sword and shield live in the prefab).
            // Bram's blunderbuss and the UBC heroes' weapons are part of their models.
            HeroWeaponMountsSO weapons = HeroWeaponMountsSO.Instance;
            bool ownWeapons = chosen == pirateModel || IsExtraModel(chosen);
            if (weapons != null && !ownWeapons) weapons.AttachTo(chosen, chosen == warriorModel ? CharacterClassType.Warrior : classType);

            Animator animator = chosen.GetComponentInChildren<Animator>(true);
            if (animator == null) return;

            CombatUnit unit = GetComponent<CombatUnit>();
            if (unit != null) unit.UnitAnimator = animator;

            PlayerExplorationMovement movement = GetComponent<PlayerExplorationMovement>();
            if (movement != null) movement.SetAnimator(animator);
        }

        private GameObject ModelFor(CharacterClassType classType)
        {
            switch (classType)
            {
                case CharacterClassType.Mage: return mageModel;
                case CharacterClassType.Rogue: return rogueModel;
                case CharacterClassType.Pirate: return pirateModel;
                case CharacterClassType.Warrior: return warriorModel;
            }
            for (int i = 0; i < extraModels.Count; i++)
            {
                if (extraModels[i].classType == classType && extraModels[i].model != null) return extraModels[i].model;
            }
            return warriorModel;
        }

        private bool IsExtraModel(GameObject model)
        {
            if (model == null) return false;
            for (int i = 0; i < extraModels.Count; i++)
            {
                if (extraModels[i].model == model) return true;
            }
            return false;
        }

        private static void SetActive(GameObject model, bool active)
        {
            if (model != null && model.activeSelf != active) model.SetActive(active);
        }
    }
}
