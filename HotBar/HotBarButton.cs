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
    // The HotBar button, docked under the right end of the game's top-right row of buttons, and
    // the list it drops down. The button is a copy of one of the game's own icon buttons, so it
    // looks and fades like them; the list is built with the game's UI builder.
    internal sealed class HotBarButton : MonoBehaviour
    {
        private const float ListWidth = 240f;
        private const float Gap = 4f;
        // Space kept between the button or list and the right edge of the screen.
        private const float Margin = 8f;

        private static HotBarButton _driver;
        private static bool _worldLoaded;
        private static Sprite _icon;

        private TopRightArea _area;
        private RectTransform _button;
        private RectTransform _blocker;
        private RectTransform _list;
        private UIPanel _panel;
        private float _nextAttach;
        private float _nextPlace;
        private Rect? _bar;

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
            if (_button == null || Time.unscaledTime < _nextPlace)
                return;
            _nextPlace = Time.unscaledTime + 0.25f;
            Place();
        }

        private void Attach()
        {
            _area = FindAnyObjectByType<TopRightArea>();
            if (_area == null)
                return;
            // An icon button: one without a text label (the balance and clock have one).
            Button template = _area.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b => b.GetComponentInChildren<TMP_Text>(true) == null && b.GetComponentsInChildren<Image>(true).Length > 0);
            if (template == null)
                return;

            GameObject go = Instantiate(template.gameObject, _area.transform, false);
            go.name = "HotBar Button";
            _button = (RectTransform)go.transform;
            Vector2 size = ((RectTransform)template.transform).rect.size;
            (go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>()).ignoreLayout = true;
            _button.anchorMin = _button.anchorMax = new Vector2(0.5f, 0.5f);
            _button.pivot = new Vector2(1f, 1f);
            _button.sizeDelta = size;

            Button button = go.GetComponent<Button>();
            // A fresh event: the copy still calls whatever the original's button did.
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Toggle);
            foreach (UITooltipProvider t in go.GetComponentsInChildren<UITooltipProvider>(true))
                Destroy(t);
            go.AddComponent<UITooltipProvider>().TooltipInfo = new TooltipInfo("HotBar", "Shortcuts to your cars and engines. Add one with Add Shortcut on a car's Car tab.");
            go.AddComponent<HoverRelay>().Area = _area;

            // The icon is the last image in the button (the first may be its background).
            Image[] images = go.GetComponentsInChildren<Image>(true);
            Image icon = images[images.Length - 1];
            icon.sprite = Icon;
            icon.overrideSprite = null;
            icon.preserveAspect = true;

            _bar = null;
            Place();
            ModEntry.Log?.Info("HotBar: docked the HotBar button under the top-right buttons.");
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
            _area = null;
            _bar = null;
        }

        // Under the right end of the row, whatever the row holds and however wide it is.
        private void Place()
        {
            Rect? bar = BarRect();
            if (bar.HasValue)
                _bar = bar;
            if (!_bar.HasValue)
                return;
            var parent = (RectTransform)_button.parent;
            Canvas canvas = _button.GetComponentInParent<Canvas>()?.rootCanvas;
            Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            // The row's reported area can run past the screen edge; keep the button on screen.
            var corner = new Vector2(Mathf.Min(_bar.Value.xMax, Screen.width - Margin * scale), _bar.Value.yMin - Gap * scale);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, corner, cam, out Vector2 local))
                _button.localPosition = new Vector3(local.x, local.y, 0f);
            if (IsOpen)
                PlaceList();
        }

        // The screen area the row of buttons covers (screen pixels, origin bottom left), leaving
        // out the HotBar button. The row fades out when not hovered, so this ignores fading.
        private Rect? BarRect()
        {
            Rect? total = null;
            var corners = new Vector3[4];
            foreach (Graphic g in _area.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.isActiveAndEnabled || g.color.a < 0.01f || g.canvas == null || g.transform.IsChildOf(_button))
                    continue;
                Canvas canvas = g.canvas.rootCanvas;
                Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                g.rectTransform.GetWorldCorners(corners);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                // Skip anything empty or as big as the screen (a hover catcher, not a button).
                if (r.width < 1f || r.height < 1f || r.width > Screen.width * 0.9f)
                    continue;
                total = total.HasValue ? Rect.MinMaxRect(Mathf.Min(total.Value.xMin, r.xMin), Mathf.Min(total.Value.yMin, r.yMin),
                    Mathf.Max(total.Value.xMax, r.xMax), Mathf.Max(total.Value.yMax, r.yMax)) : r;
            }
            return total;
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

            var list = new GameObject("HotBar List", typeof(RectTransform), typeof(Image));
            _list = (RectTransform)list.transform;
            _list.SetParent(canvas.transform, false);
            _list.anchorMin = _list.anchorMax = new Vector2(0.5f, 0.5f);
            _list.pivot = new Vector2(1f, 1f);
            _list.sizeDelta = new Vector2(ListWidth, 40f);
            list.GetComponent<Image>().color = new Color(0.11f, 0.105f, 0.095f, 0.96f);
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

        // The list's top right corner under the button's bottom right.
        private void PlaceList()
        {
            var corners = new Vector3[4];
            _button.GetWorldCorners(corners);
            var canvasRect = (RectTransform)_list.parent;
            Canvas canvas = canvasRect.GetComponent<Canvas>();
            Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float scale = canvas != null ? canvas.scaleFactor : 1f;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[3]) - new Vector2(0f, Gap * scale);
            screen.x = Mathf.Min(screen.x, Screen.width - Margin * scale);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, cam, out Vector2 local))
                _list.localPosition = new Vector3(local.x, local.y, 0f);
        }

        // A list of shortcuts: three bars with a dot before each, drawn once.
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
                    {
                        float a = 0f;
                        foreach (float row in new[] { 15f, 32f, 49f })
                        {
                            // Dot.
                            float d = Mathf.Sqrt((x + 0.5f - 12f) * (x + 0.5f - 12f) + (y + 0.5f - row) * (y + 0.5f - row));
                            a = Mathf.Max(a, Mathf.Clamp01(5.5f - d));
                            // Bar with rounded ends, 22 to 56 across, 8 thick.
                            float bx = Mathf.Clamp(x + 0.5f, 26f, 54f);
                            float db = Mathf.Sqrt((x + 0.5f - bx) * (x + 0.5f - bx) + (y + 0.5f - row) * (y + 0.5f - row));
                            a = Mathf.Max(a, Mathf.Clamp01(4.5f - db));
                        }
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                _icon = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                _icon.name = "HotBar Icon";
                return _icon;
            }
        }

        // Tells the row the pointer is over it, so it doesn't fade out under the HotBar button.
        private sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public TopRightArea Area;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (Area != null)
                    Area.OnHover(true);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if ((_driver == null || !_driver.IsOpen) && Area != null)
                    Area.OnHover(false);
            }
        }

        private sealed class ClickCatcher : MonoBehaviour, IPointerClickHandler
        {
            public System.Action Clicked;

            public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
        }
    }
}
