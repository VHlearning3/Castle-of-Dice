# Castle of Dice: ohjeet kaikille agenteille (Claude Code, Gemini / Antigravity, Codex ym.)

Tämä on kaikkien agenttien yhteinen aloitustiedosto. Lue nämä tässä järjestyksessä ennen työtä:

1. **`D:\Unity\3D DnD selainpeli\PROJECT_STATUS.md`**: projektin tila nyt (kuka tekee mitä missä worktreessä, haarat, avoimet päätökset, hahmo- ja asset-tilanne). Elävä tiedosto, vain yksi kopio pääkansiossa, ei gitissä. **Päivitä se työn alussa ja lopussa** (ohje tiedoston kohdassa 1). Jos tiedostoa ei ole, luo se samaan paikkaan.
2. **`CLAUDE.md`**: pelin säännöt ja arkkitehtuuri (sankarit, alueet, talous, D&D-säännöt, HUD, testit). Se on teknisen tiedon totuuden lähde kaikille agenteille, ei vain Claudelle.
3. Tämä tiedosto: työskentelysäännöt alla.

Vanha tämän tiedoston v2.6-sisältö (Elira, Corvo, vanhat hinnat) oli vanhentunut kopio `CLAUDE.md`:stä ja on korvattu; se löytyy git-historiasta.

---

## Projekti

- Vain 3D-peli Castle of Dice: repo `VHlearning3/Castle-of-Dice`, Unity 6 (6000.3.14f1), WebGL, URP, haara `master`. Koneella `D:\Unity\3D DnD selainpeli`.
- Älä koske muihin `D:\Unity`-kansion projekteihin (`Itch 2D game`, `EditorVrChat`, RobloxWall ym.). Älä poista `D:\Unity`-kansiosta mitään, mikä ei kuulu projektiin. Tarkista kolmesti ennen poistoja.
- Keskustelu Vilin kanssa suomeksi, pelin tekstit englanniksi.

## Git ja worktreet

- Pelityö tehdään omassa worktreessä `D:\Unity\castle-<nimi>`, haara paikallisesta masterista. Vapaan worktreen voi käyttää uudelleen: `git switch -c <haara> master`.
- Pääkansiossa on usein Vilin editori auki. Jätä pääkansion committaamattomat muutokset rauhaan.
- Älä koske toisen agentin worktreehen, jos se on `PROJECT_STATUS.md`:ssä tilassa "työn alla".
- Pushaa vain pyydettäessä, älä koskaan force-pushaa. "Tallenna tekemäni muutokset" = commit paikalliseen masteriin, ei pushia.
- "Merge" = käännä ja testaa yhdistetty tulos koneella ennen mergeä. "Minimaaliset testit" = käännös + EditMode + uudet testit.
- `git worktree remove` vaatii Vilin hyväksynnän.

## Unity-säännöt

- **Zone_1-kylä on käsin tehty:** älä koskaan rakenna tai tallenna sitä työkalulla, älä koske rakennuksiin.
- Älä aja `CastleOfDice`-valikon buildereita (myös Setup Rigged Enemies). Muokkaa skenejä ja prefabeja suoraan.
- Player Settingsin `productName` pysyy "My project" **tarkoituksella** (tallennuspaikka riippuu siitä).
- Testit: `.\Tools\run-tests.ps1` (ks. `CLAUDE.md` kohta 5). Testit voivat pyyhkiä editorin tallennuksen (`HKCU\...\My project`, `CastleOfDice_SaveData_h1923585253`): varmuuskopioi juuri ennen testiä, palauta vain re-importilla. Vain yksi testiajo kerrallaan koko koneella.
- Testipohja (sisältää UnityCliBridge-paketin): EditMode 1004/1021 (12 UnityCliBridge-virhettä, 5 skip). PlayMode 110/119; vanhat virheet `TavernHeroFindsPlayTests` x3, `Bg3Camera DoorArrivals`, `HeroPortrait ChooseYourHero`. "UNAUTHORIZED" → `.\unity-cli.exe unityd stop`.
- Batch-ajot koskevat usein `Assets/Materials/HallDecor/*.mat`-tiedostoihin (`_EMISSION`-kohina) ja jättävät `Assets/Scenes/Generated/`: palauta ne ennen committia.

## Blender ja assetit

- Blender: avoin ikkuna MCP-lisäosan kautta (portti 9876) vain yksi agentti kerrallaan, muuten taustablender tallentaa uuden .blendin. Taustablender (headless) on sallittu, kun MCP-ikkuna on varattu.
- Animaatiot: käytä tai leivo olemassa olevia (UAL1/UAL2, projektin klipit) ennen Mixamoa.
- Kaikki 3D-assetit vastaamaan LowPolyVillageAll-pakkaa ("hand painted low poly"), shader `CastleOfDice/Village Triplanar`. Ei kaikkien hahmojen restylausta. Säilytä asset-pakkojen sisältö.
- Referenssikuvilla tehtävät aluemuutokset: rakenna suoraan, ota paljon kuvakaappauksia (`D:\Unity\_shots\<pvm>_<tehtävä>\`), tasaisesti toistuvat tekstuurit (ei venytettyjä). Epäselvät pyynnöt: ehdotukset ensin.
- Tripo: vain mesh, tekstuurit maalataan Blenderissä. Kuvat ja konseptit `D:\Unity\Tripo_Inbox`.
- itch.io: Vili julkaisee itse, älä lataa mitään.
