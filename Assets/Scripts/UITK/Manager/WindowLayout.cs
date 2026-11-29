using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Manager
{
    public enum AttachSide
    {
        None,
        /// <summary>상대 창의 왼쪽에 붙음.</summary>
        Left,
        /// <summary>상대 창의 오른쪽에 붙음.</summary>
        Right,
        /// <summary>상대 창의 위에 붙음.</summary>
        Top,
        /// <summary>상대 창의 아래에 붙음.</summary>
        Bottom,
    }

    /// <summary>
    /// 창의 "원하는 위치". 사용자가 끌어서 놓을 때만 바뀌고, 화면 변화는 보이는 위치만 바꾼다.
    /// - 화면 벽: 벽에 붙인 변만 그 벽 기준(오른쪽/아래), 나머지는 왼쪽/위 기준 거리.
    /// - 다른 창에 붙임: 그 창의 어느 쪽 + 맞닿은 변을 따라 어긋난 거리. 상대 창이 움직이면 따라감.
    /// </summary>
    [Serializable]
    public struct WindowPlacement
    {
        public bool valid;
        public bool centered;
        public bool anchorRight;
        public bool anchorBottom;
        /// <summary>기준 변으로부터의 거리(x: 왼쪽 또는 오른쪽, y: 위 또는 아래).</summary>
        public Vector2 offset;
        public string attachTo;
        public AttachSide attachSide;
        /// <summary>맞닿은 변을 따라 어긋난 거리(좌우로 붙으면 y 차이, 위아래로 붙으면 x 차이).</summary>
        public float attachAlong;
        /// <summary>붙인 순간의 화면 기준 위치(anchor/offset)가 유효한지. 상대 창이 없을 때 이 위치로 간다.</summary>
        public bool hasFallback;

        public bool isAttached => !string.IsNullOrEmpty(attachTo) && attachSide != AttachSide.None;

        public static WindowPlacement At(Vector2 leftTop) => new WindowPlacement { valid = true, offset = leftTop };
        public static WindowPlacement Center => new WindowPlacement { valid = true, centered = true };
        public static WindowPlacement AttachedTo(string windowId, AttachSide side, float along = 0f) =>
            new WindowPlacement { valid = true, attachTo = windowId, attachSide = side, attachAlong = along };

        public override string ToString() =>
            centered ? "center" :
            isAttached ? $"attach {attachSide} of {attachTo} ({attachAlong})" :
            $"{(anchorRight ? "R" : "L")}{(anchorBottom ? "B" : "T")} {offset}";
    }

    /// <summary>창 배치 계산(순수 함수, 테스트 대상).</summary>
    public static class WindowLayoutMath
    {
        /// <summary>화면 벽 기준 위치.</summary>
        public static Vector2 ResolveAnchored(in WindowPlacement p, Vector2 size, Rect bounds)
        {
            if (p.centered) return bounds.center - size * 0.5f;
            float x = p.anchorRight ? bounds.xMax - p.offset.x - size.x : bounds.xMin + p.offset.x;
            float y = p.anchorBottom ? bounds.yMax - p.offset.y - size.y : bounds.yMin + p.offset.y;
            return new Vector2(x, y);
        }

        /// <summary>상대 창 기준 위치.</summary>
        public static Vector2 ResolveAttached(in WindowPlacement p, Vector2 size, Rect partner)
        {
            switch (p.attachSide)
            {
                case AttachSide.Right: return new Vector2(partner.xMax, partner.yMin + p.attachAlong);
                case AttachSide.Left: return new Vector2(partner.xMin - size.x, partner.yMin + p.attachAlong);
                case AttachSide.Bottom: return new Vector2(partner.xMin + p.attachAlong, partner.yMax);
                case AttachSide.Top: return new Vector2(partner.xMin + p.attachAlong, partner.yMin - size.y);
                default: return partner.position;
            }
        }

        /// <summary>
        /// 놓은 위치로부터 원하는 위치를 만든다. 다른 창과 맞닿아 있으면 그 창에 붙임(우선),
        /// 화면 오른쪽/아래 벽에 붙었으면 그 벽 기준, 아니면 왼쪽/위 기준.
        /// </summary>
        public static WindowPlacement FromDrop(Rect rect, Rect bounds, IReadOnlyList<(string id, Rect rect)> others, float eps = 1f)
        {
            var p = new WindowPlacement { valid = true, hasFallback = true };
            bool touchLeft = Mathf.Abs(rect.xMin - bounds.xMin) <= eps;
            bool touchRight = Mathf.Abs(rect.xMax - bounds.xMax) <= eps;
            bool touchTop = Mathf.Abs(rect.yMin - bounds.yMin) <= eps;
            bool touchBottom = Mathf.Abs(rect.yMax - bounds.yMax) <= eps;
            p.anchorRight = touchRight && !touchLeft;
            p.anchorBottom = touchBottom && !touchTop;
            p.offset = new Vector2(
                p.anchorRight ? bounds.xMax - rect.xMax : rect.xMin - bounds.xMin,
                p.anchorBottom ? bounds.yMax - rect.yMax : rect.yMin - bounds.yMin);

            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    var o = others[i].rect;
                    bool vOverlap = rect.yMin < o.yMax && o.yMin < rect.yMax;
                    bool hOverlap = rect.xMin < o.xMax && o.xMin < rect.xMax;
                    AttachSide side = AttachSide.None;
                    if (vOverlap && Mathf.Abs(rect.xMin - o.xMax) <= eps) side = AttachSide.Right;
                    else if (vOverlap && Mathf.Abs(rect.xMax - o.xMin) <= eps) side = AttachSide.Left;
                    else if (hOverlap && Mathf.Abs(rect.yMin - o.yMax) <= eps) side = AttachSide.Bottom;
                    else if (hOverlap && Mathf.Abs(rect.yMax - o.yMin) <= eps) side = AttachSide.Top;
                    if (side == AttachSide.None) continue;
                    p.attachTo = others[i].id;
                    p.attachSide = side;
                    p.attachAlong = side == AttachSide.Left || side == AttachSide.Right ? rect.yMin - o.yMin : rect.xMin - o.xMin;
                    break;
                }
            }
            return p;
        }

        /// <summary>두 사각형이 겹치는지(변이 맞닿은 것은 겹침 아님).</summary>
        public static bool Overlaps(Rect a, Rect b, float eps = 0.5f) =>
            a.xMin < b.xMax - eps && b.xMin < a.xMax - eps && a.yMin < b.yMax - eps && b.yMin < a.yMax - eps;

        /// <summary>
        /// 겹침 정리. 앞쪽 창부터 자리를 잡고, 겹치는 창은 원래 위치에서 가장 가까운 빈 자리로 옮긴다
        /// (HUD 영역은 가능하면 피함). 빈 자리가 없으면 맨 앞 창에서 계단식으로 비켜 놓는다.
        /// </summary>
        public static Vector2[] Arrange(IReadOnlyList<Rect> frontToBack, Rect bounds, IReadOnlyList<Rect> avoid, float cascadeStep)
        {
            var result = new Vector2[frontToBack.Count];
            var placed = new List<Rect>(frontToBack.Count);
            var candidates = new List<Vector2>(32);
            int cascade = 0;

            for (int i = 0; i < frontToBack.Count; i++)
            {
                var r = frontToBack[i];
                if (placed.Count == 0 || !OverlapsAny(r, placed))
                {
                    result[i] = r.position;
                    placed.Add(r);
                    continue;
                }

                var size = r.size;
                candidates.Clear();
                foreach (var p in placed)
                {
                    candidates.Add(new Vector2(p.xMax, r.y));
                    candidates.Add(new Vector2(p.xMin - size.x, r.y));
                    candidates.Add(new Vector2(r.x, p.yMax));
                    candidates.Add(new Vector2(r.x, p.yMin - size.y));
                    candidates.Add(new Vector2(p.xMax, p.yMin));
                    candidates.Add(new Vector2(p.xMin - size.x, p.yMin));
                    candidates.Add(new Vector2(p.xMin, p.yMax));
                    candidates.Add(new Vector2(p.xMin, p.yMin - size.y));
                }
                candidates.Add(new Vector2(bounds.xMin, bounds.yMin));
                candidates.Add(new Vector2(bounds.xMax - size.x, bounds.yMin));
                candidates.Add(new Vector2(bounds.xMin, bounds.yMax - size.y));
                candidates.Add(new Vector2(bounds.xMax - size.x, bounds.yMax - size.y));

                float bestScore = float.MaxValue;
                Vector2 best = default;
                foreach (var c in candidates)
                {
                    var pos = SnapSolver.Clamp(c, size, bounds);
                    var cr = new Rect(pos, size);
                    if (OverlapsAny(cr, placed)) continue;
                    float score = (pos - r.position).sqrMagnitude;
                    if (avoid != null && OverlapsAny(cr, avoid)) score += 1e9f;
                    if (score < bestScore) { bestScore = score; best = pos; }
                }

                if (bestScore == float.MaxValue)
                {
                    cascade++;
                    best = SnapSolver.Clamp(placed[0].position + Vector2.one * cascadeStep * cascade, size, bounds);
                }
                result[i] = best;
                placed.Add(new Rect(best, size));
            }
            return result;
        }

        static bool OverlapsAny(Rect r, IReadOnlyList<Rect> list)
        {
            for (int i = 0; i < list.Count; i++) if (Overlaps(r, list[i])) return true;
            return false;
        }
    }

    /// <summary>
    /// 창 배치 적용. 화면 크기/방향 변화, 창 열림, 크기 변화 때 모든 창의 "보이는 위치"를 원하는 위치로부터 다시 계산한다.
    /// 세로 모드에서는 팝업 개수를 제한하고(넘으면 가장 오래 안 만진 창을 닫음), 겹치면 비켜 놓는다.
    /// </summary>
    public sealed class WindowLayoutService
    {
        readonly UIManager m_Manager;
        readonly List<EWindow> m_Windows = new List<EWindow>();
        readonly Dictionary<EWindow, Rect> m_Resolved = new Dictionary<EWindow, Rect>();
        readonly HashSet<EWindow> m_Visiting = new HashSet<EWindow>();
        readonly List<(string, Rect)> m_Others = new List<(string, Rect)>();
        bool m_Queued;

        /// <summary>진단용 배치 로그(임시). Logs/Editor.log에서 확인.</summary>
        public static bool debugLog = false;
        internal static void Log(string msg) { if (debugLog) Debug.Log("[UITK.Layout] " + msg + " f=" + Time.frameCount); }

        internal WindowLayoutService(UIManager manager)
        {
            m_Manager = manager;
            manager.GetLayer(UILayer.Popup).RegisterCallback<GeometryChangedEvent>(_ => RequestLayout());
            UIManager.OrientationChanged += OnOrientationChanged;
        }

        internal void Dispose() => UIManager.OrientationChanged -= OnOrientationChanged;

        VisualElement Layer => m_Manager.GetLayer(UILayer.Popup);

        /// <summary>다음 프레임에 배치를 다시 계산(여러 번 불러도 한 번).</summary>
        public void RequestLayout()
        {
            if (m_Queued) return;
            m_Queued = true;
            Layer.schedule.Execute(Run);
        }

        internal void OnWindowShown(EWindow w)
        {
            EnforcePortraitLimit();
            RequestLayout();
        }

        void OnOrientationChanged(ScreenOrientationMode mode)
        {
            Log("orientation -> " + mode + " screen=" + Screen.width + "x" + Screen.height);
            foreach (var child in Layer.Children())
                if (child is EWindow w) w.ReloadPlacement(); // 방향별 원하는 위치로 교체
            EnforcePortraitLimit();
            RequestLayout();
        }

        /// <summary>세로 모드: 보이는 팝업이 최대 개수를 넘으면 가장 오래 안 만진 창(맨 뒤)부터 닫는다.</summary>
        void EnforcePortraitLimit()
        {
            if (m_Manager.orientation != ScreenOrientationMode.Portrait) return;
            int max = UITKConfig.Active.portraitMaxWindows;
            if (max <= 0) return;
            CollectShown();
            for (int i = 0; m_Windows.Count - i > max; i++)
            {
                Log("portrait limit: close " + m_Windows[i].windowId);
                m_Windows[i].Close(); // 0 = 맨 뒤
            }
        }

        void CollectShown()
        {
            m_Windows.Clear();
            foreach (var child in Layer.Children())
                if (child is EWindow w && w.isShown) m_Windows.Add(w);
        }

        EWindow FindShown(string id, EWindow except)
        {
            foreach (var w in m_Windows) if (w != except && w.windowId == id) return w;
            return null;
        }

        /// <summary>사용자가 창을 놓았을 때: 원하는 위치를 새로 만들고, 이 창에 붙어 있던 창들은 관계를 푼다.</summary>
        internal void CommitDrop(EWindow dropped)
        {
            CollectShown();
            var bounds = Layer.contentRect;
            m_Others.Clear();
            foreach (var w in m_Windows) if (w != dropped) m_Others.Add((w.windowId, w.layout));
            dropped.SetPlacement(WindowLayoutMath.FromDrop(dropped.layout, bounds, m_Others), save: true);
            Log("drop " + dropped.windowId + " rect=" + dropped.layout + " -> " + dropped.placement + " key=" + UIManager.OrientationKey);

            foreach (var w in m_Windows)
            {
                if (w == dropped || w.placement.attachTo != dropped.windowId) continue;
                m_Others.Clear();
                foreach (var o in m_Windows) if (o != w && o != dropped) m_Others.Add((o.windowId, o.layout));
                w.SetPlacement(WindowLayoutMath.FromDrop(w.layout, bounds, m_Others), save: true);
                Log("  detach " + w.windowId + " -> " + w.placement);
            }
        }

        void Run()
        {
            m_Queued = false;
            var bounds = Layer.contentRect;
            if (bounds.width <= 0 || bounds.height <= 0) return; // 레이어 크기가 정해지면 GeometryChanged로 다시 옴

            CollectShown();
            m_Resolved.Clear();
            bool retry = false;
            foreach (var w in m_Windows)
            {
                var size = w.layout.size;
                if (float.IsNaN(size.x) || size.x <= 0) { retry = true; continue; }
                Resolve(w, bounds);
            }

            // 세로 모드: 겹침 정리(앞 창부터). 끌고 있는 창은 그대로.
            if (m_Manager.orientation == ScreenOrientationMode.Portrait)
            {
                var order = new List<EWindow>();
                for (int i = m_Windows.Count - 1; i >= 0; i--)
                    if (m_Resolved.ContainsKey(m_Windows[i]) && !m_Windows[i].isDragging) order.Add(m_Windows[i]);
                var rects = new List<Rect>(order.Count);
                foreach (var w in order) rects.Add(m_Resolved[w]);
                var arranged = WindowLayoutMath.Arrange(rects, bounds, CollectHudRects(), UITKConfig.Active.windowCascadeStep);
                for (int i = 0; i < order.Count; i++) m_Resolved[order[i]] = new Rect(arranged[i], rects[i].size);
            }

            foreach (var kv in m_Resolved)
            {
                if (kv.Key.isDragging) continue;
                if (debugLog && kv.Key.position != kv.Value.position)
                    Log("place " + kv.Key.windowId + " " + kv.Key.position + " -> " + kv.Value.position + " (" + kv.Key.placement + ") bounds=" + bounds.size);
                kv.Key.ApplyLayoutPosition(kv.Value.position);
            }

            if (retry) RequestLayout();
        }

        Rect Resolve(EWindow w, Rect bounds)
        {
            if (m_Resolved.TryGetValue(w, out var done)) return done;
            var size = w.layout.size;
            if (w.isDragging) return m_Resolved[w] = w.layout;

            m_Visiting.Add(w);
            var p = w.placement;
            Vector2 pos;
            var partner = p.isAttached ? FindShown(p.attachTo, w) : null;
            if (partner != null && !m_Visiting.Contains(partner) && !float.IsNaN(partner.layout.width))
                pos = WindowLayoutMath.ResolveAttached(p, size, Resolve(partner, bounds));
            else if (p.isAttached && p.hasFallback)
                pos = WindowLayoutMath.ResolveAnchored(p, size, bounds); // 상대 창이 없음: 붙였을 때의 화면 위치(관계는 남겨 둠)
            else if (p.isAttached && w.isPlaced)
                pos = w.position; // 기본값 관계(화면 위치 정보 없음): 지금 자리 유지
            else if (p.isAttached)
                pos = bounds.center - size * 0.5f; // 처음 여는데 상대 창이 없음: 가운데
            else
                pos = WindowLayoutMath.ResolveAnchored(p, size, bounds);
            m_Visiting.Remove(w);

            pos = SnapSolver.RoundToPixel(SnapSolver.Clamp(pos, size, bounds));
            return m_Resolved[w] = new Rect(pos, size);
        }

        List<Rect> CollectHudRects()
        {
            var list = new List<Rect>();
            var layer = Layer;
            m_Manager.GetLayer(UILayer.HUD).Query(className: EWindow.snapTargetUssClassName).ForEach(ve =>
            {
                if (ve.panel != null && ve.resolvedStyle.display != DisplayStyle.None)
                    list.Add(layer.WorldToLocal(ve.worldBound));
            });
            return list;
        }
    }
}
