# Unique quests for the 7 newer heroes (design v2, 2026-12-03)

Status: **test scene only.** The quests live in `Assets/Scenes/Test/Unique quests test scene.unity` and are
handed out only while that scene is loaded (`ClassQuestDialogues.ExtendedQuestsEnabled`). No real zone holds them.
Played through **CastleOfDice/Test Start** (the village holds the HUD, dialogue and dice UI, so the scene is
entered from the main menu like any zone). v1 = designer draft, reviewed by a critic; this v2 applies the review.

## Shared rules (same as Roland / Elisa / Sylvaine)
- `ClassQuests.Definition` per class (`ClassQuests.Extended`, `ClassQuests.Every`); reward = chest with
  `ClassQuestReward` → +1 weapon damage + 150 XP once (`<quest>_rewarded` flag).
- Giver line in `ClassQuestDialogues` (Ask / Answer / Accept / Farewell), shown only to the leading hero of that class.
- **Fix that also helps the old three:** a quest chest stays shut ("This is the cleric's to claim") unless the
  quest's class is in the party, and the reward goes to that hero (`ClassQuestActor.Find`), not to whoever clicked.
- The class gate: the hero in control, or a standing party member of the class, does the work
  (`ClassQuestActor.Find`, "Maren steps forward."). Anyone else gets the class's "only a … could" toast.
- Checks go through `ClassQuestRoll` (RerollableRoll → dice modal + Rune of Fate; callback after the modal),
  each check with its own XP key `UQ:<Class>:<n>` (10 XP once). Prompts name the skill and DC.
- Open state is a story flag; after something that blocked the path moves, `RuntimeNavMesh.RefreshAsync`.
- No combat in v1. No new external models: LowPolyVillageAll prefabs, the Graveyard kit, primitives with
  `CastleOfDice/Village Triplanar`. Animations: existing triggers only (`Attack`, `CastSpell`, `Victory`).

| Hero | Giver | Verb | Check(s) | UI |
|---|---|---|---|---|
| Sister Maren (Cleric) | Elder Othelia | read epitaphs, say the right rite | WIS + prof (rite) DC 12, right rite = advantage | dialogue |
| Kestrel (Ranger) | Old Hermit | follow tracks only she sees, pick forks, shoot the rope | Survival DC 12, attack vs 13 | world clicks |
| Grisa (Barbarian) | Baldur | timed HEAVE on three boulders | Athletics DC 12/13/14, good timing = advantage | rage-meter panel |
| Fennick (Bard) | Blonde Elf | sing the stones' phrases back | Performance DC 12 (slower phrase) | lute panel |
| Wren (Druid) | Mirabel | calm and mend a wounded wolf | Animal Handling, Nature, Medicine | dialogue |
| Vesper (Warlock) | Pip | spot the lie in each pact | Deception DC 13 reveals the small print | dialogue |
| Bram (Pirate) | Barnaby | read the chart, lay the cannon, fire | attack roll, DC set by aim | chart + aim panel |

## 1. Cleric: The Restless Chapel Yard
Four graves, each with an epitaph that hints at the man's wish (e.g. "He held the gate until the dawn" → Rite of
the Dawn; "Drowned in the moat, never found" → Rite of Waters; "Feared nothing but fire" → Rite of the Hearth;
"Sang louder than the bells" → Rite of Bells). Clicking a grave opens a short dialogue: the epitaph, then the four
rites as options. The cleric rolls WIS + proficiency ("Rite") DC 12; the matching rite gives advantage, a wrong rite
rolls flat. Success: the blue spirit flame turns gold and fades. Failure: "The flame gutters. The spirit is listening
now." and the next try at that grave has advantage. All four laid → the crypt slab grinds aside and the chest rises.
Flag `ClericGravesBlessed` (+ per grave `ClericGraveLaid_<n>`). Non-class: "Blue flames gutter over the graves.\nOnly a priest's rite could lay these dead to rest."

## 2. Ranger: The White Hart's Trail
Hoofprints show only while a ranger is within ~5 m (one controller, checked every 0.2 s). Three forks; at each,
clicking the fork marker rolls Survival DC 12: success lights the true branch; failure lights both as "uncertain".
Walking to a false branch's end trips a snare ("A poacher's false trail.", short stumble), and the hero walks back.
The cache rope can be shot only once all three forks are read: attack roll vs 13 (Attack trigger + ranged bolt);
a miss can be retried. Hit: rope snaps, chest drops. Flags `RangerForkRead_<n>`, `RangerCacheDropped`.
Non-class: "Leaves and mud, nothing more.\nOnly a ranger could read a trail here."

## 3. Barbarian: The Collapsed Shaft
Click a boulder → panel with a rage bar and a HEAVE button (hold to build, release in the green band). Release in
the band = advantage. Athletics DC 12 / 13 / 14 for the three boulders, band 30 % / 22 % / 15 %. Failure adds +1
Fury (+1 to the next try at that boulder). Success: boulder rolls aside, camera shake, Attack trigger. Third boulder
→ mine entrance open, chest inside. Flags `BarbarianBoulderMoved_<n>`, `BarbarianShaftCleared`.
Non-class: "You strain until your arms shake. It doesn't move an inch.\nThis needs a barbarian's fury."

