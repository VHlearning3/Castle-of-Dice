using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// A stand-in quest giver in the Unique quests test scene (2026-12-03). The villager's model with a
    /// <see cref="VillageNPC"/> whose name holds the ClassQuestDialogues giver key (Othelia, Hermit, Baldur, Blonde Elf,
    /// Mirabel, Pip, Barnaby). Opens with a one-line test intro instead of the village greeting; the quest choice itself
    /// is added by VillageNPC for the leading hero of the class. No shop, brawl or village quest here.
    /// </summary>
    [RequireComponent(typeof(VillageNPC))]
    public class UniqueQuestGiver : MonoBehaviour
    {
        /// <summary>Quest id no quest uses, so the stand-in neither shows nor hands in a village quest.</summary>
        public const string NoQuestId = "uq_test_standin_none";

        [SerializeField] private CharacterClassType questClass = CharacterClassType.Cleric;

        private DialogueNodeSO introNode;

        /// <summary>The class whose quest this stand-in hands out.</summary>
        public CharacterClassType QuestClass
        {
            get => questClass;
            set => questClass = value;
        }

        /// <summary>"(Test stand-in) Lead with Sister Maren to hear about The Restless Chapel Yard."</summary>
        public static string IntroLine(CharacterClassType cls)
        {
            CharacterClassSO hero = HeroRosterSO.Find(cls);
            string heroName = hero != null && !string.IsNullOrEmpty(hero.CharacterName) ? hero.CharacterName : "the " + cls;
            ClassQuests.Definition def = ClassQuests.For(cls);
            string title = def != null ? def.Title : "their quest";
            return $"(Test stand-in) Lead with {heroName} to hear about {title}.";
        }

        private void Awake()
        {
            VillageNPC npc = GetComponent<VillageNPC>();
            npc.IsBlacksmith = false;
            npc.OpenShopDirectlyOnInteract = false;
            npc.OfferFightOption = false;
            npc.QuestId = NoQuestId;

            introNode = ScriptableObject.CreateInstance<DialogueNodeSO>();
            introNode.name = "UQ_StandIn_" + questClass;
            introNode.hideFlags = HideFlags.DontSave;
            introNode.Initialize(npc.NpcName, IntroLine(questClass), null, false);
            introNode.SetOptions(new List<DialogueOption>
            {
                new DialogueOption("[Leave] Farewell.", null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE)
            });
            npc.StartingDialogueNode = introNode;
        }

        private void OnDestroy()
        {
            if (introNode != null) Destroy(introNode);
        }
    }
}
