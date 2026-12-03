using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Audio;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Master controller for the Expedition Map UI Modal (MasterSpec §3, §6).
    /// Shows the seven world zones as connected cards in the dark/gold HUD style, highlights the zone the
    /// player is in (pulsing gold frame, "YOU ARE HERE" tag and a header line), marks cleared bosses and
    /// locked areas, draws the Rogue secret route, suspends exploration input while open, and binds to the
    /// [M] hotkey and HUD button.
    /// </summary>
    public class DungeonMapUIController : MonoBehaviour
    {
        #region Singleton

        public static DungeonMapUIController Instance { get; private set; }

        #endregion

        #region Layout Constants

        public const string ModalName = "Dungeon_Map_Modal";

        public const string KeyVillage = "Village";
        public const string KeyForest = "Forest";
        public const string KeyCourtyard = "Courtyard";
        public const string KeyLibrary = "Library";
        public const string KeyHall = "Hall";
        public const string KeyTower = "Tower";
        public const string KeyCrownHall = "CrownHall";
        // A Rose for Vargrave: the marsh and the places reached from it, west of the Whispering Woods
        public const string KeyMarsh = "Marsh";
        public const string KeyManor = "Manor";
        public const string KeyElowen = "ElowenTower";
        public const string KeySkull = "SkullGate";
        public const string KeyUndercroft = "Undercroft";
        public const string KeyMarshGate = "MarshGate";
        // Map expansion (2026-12-03): the newer heroes' quest places. The Archive Cellars sit on the Grand Archives' card.
        public const string KeyElderwood = "Elderwood";
        public const string KeyMine = "Mine";
        public const string KeyGrotto = "Grotto";

        // A+C HUD (Vili, 2026-10-13): the drawn expedition map covers most of the screen and leaves the turn
        // order and the action bar showing. The art is Resources/Map/ExpeditionMap (konseptit/hud/kartta_lahde,
        // drawn without markers); the markers are placed here in the art's own 1300 x 590 coordinates, so a new
        // map picture only needs new numbers in MapPoints.
        private static readonly Vector2 FrameSize = new Vector2(1606f, 827f);
        private static readonly Vector2 FramePosition = new Vector2(137f, 58f);
        private static readonly Vector2 MapArtSize = new Vector2(1562f, 709f);
        private static readonly Vector2 MapArtUnits = new Vector2(1300f, 590f);
        private static readonly Vector2 CardSize = new Vector2(380f, 128f);
        private static readonly Vector2 MarkerSize = new Vector2(46f, 46f);
        private static readonly Vector2 PinOffset = new Vector2(0f, 24f);
        public const string MapArtResource = "Map/ExpeditionMap";

        /// <summary>Where each zone's marker sits on the map art (1300 x 590, top left is 0,0).</summary>
        public static Vector2 MapPoint(string key)
        {
            switch (key)
            {
                case KeyVillage: return new Vector2(272f, 440f);
                case KeyForest: return new Vector2(600f, 330f);
                case KeyCourtyard: return new Vector2(1040f, 300f);
                case KeyLibrary: return new Vector2(949f, 168f);
                case KeyHall: return new Vector2(1062f, 196f);
                case KeyTower: return new Vector2(1168f, 128f);
                case KeyCrownHall: return new Vector2(1062f, 74f);
                // drawn into the meadow north-west of the woods, where the art has no buildings
                // (kept below y 160, clear of the place card in the map's top left corner)
                case KeyMarsh: return new Vector2(240f, 285f);
                case KeyManor: return new Vector2(90f, 305f);
                case KeyElowen: return new Vector2(75f, 165f);
                case KeySkull: return new Vector2(360f, 175f);
                case KeyUndercroft: return new Vector2(220f, 165f);
                // the gate in the woods' west wall that leads to the marsh
                case KeyMarshGate: return new Vector2(430f, 352f);
                // map expansion: the old forest north of the woods, the mine in the northern hills, the sea cave on the lake shore
                case KeyElderwood: return new Vector2(600f, 205f);
                case KeyMine: return new Vector2(790f, 95f);
                case KeyGrotto: return new Vector2(225f, 540f);
                default: return new Vector2(650f, 295f);
            }
        }

        /// <summary>A map art point as a position on the drawn map (centre origin).</summary>
        public static Vector2 ArtToLocal(Vector2 point)
        {
            return new Vector2((point.x / MapArtUnits.x - 0.5f) * MapArtSize.x, (0.5f - point.y / MapArtUnits.y) * MapArtSize.y);
        }

        private static readonly Color GoldText = new Color(0.98f, 0.85f, 0.45f, 1f);
        private static readonly Color HereGold = new Color(1f, 0.80f, 0.25f, 1f);
        private static readonly Color CardFillNormal = new Color(0.07f, 0.08f, 0.12f, 0.95f);
        private static readonly Color CardFillCurrent = new Color(0.24f, 0.17f, 0.05f, 0.97f);
        private static readonly Color CardFillLocked = new Color(0.05f, 0.05f, 0.07f, 0.95f);
        private static readonly Color PathOpen = new Color(0.78f, 0.60f, 0.28f, 0.95f);
        private static readonly Color PathLocked = new Color(0.32f, 0.32f, 0.36f, 0.8f);
        private static readonly Color PathSecret = new Color(0.22f, 0.74f, 0.97f, 0.95f);

        #endregion

        #region Serialized Fields

        [Header("UI Modal Root")]
        [Tooltip("Root GameObject for the map modal dialog. Rebuilt procedurally at runtime.")]
        [SerializeField] private GameObject mapModalPanel;

        [Header("Theme Sprites")]
        [SerializeField] private Sprite panelDarkSprite;
        [SerializeField] private Sprite dividerGoldSprite;
        [SerializeField] private Sprite slotFrameSprite;
        [SerializeField] private Sprite buttonNormalSprite;
        [SerializeField] private Sprite pillBadgeSprite;

        [Header("Header Elements")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private Button closeButton;

        #endregion

        #region Zone Node Representation

        private class ZoneNodeUI
        {
            public string ZoneKey;
            public string DisplayName;
            public RectTransform ContainerRect;
            public Image BackgroundImage;
            public Image FillImage;
            public Image GlowImage;
            public TMP_Text TitleLabel;
            public TMP_Text StatusBadge;
            public TMP_Text DescLabel;
            public GameObject LocationPin;
            public TMP_Text LocationPinLabel;
            public bool IsCurrent;
            public bool IsUnlocked;
        }

        private class PathUI
        {
            public string FromKey;
            public string ToKey;
            public bool IsSecret;
            public readonly List<Image> Segments = new List<Image>();
        }

        private readonly List<ZoneNodeUI> zoneNodes = new List<ZoneNodeUI>();
        private readonly List<PathUI> paths = new List<PathUI>();
        private ZoneNodeUI currentNode;

        #endregion

        #region Public Properties

        /// <summary>Whether the expedition map modal is currently open on screen.</summary>
        public bool IsMapOpen => mapModalPanel != null && mapModalPanel.activeSelf;

        /// <summary>Number of zone cards on the map (one per world zone).</summary>
        public int ZoneNodeCount => zoneNodes.Count;

        /// <summary>Node key of the zone marked "YOU ARE HERE" after the last refresh (null if none).</summary>
        public string CurrentNodeKey => currentNode != null ? currentNode.ZoneKey : null;

        /// <summary>Header text telling the player which zone they are in.</summary>
        public string CurrentLocationHeader => subtitleText != null ? subtitleText.text : string.Empty;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            LoadThemeSpritesIfMissing();
            EnsureUIHierarchy();

            if (mapModalPanel != null)
            {
                mapModalPanel.SetActive(false);
            }
        }

        private void Start()
        {
            if (mapModalPanel != null)
            {
                mapModalPanel.SetActive(false);
            }

            WireListeners();
            SubscribeToGameEvents();
        }

        private void Update()
        {
            // Toggle map via [M] hotkey
            if (GameInput.IsMapHotkeyPressed())
            {
                ToggleMap();
            }
            // Close via [ESC] if open
            else if (IsMapOpen && GameInput.GetKeyDown(KeyCode.Escape))
            {
                CloseMap();
            }

            if (IsMapOpen)
            {
                AnimateCurrentZoneMarker();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeFromGameEvents();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        #endregion

        #region Event Subscriptions

        private void SubscribeToGameEvents()
        {
            GameManager.OnLocationChanged += HandleLocationChanged;
            GameManager.OnWingCleared += HandleWingCleared;
            GameManager.OnBossDefeated += HandleBossDefeated;
        }

        private void UnsubscribeFromGameEvents()
        {
            GameManager.OnLocationChanged -= HandleLocationChanged;
            GameManager.OnWingCleared -= HandleWingCleared;
            GameManager.OnBossDefeated -= HandleBossDefeated;
        }

        private void HandleLocationChanged(GameLocation loc)
        {
            if (IsMapOpen)
            {
                RefreshMapNodes();
            }
        }

        private void HandleWingCleared(GameLocation loc)
        {
            if (IsMapOpen)
            {
                RefreshMapNodes();
            }
        }

        private void HandleBossDefeated(string bossID)
        {
            if (IsMapOpen)
            {
                RefreshMapNodes();
            }
        }

        #endregion

        #region Public Modal API

        /// <summary>
        /// Toggles the map modal on or off.
        /// </summary>
        public void ToggleMap()
        {
            if (IsMapOpen)
            {
                CloseMap();
            }
            else
            {
                ShowMap();
            }
        }

        /// <summary>
        /// Displays the Expedition Map modal, refreshes room statuses, and suspends exploration input.
        /// </summary>
        public void ShowMap()
        {
            EnsureUIHierarchy();

            if (mapModalPanel != null)
            {
                mapModalPanel.transform.SetAsLastSibling();
                mapModalPanel.SetActive(true);
            }

            // Suspend world exploration movement (a fight keeps its own input; the map opens in fights too)
            mapPausedExploration = GameManager.Instance == null || GameManager.Instance.CurrentMode != GamePlayMode.Combat;
            if (mapPausedExploration) GameInput.SetExplorationInputEnabled(false);

            RefreshMapNodes();

            // Play open audio
            PlaySound(SFXClipType.ButtonClick);

            Debug.Log("[DungeonMapUIController] Expedition Map opened.");
        }

        /// <summary>
        /// Closes the Expedition Map modal and restores world exploration input.
        /// </summary>
        public void CloseMap()
        {
            if (mapModalPanel != null)
            {
                mapModalPanel.SetActive(false);
            }

            // Restore world exploration movement
            if (mapPausedExploration || GameManager.Instance == null || GameManager.Instance.CurrentMode != GamePlayMode.Combat) GameInput.SetExplorationInputEnabled(true);
            mapPausedExploration = false;

            // Play close audio
            PlaySound(SFXClipType.ButtonClick);

            Debug.Log("[DungeonMapUIController] Expedition Map closed.");
        }

        #endregion

        #region Zone Mapping

        /// <summary>
        /// Map card that represents a game location. The wine cellar sits under the village card and the
        /// Throne Room is the Crown Hall card.
        /// </summary>
        public static string GetNodeKeyForLocation(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Village:
                case GameLocation.Cellar:
                case GameLocation.Tavern:
                    return KeyVillage;
                case GameLocation.Forest:
                    return KeyForest;
                case GameLocation.Swamp:
                    return KeyMarsh;
                case GameLocation.Manor:
                    return KeyManor;
                case GameLocation.AlchemistTower:
                    return KeyElowen;
                case GameLocation.SkullCave:
                    return KeySkull;
                case GameLocation.Undercroft:
                    return KeyUndercroft;
                case GameLocation.Courtyard:
                    return KeyCourtyard;
                case GameLocation.Library:
                case GameLocation.ArchiveCellars: // under the Grand Archives, on its card
                    return KeyLibrary;
                case GameLocation.Elderwood:
                    return KeyElderwood;
                case GameLocation.IronridgeMine:
                    return KeyMine;
                case GameLocation.SmugglersGrotto:
                    return KeyGrotto;
                case GameLocation.CastleHall:
                case GameLocation.FoundersVault: // under the Great Hall, on its card
                    return KeyHall;
                case GameLocation.Tower:
                    return KeyTower;
                case GameLocation.CrownHall:
                    return KeyCrownHall;
                default:
                    return KeyVillage;
            }
        }

        /// <summary>
        /// Zone name shown in the map header. Matches the names on the top-center zone banner.
        /// </summary>
        public static string GetZoneDisplayName(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Village: return "Oakhaven Village";
                case GameLocation.Cellar: return "Village Wine Cellar";
                case GameLocation.Tavern: return CastleOfTheD20.World.TavernEntrance.DisplayName;
                case GameLocation.Forest: return "Whispering Woods";
                case GameLocation.Courtyard: return "Castle Courtyard";
                case GameLocation.Library: return "Grand Archives";
                case GameLocation.CastleHall: return "The Great Hall";
                case GameLocation.Tower: return "Treasure Tower";
                case GameLocation.CrownHall: return "The Throne Room";
                case GameLocation.Swamp: return CastleOfTheD20.World.VargraveZones.SwampName;
                case GameLocation.Manor: return CastleOfTheD20.World.VargraveZones.ManorName;
                case GameLocation.AlchemistTower: return CastleOfTheD20.World.VargraveZones.TowerName;
                case GameLocation.SkullCave: return CastleOfTheD20.World.VargraveZones.SkullName;
                case GameLocation.Undercroft: return CastleOfTheD20.World.VargraveZones.UndercroftName;
                case GameLocation.FoundersVault: return CastleOfTheD20.Features.FoundersChalice.ChaliceVaultTexts.ZoneName;
                case GameLocation.Elderwood:
                case GameLocation.IronridgeMine:
                case GameLocation.ArchiveCellars:
                case GameLocation.SmugglersGrotto:
                    return CastleOfTheD20.World.MapExpansionZones.DisplayName(location);
                default: return "Castle of Dice";
            }
        }

        #endregion

        #region Dynamic Refresh & Node State

        /// <summary>
        /// Refreshes all zone badges, the current location highlight, locked areas and path colours.
        /// </summary>
        public void RefreshMapNodes()
        {
            GameManager gm = GameManager.Instance;
            GameLocation curLoc = gm != null ? gm.CurrentLocation : GameLocation.Village;
            string curKey = GetNodeKeyForLocation(curLoc);

            bool isCourtyardCleared = gm != null && (gm.IsCommanderDefeated || gm.IsWingCleared(GameLocation.Courtyard));
            bool isLibraryCleared = gm != null && (gm.IsMalakorDefeated || gm.IsWingCleared(GameLocation.Library));
            bool isCrownHallCleared = gm != null && (gm.IsGargoyleKingDefeated || gm.IsWingCleared(GameLocation.CrownHall));
            bool isThroneGateOpen = gm == null || gm.CanEnterLocation(GameLocation.CrownHall) || curKey == KeyCrownHall;
            bool isTowerCleared = StoryFlags.Has(CastleOfTheD20.World.TowerChallenge.CompletedFlag);

            // The Hidden Trail scene has no location of its own: show it on the Whispering Woods card.
            bool onHiddenTrail = CastleOfTheD20.World.SecretForestPath.IsActive;
            if (onHiddenTrail) curKey = KeyForest;
            string hereName = onHiddenTrail ? CastleOfTheD20.World.SecretForestPath.DisplayName : GetZoneDisplayName(curLoc);

            if (subtitleText != null)
            {
                bool inFight = gm != null && gm.CurrentMode == GamePlayMode.Combat;
                subtitleText.text = $"You are in:  <color=#ffd34d><b>{hereName}</b></color>" + (inFight ? "  <color=#ff8a7a>· in combat</color>" : string.Empty);
            }

            currentNode = null;

            for (int i = 0; i < zoneNodes.Count; i++)
            {
                ZoneNodeUI node = zoneNodes[i];
                if (node == null || node.ContainerRect == null) continue;

                bool isCurrent = node.ZoneKey == curKey;
                bool isUnlocked = true;
                string statusText;
                string statusColor;

                switch (node.ZoneKey)
                {
                    case KeyVillage:
                        statusText = "SAFE HAVEN";
                        statusColor = "#7cb8ff";
                        break;

                    case KeyForest:
                        statusText = "WILDERNESS";
                        statusColor = "#5fd49a";
                        break;

                    case KeyCourtyard:
                        statusText = isCourtyardCleared ? "CLEARED" : "BOSS: CURSED COMMANDER";
                        statusColor = isCourtyardCleared ? "#6ee78f" : "#ff7a7a";
                        break;

                    case KeyLibrary:
                        statusText = isLibraryCleared ? "CLEARED" : "BOSS: SHADOW WITCH";
                        statusColor = isLibraryCleared ? "#6ee78f" : "#ff7a7a";
                        break;

                    // The Great Hall and the Tower have no gate (DoorTeleporter only seals the Throne Room)
                    case KeyHall:
                        statusText = "SAFE HAVEN - SAVE SHRINE";
                        statusColor = "#7cb8ff";
                        break;

                    case KeyTower:
                        statusText = isTowerCleared ? "CHALLENGE COMPLETE" : "TOWER CHALLENGE";
                        statusColor = isTowerCleared ? "#6ee78f" : "#ffc44d";
                        break;

                    case KeyCrownHall:
                        // Same rule as the Great Hall's throne doors: shut until the door guards fall
                        isUnlocked = isThroneGateOpen;
                        statusText = isCrownHallCleared ? "VANQUISHED" : (isUnlocked ? "FINAL BOSS: GARGOYLE KING" : "LOCKED - DEFEAT THE DOOR GUARDS");
                        statusColor = isCrownHallCleared ? "#6ee78f" : (isUnlocked ? "#ff5c5c" : "#8b8f99");
                        break;

                    case KeyMarsh:
                        statusText = "WILDERNESS";
                        statusColor = "#5fd49a";
                        break;

                    case KeyManor:
                        statusText = "LORD VARGRAVE'S HOUSE";
                        statusColor = "#7cb8ff";
                        break;

                    case KeyElowen:
                        statusText = "ELOWEN'S LABORATORY";
                        statusColor = "#ffc44d";
                        break;

                    case KeySkull:
                    case KeyUndercroft:
                        bool hollowBeaten = StoryFlags.Has(Economy.VargraveQuest.HollowDefeatedFlag);
                        statusText = hollowBeaten ? "CLEARED" : node.ZoneKey == KeySkull ? "TOMB OF HOUSE VARGRAVE" : "BOSS: MOTHER HOLLOW";
                        statusColor = hollowBeaten ? "#6ee78f" : "#ff7a7a";
                        break;

                    case KeyElderwood:
                    case KeyGrotto:
                        statusText = "WILDERNESS";
                        statusColor = "#5fd49a";
                        break;

                    case KeyMine:
                        statusText = "OLD IRON MINE";
                        statusColor = "#ffc44d";
                        break;

                    default:
                        statusText = "UNEXPLORED";
                        statusColor = "#9ca3af";
                        break;
                }

                node.IsCurrent = isCurrent;
                node.IsUnlocked = isUnlocked;

                if (node.StatusBadge != null)
                {
                    node.StatusBadge.text = $"<color={statusColor}>{statusText}</color>";
                }
                ColorUtility.TryParseHtmlString(statusColor, out Color markerColor);

                if (node.LocationPin != null)
                {
                    node.LocationPin.SetActive(isCurrent);
                }

                if (isCurrent && node.LocationPinLabel != null)
                {
                    node.LocationPinLabel.text = onHiddenTrail ? "YOU ARE HERE: HIDDEN TRAIL"
                        : curLoc == GameLocation.Cellar ? "YOU ARE HERE: WINE CELLAR"
                        : curLoc == GameLocation.Tavern ? "YOU ARE HERE: TAVERN"
                        : curLoc == GameLocation.ArchiveCellars ? "YOU ARE HERE: ARCHIVE CELLARS"
                        : "YOU ARE HERE";
                    FitPinToLabel(node);
                }

                if (node.GlowImage != null)
                {
                    node.GlowImage.gameObject.SetActive(isCurrent);
                }

                if (node.FillImage != null)
                {
                    // The marker shows the place's state: blue safe, green cleared, red boss, grey locked
                    node.FillImage.color = isUnlocked ? Color.Lerp(markerColor, Color.black, 0.25f) : CardFillLocked;
                }

                if (node.BackgroundImage != null)
                {
                    node.BackgroundImage.color = isCurrent ? HereGold : (isUnlocked ? Color.white : new Color(0.45f, 0.45f, 0.5f, 0.9f));
                }

                if (node.TitleLabel != null)
                {
                    node.TitleLabel.color = isCurrent ? new Color(1f, 0.93f, 0.62f) : (isUnlocked ? GoldText : new Color(0.55f, 0.55f, 0.6f));
                }

                if (node.DescLabel != null)
                {
                    node.DescLabel.color = isUnlocked ? new Color(0.86f, 0.87f, 0.9f) : new Color(0.5f, 0.5f, 0.55f);
                }

                if (isCurrent)
                {
                    currentNode = node;
                }
                else if (node.LocationPin != null)
                {
                    ((RectTransform)node.LocationPin.transform).anchoredPosition = PinOffset;
                }
            }

            SelectPlace(selectedPlace != null && mapModalPanel != null && mapModalPanel.activeSelf ? selectedPlace : curKey);

            for (int i = 0; i < paths.Count; i++)
            {
                PathUI path = paths[i];
                bool open = IsNodeUnlocked(path.FromKey) && IsNodeUnlocked(path.ToKey);
                Color c = path.IsSecret ? PathSecret : (open ? PathOpen : PathLocked);
                for (int s = 0; s < path.Segments.Count; s++)
                {
                    if (path.Segments[s] != null) path.Segments[s].color = c;
                }
            }
        }

        /// <summary>Widens the "YOU ARE HERE" tag to its text so "YOU ARE HERE: TAVERN" stays on one line.</summary>
        private static void FitPinToLabel(ZoneNodeUI node)
        {
            if (node.LocationPin == null || node.LocationPinLabel == null) return;
            float textWidth = node.LocationPinLabel.GetPreferredValues(node.LocationPinLabel.text, 1000f, 34f).x;
            RectTransform pinRt = (RectTransform)node.LocationPin.transform;
            pinRt.sizeDelta = new Vector2(Mathf.Clamp(textWidth + 36f, 200f, CardSize.x), pinRt.sizeDelta.y);
        }

        private bool IsNodeUnlocked(string key)
        {
            for (int i = 0; i < zoneNodes.Count; i++)
            {
                if (zoneNodes[i].ZoneKey == key) return zoneNodes[i].IsUnlocked;
            }
            return true;
        }

        /// <summary>Pulses the gold frame and bobs the "YOU ARE HERE" tag on the current zone card.</summary>
        private void AnimateCurrentZoneMarker()
        {
            if (currentNode == null) return;

            float t = Time.unscaledTime;

            if (currentNode.GlowImage != null)
            {
                Color g = HereGold;
                g.a = 0.55f + 0.45f * Mathf.Sin(t * 3.5f);
                currentNode.GlowImage.color = g;
            }

            if (currentNode.LocationPin != null)
            {
                RectTransform pinRt = (RectTransform)currentNode.LocationPin.transform;
                pinRt.anchoredPosition = PinOffset + new Vector2(0f, 4f * Mathf.Sin(t * 4f));
            }
        }

        #endregion

        #region Setup & Procedural Hierarchy Builder

        private void LoadThemeSpritesIfMissing()
        {
            if (panelDarkSprite == null)
                panelDarkSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Panel_Dark.png");
            if (dividerGoldSprite == null)
                dividerGoldSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Divider_Gold.png");
            if (slotFrameSprite == null)
                slotFrameSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Slot_Frame.png");
            if (buttonNormalSprite == null)
                buttonNormalSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Button_Normal.png");
            if (pillBadgeSprite == null)
                pillBadgeSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Pill_Badge.png");
        }

        private void WireListeners()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(CloseMap);
                closeButton.onClick.AddListener(CloseMap);
            }
        }

        /// <summary>
        /// Builds the whole map modal once per controller instance. Any modal left in the scene from an
        /// earlier layout (older scenes carry a baked copy with a white frame and duplicated cards) is
        /// thrown away and replaced, so the map always matches this code.
        /// </summary>
        public void EnsureUIHierarchy()
        {
            if (mapModalPanel != null && zoneNodes.Count > 0)
            {
                return;
            }

            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas == null)
            {
                parentCanvas = FindAnyObjectByType<Canvas>();
            }

            if (parentCanvas == null)
            {
                Debug.LogWarning("[DungeonMapUIController] No Canvas found in scene to mount Expedition Map modal.");
                return;
            }

            LoadThemeSpritesIfMissing();
            RemoveStaleModals(parentCanvas.transform);

            zoneNodes.Clear();
            paths.Clear();
            currentNode = null;

            // 1. Root Modal Panel (fullscreen dark dimmer that also blocks clicks to the world)
            mapModalPanel = new GameObject(ModalName, typeof(RectTransform), typeof(Image));
            mapModalPanel.transform.SetParent(parentCanvas.transform, false);
            RectTransform rootRt = mapModalPanel.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            mapModalPanel.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.45f);

            // 2. Dark/gold frame matching the HUD cards
            GameObject frameObj = new GameObject("Map_Frame_Panel", typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(mapModalPanel.transform, false);
            RectTransform frRt = frameObj.GetComponent<RectTransform>();
            frRt.anchorMin = new Vector2(0.5f, 0.5f);
            frRt.anchorMax = new Vector2(0.5f, 0.5f);
            frRt.sizeDelta = FrameSize;
            frRt.anchoredPosition = FramePosition;
            ApplyPanelLook(frameObj.GetComponent<Image>(), panelDarkSprite, new Color(0.06f, 0.07f, 0.1f, 0.98f), 3f);

            // Solid backing inside the border: the themed panel sprite is see-through in the middle, which let
            // the title menu and HUD text show through the map.
            GameObject backingObj = new GameObject("Map_Frame_Backing", typeof(RectTransform), typeof(Image));
            backingObj.transform.SetParent(frameObj.transform, false);
            RectTransform bkRt = backingObj.GetComponent<RectTransform>();
            bkRt.anchorMin = Vector2.zero;
            bkRt.anchorMax = Vector2.one;
            bkRt.offsetMin = new Vector2(8f, 8f);
            bkRt.offsetMax = new Vector2(-8f, -8f);
            Image bkImg = backingObj.GetComponent<Image>();
            bkImg.color = new Color(0.05f, 0.06f, 0.09f, 1f);
            bkImg.raycastTarget = false;

            BuildHeader(frameObj.transform);

            // 3. The drawn map, with the markers on it
            GameObject artObj = new GameObject("Map_Art", typeof(RectTransform), typeof(Image));
            artObj.transform.SetParent(frameObj.transform, false);
            RectTransform artRt = artObj.GetComponent<RectTransform>();
            artRt.anchorMin = artRt.anchorMax = new Vector2(0.5f, 0.5f);
            artRt.sizeDelta = MapArtSize;
            artRt.anchoredPosition = new Vector2(0f, -4f);
            Image artImg = artObj.GetComponent<Image>();
            artImg.sprite = Resources.Load<Sprite>(MapArtResource);
            artImg.color = artImg.sprite != null ? Color.white : new Color(0.32f, 0.29f, 0.22f, 1f);
            artImg.raycastTarget = false;

            GameObject nodesObj = new GameObject("Zone_Nodes_Container", typeof(RectTransform));
            nodesObj.transform.SetParent(artObj.transform, false);
            RectTransform nodesRt = nodesObj.GetComponent<RectTransform>();
            nodesRt.anchorMin = new Vector2(0.5f, 0.5f);
            nodesRt.anchorMax = new Vector2(0.5f, 0.5f);
            nodesRt.sizeDelta = Vector2.zero;
            nodesRt.anchoredPosition = Vector2.zero;

            GameObject pathsObj = new GameObject("Zone_Paths", typeof(RectTransform));
            pathsObj.transform.SetParent(nodesObj.transform, false);
            RectTransform pathsRt = pathsObj.GetComponent<RectTransform>();
            pathsRt.sizeDelta = Vector2.zero;

            BuildZoneMap(nodesObj.transform, pathsObj.transform);
            pathsObj.SetActive(false); // the roads are drawn on the map art
            BuildPlaceCard(artObj.transform);

            // 4. Legend along the bottom edge
            BuildLegend(frameObj.transform);

            mapModalPanel.SetActive(false);
            WireListeners();
        }

        private void RemoveStaleModals(Transform canvasTr)
        {
            var stale = new List<GameObject>();
            for (int i = 0; i < canvasTr.childCount; i++)
            {
                Transform child = canvasTr.GetChild(i);
                if (child.name == ModalName)
                {
                    stale.Add(child.gameObject);
                }
            }

            if (mapModalPanel != null && !stale.Contains(mapModalPanel))
            {
                stale.Add(mapModalPanel);
            }

            for (int i = 0; i < stale.Count; i++)
            {
                GameObject go = stale[i];
                if (go == null) continue;

                go.SetActive(false);
                go.name = ModalName + "_Stale";
                if (Application.isPlaying)
                {
                    Destroy(go);
                }
                else
                {
                    DestroyImmediate(go);
                }
            }

            mapModalPanel = null;
        }

        private void BuildHeader(Transform frame)
        {
            titleText = CreateText(frame, "Header_Title", "EXPEDITION MAP", 32f, GoldText, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            RectTransform tRt = titleText.rectTransform;
            tRt.anchorMin = tRt.anchorMax = new Vector2(0f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.sizeDelta = new Vector2(330f, 44f);
            tRt.anchoredPosition = new Vector2(24f, -12f);
            titleText.characterSpacing = 3f;

            subtitleText = CreateText(frame, "Header_Subtitle", "You are in:", 20f, new Color(0.93f, 0.90f, 0.85f), FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            RectTransform sRt = subtitleText.rectTransform;
            sRt.anchorMin = sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 1f);
            sRt.sizeDelta = new Vector2(820f, 44f);
            sRt.anchoredPosition = new Vector2(360f, -12f);

            TMP_Text hint = CreateText(frame, "Header_Hint", "M / Esc to close", 16f, new Color(0.75f, 0.73f, 0.68f), FontStyles.Normal, TextAlignmentOptions.MidlineRight);
            RectTransform hRt = hint.rectTransform;
            hRt.anchorMin = hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(1f, 1f);
            hRt.sizeDelta = new Vector2(200f, 44f);
            hRt.anchoredPosition = new Vector2(-76f, -12f);

            GameObject btnObj = new GameObject("Button_Close", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(frame, false);
            RectTransform bRt = btnObj.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(1f, 1f);
            bRt.sizeDelta = new Vector2(40f, 40f);
            bRt.anchoredPosition = new Vector2(-20f, -14f);
            ApplyPanelLook(btnObj.GetComponent<Image>(), slotFrameSprite, new Color(0.25f, 0.18f, 0.08f, 1f), 2f);
            closeButton = btnObj.GetComponent<Button>();

            TMP_Text lbl = CreateText(btnObj.transform, "Label", "X", 22f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(lbl.rectTransform);
        }

        private void BuildZoneMap(Transform nodesRoot, Transform pathsRoot)
        {
            // Card positions follow the real door links between the zone scenes:
            // Village - Forest; Forest - Courtyard; Forest - Library (secret Rogue gate);
            // Courtyard/Library - Great Hall; Great Hall - Tower; Great Hall - Throne Room.
            // Rows are 56px apart so the "YOU ARE HERE" tag fits between a card and the one above it.
            Vector2 throne = ArtToLocal(MapPoint(KeyCrownHall));
            Vector2 hall = ArtToLocal(MapPoint(KeyHall));
            Vector2 tower = ArtToLocal(MapPoint(KeyTower));
            Vector2 library = ArtToLocal(MapPoint(KeyLibrary));
            Vector2 courtyard = ArtToLocal(MapPoint(KeyCourtyard));
            Vector2 forest = ArtToLocal(MapPoint(KeyForest));
            Vector2 village = ArtToLocal(MapPoint(KeyVillage));

            CreatePath(pathsRoot, KeyVillage, village, KeyForest, forest, false);
            CreatePath(pathsRoot, KeyForest, forest, KeyCourtyard, courtyard, false);
            CreatePath(pathsRoot, KeyForest, forest, KeyLibrary, library, true);
            CreatePath(pathsRoot, KeyCourtyard, courtyard, KeyHall, hall, false);
            CreatePath(pathsRoot, KeyLibrary, library, KeyHall, hall, false);
            CreatePath(pathsRoot, KeyHall, hall, KeyTower, tower, false);
            CreatePath(pathsRoot, KeyHall, hall, KeyCrownHall, throne, false);

            // Secret route tag just right of the dashed Forest-Library line, clear of the village's
            // "YOU ARE HERE" tag and of the line itself
            GameObject secretObj = new GameObject("Secret_Route_Indicator", typeof(RectTransform), typeof(Image));
            secretObj.transform.SetParent(pathsRoot, false);
            RectTransform secRt = secretObj.GetComponent<RectTransform>();
            secRt.sizeDelta = new Vector2(170f, 32f);
            secRt.anchoredPosition = ArtToLocal(new Vector2(585f, 221f));
            secretObj.SetActive(false); // the Hidden Trail is drawn and named on the map art
            Image secImg = secretObj.GetComponent<Image>();
            ApplyPanelLook(secImg, pillBadgeSprite, new Color(0.04f, 0.12f, 0.2f, 0.95f), 0f);
            secImg.color = new Color(0.1f, 0.35f, 0.55f, 1f);
            secImg.raycastTarget = false;
            TMP_Text secText = CreateText(secretObj.transform, "Label", "HIDDEN TRAIL", 16f, new Color(0.75f, 0.93f, 1f), FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(secText.rectTransform);

            CreateNode(nodesRoot, KeyVillage, "OAKHAVEN VILLAGE",
                "Baldur's forge, The Foaming Tankard and the wine cellar.", village);
            CreateNode(nodesRoot, KeyForest, "WHISPERING WOODS",
                "The road to the castle. A locked gate only a Rogue can open.", forest);
            CreateNode(nodesRoot, KeyCourtyard, "CASTLE COURTYARD",
                "Wing 1. The Cursed Commander guards the way into the castle.", courtyard);
            CreateNode(nodesRoot, KeyLibrary, "GRAND ARCHIVES",
                "Wing 2. The Shadow Witch haunts the library.", library);
            CreateNode(nodesRoot, KeyHall, "THE GREAT HALL",
                "Runestone Shrine to rest and save, and Pip the Peddler.", hall);
            CreateNode(nodesRoot, KeyTower, "TREASURE TOWER",
                "Rune pillar challenge: Othelia's ring and a +15 Max HP elixir.", tower);
            CreateNode(nodesRoot, KeyCrownHall, "THE THRONE ROOM",
                "Wing 3. The Gargoyle King waits behind sealed doors.", throne);

            // A Rose for Vargrave: the art has no marsh, so these markers carry their own name tags
            Vector2 gate = ArtToLocal(MapPoint(KeyMarshGate));
            Vector2 marsh = ArtToLocal(MapPoint(KeyMarsh));
            Vector2 manor = ArtToLocal(MapPoint(KeyManor));
            Vector2 elowen = ArtToLocal(MapPoint(KeyElowen));
            Vector2 skull = ArtToLocal(MapPoint(KeySkull));
            Vector2 undercroft = ArtToLocal(MapPoint(KeyUndercroft));
            CreatePath(pathsRoot, KeyForest, gate, KeyMarsh, marsh, false);
            CreatePath(pathsRoot, KeyMarsh, marsh, KeyManor, manor, false);
            CreatePath(pathsRoot, KeyMarsh, marsh, KeyElowen, elowen, false);
            CreatePath(pathsRoot, KeyMarsh, marsh, KeySkull, skull, false);
            CreatePath(pathsRoot, KeySkull, skull, KeyUndercroft, undercroft, false);
            CreatePath(pathsRoot, KeyUndercroft, undercroft, KeyManor, manor, true);
            CreatePlaceTag(nodesRoot, "Marsh Gate", gate + new Vector2(0f, -26f), 120f);
            CreateNode(nodesRoot, KeyMarsh, CastleOfTheD20.World.VargraveZones.SwampName.ToUpperInvariant(),
                "West of the woods, through the gate in the old wall. Granny Bramble's hut and the ferry.", marsh);
            CreateNode(nodesRoot, KeyManor, CastleOfTheD20.World.VargraveZones.ManorName.ToUpperInvariant(),
                "Lord Casimir's house across the water. Reached by the marsh ferry.", manor);
            CreateNode(nodesRoot, KeyElowen, CastleOfTheD20.World.VargraveZones.TowerName.ToUpperInvariant(),
                "The old alchemist's tower, east path of the marsh.", elowen);
            CreateNode(nodesRoot, KeySkull, CastleOfTheD20.World.VargraveZones.SkullName.ToUpperInvariant(),
                "The giant skull in the deep fen: tomb of House Vargrave.", skull);
            CreateNode(nodesRoot, KeyUndercroft, CastleOfTheD20.World.VargraveZones.UndercroftName.ToUpperInvariant(),
                "The old Vargrave castle under the skull, lair of the Hollow Harvest.", undercroft);
            foreach (string key in new[] { KeyMarsh, KeyManor, KeyElowen, KeySkull, KeyUndercroft })
            {
                string tag = GetZoneDisplayName(CastleOfTheD20.World.VargraveZones.LocationForMapKey(key));
                CreatePlaceTag(nodesRoot, tag, ArtToLocal(MapPoint(key)) + new Vector2(0f, -38f), 140f);
            }

            // Map expansion (2026-12-03): Elderwood north of the woods, the mine beyond it, the grotto on the marsh's
            // south shore. The art does not name them, so each marker carries its own tag.
            Vector2 elderwood = ArtToLocal(MapPoint(KeyElderwood));
            Vector2 mine = ArtToLocal(MapPoint(KeyMine));
            Vector2 grotto = ArtToLocal(MapPoint(KeyGrotto));
            CreatePath(pathsRoot, KeyForest, forest, KeyElderwood, elderwood, false);
            CreatePath(pathsRoot, KeyElderwood, elderwood, KeyMine, mine, false);
            CreatePath(pathsRoot, KeyMarsh, marsh, KeyGrotto, grotto, false);
            CreateNode(nodesRoot, KeyElderwood, CastleOfTheD20.World.MapExpansionZones.ElderwoodName.ToUpperInvariant(),
                "The old forest north of the woods: a white hart's trail and a glade of singing stones.", elderwood);
            CreateNode(nodesRoot, KeyMine, CastleOfTheD20.World.MapExpansionZones.MineName.ToUpperInvariant(),
                "Baldur's old ore shaft in the hills beyond Elderwood, sealed by a rockfall.", mine);
            CreateNode(nodesRoot, KeyGrotto, CastleOfTheD20.World.MapExpansionZones.GrottoName.ToUpperInvariant(),
                "A sea cave in the cliff on the marsh's south shore. An old cannon still guards it.", grotto);
            CreatePlaceTag(nodesRoot, CastleOfTheD20.World.MapExpansionZones.ElderwoodName, elderwood + new Vector2(0f, -38f), 140f);
            CreatePlaceTag(nodesRoot, CastleOfTheD20.World.MapExpansionZones.MineName, mine + new Vector2(0f, -38f), 140f);
            CreatePlaceTag(nodesRoot, CastleOfTheD20.World.MapExpansionZones.GrottoName, grotto + new Vector2(0f, -38f), 150f);
        }

        /// <summary>A small parchment name tag on the map, for places the drawn art does not name.</summary>
        private void CreatePlaceTag(Transform parent, string text, Vector2 pos, float width)
        {
            GameObject tag = new GameObject("Tag_" + text, typeof(RectTransform), typeof(Image));
            tag.transform.SetParent(parent, false);
            RectTransform rt = tag.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 26f);
            rt.anchoredPosition = pos;
            Image img = tag.GetComponent<Image>();
            img.sprite = HudShapes.RoundedSquare;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.93f, 0.87f, 0.7f, 0.95f);
            img.raycastTarget = false;
            TMP_Text label = CreateText(tag.transform, "Label", text, 14f, new Color(0.2f, 0.13f, 0.06f), FontStyles.Bold | FontStyles.SmallCaps, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void CreatePath(Transform parent, string fromKey, Vector2 from, string toKey, Vector2 to, bool dashed)
        {
            var path = new PathUI { FromKey = fromKey, ToKey = toKey, IsSecret = dashed };

            Vector2 delta = to - from;
            float length = delta.magnitude;
            Vector2 dir = delta / length;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            float thickness = dashed ? 6f : 8f;

            if (!dashed)
            {
                path.Segments.Add(CreateLineSegment(parent, $"Path_{fromKey}_{toKey}", (from + to) * 0.5f, length, thickness, angle));
            }
            else
            {
                const float dash = 22f;
                const float gap = 14f;
                int index = 0;
                for (float d = 0f; d < length; d += dash + gap)
                {
                    float segLen = Mathf.Min(dash, length - d);
                    Vector2 center = from + dir * (d + segLen * 0.5f);
                    path.Segments.Add(CreateLineSegment(parent, $"Path_{fromKey}_{toKey}_{index++}", center, segLen, thickness, angle));
                }
            }

            paths.Add(path);
        }

        private Image CreateLineSegment(Transform parent, string name, Vector2 center, float length, float thickness, float angle)
        {
            GameObject seg = new GameObject(name, typeof(RectTransform), typeof(Image));
            seg.transform.SetParent(parent, false);
            RectTransform rt = seg.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(length, thickness);
            rt.anchoredPosition = center;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            Image img = seg.GetComponent<Image>();
            img.color = PathOpen;
            img.raycastTarget = false;
            return img;
        }

        private void CreateNode(Transform parent, string key, string name, string desc, Vector2 pos)
        {
            // Pulsing gold ring behind the current zone's marker
            GameObject glowObj = new GameObject($"Glow_{key}", typeof(RectTransform), typeof(Image));
            glowObj.transform.SetParent(parent, false);
            RectTransform gRt = glowObj.GetComponent<RectTransform>();
            gRt.anchoredPosition = pos;
            gRt.sizeDelta = MarkerSize + new Vector2(22f, 22f);
            Image glow = glowObj.GetComponent<Image>();
            glow.sprite = HudShapes.Disc;
            glow.color = HereGold;
            glow.raycastTarget = false;
            glowObj.SetActive(false);

            // The marker: a round pin, clickable to read about the place
            GameObject nodeObj = new GameObject($"Node_{key}", typeof(RectTransform), typeof(Image), typeof(Button));
            nodeObj.transform.SetParent(parent, false);
            RectTransform nRt = nodeObj.GetComponent<RectTransform>();
            nRt.anchoredPosition = pos;
            nRt.sizeDelta = MarkerSize;
            Image bg = nodeObj.GetComponent<Image>();
            bg.sprite = HudShapes.Disc;
            bg.color = Color.white;
            bg.raycastTarget = true;
            Button pick = nodeObj.GetComponent<Button>();
            pick.targetGraphic = bg;
            string pickedKey = key;
            pick.onClick.AddListener(() => SelectPlace(pickedKey));

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(nodeObj.transform, false);
            RectTransform fRt = fillObj.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(5f, 5f);
            fRt.offsetMax = new Vector2(-5f, -5f);
            Image fill = fillObj.GetComponent<Image>();
            fill.sprite = HudShapes.Disc;
            fill.color = CardFillNormal;
            fill.raycastTarget = false;

            // Name and description go to the place card; the art already names each place
            TMP_Text title = CreateText(nodeObj.transform, "Title", name, 25f, GoldText, FontStyles.Bold, TextAlignmentOptions.Left);
            title.gameObject.SetActive(false);
            TMP_Text dText = CreateText(nodeObj.transform, "Description", desc, 17f, new Color(0.86f, 0.87f, 0.9f), FontStyles.Normal, TextAlignmentOptions.Left);
            dText.gameObject.SetActive(false);

            // The state ("BOSS: SHADOW WITCH") is read on the place card; the marker's colour shows it on the map
            TMP_Text status = CreateText(nodeObj.transform, "StatusBadge", "UNEXPLORED", 14f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            status.gameObject.SetActive(false);
            status.textWrappingMode = TextWrappingModes.NoWrap;
            status.enableAutoSizing = true;
            status.fontSizeMin = 10f;
            status.fontSizeMax = 14f;

            // "YOU ARE HERE" tag just above the marker
            GameObject pinObj = new GameObject("Pin", typeof(RectTransform), typeof(Image));
            pinObj.transform.SetParent(nodeObj.transform, false);
            RectTransform pRt = pinObj.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 1f);
            pRt.anchorMax = new Vector2(0.5f, 1f);
            pRt.sizeDelta = new Vector2(220f, 30f);
            pRt.anchoredPosition = PinOffset;
            Image pinImg = pinObj.GetComponent<Image>();
            pinImg.sprite = HudShapes.RoundedSquare;
            pinImg.type = Image.Type.Sliced;
            pinImg.color = HereGold;
            pinImg.raycastTarget = false;

            TMP_Text pinText = CreateText(pinObj.transform, "Label", "YOU ARE HERE", 17f, new Color(0.14f, 0.08f, 0.01f), FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(pinText.rectTransform);
            pinText.textWrappingMode = TextWrappingModes.NoWrap;
            pinObj.SetActive(false);

            zoneNodes.Add(new ZoneNodeUI
            {
                ZoneKey = key,
                DisplayName = name,
                ContainerRect = nRt,
                BackgroundImage = bg,
                FillImage = fill,
                GlowImage = glow,
                TitleLabel = title,
                StatusBadge = status,
                DescLabel = dText,
                LocationPin = pinObj,
                LocationPinLabel = pinText,
                IsUnlocked = true
            });
        }

        private bool mapPausedExploration;
        private RectTransform placeCard;
        private TMP_Text placeTitle;
        private TMP_Text placeBody;
        private Image placePortrait;
        private string selectedPlace;

        /// <summary>The place whose card is showing (the current zone until a marker is clicked).</summary>
        public string SelectedPlaceKey => selectedPlace;

        /// <summary>The "SELECTED PLACE" card in the map's top-left corner.</summary>
        private void BuildPlaceCard(Transform art)
        {
            GameObject card = new GameObject("Selected_Place_Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(art, false);
            placeCard = card.GetComponent<RectTransform>();
            placeCard.anchorMin = placeCard.anchorMax = new Vector2(0f, 1f);
            placeCard.pivot = new Vector2(0f, 1f);
            placeCard.anchoredPosition = new Vector2(16f, -16f);
            placeCard.sizeDelta = new Vector2(430f, 156f);
            ApplyPanelLook(card.GetComponent<Image>(), panelDarkSprite, new Color(0.06f, 0.07f, 0.1f, 0.97f), 2f);
            card.GetComponent<Image>().raycastTarget = false;

            GameObject faceObj = new GameObject("Place_Portrait", typeof(RectTransform), typeof(Image));
            faceObj.transform.SetParent(card.transform, false);
            RectTransform faceRt = faceObj.GetComponent<RectTransform>();
            faceRt.anchorMin = faceRt.anchorMax = new Vector2(0f, 0.5f);
            faceRt.pivot = new Vector2(0f, 0.5f);
            faceRt.anchoredPosition = new Vector2(14f, 0f);
            faceRt.sizeDelta = new Vector2(110f, 110f);
            placePortrait = faceObj.GetComponent<Image>();
            placePortrait.preserveAspect = true;
            placePortrait.raycastTarget = false;

            TMP_Text kicker = CreateText(card.transform, "Place_Kicker", "SELECTED PLACE", 13f, new Color(0.75f, 0.73f, 0.68f), FontStyles.Bold, TextAlignmentOptions.TopLeft);
            kicker.characterSpacing = 2f;
            RectTransform kRt = kicker.rectTransform;
            kRt.anchorMin = kRt.anchorMax = new Vector2(0f, 1f);
            kRt.pivot = new Vector2(0f, 1f);
            kRt.anchoredPosition = new Vector2(138f, -14f);
            kRt.sizeDelta = new Vector2(280f, 20f);

            placeTitle = CreateText(card.transform, "Place_Title", string.Empty, 22f, GoldText, FontStyles.Bold, TextAlignmentOptions.TopLeft);
            RectTransform tRt = placeTitle.rectTransform;
            tRt.anchorMin = tRt.anchorMax = new Vector2(0f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(138f, -34f);
            tRt.sizeDelta = new Vector2(280f, 30f);

            placeBody = CreateText(card.transform, "Place_Body", string.Empty, 15f, new Color(0.9f, 0.88f, 0.83f), FontStyles.Normal, TextAlignmentOptions.TopLeft);
            placeBody.textWrappingMode = TextWrappingModes.Normal;
            placeBody.richText = true;
            RectTransform bRt = placeBody.rectTransform;
            bRt.anchorMin = bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(138f, -66f);
            bRt.sizeDelta = new Vector2(280f, 84f);
        }

        /// <summary>Shows a place on the card (clicking its marker).</summary>
        public void SelectPlace(string key)
        {
            selectedPlace = key;
            ZoneNodeUI node = null;
            for (int i = 0; i < zoneNodes.Count; i++) if (zoneNodes[i].ZoneKey == key) node = zoneNodes[i];
            if (node == null || placeCard == null) return;
            placeTitle.text = node.DisplayName;
            placeBody.text = (node.DescLabel != null ? node.DescLabel.text : string.Empty) + "\n" + (node.StatusBadge != null ? node.StatusBadge.text : string.Empty);
            placePortrait.sprite = PlacePortrait(key);
            placePortrait.enabled = placePortrait.sprite != null;
            placeTitle.rectTransform.anchoredPosition = new Vector2(placePortrait.enabled ? 138f : 20f, -34f);
            placeBody.rectTransform.anchoredPosition = new Vector2(placePortrait.enabled ? 138f : 20f, -66f);
            ((RectTransform)placeTitle.transform.parent.Find("Place_Kicker")).anchoredPosition = new Vector2(placePortrait.enabled ? 138f : 20f, -14f);
        }

        /// <summary>The face of who waits at a place (the bosses and Pip), or null.</summary>
        private static Sprite PlacePortrait(string key)
        {
            switch (key)
            {
                case KeyCourtyard: return CastleOfTheD20.Dialogue.DialoguePortraits.For("Commander");
                case KeyLibrary: return CastleOfTheD20.Dialogue.DialoguePortraits.For("Witch");
                case KeyCrownHall: return CastleOfTheD20.Dialogue.DialoguePortraits.For("Gargoyle King");
                case KeyHall: return CastleOfTheD20.Dialogue.DialoguePortraits.For("Pip");
                case KeyVillage: return CastleOfTheD20.Dialogue.DialoguePortraits.For("Baldur");
                default: return null;
            }
        }

        private void BuildLegend(Transform frame)
        {
            GameObject legObj = new GameObject("Legend_Bar", typeof(RectTransform));
            legObj.transform.SetParent(frame, false);
            RectTransform lRt = legObj.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0.5f, 0f);
            lRt.anchorMax = new Vector2(0.5f, 0f);
            lRt.sizeDelta = new Vector2(1400f, 36f);
            lRt.anchoredPosition = new Vector2(0f, 24f);

            CreateLegendItem(legObj.transform, -525f, HereGold, "You are here");
            CreateLegendItem(legObj.transform, -175f, new Color(0.43f, 0.9f, 0.56f), "Cleared");
            CreateLegendItem(legObj.transform, 175f, new Color(1f, 0.45f, 0.45f), "Boss fight");
            CreateLegendItem(legObj.transform, 525f, PathSecret, "Hidden Trail (Rogue)");
        }

        private void CreateLegendItem(Transform parent, float x, Color color, string label)
        {
            GameObject swatch = new GameObject($"Legend_Swatch_{label}", typeof(RectTransform), typeof(Image));
            swatch.transform.SetParent(parent, false);
            RectTransform sRt = swatch.GetComponent<RectTransform>();
            sRt.sizeDelta = new Vector2(24f, 24f);
            sRt.anchoredPosition = new Vector2(x - 120f, 0f);
            Image sImg = swatch.GetComponent<Image>();
            sImg.sprite = HudShapes.Disc;
            sImg.color = color;
            sImg.raycastTarget = false;

            TMP_Text text = CreateText(parent, $"Legend_{label}", label, 18f, new Color(0.9f, 0.88f, 0.83f), FontStyles.Normal, TextAlignmentOptions.Left);
            RectTransform tRt = text.rectTransform;
            tRt.sizeDelta = new Vector2(230f, 36f);
            tRt.anchoredPosition = new Vector2(x + 13f, 0f);
        }

        private static TMP_Text CreateText(Transform parent, string name, string content, float size, Color color, FontStyles style, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TMP_Text text = obj.GetComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = align;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetBand(RectTransform rt, float yMin, float yMax)
        {
            rt.anchorMin = new Vector2(0f, yMin);
            rt.anchorMax = new Vector2(1f, yMax);
            rt.offsetMin = new Vector2(18f, 0f);
            rt.offsetMax = new Vector2(-18f, 0f);
        }

        /// <summary>
        /// Uses the themed sliced sprite when available; otherwise a solid dark fill with a gold outline so
        /// the panel never renders as a plain white box.
        /// </summary>
        private static void ApplyPanelLook(Image img, Sprite sprite, Color fallbackColor, float fallbackOutline)
        {
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.sprite = null;
                img.color = fallbackColor;
                if (fallbackOutline > 0f)
                {
                    Outline outline = img.gameObject.AddComponent<Outline>();
                    outline.effectColor = new Color(0.85f, 0.66f, 0.3f, 1f);
                    outline.effectDistance = new Vector2(fallbackOutline, -fallbackOutline);
                }
            }
        }

        private void PlaySound(SFXClipType clipType)
        {
            if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(clipType);
            }
        }

        #endregion
    }
}