## 4. Bard: The Song of the Singing Stones
Five crystal stones each sing a note (procedural tones through the SFX pool). Click the echo stone → lute panel with
five coloured strings (also keys 1–5). Three rounds, phrases of 3, 4 and 5 notes. Before each round a Performance
DC 12 roll ("Feel the rhythm") slows the phrase and highlights the strings. A wrong note replays the round.
Done: Victory trigger, crystals pulse, the vault door sinks. Flag `BardStonesAnswered`.
Non-class: "The stones hum, waiting for an answer.\nOnly a bard could sing it back."

## 5. Druid: The Wolf in the Withered Grove
The wolf is a talker (dialogue): `[Animal Handling DC 12] Speak softly` → `[Nature DC 12] Offer herbs` →
`[Medicine DC 13] Draw the bolt and mend the wound`. A failure: "It snarls and backs away. Try again more gently."
(the step repeats). Success: the wolf lies down, the grove regrows (dead props shrink, green props grow), the hollow
oak opens on the chest. Flag `DruidGroveHealed` (+ step flags).
Non-class: "The wolf bares its teeth and backs into the thorns.\nOnly a druid could reach it."

## 6. Warlock: The Ghost's Bargain
Three sigil stones. At each, a dialogue: the patron offers two pacts; one hides a lie a careful reader can spot.
`[Deception DC 13] Read the small print` reveals which. Choosing the true pact lights the stone violet; the lie costs
2 HP (never below 1) and draws a new pair. Three lit → the chest materialises in the circle. Flag
`WarlockPactsSealed` (+ per stone). Non-class: "A voice whispers in a tongue you can't follow.\nOnly one already bound to a patron could bargain here."

## 7. Pirate: Powderbeard's Buried Hoard
Pirate-only chart (a parchment panel) is the firing solution: a riddle naming the marks to lay the cannon by
("Lay her on the leaning post, then two hands right; raise her till the crow's nest sits on the rock."). At the cannon:
yaw and elevation sliders, a trajectory preview, and FIRE = attack roll whose DC falls with aim (spot on DC 8,
close DC 14, off = sure miss with a "Long! / Short!" toast). Hit: the sea wall bursts, chest in the cove.
Flag `PirateCoveOpened`. Non-class: "Nothing but stains and squiggles.\nOnly a sailor could read this chart."

## Test scene contract (builder ↔ quest wiring)
Builder `Assets/Scripts/Editor/UniqueQuestsTestSceneBuilder.cs` (batch only, behind BuilderGuard) builds the hub
and the 7 stations' environments, then calls `UniqueQuestsWiring.All(root)` — a `static partial class` with
`static partial void <Class>(Transform station)` methods each quest implements in its own editor file.
Each station is a root `Station_<Class>`, its centre on a ring around the hub, rotated so local −Z faces the hub
(entrance at local z = −11, back at z = +12, x in −12…12). Anchors are named children (local coordinates):

- **Common:** `Giver` (stand-in NPC), `Spawn_UQ_<Class>` (plain transform at the entrance), `ChestSpot`.
- **Cleric:** `Grave_1..4` at (−6,0,0) (−2,0,−1.5) (2,0,−1.5) (6,0,0), each a mound + headstone; `Crypt` platform at (0,0,6) with `CryptSlab`; chapel front behind; `ChestSpot` (0,0,6).
- **Ranger:** `Fork_1..3` at (0,0,−6) (0,0,−1) (0,0,4), branch ends `Fork_<n>_L` (−4,0,z+2.5) and `Fork_<n>_R` (4,0,z+2.5); tree walls between branches; `CacheTree` (0,0,9) with a branch at ~4 m; `ChestSpot` (0,0,8).
- **Barbarian:** `Mine` at (0,0,10) facing −Z; `Boulder_1..3` at (−1.6,0,7) (1.6,0,7) (0,0,8.2) blocking it; `ChestSpot` (0,0,10.5).
- **Bard:** `EchoStone` (0,0,2); `Stone_1..5` on a 5 m circle around it; `VaultArch` (0,0,10) with `VaultDoor`; `ChestSpot` (0,0,11.3).
- **Druid:** `Wolf` (0,0,3.5) (visual wolf); `HollowOak` (0,0,9.5); `DeadProps` and `Regrowth` groups; `ChestSpot` (0,0,8.4).
- **Warlock:** `Sigil_1..3` at (0,0,7) (−4.5,0,0.5) (4.5,0,0.5); `ChestSpot` (0,0,3).
- **Pirate:** `Chart` board (−3,0,−6); `Cannon` on the bluff (−6,1.5,−1) with `Cannon/Pivot/Barrel/Muzzle`; `SeaWall` (6,0,9); landmarks `Mark_LeaningPost`, `Mark_CrowsNest`, `Mark_Rock`; `ChestSpot` (8,0,11).
- **Hub:** `Spawn_UQ_Hub` (the only StartSpawnPoint), `PartyBoard`, `ResetStation`, a signpost per station.
