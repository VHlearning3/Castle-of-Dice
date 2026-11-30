# 🎲 CASTLE OF DICE — MASTER AGENT & ARCHITECTURE DIRECTIVES (v2.7)

Tämä tiedosto on Antigravity- ja Claude Code -agenttien ylin ohjesääntö ja totuuden lähde (Source of Truth).
Kohdeympäristö: **Unity 6 (6000.3.14f1 LTS) WebGL (60 FPS)** | C# (.NET Standard) | URP Low-Poly.
Päivitetty 6.10.2026 vastaamaan paikallista masteria (b065192).

> **Lue ensin `AGENTS.md`** (kaikkien agenttien yhteiset työskentelysäännöt) ja **`D:\Unity\3D DnD selainpeli\PROJECT_STATUS.md`** (projektin tila nyt: worktreet, haarat, kuka tekee mitä, avoimet päätökset). Päivitä `PROJECT_STATUS.md` työn alussa ja lopussa; se on pääkansiossa, ei gitissä, joten muokkaa sitä absoluuttisella polulla myös worktreestä.

---

## 1. KNOWLEDGE BASE & GROUNDING (Strict NotebookLM Policy)

- Kaikkien alagenttien ja orkestraattorin AINOA sallittu ulkoinen tietolähde on:
  - **Notebook ID:** `ab6acec3-5413-4df2-8352-5fd173af3806`
  - **Resource Name:** `notebooks/ab6acec3-5413-4df2-8352-5fd173af3806`
- **Työkalusäännöt:**
  1. Älä koskaan kutsu `list_notebooks` -työkalua (ID on jo lukittu).
  2. Käytä hauissa (`retrieve_relevant_chunks`, `query_notebook`) AINA yllä olevaa ID:tä.
  3. ÄLÄ koskaan lue tai huomioi tiedostoja kansioista `_archive_docs/` tai `scratch/`.
- Jos NotebookLM ja koodi ovat ristiriidassa, **koodi ja tämä tiedosto voittavat**.

---

## 2. TYÖSKENTELYSÄÄNNÖT (lue ennen kuin kosket skeneihin)

1. **Kylä (Zone 1) on Vilin käsin muokkaama.** `Zone_1_VillageAndCellar`-skenen `Village_Reference`-juurta ei saa koskaan rakentaa uudelleen eikä tallentaa työkalulla. Kylän muutokset tehdään editorissa paikan päällä. Rebuild Village / Build Complete Village Layout / Build Cellar and Door kysyvät ensin, batch-rakennus vaatii `-forceVillageRebuild`. Uudet builderit pidetään saman vartijan takana. Kylän runtime-lisäykset (lore-kirjeet `RuntimeLoreSpawner`, `ZoneExitSign`, `PickupBeacon`) rakennetaan koodissa, ei skeneen.
2. **Editorin käsimuokkaukset pysyvät.** Älä ylikirjoita Vilin skeneen tekemiä muutoksia builderilla. Jos muutos tarvitaan, tee se pienenä in-place-muokkauksena.
3. **`CastleOfDice/…`-valikon builderit korvaavat oman juuriobjektinsa**, jos ne ajetaan uudelleen (muu skene jää ennalleen):
   - `Dress Zones 2-7 (Floor Plans)` → `Zone_Dressing` (`ZoneDressingBuilder`). Ohittaa skenet, joissa on `Forest_Expansion`-juuri, joten Zone 2:n koristelu on nyt vain käsin muokattavaa.
   - `Add Review Content (Zones 2-7)` → `Review_Content` (`ReviewContentBuilder`).
   - `Class Quests/Build All` → `Class_Quests` alueissa 2.5, 4 ja 5 (`ClassQuestBuilder`).
   - `Castle Doors (Double + Single)` → ovet alueissa 3–7 (`CastleDoorSetup`); `Build Hidden Trail (Zone 2.5)` → `SecretForestPathBuilder`.
   - `Build Tavern (Zone_Tavern only)` → koko `Zone_Tavern` (`TavernSceneBuilder`, sisätila `BlenderSources/Tavern_Interior_build.py`); `Setup Elf Waitress (prefab only)` → `NPC_Elf_Waitress`-prefab.
   - **Älä aja `Build Zone Scenes`** (`ZoneSceneBuilder`): se rakentaa alueet 2–7 tyhjästä ja pyyhkisi myöhemmät lisäykset.
