using System.Collections.Generic;
using System.Linq;
using Model;
using TMPro;
using UI;
using UI.Builder;
using UI.Tooltips;
using UI.Windows;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HotBar
{
    // The HotBar button, first in the game's top-right row of buttons (Company, Roster, Switch
    // List...), and the list it drops down. The button is a copy of one of the game's own icon
    // buttons, so it looks and fades like them; the list is built with the game's UI builder.
    internal sealed class HotBarButton : MonoBehaviour
    {
        private const float ListWidth = 240f;
        private const float Gap = 4f;
        private const float TabPad = 1f;
        // Space kept between the list and the edges of the screen.
        private const float Margin = 8f;

        private static HotBarButton _driver;
        private static bool _worldLoaded;
        private static Sprite _icon;

        private TopRightArea _area;
        private RectTransform _button;
        private RectTransform _blocker;
        private RectTransform _list;
        private HotBarFrame _frame;
        private UIPanel _panel;
        private Vector3 _lastBtnCorner0;
        private Vector3 _lastBtnCorner2;
        private float _nextAttach;

        public static void Install()
        {
            if (_driver != null)
                return;
            var go = new GameObject("HotBar");
            DontDestroyOnLoad(go);
            _driver = go.AddComponent<HotBarButton>();
            Shortcuts.Changed += () =>
            {
                if (_driver != null && _driver.IsOpen)
                    _driver.BuildList();
            };
        }

        public static void Remove()
        {
            if (_driver == null)
                return;
            _driver.Detach();
            Destroy(_driver.gameObject);
            _driver = null;
        }

        public static void WorldLoaded(bool loaded)
        {
            _worldLoaded = loaded;
            if (!loaded && _driver != null)
                _driver.Detach();
        }

        private bool IsOpen => _list != null && _list.gameObject.activeSelf;

        private void Update()
        {
            // The top-right area belongs to the map's scene: find it once it's there, again after a reload.
            if (_button == null && _worldLoaded && Time.unscaledTime >= _nextAttach)
            {
                _nextAttach = Time.unscaledTime + 1f;
                Attach();
            }
        }

        private void LateUpdate()
        {
            // Keep the list and its tab outline locked to the button if the top-right bar shifts.
            if (!IsOpen || _button == null || _list == null)
                return;
            var corners = new Vector3[4];
            _button.GetWorldCorners(corners);
            if ((corners[0] - _lastBtnCorner0).sqrMagnitude > 0.01f
                || (corners[2] - _lastBtnCorner2).sqrMagnitude > 0.01f)
                PlaceList();
        }

        private void Attach()
        {
            _area = FindAnyObjectByType<TopRightArea>();
            if (_area == null)
                return;
            // The row's icon buttons: ones without a text label (the balance and clock have one).
            // The Switch List button marks the row, as other mods (Anticipation) add to it too.
            List<Button> icons = _area.GetComponentsInChildren<Button>(false)
                .Where(b => b.GetComponentInChildren<TMP_Text>(true) == null && b.GetComponentsInChildren<Image>(true).Length > 0)
                .ToList();
            Button marker = icons.FirstOrDefault(b => b.onClick.GetPersistentEventCount() > 0
                && b.onClick.GetPersistentMethodName(0) == nameof(TopRightArea.ClickedSwitchList)) ?? icons.FirstOrDefault();
            if (marker == null)
                return;
            Transform row = marker.transform.parent;
            // The leftmost icon button in that row: HotBar goes in front of it.
            Button template = icons.Where(b => b.transform.parent == row).OrderBy(b => b.transform.GetSiblingIndex()).First();

            GameObject go = Instantiate(template.gameObject, row, false);
            go.name = "HotBar Button";
            go.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
            _button = (RectTransform)go.transform;

            Button button = go.GetComponent<Button>();
            // A fresh event: the copy still calls whatever the original's button did.
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Toggle);
            foreach (UITooltipProvider t in go.GetComponentsInChildren<UITooltipProvider>(true))
                Destroy(t);
            go.AddComponent<UITooltipProvider>().TooltipInfo = new TooltipInfo("HotBar", "Shortcuts to your cars and engines. Add one with Add Shortcut on a car's Car tab.");

            // The icon is the last image in the button (the first may be its background).
            Image[] images = go.GetComponentsInChildren<Image>(true);
            Image icon = images[images.Length - 1];
            icon.sprite = Icon;
            icon.overrideSprite = null;
            icon.preserveAspect = true;

            ModEntry.Log?.Info("HotBar: added the HotBar button to the top-right buttons.");
        }

        private void Detach()
        {
            Close();
            if (_list != null)
                Destroy(_list.gameObject);
            if (_blocker != null)
                Destroy(_blocker.gameObject);
            if (_button != null)
                Destroy(_button.gameObject);
            _list = _blocker = _button = null;
            _frame = null;
            _area = null;
        }

        private void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open();
        }

        private void Open()
        {
            if (_button == null)
                return;
            Canvas canvas = _button.GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null)
                return;
            if (_list == null)
                MakeList(canvas);
            _blocker.gameObject.SetActive(true);
            _list.gameObject.SetActive(true);
            _blocker.SetAsLastSibling();
            _list.SetAsLastSibling();
            BuildList();
            PlaceList();
            // Keep the row showing while the list is down.
            _area.OnHover(true);
        }

        private void Close()
        {
            if (!IsOpen)
                return;
            _panel?.Dispose();
            _panel = null;
            _list.gameObject.SetActive(false);
            _blocker.gameObject.SetActive(false);
            if (_area != null)
                _area.OnHover(false);
        }

        private void MakeList(Canvas canvas)
        {
            // A clear sheet over the whole screen behind the list: a click anywhere else closes it.
            var blocker = new GameObject("HotBar Blocker", typeof(RectTransform), typeof(Image));
            _blocker = (RectTransform)blocker.transform;
            _blocker.SetParent(canvas.transform, false);
            _blocker.anchorMin = Vector2.zero;
            _blocker.anchorMax = Vector2.one;
            _blocker.offsetMin = _blocker.offsetMax = Vector2.zero;
            blocker.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            blocker.AddComponent<ClickCatcher>().Clicked = Close;

            var list = new GameObject("HotBar List", typeof(RectTransform), typeof(HotBarFrame));
            _list = (RectTransform)list.transform;
            _frame = list.GetComponent<HotBarFrame>();
            _list.SetParent(canvas.transform, false);
            _list.anchorMin = _list.anchorMax = new Vector2(0.5f, 0.5f);
            _list.pivot = new Vector2(0f, 1f);
            _list.sizeDelta = new Vector2(ListWidth, 40f);
            var layout = list.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 4f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            list.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _blocker.gameObject.SetActive(false);
            _list.gameObject.SetActive(false);
        }

        private void BuildList()
        {
            WindowManager manager = WindowManager.Shared;
            if (manager == null || _list == null)
                return;
            _panel?.Dispose();
            _panel = UIPanel.Create(_list, manager.builderAssets, builder =>
            {
                List<Shortcut> list = Shortcuts.Current;
                if (list.Count == 0)
                    builder.AddLabel("<size=85%>No shortcuts yet. Select a car/loco and press <b>Add Shortcut</b> on its Car tab.</size>");
                foreach (Shortcut s in list)
                {
                    Shortcut shortcut = s;
                    Where where = Shortcuts.Locate(s, out Car car);
                    builder.AddButton(Shortcuts.Escape(s.label), () =>
                    {
                        Close();
                        Shortcuts.JumpTo(shortcut);
                    }).Disable(where != Where.OnMap).Tooltip(Shortcuts.Escape(s.label),
                        where == Where.OnMap ? "Jump the camera to " + car.DisplayName + " and follow it." : Shortcuts.Absence(where));
                }
                builder.Spacer(4f);
                builder.AddButton("Edit List", () =>
                {
                    Close();
                    EditListWindow.Open();
                });
            });
            LayoutRebuilder.ForceRebuildLayoutImmediate(_list);
        }

        // The list's top left corner under the button's bottom left, kept on screen.
        private void PlaceList()
        {
            var corners = new Vector3[4];
            _button.GetWorldCorners(corners);
            _lastBtnCorner0 = corners[0];
            _lastBtnCorner2 = corners[2];
            var canvasRect = (RectTransform)_list.parent;
            Canvas canvas = canvasRect.GetComponent<Canvas>();
            Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[0]) - new Vector2(TabPad * scale, Gap * scale);
            screen.x = Mathf.Min(screen.x, Screen.width - (ListWidth + Margin) * scale);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, cam, out Vector2 local))
                _list.localPosition = new Vector3(local.x, local.y, 0f);
            UpdateFrame(corners, canvasRect);
        }

        private void UpdateFrame(Vector3[] btnCorners, RectTransform canvasRect)
        {
            if (_frame == null)
                return;
            Vector3 topLeft = _list.InverseTransformPoint(btnCorners[1]);
            Vector3 topRight = _list.InverseTransformPoint(btnCorners[2]);
            var canvasCorners = new Vector3[4];
            canvasRect.GetWorldCorners(canvasCorners);
            float canvasTop = _list.InverseTransformPoint(canvasCorners[1]).y;
            float tabL = topLeft.x - TabPad;
            float tabR = topRight.x + TabPad;
            float tabT = Mathf.Min(topLeft.y + TabPad, canvasTop - 0.5f);
            _frame.SetTab(tabL, tabR, tabT);
        }

        // A rounded square with an arrow pointing down to the left, drawn once in the cream of
        // the game's own icons (their colour is in their pictures, not the button's tint).
        private static Sprite Icon
        {
            get
            {
                if (_icon != null)
                    return _icon;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                        px[y * n + x] = new Color32(208, 201, 188, (byte)(Coverage(x + 0.5f, y + 0.5f) * 255f));
                }
                tex.SetPixels32(px);
                tex.Apply();
                _icon = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                _icon.name = "HotBar Icon";
                return _icon;
            }
        }

        // How much of the pixel at (x, y) (y up) the icon covers.
        private static float Coverage(float x, float y)
        {
            // Outline of a rounded square: centre 32, half size 22.5, corner radius 7.5, ~2.6 thick.
            float qx = Mathf.Abs(x - 32f) - 15f, qy = Mathf.Abs(y - 32f) - 15f;
            float box = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - 7.5f;
            float a = Mathf.Clamp01(1.8f - Mathf.Abs(box));
            // Shaft from the upper right toward the lower left, matching the outline weight.
            a = Mathf.Max(a, Mathf.Clamp01(1.8f - Segment(new Vector2(x, y), new Vector2(43f, 43f), new Vector2(28f, 28f))));
            // Head: a compact triangle with its tip at (21, 21), 12.5 px along the diagonal, 13 px across.
            Vector2 p = new Vector2(x - 21f, y - 21f);
            float along = (p.x + p.y) / Mathf.Sqrt(2f);
            float across = Mathf.Abs(p.y - p.x) / Mathf.Sqrt(2f);
            const float length = 12.5f;
            float inside = Mathf.Min(along, Mathf.Min(length - along, along / length * 6.5f - across));
            return Mathf.Max(a, Mathf.Clamp01(inside + 0.5f));
        }

        private static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - t * ab).magnitude;
        }

        private sealed class ClickCatcher : MonoBehaviour, IPointerClickHandler
        {
            public System.Action Clicked;

            public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
        }
    }
}
