using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace UITK.Element
{
    /// <summary>가상화 목록의 보이는 범위 계산(순수 함수, 테스트 대상).</summary>
    public static class VirtualRange
    {
        /// <summary>뷰포트 폭에 들어가는 열 수(최소 1).</summary>
        public static int Columns(float viewportWidth, float cellWidth, float spacing)
        {
            if (cellWidth <= 0) return 1;
            return Mathf.Max(1, Mathf.FloorToInt((viewportWidth + spacing + 0.01f) / (cellWidth + spacing)));
        }

        public static int Rows(int itemCount, int columns) => columns <= 0 ? 0 : (itemCount + columns - 1) / columns;

        /// <summary>
        /// 보이는 행 범위 [first, last] (buffer 행 포함). 아이템이 없으면 (0, -1).
        /// </summary>
        public static (int first, int last) VisibleRows(float scroll, float viewport, float rowExtent, int rowCount, int buffer)
        {
            if (rowCount <= 0 || rowExtent <= 0) return (0, -1);
            int first = Mathf.FloorToInt(Mathf.Max(0, scroll) / rowExtent) - buffer;
            int last = Mathf.FloorToInt((Mathf.Max(0, scroll) + Mathf.Max(0, viewport)) / rowExtent) + buffer;
            first = Mathf.Clamp(first, 0, rowCount - 1);
            last = Mathf.Clamp(last, 0, rowCount - 1);
            return (first, last);
        }
    }

    /// <summary>
    /// 가상화 목록 공통 기반(세로). 화면에 보이는 만큼만 요소를 만들고 재사용한다.
    /// itemsSource / makeItem / bindItem / unbindItem은 엔진 ListView와 같은 방식.
    /// </summary>
    public abstract partial class EVirtualView : EScrollView
    {
        public const string itemUssClassName = "e-virtual__item";

        readonly Dictionary<int, VisualElement> m_Active = new Dictionary<int, VisualElement>();
        readonly Stack<VisualElement> m_Pool = new Stack<VisualElement>();
        readonly List<int> m_ToRelease = new List<int>();
        IList m_Items;
        bool m_RefreshQueued;
        int m_Columns = 1;

        public Func<VisualElement> makeItem;
        public Action<VisualElement, int> bindItem;
        public Action<VisualElement, int> unbindItem;

        protected EVirtualView() : base(ScrollViewMode.Vertical)
        {
            horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            contentContainer.style.position = Position.Relative;
            verticalScroller.valueChanged += _ => RefreshVisible();
            contentViewport.RegisterCallback<GeometryChangedEvent>(_ => Rebuild());
        }

        public IList itemsSource
        {
            get => m_Items;
            set { m_Items = value; Rebuild(); }
        }

        public int itemCount => m_Items?.Count ?? 0;

        /// <summary>위아래로 미리 만들어 둘 여분 행 수.</summary>
        public int bufferRows { get; set; } = 2;

        protected abstract float CellWidth { get; }
        protected abstract float CellHeight { get; }
        protected abstract float Spacing { get; }
        protected abstract bool IsGrid { get; }

        protected int columns => m_Columns;
        float RowExtent => CellHeight + Spacing;

        /// <summary>데이터 개수/구조가 바뀌었을 때(전체 다시 바인딩).</summary>
        public void Rebuild()
        {
            ReleaseAll();
            QueueRefresh();
        }

        /// <summary>데이터 내용만 바뀌었을 때(보이는 항목 다시 바인딩).</summary>
        public void RefreshItems()
        {
            foreach (var kv in m_Active) bindItem?.Invoke(kv.Value, kv.Key);
        }

        /// <summary>특정 인덱스가 보이면 다시 바인딩.</summary>
        public void RefreshItem(int index)
        {
            if (m_Active.TryGetValue(index, out var ve)) bindItem?.Invoke(ve, index);
        }

        public void ScrollToIndex(int index)
        {
            if (m_Columns <= 0) return;
            int row = index / m_Columns;
            scrollOffset = new Vector2(0, row * RowExtent);
        }

        void QueueRefresh()
        {
            if (m_RefreshQueued) return;
            m_RefreshQueued = true;
            schedule.Execute(() => { m_RefreshQueued = false; RefreshVisible(); });
        }

        void RefreshVisible()
        {
            float viewportW = contentViewport.layout.width;
            float viewportH = contentViewport.layout.height;
            if (float.IsNaN(viewportW) || float.IsNaN(viewportH)) return;

            int count = itemCount;
            m_Columns = IsGrid ? VirtualRange.Columns(viewportW, CellWidth, Spacing) : 1;
            int rows = VirtualRange.Rows(count, m_Columns);
            float contentH = rows > 0 ? rows * RowExtent - Spacing : 0;
            contentContainer.style.height = Mathf.Max(0, contentH);

            var (first, last) = VirtualRange.VisibleRows(scrollOffset.y, viewportH, RowExtent, rows, bufferRows);
            int firstIndex = first * m_Columns;
            int lastIndex = Mathf.Min(count - 1, (last + 1) * m_Columns - 1);

            // 범위 밖 반납
            m_ToRelease.Clear();
            foreach (var kv in m_Active)
                if (kv.Key < firstIndex || kv.Key > lastIndex || kv.Key >= count) m_ToRelease.Add(kv.Key);
            foreach (int i in m_ToRelease) Release(i);

            if (count == 0 || lastIndex < firstIndex) return;

            // 그리드는 남는 폭을 열 사이에 균등 분배하지 않고 왼쪽 정렬(도트 규칙: 정수 위치)
            for (int i = firstIndex; i <= lastIndex; i++)
            {
                if (!m_Active.TryGetValue(i, out var ve))
                {
                    ve = m_Pool.Count > 0 ? m_Pool.Pop() : CreateItem();
                    if (ve == null) return;
                    ve.style.display = DisplayStyle.Flex;
                    if (ve.parent != contentContainer) contentContainer.Add(ve);
                    m_Active[i] = ve;
                    bindItem?.Invoke(ve, i);
                }
                int row = i / m_Columns, col = i % m_Columns;
                float x = IsGrid ? col * (CellWidth + Spacing) : 0;
                ve.style.translate = new Translate(Mathf.Round(x), Mathf.Round(row * RowExtent));
            }
        }

        VisualElement CreateItem()
        {
            var ve = makeItem?.Invoke();
            if (ve == null) return null;
            ve.AddToClassList(itemUssClassName);
            ve.style.position = Position.Absolute;
            ve.style.left = 0;
            ve.style.top = 0;
            if (IsGrid) ve.style.width = CellWidth;
            else { ve.style.left = 0; ve.style.right = 0; }
            ve.style.height = CellHeight;
            ve.usageHints = UsageHints.DynamicTransform;
            return ve;
        }

        void Release(int index)
        {
            if (!m_Active.TryGetValue(index, out var ve)) return;
            m_Active.Remove(index);
            unbindItem?.Invoke(ve, index);
            ve.style.display = DisplayStyle.None;
            m_Pool.Push(ve);
        }

        void ReleaseAll()
        {
            m_ToRelease.Clear();
            m_ToRelease.AddRange(m_Active.Keys);
            foreach (int i in m_ToRelease) Release(i);
        }

        protected override float ComputeSnapTarget(float current)
        {
            if (snapMode != EScrollSnapMode.Item) return base.ComputeSnapTarget(current);
            return Mathf.Round(current / RowExtent) * RowExtent;
        }
    }

    /// <summary>가상화 세로 목록(길드원, 채팅 로그, 퀘스트 목록). 고정 아이템 높이.</summary>
    [UxmlElement]
    public partial class EListView : EVirtualView
    {
        public new const string ussClassName = "e-list";

        public EListView() { AddToClassList(ussClassName); }

        [UxmlAttribute] public float itemHeight { get; set; } = 24f;
        [UxmlAttribute] public float spacing { get; set; } = 0f;

        protected override float CellWidth => 0f;
        protected override float CellHeight => itemHeight;
        protected override float Spacing => spacing;
        protected override bool IsGrid => false;
    }

    /// <summary>가상화 격자(인벤토리, 창고, 상점). 고정 칸 크기, 열 수는 뷰포트 폭으로 자동 계산.</summary>
    [UxmlElement]
    public partial class EGridView : EVirtualView
    {
        public new const string ussClassName = "e-grid";

        public EGridView() { AddToClassList(ussClassName); }

        [UxmlAttribute] public float cellWidth { get; set; } = 36f;
        [UxmlAttribute] public float cellHeight { get; set; } = 36f;
        [UxmlAttribute] public float spacing { get; set; } = 2f;

        /// <summary>현재 열 수.</summary>
        public int columnCount => columns;

        protected override float CellWidth => cellWidth;
        protected override float CellHeight => cellHeight;
        protected override float Spacing => spacing;
        protected override bool IsGrid => true;
    }
}