4. **Worktree + batch-tila.** Kun Vilin editori on auki pääkansiossa, työskentele omassa worktreessä ja aja Unity batch-tilassa (`-batchmode -executeMethod …`). Worktree-paikat: `D:\Unity\castle-a`, `castle-b`, `castle-c` rinnakkaisille tehtäville ja `D:\Unity\castle-merge` yhdistettyjen haarojen kääntämiseen ja testaamiseen ennen mergeä. Vapaa worktree käytetään uudelleen uudelle tehtävälle: `git switch -c <haara> master` (Library säilyy, ei täyttä uudelleenimportia). Kuvakaappaukset kansioon `D:\Unity\_shots\<pvm>_<tehtävä>\`. Testiajot jättävät `Assets/Scenes/Generated/` ja rivinvaihtomuutoksen `ProjectSettings/EditorBuildSettings.asset`-tiedostoon: hylkää ne ennen committia.
   - **Builderit ovat lukossa (`BuilderGuard`):** kohdan 3 builderit sekä kylän ja kellarin rakentajat (Rebuild Village, Build Complete Village, Build/Re-align/Repair Cellar, Lockpick Practice Chest, Setup Rigged Enemies, Setup Elf Waitress) ovat harmaana valikossa ja niiden metodit (myös `-executeMethod`) vain varoittavat, ellei scripting define `COD_ALLOW_BUILDERS` ole päällä.
5. **Ikonit:** `CoinIcon` ja `HealthPotionIcon` ovat Vilin piirtämiä, niitä ei piirretä uudelleen. Muut 256 px ikonit tehdään `Tools/Icons/gen.js` -skriptillä; editorityökalut eivät saa generoida niitä uudelleen.
6. **Kieli:** pelin tekstit englanniksi, keskustelu Vilin kanssa suomeksi.

---

## 3. PELIKONSEPTI & YDINSÄÄNNÖT

1. **D20-Sääntöjärjestelmä:**
   - Kaikki toiminnot ratkaistaan kaavalla: `d20 + bonus >= AC / DC`. Nat 20 = tuplavahinko, Nat 1 = automaattinen huti.
   - Vihollisen Nat 20 tuplaa vain vahinkonopat, ei kiinteää bonusta (`EnemyUnit.RollCriticalDamage`, 6.10.2026); sankarin Nat 20 tuplaa koko vahingon.
   - Nopanheiton pysäytys (`DiceUIController` + `RuneOfRerollController`): jos pelaajalla on **Rune of Fate** (`item_reroll_rune`), epäonnistunut heitto pysähtyy valintaan `[Jatka]` / `Use Rune of Fate (n)`. Ilman riimua heitto etenee automaattisesti 1.0 sekunnin jälkeen.
2. **Sankarit (sooloseikkailu).** Näyttönimet ovat kiinteät; sisäiset ID:t ja assetit (`Character_Mage_Elira`, `Character_Rogue_Corvo`, `ShadowMageMalakor`, tallennusliput) pidetään tarkoituksella ennallaan. Vanhat nimet (Elira, Corvo, Malakor, Gareth, Aldred, Petrified King) eivät saa näkyä pelaajalle.
   - 🛡️ **Sir Roland the Brave** (Soturi): 30 HP, 14 AC, Liike 4. *Sword Slash* (2d6+STR, iso miekka, puolet vahingosta viereiseen), *Shield Block* (+4 AC & vastaisku 1d6), *War Cry* (viereiset viholliset työntö 1–2 ruutua + 1d4+STR), *Iron Will* (30 % max HP:sta + puhdistus). Taso 4: *Retaliation*.
   - 🔮 **Scholar Elisa Star-Eye** (Velho, nainen): 20 HP, 12 AC, Liike 3. *Frostbite* (kantama 6, 1d6+INT, puolittaa liikkeen), *Fireball* (kantama 4, 2d6+INT 3x3), *Mana Shield* (absorboi seuraavan osuman kokonaan), *Blink* (teleportti enintään 7 ruutua). Taso 4: *Arcane Chains*. Elisa näkee aina Shadow Witchin harhojen läpi.
   - 🗡️ **Sylvaine the Veiled** (Varas, naishaltia): 25 HP, 13 AC, Liike 5. *Poison Dagger*, *Backstab* (2d6+AGI, +2d6 Sneak Attack sokeaa vastaan tai Shadow Stepin jälkeen), *Smoke Bomb* (3x3 sokaisu), *Shadow Step* (3 ruudun teleportti + Advantage). Taso 4: *Poison Cloud*. Shadow Stepillä 1 vuoron jäähy (`AbilityCooldowns` 2, sama kuin Smoke Bomb). *Tiirikointi* on vain varkaan passiivinen tutkimustaito (`LockpickInteraction.cs`, standardi DC 13); Forest Pathin salaportti on vain varkaalle.
3. **Tasot = kokemuspisteet (12.10.2026, `PlayerProgressionManager`, `ExperienceTable`, `PlayerUnit.MaxLevel = 5`):** tasot 50 / 400 / 800 / 1300 XP.
   - Viholliset (`EnemyUnit.ExperienceValue`): rotta/susi 25, tavallinen (zombi, luurankovartija/miekkaluuranko, jousimies, kultisti) 50, mimic 150, Commander 300, Witch 400, Mirror Twin 500, King 600 (vain tilastoihin). Huoneen XP = taisteluun osallistuneet viholliset (`DungeonRoomController.ExperienceReward`), kerran per huone (`BattleWon:<scene>/<room>`). Antautuminen = täysi XP. Ohi hiipiminen ei anna mitään. Kylän nyrkkitappelu 0.
   - Tehtävät: Cellar Pests 25, Herbs 50, Scrap 50, Signet 100, oma luokkatehtävä 150, Tornin haaste 200. Onnistunut tutkimus-, tiirikointi- tai keskustelutaitoheitto 10 (`AwardSkillCheck`). Jokainen lähde maksaa kerran (`XP:`-tarinaliput).
   - Tasonnousu (`LevelUpUIController`): tasot 2, 3 ja 5 = kyky Rank 2:een (5 paikkaa, myös tason 4 kyky tasolla 5) TAI +8 Max HP; taso 4 = +1 pääominaisuus (ainoa kerta, enintään +4) TAI Tough (+2 Max HP per taso). HP per taso (6/5/4) ja taitobonus +3 tasolla 5 ennallaan. **Taso 4 avaa viidennen kyvyn** (`PlayerUnit.FifthAbilityLevel`, `CharacterClassSO.level4Ability`).
   - Luokkapiirteet (`ClassFeatures`): Roland L2 Action Surge (yksi lisätoiminto per taistelu), L3 kriittinen 19–20, L5 Extra Attack (Sword Slashin jälkeen toinen isku 1d6+STR). Elisa L2 Arcane Recovery (bonustoiminto, nollaa pisimmän jäähyn, kerran per taistelu), L3 Frostbite puolikas vahinko ohilyönnillä, L5 Frostbite 2d6 ja Fireball 3d6. Sylvaine L2 Cunning Action (Dash/Disengage bonustoimintona), L3 Assassinate (Advantage vihollisiin, jotka eivät ole vielä toimineet; yllätetty kohde ottaa kriittisen), L5 Uncanny Dodge (reaktio puolittaa yhden osuman per kierros). Action Surge / Arcane Recovery -nappi toimintorivillä.
   - XP-palkki HP:n alla (`HeroXpBar`), "+XP" voiton jälkeen, hahmokortissa XP / seuraava taso. Tallennus v5 tallentaa XP:n ja Toughin; vanhat tallennukset saavat tasonsa kynnyksen. Test Start asettaa XP:n tasosta.
4. **Sankarien omat tehtävät (`ClassQuests`, antajat Baldur / Othelia / Barnaby):** soturi rikkoo laatikot Castle Hallin koilliskulmassa (`BreakableCrates`), velho järjestää Libraryn kirjat ja avaa salahuoneen (`TomeShelfPuzzle` + `TomeShelfMinigameUI`), varas löytää salakuljettajien arkun Hidden Traililta. Palkkio kerran: +1 aseen vahinko ja 150 XP.
5. **Taktinen ruudukko & taistelutempo:**
   - Perustaistelut 12x12 (`DungeonRoomController.gridWidth/gridHeight = 12`, `GridManager.tileSize = 1.6f`). Pomoareenat ovat isompia: Commander 22x22 (18.10.2026, ennen 32x32), Shadow Witch 19x19 (alue x -15.5..15.5, z -19..12), Gargoyle King 20x20.
   - Taisteluissa on **1 eliitti tai max 2 vihollista**. Pomon apujoukot rajoitettu 1 yksikköön (Commanderin luuranko 50 % HP:ssa).
   - Voitetusta taistelusta 2–10 romumetallia (`TurnManager.AwardCombatVictoryScrap()`).
   - Toinen kohtaaminen samalla alueella tarvitsee `roomKey`-arvon `DungeonRoomController`-ohjaimeen.
6. **Pomot (näyttönimet kaikkialla; kirjeissä "the old commander", "the Witch", "the King"):**
   - **Cursed Commander** (Zone 3): 54 HP, 16 AC. Baldurin vihje ruostuneista säärisuojista (`CommanderArmorWeakened`) = −2 AC koko taistelun ajan kaikille sankareille; lippu ei kulu, pätee myös uusintayrityksessä.
   - **Shadow Witch** (Zone 4, nainen): 44 HP, 13 AC. Varjosalama 4 ruutua (2d4+3), yksi peilikuva, teleporttaa enintään joka toinen vuoro.
   - Commander ja Witch ovat vapaaehtoisia (12.10.2026): Throne Roomin ovea pitää kiinni vain Castle Hallin ovivartijoiden taistelu (`GameManager.ThroneGuardsRoomKey` = `HallThroneGuards`). Päätehtävä osoittaa Kingiin ja päättyy hänen kaatumiseensa.
   - **The Gargoyle King** (Zone 7): 100 HP (12.10.2026), 15 AC. Vaihe 2 (50 % HP) *Stone Form* +2 AC ja kivettävä katse (DC 13 CON). Othelian sormus rikkoo kivihaarniskan 2 vuoroksi. Lyönti 2d8+2, maanjäristys 3d6 (8.10.2026).
   - **Mirror Twin** (salainen pomo, Tornin peilihuone): 70 HP. Tavernan blondi haltia varoittaa; Twin pudottaa Black Tridentin (ei kultaa). Kun trident annetaan haltialle, alkaa salainen loppu "You cleansed the tower" (`MirrorTwinQuest`, `ThroneRoomEnding`); seikkailu lasketaan voitetuksi ilman Kingiä.
7. **Maailmankartta (Build Settings -järjestys, bannerin nimi suluissa):**
   - `Zone_1_VillageAndCellar` (Oakhaven Village / Village Wine Cellar): kylä, paja, taverna, kellari.
   - `Zone_2_ForestPath` (Whispering Woods): laajennettu x -40..80, z -95..55, mökki ja lampi (`Forest_Expansion`). Taistelut: zombi vartiotornin luona, partioivat sudet (`WolfPackPatrol`), väijytys ison kiven takaa (luurankojousimies + kultisti). Erakko tukilla (`ForestHermit`, puhekupla), rajoina puut ja kukkulat. Lukittu portti länsiseinällä (vain varas).
   - `Zone_2.5_SecretForestPath` (**Hidden Trail**): salapolku Forestin portilta Libraryn sivuovelle (`Door_Library_SecretSide`); varkaan arkku.
   - `Zone_3_CastleCourtyard` (Castle Courtyard): vapaaehtoinen pomo Cursed Commander, hautausmaataistelu (2 zombia + luurankovartija).
   - `Zone_4_Library` (Grand Archives): vapaaehtoinen pomo Shadow Witch, kultistit saapuessa, velhon kirjahyllytehtävä.
   - `Zone_5_CastleHall` (The Great Hall): turva-alue, `SavePoint.cs` -riimukivialttari, Pip the Peddler (aave), soturin laatikot.
   - `Zone_6_Tower` (Treasure Tower): Tornin haaste (kolme riimupilaria SUN–MOON–STAR, painelaattaloukut DEX DC 12, mimic-vartija) avaa Othelian sormuksen ja +15 Max HP Giant's Elixirin (`GiantElixirInteraction.ElixirMaxHPBonus`).
   - `Zone_7_ThroneRoom` (The Throne Room): loppupomo The Gargoyle King; ovi aukeaa, kun Castle Hallin ovivartijat (2 miekkaluurankoa + jousimies) on voitettu.
   - `Zone_Tavern` (**The Foaming Tankard**, `GameLocation.Tavern`): kylän tavernan sisätila, kaksi kerrosta (parvi + portaat), takka, baari ja haltiatarjoilija (`TavernWaitress`, kiertää pöytiä). Sisäänkäynti on Barnabyn takana olevan "Tavern"-talon ovi, jonka `TavernEntrance` rakentaa ajossa (kylän skeneen ei kosketa); paluu `Spawn_From_Tavern`-pisteeseen oven eteen.
   - Linnan alueiden 3–7 uloskäynnit ovat puisia `SwingDoor`-ovia (`Assets/PREFABS/Doors`, aukeavat 7 m päästä). Jokainen alueen vaihtava `DoorTeleporter` rakentaa ajossa "To <zone>" -kyltin (`ZoneExitSign`).
8. **Talous:**
   - **Seppä Baldur:** romu 1 = 5 kultaa (`ShopManager.SCRAP_TO_GOLD_RATE`, muutettu 6.10.2026). Small Health Potion 25g, Greater Health Potion 45g, Poison Vial 30g, Rune of Fate 75g. Sharpened Blade (+1 DMG) ja Runic Armor (+1 AC) enintään +3, hinnat 50 / 75 / 100g.
   - Baldurin pykälät lasketaan `BaldurUpgrade:`-tarinalipuista, joten tehtävistä saatu +DMG ei kuluta niitä.
   - **Pip the Peddler** (Castle Hall, `ScriptedNpc.MerchantStock`): Scroll of Warding 60g, Scroll of Embers 50g, Rune of Fate 60g, Greater Health Potion 40g.
   - Uusi seikkailu alkaa 50 kullalla (`InventoryManager.StartingGold`, koodi ohittaa skenen arvon).
   - Uudet itemit menevät `Assets/Resources/Items`-kansioon (`InventoryManager` hakee sieltä varalla).
9. **Musiikki (`MusicManager`):** kylällä oma teema, muut alueet `Castle_adventure_song`, pomoilla omat taistelukappaleet (Kingillä kaksi vaihetta). Alueen oma tutkimuskappale: `Assets/Resources/Music/Explore_<Forest|Courtyard|Library|CastleHall|Tower|CrownHall>.mp3` tai MusicManagerin per-zone-slotit Zone 1:ssä (tällä hetkellä tyhjiä).
10. **D&D-säännöt (6.10.2026):**
   - Taitobonus +2 (taso 5: +3) osumaan, luokan taitoihin ja kahteen pelastusheittoon; DC = 8 + taito + pääominaisuus (`HeroAttributes`). Varkaalla Expertise (Stealth, Sleight of Hand).
   - Viholliset heittävät pelastusheitot (`EnemyUnit.SaveProfile`, `CombatRules.TryGetSave`): Fireball DEX ½, War Cry STR ½, Arcane Chains STR ½, Poison Cloud CON ½, Smoke Bomb CON.
   - Vuorossa liike + toiminto + bonustoiminto (`ActionEconomy`: Iron Will, Blink, Shadow Step, juoma, myrkkypullo; varkaan Dash/Disengage tasolta 2) ja reaktio (vapaalyönti pakenevaan, ei velholla). Toimintorivi: Dash, Dodge, Disengage, käärö (toiminto), myrkky.
   - Death's Door kerran taistelussa (DC 10, ei nyrkkitappelussa), HP joka tasolta (6/5/4), yllätys: hiiviminen (V) → Stealth, väijytys → Perception DC 13.
   - Antautuminen vain kultistilla (25 %, WIS DC 12) ja Noidalla (20 %; Isolden sormus = aina) → `SurrenderDialogues`. Inspiraatio hyvistä teoista (`HeroicInspiration`). Evil ending: kruunu (`ThroneRoomEnding.EvilEndingFlag`).
   - Taikaesineet (`MagicItems`, `Resources/Items`, `ItemType.Wondrous`) ja tutkittavat kohdat (`InvestigationSpawner`) sijoitetaan ajossa, ei skeneihin. Hahmokortti: C.

---

## 4. UNITY 6 & WEBGL -ARKKITEHTUURISÄÄNNÖT

1. **Syöte (`Active Input Handling = Both`):**
   - Player Settingsissä `Both` (`activeInputHandler: 2`).
   - `EventSystem`-objektissa `InputSystemUIInputModule`.
   - Pelin syöte luetaan staattisesta `GameInput.cs`-sillasta (New Input System, Legacy-varapolku, allokaatioton pollaus). Pelitila vaihdetaan `GameManager.Instance.SetMode(GamePlayMode.Exploration / Combat)`. Erillisiä Exploration/Combat-action mapeja ei ole (assetissa vain `Player` ja `UI`).
   - Pikanäppäimet: `1`–`5` kyvyt, `H` pika-HP-juoma, `I` laukku (`InventoryUI`), `C` hahmokortti, `J` tehtävät, `M` kartta, `L` taisteluloki (`CombatLogPanel`), `Esc` sulkee/tauko, `F3` kohtaamisten debug-overlay (`EncounterDebugOverlay`, vain Editor ja development build). Kaikki valikot aukeavat myös taistelussa (keskustelun ja kaupan aikana ei), ja tallennus toimii taistelussa (17.10.2026).
   - **BG3-ohjaus (7.10.2026):** hiiren klikkaus kävelee (`PlayerInteractionRaycaster` → `PlayerExplorationMovement.MoveTo`, polut ajossa rakennetusta NavMeshistä `RuntimeNavMesh`), klikkaus esineeseen/NPC:hen kävelee viereen ja käyttää sen. Kamera (`CameraFollow`): Q/E ja keskihiiren veto kääntävät, rulla zoomaa ja kallistaa, WASD/nuolet panoroivat, Home keskittää; seinät kameran ja sankarin välissä piilotetaan (`CameraFollow.IsCutAway`). Peliohjain liikuttaa sankaria suoraan.
2. **WebGL Air-Gap & Zero-GC Muistisäännöt:**
   - Älä koskaan tee `System.IO`-kovalevykutsuja tai ulkoisia HTTP-kutsuja pelisilmukassa.
   - Tallennus: JSON `PlayerPrefs`-muistiin avaimella `CastleOfDice_SaveData` (`SaveSystem.cs`). Tarinavalinnat ja edistyminen ovat `StoryFlags`-lippuja, jotka tallentuvat mukana.
   - Äänentoisto: aina 12x AudioSource -poolin kautta (`SFXManager.DefaultPoolSize`). Ei jatkuvaa `Instantiate`/`Destroy`-kutsua.
   - Ei LINQ-hakuja (`.Where()`, `.Select()`) eikä jatkuvaa merkkijonokonkatenaatiota `Update()`-metodeissa; HUD vertaa kokonaislukuja ja rakentaa tekstin vain muutoksessa.
3. **Layerit:** omia layereita 6–9 ei ole määritelty (`TagManager.asset`). Ajossa rakennettavat koristeet (`ZoneExitSign`, `PickupBeacon`) laitetaan layeriin 2 (Ignore Raycast), jotta ne eivät vie klikkauksia.
4. **Persistent Managers (`DontDestroyOnLoad`):** `GameManager`, `SceneLoader`, `MusicManager`, `SFXManager`, `PlayerProgressionManager`, `InventoryManager` sekä `PlayerHUD`, `PauseMenuUI`, `QuestJournalUI`. Jokaisessa skenessä on `Managers`-objekti; tuplat poistetaan `ManagerDuplicates`-apurilla.
5. **UI Canvas (1920x1080 Match 0.5), A+C-HUD (17.10.2026, kuvat `konseptit/hud/HUD_AC_*`):**
   - Taistelussa näkyy vain vuoro, oma HP, kyvyt ja kohde (`CombatHud` piilottaa muut CanvasGroupilla, ne päivittyvät silti):
     - `Turn_Order` (vasen ylä): ROUND n ja elävät taistelijat vuorojärjestyksessä muotokuvin ja HP-palkein, vuorossa oleva kultaisella (sankari) tai punaisella (vihollinen) kehyksellä.
     - `Turn_Banner` (ylhäällä): YOUR TURN / "<VIHOLLINEN>'S TURN"; pomoilla sen yllä `Boss_Bar` (Kingillä Stone Form -merkki 50 %:ssa).
     - `CombatActionBar` (alhaalla): `Hero_Orb` (muotokuva, HP-rengas vihreä/punainen 50 %:n rajalla, AC-merkki), neliömäiset kykypaikat 1–5 (5. paikka lukittuna "LV 4" kunnes `PlayerUnit.FifthAbilityLevel`), `Potion_Slot` [H] ja pyöreä END (vihollisen vuorolla WAIT, palkki himmenee mutta pysyy). Yläpuolella toimintarivi Action ● / Bonus ▲ / Move-palkki (painike, joka käynnistää liikkeen) / Reaction ◆. Oikealla `Actions_Pocket` (Dash, Dodge, Disengage, käärö, myrkky, Action Surge / Arcane Recovery) ja hover-kortti.
     - `Target_Card`: hiiren alla olevan vihollisen nimi, HP, AC ja osumis- tai pelastusheittotodennäköisyys. `Fading_Log`: kolme viimeistä lokiriviä palkin yllä.
   - Tutkiessa: lyhyt `Hero_Status_Card` (vasen ylä: HP, XP, juoma [H], kulta, romu), `Zone_Indicator_Banner`, `Quest_Tracker_Card` ja vihjerivi alhaalla. `Enemy_Stats_Strip` ja `Hero_Stats_Panel` ovat yhä olemassa mutta piilossa.
   - `Menu_Bar` (vasen ala, aina): BAG (I), HERO (C), QUESTS (J), MAP (M), LOG (L). Sivupaneelit (laukku taistelussa, hahmokortti välilehdin Stats / Skills & Level / Features, tehtävät, loki) avautuvat samaan kohtaan oikealle (`CombatLogPanel.DockRight`, 460 px). Taistelussa laukussa on ensin Combat Items -osio Use-napein.
   - Kartta (`DungeonMapUIController`): piirretty pohja `Resources/Map/ExpeditionMap.png` (ilman merkkejä), merkit koodista `MapPoint()`-koordinaateista (1300x590). Uusi kartta = uusi kuva ja uudet koordinaatit.
   - Ikonit: `Tools/Icons/gen_hud.js` → `Resources/HudIcons` (Dash, Dodge, Disengage, ActionSurge, ArcaneRecovery, Menu_*). Ympyrät, renkaat ja merkit piirtää `HudShapes` ajossa.
   - `DiceModalPanel` (keskellä): D20-heittoikkuna.

---

## 5. TESTIT

- **Aja testit skriptillä** `.\Tools\run-tests.ps1 -Platform EditMode|PlayMode [-Full] [-Filter <nimi>] [-UpdateBaseline]` (worktreessä, editori kiinni). Se ajaa vain pelin omat testiassemblyt (`CastleOfTheD20.Tests.EditMode` / `.PlayMode`, ei `UnityCliBridge`-pakettia), odottaa jos toinen testi- tai `-executeMethod`-ajo on käynnissä, vie tallennuksen `D:\Unity\_backups\save_<aika>.reg`-tiedostoon ja tarkistaa sen tavu tavulta ajon jälkeen. Se vertaa tuloksia tiedostoon `Tools/test-baseline.txt` (tunnetut virheet, yksi täysi nimi per rivi) ja tulostaa UUDET VIRHEET ja KORJAANTUNEET. Exit 1 vain uusista virheistä.
- **Testit eivät koske oikeaan tallennukseen:** `TestSaveIsolation` ([SetUpFixture] kummassakin assemblyssä) ohjaa tallennukset avaimeen `CastleOfDice_SaveData_Test` (`SaveSystem.EditorSaveKeyOverride` + `EditorTestRunSaveKey`). Testeissä käytetään `TestSaveIsolation.Key`, ei `"CastleOfDice_SaveData"`. PlayModessa nopat alkavat siemenestä 20261129.
- **EditMode** (`Assets/Tests/EditMode`): lähtötaso 29.11.2026 **431 / 431 läpi** (pelin omat testit, n. 30 s). Pelin omien testien pitää mennä läpi.
- **PlayMode** (`Assets/Tests/PlayMode`): ilman `-Full` jää pois `[Category("Slow")]` (`MainPathSmokeTests`, `AllCombatGridsPlayTests`, `XpLevelUpPlayTests`, `VargraveZonesPlayTests`). Lähtötaso 29.11.2026: nopea sarja **79 / 83** (n. 15 min), koko sarja **86 / 91** (n. 31 min). Tunnetut virheet ovat `test-baseline.txt`-tiedostossa (`TavernHeroFindsPlayTests` x3, `HeroPortrait ChooseYourHero`). `AllCombatGrids` Warrior on joskus epävakaa (Mirror Twinin taistelu ei ala 20 s:ssa kylmällä käynnistyksellä). `MainPathSmokeTests` pelaa pääreitin jokaisella luokalla (3–6 min / luokka). Pääreitin testit riippuvat nopista, joten satunnainen hylkäys ei yksin todista bugia; aja uudelleen ennen johtopäätöksiä. Batch-PlayMode-testeissä käytä `yield return null`, ei `WaitForEndOfFrame` (ei laukea `-batchmode`-tilassa).

---

## 6. C#-KOODAUSKAAVAT

### D20-Heitot
```csharp
DiceResult result = DiceSystem.RollD20(bonus: player.PrimaryAttributeBonus, targetDC: enemy.ArmorClass);
DiceResult advResult = DiceSystem.RollD20(bonus: player.PrimaryAttributeBonus, targetDC: 14, advantage: AdvantageType.Advantage);
```

### Kyvyn animaatio ja ääni
```csharp
// AbilityExecutor: kyvyn oma trigger (BaseAbilityID), muuten yleinen loitsu tai lyönti
if (!caster.TrySetAnimatorTrigger(ability.BaseAbilityID))
    caster.UnitAnimator.SetTrigger(isSpell ? "CastSpell" : "Attack");
SFXManager.Instance.PlaySFX(SFXClipType.SwordHit, transform.position);
```

### Tarinaliput
```csharp
StoryFlags.Set("CommanderArmorWeakened");   // tallentuu seikkailun mukana
if (ClassQuests.IsRewarded(ClassQuests.For(hero))) { /* ... */ }
```
