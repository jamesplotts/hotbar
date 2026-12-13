using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HotBar
{
    // Draws the shortcut dropdown's rounded dark body and a single continuous warm border
    // that wraps up around the HotBar top-bar icon (like an active tab) and around the list.
    internal sealed class HotBarFrame : MaskableGraphic
    {
        private const float BodyCornerRadius = 6f;
        private const float TabCornerRadius = 5f;
        private const float InnerCornerRadius = 4f;
        private const float StrokeCore = 1.25f;
        private const float StrokeAA = 0.75f;
        private const int ArcSegments = 8;

        private static readonly Color32 FillColor = new Color(0.11f, 0.105f, 0.095f, 0.96f);
        private static readonly Color32 BorderColor = new Color32(180, 170, 148, 245);
        private static readonly Color32 BorderClear = new Color32(180, 170, 148, 0);

        private bool _hasTab;
        private float _tabL;
        private float _tabR;
        private float _tabT;

        private readonly List<Vector2> _corners = new List<Vector2>(8);
        private readonly List<float> _radii = new List<float>(8);
        private readonly List<Vector2> _outerAA = new List<Vector2>(64);
        private readonly List<Vector2> _outer = new List<Vector2>(64);
        private readonly List<Vector2> _inner = new List<Vector2>(64);
        private readonly List<Vector2> _innerAA = new List<Vector2>(64);
        private readonly List<Vector2> _fillRing = new List<Vector2>(40);

        public void SetTab(float left, float right, float top)
        {
            if (_hasTab
                && Mathf.Abs(_tabL - left) < 0.01f
                && Mathf.Abs(_tabR - right) < 0.01f
                && Mathf.Abs(_tabT - top) < 0.01f)
                return;
            _hasTab = true;
            _tabL = left;
            _tabR = right;
            _tabT = top;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width < 4f || rect.height < 4f)
                return;

            float bodyL = rect.xMin;
            float bodyR = rect.xMax;
            float bodyB = rect.yMin;
            float bodyT = rect.yMax;

            bool drawTab = _hasTab && _tabT > bodyT + 2f;
            float tabL = bodyL;
            float tabR = bodyR;
            bool leftFlush = true;
            bool rightFlush = true;

            if (drawTab)
            {
                tabL = Mathf.Abs(_tabL - bodyL) <= 2f ? bodyL : Mathf.Clamp(_tabL, bodyL, bodyR - 8f);
                tabR = Mathf.Abs(_tabR - bodyR) <= 2f ? bodyR : Mathf.Clamp(_tabR, tabL + 8f, bodyR);
                leftFlush = tabL <= bodyL + 0.5f;
                rightFlush = tabR >= bodyR - 0.5f;
            }

            // 1. Dark body background (only inside the dropdown body, leaving the tab interior clear
            // so the HotBar icon in TopRightArea shows cleanly through).
            float inset = StrokeCore * 0.5f;
            AddRoundedRectFill(
                vh,
                bodyL + inset,
                bodyB + inset,
                bodyR - inset,
                bodyT - inset,
                Mathf.Max(0f, BodyCornerRadius - inset),
                Mathf.Max(0f, BodyCornerRadius - inset),
                drawTab && rightFlush ? 0f : Mathf.Max(0f, BodyCornerRadius - inset),
                drawTab && leftFlush ? 0f : Mathf.Max(0f, BodyCornerRadius - inset));

            // Bridge the 0.5-stroke strip across the open tab throat (and under the concave inner
            // fillets) so no hairline seam can appear between the body fill and the top bar.
            if (drawTab)
            {
                float bridgeL = leftFlush ? tabL + inset : Mathf.Max(bodyL + inset, tabL - 2f);
                float bridgeR = rightFlush ? tabR - inset : Mathf.Min(bodyR - inset, tabR + 2f);
                AddQuad(vh, new Vector2(bridgeL, bodyT - inset), new Vector2(bridgeR, bodyT - inset),
                    new Vector2(bridgeR, bodyT), new Vector2(bridgeL, bodyT), FillColor);
            }

            // 2. Continuous outline wrapping the tab (around the icon) and the dropdown body.
            _corners.Clear();
            _radii.Clear();

            if (!drawTab || (leftFlush && rightFlush))
            {
                float top = drawTab ? _tabT : bodyT;
                float topR = drawTab ? TabCornerRadius : BodyCornerRadius;
                AddCorner(bodyL, bodyB, BodyCornerRadius);
                AddCorner(bodyL, top, topR);
                AddCorner(bodyR, top, topR);
                AddCorner(bodyR, bodyB, BodyCornerRadius);
            }
            else if (leftFlush)
            {
                AddCorner(bodyL, bodyB, BodyCornerRadius);
                AddCorner(bodyL, _tabT, TabCornerRadius);
                AddCorner(tabR, _tabT, TabCornerRadius);
                AddCorner(tabR, bodyT, InnerCornerRadius);
                AddCorner(bodyR, bodyT, BodyCornerRadius);
                AddCorner(bodyR, bodyB, BodyCornerRadius);
            }
            else if (rightFlush)
            {
                AddCorner(bodyL, bodyB, BodyCornerRadius);
                AddCorner(bodyL, bodyT, BodyCornerRadius);
                AddCorner(tabL, bodyT, InnerCornerRadius);
                AddCorner(tabL, _tabT, TabCornerRadius);
                AddCorner(bodyR, _tabT, TabCornerRadius);
                AddCorner(bodyR, bodyB, BodyCornerRadius);
            }
            else
            {
                AddCorner(bodyL, bodyB, BodyCornerRadius);
                AddCorner(bodyL, bodyT, BodyCornerRadius);
                AddCorner(tabL, bodyT, InnerCornerRadius);
                AddCorner(tabL, _tabT, TabCornerRadius);
                AddCorner(tabR, _tabT, TabCornerRadius);
                AddCorner(tabR, bodyT, InnerCornerRadius);
                AddCorner(bodyR, bodyT, BodyCornerRadius);
                AddCorner(bodyR, bodyB, BodyCornerRadius);
            }

            AddStrokeLoop(vh);
        }

        private void AddCorner(float x, float y, float radius)
        {
            _corners.Add(new Vector2(x, y));
            _radii.Add(radius);
        }

        private void AddRoundedRectFill(VertexHelper vh, float l, float b, float r, float t,
            float rBL, float rBR, float rTR, float rTL)
        {
            float maxR = Mathf.Min(r - l, t - b) * 0.5f;
            if (maxR <= 0f)
                return;
            rBL = Mathf.Min(rBL, maxR);
            rBR = Mathf.Min(rBR, maxR);
            rTR = Mathf.Min(rTR, maxR);
            rTL = Mathf.Min(rTL, maxR);

            _fillRing.Clear();
            AppendCornerArc(_fillRing, new Vector2(l + rBL, b + rBL), rBL, Mathf.PI, Mathf.PI * 1.5f);
            AppendCornerArc(_fillRing, new Vector2(r - rBR, b + rBR), rBR, Mathf.PI * 1.5f, Mathf.PI * 2f);
            AppendCornerArc(_fillRing, new Vector2(r - rTR, t - rTR), rTR, 0f, Mathf.PI * 0.5f);
            AppendCornerArc(_fillRing, new Vector2(l + rTL, t - rTL), rTL, Mathf.PI * 0.5f, Mathf.PI);

            int centerIdx = vh.currentVertCount;
            vh.AddVert(new Vector3((l + r) * 0.5f, (b + t) * 0.5f, 0f), FillColor, Vector4.zero);
            int ringStart = vh.currentVertCount;
            int count = _fillRing.Count;
            for (int i = 0; i < count; i++)
                vh.AddVert(new Vector3(_fillRing[i].x, _fillRing[i].y, 0f), FillColor, Vector4.zero);
            for (int i = 0; i < count; i++)
                vh.AddTriangle(centerIdx, ringStart + i, ringStart + (i + 1) % count);
        }

        private static void AppendCornerArc(List<Vector2> dst, Vector2 center, float radius, float startAng, float endAng)
        {
            if (radius <= 0.01f)
            {
                dst.Add(center);
                return;
            }
            for (int i = 0; i <= ArcSegments; i++)
            {
                float ang = Mathf.Lerp(startAng, endAng, i / (float)ArcSegments);
                dst.Add(new Vector2(center.x + Mathf.Cos(ang) * radius, center.y + Mathf.Sin(ang) * radius));
            }
        }

        private void AddStrokeLoop(VertexHelper vh)
        {
            _outerAA.Clear();
            _outer.Clear();
            _inner.Clear();
            _innerAA.Clear();

            int n = _corners.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = _corners[(i - 1 + n) % n];
                Vector2 curr = _corners[i];
                Vector2 next = _corners[(i + 1) % n];

                Vector2 dIn = curr - prev;
                Vector2 dOut = next - curr;
                float lenIn = dIn.magnitude;
                float lenOut = dOut.magnitude;
                if (lenIn < 0.001f || lenOut < 0.001f)
                    continue;
                dIn /= lenIn;
                dOut /= lenOut;

                float r = Mathf.Min(_radii[i], lenIn * 0.45f, lenOut * 0.45f);
                // Clockwise polygon in +X right / +Y up: right turn (cross < 0) is convex, left turn is concave.
                bool concave = dIn.x * dOut.y - dIn.y * dOut.x > 0f;

                Vector2 a = curr - dIn * r;
                Vector2 b = curr + dOut * r;
                Vector2 center = a + dOut * r;

                float ang0 = Mathf.Atan2(a.y - center.y, a.x - center.x);
                float ang1 = Mathf.Atan2(b.y - center.y, b.x - center.x);
                float diff = ang1 - ang0;
                while (diff > Mathf.PI)
                    diff -= Mathf.PI * 2f;
                while (diff < -Mathf.PI)
                    diff += Mathf.PI * 2f;

                float rOuter = r;
                float rInner = concave ? r + StrokeCore : Mathf.Max(0f, r - StrokeCore);
                float rOuterAA = concave ? Mathf.Max(0f, r - StrokeAA) : r + StrokeAA;
                float rInnerAA = concave ? r + StrokeCore + StrokeAA : Mathf.Max(0f, r - StrokeCore - StrokeAA);

                for (int k = 0; k <= ArcSegments; k++)
                {
                    float ang = ang0 + diff * (k / (float)ArcSegments);
                    Vector2 u = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    _outerAA.Add(center + u * rOuterAA);
                    _outer.Add(center + u * rOuter);
                    _inner.Add(center + u * rInner);
                    _innerAA.Add(center + u * rInnerAA);
                }
            }

            int count = _outer.Count;
            if (count < 3)
                return;

            AddRingStrip(vh, _outerAA, BorderClear, _outer, BorderColor);
            AddRingStrip(vh, _outer, BorderColor, _inner, BorderColor);
            AddRingStrip(vh, _inner, BorderColor, _innerAA, BorderClear);
        }

        private static void AddRingStrip(VertexHelper vh, List<Vector2> a, Color32 colA, List<Vector2> b, Color32 colB)
        {
            int count = a.Count;
            int start = vh.currentVertCount;
            for (int i = 0; i < count; i++)
            {
                vh.AddVert(new Vector3(a[i].x, a[i].y, 0f), colA, Vector4.zero);
                vh.AddVert(new Vector3(b[i].x, b[i].y, 0f), colB, Vector4.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                int a0 = start + i * 2;
                int b0 = a0 + 1;
                int a1 = start + next * 2;
                int b1 = a1 + 1;
                vh.AddTriangle(a0, b0, b1);
                vh.AddTriangle(a0, b1, a1);
            }
        }

        private static void AddQuad(VertexHelper vh, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color32 col)
        {
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(p0.x, p0.y, 0f), col, Vector4.zero);
            vh.AddVert(new Vector3(p1.x, p1.y, 0f), col, Vector4.zero);
            vh.AddVert(new Vector3(p2.x, p2.y, 0f), col, Vector4.zero);
            vh.AddVert(new Vector3(p3.x, p3.y, 0f), col, Vector4.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
