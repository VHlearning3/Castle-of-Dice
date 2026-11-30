using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The full combat log (A+C HUD, Vili 2026-10-17): a side panel on the right edge, opened and closed with [L]
    /// or the LOG button, in a fight or after it. It shows the lines <see cref="CombatUIController.LogCombatMessage"/>
    /// writes (turns, attack rolls, damage, loot), newest at the bottom, filtered All / Rolls / Damage.
    /// During the fight only the last three lines show above the action bar (<see cref="CombatHud"/>).
    /// </summary>
    public class CombatLogPanel : MonoBehaviour
    {
        public const string PanelName = "Combat_Log_Panel";
        public const KeyCode LogKey = KeyCode.L;

        /// <summary>Width of the side panels (log, bag in a fight, hero sheet).</summary>
        public const float PanelWidth = 460f;
        public const float RightMargin = 24f;
        public const float TopMargin = 18f;

        /// <summary>The bottom of the side panels: clear of the actions pocket right of the bar.</summary>
        public const float BottomMargin = 170f;

        public enum Filter { All, Rolls, Damage }

        private static CombatLogPanel instance;

        private TMP_Text logText;
        private CanvasGroup group;
        private Filter filter = Filter.All;
        private readonly Image[] filterBacks = new Image[3];
        private string shownLast;
        private int shownCount = -1;
        private Filter shownFilter;
        private int closedFrame = -1;
        private bool built;
        private readonly StringBuilder sb = new StringBuilder(2048);

        public TMP_Text LogText => logText;
        public bool IsShown => group != null && group.alpha > 0.01f;

        /// <summary>Whether the log panel is open.</summary>
        public static bool IsOpen => instance != null && instance.IsShown;

        /// <summary>True when Esc belongs to the log this frame (open, or just closed by this key press).</summary>
        public static bool UsesEscape => IsOpen || (instance != null && instance.closedFrame == Time.frameCount);

        /// <summary>The filter in use.</summary>
        public Filter CurrentFilter => filter;

        /// <summary>Finds the panel under <paramref name="canvas"/>, building it the first time.</summary>
        public static CombatLogPanel Ensure(RectTransform canvas, Sprite panelSprite, Sprite dividerSprite)
        {
            if (canvas == null) return null;

            Transform existing = canvas.Find(PanelName);
            GameObject panelObj = existing != null
                ? existing.gameObject
                : new GameObject(PanelName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            panelObj.transform.SetParent(canvas, false);

            CombatLogPanel panel = panelObj.GetComponent<CombatLogPanel>();
            if (panel == null) panel = panelObj.AddComponent<CombatLogPanel>();
            panel.Build(panelSprite, dividerSprite);
            instance = panel;
            return panel;
        }

        /// <summary>Opens or closes the log ([L] and the LOG button).</summary>
        public static void Toggle()
        {
            if (instance == null)
            {
                CombatUIController ui = CombatUIController.Instance;
                if (ui != null) ui.EnsureStyledHierarchy();
            }
            if (instance == null) return;
            instance.SetShown(!instance.IsShown);
        }

        /// <summary>Puts a side panel (log, bag, hero sheet) in the shared spot on the right edge.</summary>
        public static void DockRight(RectTransform rect)
        {
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.offsetMin = new Vector2(-RightMargin - PanelWidth, BottomMargin);
            rect.offsetMax = new Vector2(-RightMargin, -TopMargin);
            rect.localScale = Vector3.one;
        }

        private void Build(Sprite panelSprite, Sprite dividerSprite)
        {
            RectTransform rect = (RectTransform)transform;
            DockRight(rect);

            Image bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            if (panelSprite != null)
            {
                bg.sprite = panelSprite;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(1f, 1f, 1f, 0.96f);
            }
            else
            {
                bg.color = UITheme.PanelSlate;
            }
            bg.raycastTarget = true;

            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();

            // Header
            TMP_Text header = FindOrCreateText(transform, "Combat_Log_Header");
            header.text = "COMBAT LOG";
            header.fontSize = 22f;
            header.fontStyle = FontStyles.Bold;
            header.characterSpacing = 2f;
            header.color = new Color(0.92f, 0.78f, 0.38f, 1f);
            header.alignment = TextAlignmentOptions.MidlineLeft;
            header.raycastTarget = false;
            RectTransform hRect = header.rectTransform;
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0f, 1f);
            hRect.anchoredPosition = new Vector2(20f, -12f);
            hRect.sizeDelta = new Vector2(-90f, 32f);

            TMP_Text key = FindOrCreateText(transform, "Combat_Log_Key");
            key.text = "[L] close";
            key.fontSize = 15f;
            key.color = UITheme.SoftText;
            key.alignment = TextAlignmentOptions.MidlineRight;
            key.raycastTarget = false;
            RectTransform kRect = key.rectTransform;
            kRect.anchorMin = kRect.anchorMax = new Vector2(1f, 1f);
            kRect.pivot = new Vector2(1f, 1f);
            kRect.anchoredPosition = new Vector2(-20f, -14f);
            kRect.sizeDelta = new Vector2(100f, 28f);

            // Filter tabs
            string[] names = { "All", "Rolls", "Damage" };
            for (int i = 0; i < names.Length; i++)
            {
                Filter f = (Filter)i;
                string objectName = "Filter_" + names[i];
                Transform tabTr = transform.Find(objectName);
                GameObject tab = tabTr != null ? tabTr.gameObject : new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                tab.transform.SetParent(transform, false);
                RectTransform tRect = (RectTransform)tab.transform;
                tRect.anchorMin = tRect.anchorMax = new Vector2(0f, 1f);
                tRect.pivot = new Vector2(0f, 1f);
                tRect.anchoredPosition = new Vector2(20f + i * 96f, -50f);
                tRect.sizeDelta = new Vector2(88f, 28f);
                Image back = tab.GetComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                filterBacks[i] = back;
                Button button = tab.GetComponent<Button>();
                button.targetGraphic = back;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => SetFilter(f));
                TMP_Text label = FindOrCreateText(tab.transform, "Label");
                label.text = names[i];
                label.fontSize = 15f;
                label.fontStyle = FontStyles.Bold;
                label.color = UITheme.CreamText;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                RectTransform lRect = label.rectTransform;
                lRect.anchorMin = Vector2.zero;
                lRect.anchorMax = Vector2.one;
                lRect.offsetMin = Vector2.zero;
                lRect.offsetMax = Vector2.zero;
            }

            // Divider
            Transform divTr = transform.Find("Combat_Log_Divider");
            GameObject divObj = divTr != null ? divTr.gameObject : new GameObject("Combat_Log_Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            divObj.transform.SetParent(transform, false);
            RectTransform dRect = (RectTransform)divObj.transform;
            dRect.anchorMin = new Vector2(0f, 1f);
            dRect.anchorMax = new Vector2(1f, 1f);
            dRect.pivot = new Vector2(0.5f, 1f);
            dRect.anchoredPosition = new Vector2(0f, -88f);
            dRect.sizeDelta = new Vector2(-32f, 3f);
            Image dImg = divObj.GetComponent<Image>();
            dImg.raycastTarget = false;
            if (dividerSprite != null)
            {
                dImg.sprite = dividerSprite;
                dImg.type = Image.Type.Sliced;
            }
            else
            {
                dImg.color = new Color(0.92f, 0.78f, 0.38f, 0.6f);
            }

            // Clipped viewport: lines grow upwards from the bottom and the oldest ones slide out of view
            Transform viewTr = transform.Find("Combat_Log_Viewport");
            GameObject viewObj = viewTr != null ? viewTr.gameObject : new GameObject("Combat_Log_Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewObj.transform.SetParent(transform, false);
            RectTransform vRect = (RectTransform)viewObj.transform;
            vRect.anchorMin = Vector2.zero;
            vRect.anchorMax = Vector2.one;
            vRect.pivot = new Vector2(0.5f, 0.5f);
            vRect.offsetMin = new Vector2(20f, 16f);
            vRect.offsetMax = new Vector2(-18f, -98f);

            logText = FindOrCreateText(viewObj.transform, "Combat_Log_Text");
            logText.fontSize = 16f;
            logText.enableAutoSizing = false;
            logText.alignment = TextAlignmentOptions.BottomLeft;
            logText.textWrappingMode = TextWrappingModes.Normal;
            logText.overflowMode = TextOverflowModes.Overflow;
            logText.richText = true;
            logText.color = UITheme.ParchmentText;
            logText.paragraphSpacing = 5f;
            logText.margin = Vector4.zero;
            logText.raycastTarget = false;
            RectTransform tRect2 = logText.rectTransform;
            tRect2.anchorMin = Vector2.zero;
            tRect2.anchorMax = Vector2.one;
            tRect2.pivot = new Vector2(0.5f, 0f);
            tRect2.offsetMin = Vector2.zero;
            tRect2.offsetMax = Vector2.zero;

            // Closed until the player asks for it ([L] or the LOG button)
            if (!built) SetShown(false);
            built = true;
            PaintFilters();
        }

        private static TMP_Text FindOrCreateText(Transform parent, string name)
        {
            Transform tr = parent.Find(name);
            if (tr == null)
            {
                GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                obj.transform.SetParent(parent, false);
                tr = obj.transform;
            }
            return tr.GetComponent<TMP_Text>();
        }

        /// <summary>Shows only the rolls, only the damage, or everything.</summary>
        public void SetFilter(Filter newFilter)
        {
            filter = newFilter;
            PaintFilters();
            Rebuild();
        }

        private void PaintFilters()
        {
            for (int i = 0; i < filterBacks.Length; i++)
            {
                if (filterBacks[i] == null) continue;
                filterBacks[i].color = (int)filter == i ? new Color(0.55f, 0.42f, 0.14f, 1f) : new Color(0.10f, 0.09f, 0.12f, 0.95f);
            }
        }

        /// <summary>Whether a log line belongs under a filter (turn headers always do).</summary>
        public static bool Matches(string line, Filter filter)
        {
            if (filter == Filter.All || string.IsNullOrEmpty(line)) return true;
            if (line.IndexOf("'s turn", System.StringComparison.Ordinal) >= 0) return true;
            if (filter == Filter.Rolls)
            {
                return line.IndexOf(" rolls ", System.StringComparison.Ordinal) >= 0
                    || line.IndexOf(" vs ", System.StringComparison.Ordinal) >= 0
                    || line.IndexOf(" save", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("Natural", System.StringComparison.Ordinal) >= 0;
            }
            return line.IndexOf("damage", System.StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf(" falls", System.StringComparison.Ordinal) >= 0
                || line.IndexOf("heal", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// One colour per kind of line (Vili, 2026-11-30, BG3 style): turns gold, critical hits orange, hits and
        /// damage red, misses grey, healing green, saves blue. Lines that bring their own colours stay as they are.
        /// </summary>
        public static string Colourize(string line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf("<color", System.StringComparison.Ordinal) >= 0) return line;
            string colour = null;
            if (line.IndexOf("'s turn", System.StringComparison.Ordinal) >= 0) return "<color=#F2D37A><b>" + line + "</b></color>";
            if (line.IndexOf("Natural 20", System.StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("critical", System.StringComparison.OrdinalIgnoreCase) >= 0) colour = "#F2A93B";
            else if (line.IndexOf("miss", System.StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("Natural 1", System.StringComparison.OrdinalIgnoreCase) >= 0) colour = "#9A968C";
            else if (line.IndexOf("heal", System.StringComparison.OrdinalIgnoreCase) >= 0) colour = "#7FD47F";
            else if (line.IndexOf("damage", System.StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf(" falls", System.StringComparison.Ordinal) >= 0 || line.IndexOf(" hits", System.StringComparison.Ordinal) >= 0) colour = "#E8806A";
            else if (line.IndexOf(" save", System.StringComparison.OrdinalIgnoreCase) >= 0) colour = "#8FB8E8";
            return colour == null ? line : "<color=" + colour + ">" + line + "</color>";
        }

        private void Rebuild()
        {
            if (logText == null) return;
            CombatUIController ui = CombatUIController.Instance;
            IReadOnlyList<string> history = ui != null ? ui.LogHistory : null;
            sb.Length = 0;
            if (history != null)
            {
                for (int i = 0; i < history.Count; i++)
                {
                    if (!Matches(history[i], filter)) continue;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(Colourize(history[i]));
                }
                shownCount = history.Count;
                shownLast = history.Count > 0 ? history[history.Count - 1] : null;
            }
            if (sb.Length == 0) sb.Append("<color=#8A93A3>Nothing yet. Fights write their rolls and damage here.</color>");
            shownFilter = filter;
            logText.text = sb.ToString();
        }

        private void Update()
        {
            if (GameInput.GetKeyDown(LogKey))
            {
                SetShown(!IsShown);
            }
            else if (IsShown && GameInput.GetKeyDown(KeyCode.Escape))
            {
                SetShown(false);
            }

            if (!IsShown) return;
            CombatUIController ui = CombatUIController.Instance;
            IReadOnlyList<string> history = ui != null ? ui.LogHistory : null;
            int count = history != null ? history.Count : 0;
            string last = count > 0 ? history[count - 1] : null;
            if (count != shownCount || !ReferenceEquals(last, shownLast) || filter != shownFilter) Rebuild();
        }

        private void SetShown(bool shown)
        {
            if (group == null) return;
            if (!shown && group.alpha > 0.01f) closedFrame = Time.frameCount;
            group.alpha = shown ? 1f : 0f;
            group.interactable = shown;
            group.blocksRaycasts = shown;
            if (shown)
            {
                transform.SetAsLastSibling();
                Rebuild();
            }
        }
    }
}
