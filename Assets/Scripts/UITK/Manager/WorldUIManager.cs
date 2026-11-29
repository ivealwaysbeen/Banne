using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Manager
{
    /// <summary>
    /// World UI(머리 위 이름표) 일괄 갱신. 2D 직교 카메라 전용.
    /// 대상마다 Update를 돌리지 않고 여기서 한 번에 월드→패널 좌표를 계산한다.
    /// </summary>
    public sealed class WorldUIManager
    {
        sealed class Entry
        {
            public Transform target;
            public Vector3 offset;
            public ENameplate plate;
            public float screenY;
        }

        readonly UIManager m_Manager;
        readonly List<Entry> m_Entries = new List<Entry>();
        readonly Stack<ENameplate> m_Pool = new Stack<ENameplate>();
        readonly Dictionary<ENameplate, Entry> m_ByPlate = new Dictionary<ENameplate, Entry>();
        int m_Frame;

        /// <summary>새 이름표를 만들 때 사용할 팩토리. 기본은 new ENameplate(). UXML 템플릿으로 바꿀 수 있다.</summary>
        public System.Func<ENameplate> plateFactory;

        internal WorldUIManager(UIManager manager) { m_Manager = manager; }

        public int count => m_Entries.Count;

        /// <summary>대상 Transform 위에 이름표를 붙인다(풀에서 재사용).</summary>
        public ENameplate Register(Transform target, Vector3 offset, string displayName = null)
        {
            var plate = m_Pool.Count > 0 ? m_Pool.Pop() : (plateFactory != null ? plateFactory() : new ENameplate());
            plate.ResetState();
            if (displayName != null) plate.displayName = displayName;
            var e = new Entry { target = target, offset = offset, plate = plate };
            m_Entries.Add(e);
            m_ByPlate[plate] = e;
            m_Manager.worldRoot.Add(plate);
            return plate;
        }

        public void Unregister(ENameplate plate)
        {
            if (plate == null || !m_ByPlate.TryGetValue(plate, out var e)) return;
            m_ByPlate.Remove(plate);
            m_Entries.Remove(e);
            plate.RemoveFromHierarchy();
            m_Pool.Push(plate);
        }

        internal void LateUpdate(Camera cam)
        {
            if (m_Entries.Count == 0) return;
            var panel = m_Manager.worldRoot.panel;
            if (panel == null || cam == null) return;

            for (int i = m_Entries.Count - 1; i >= 0; i--)
            {
                var e = m_Entries[i];
                if (e.target == null) { Unregister(e.plate); continue; }

                var world = e.target.position + e.offset;
                var vp = cam.WorldToViewportPoint(world);
                bool visible = vp.x >= -0.1f && vp.x <= 1.1f && vp.y >= -0.1f && vp.y <= 1.2f && e.target.gameObject.activeInHierarchy;
                e.plate.SetVisible(visible);
                if (!visible) continue; // 화면 밖: 위치 계산 생략

                var p = RuntimePanelUtils.CameraTransformWorldToPanel(panel, world, cam);
                var size = e.plate.layout.size;
                if (float.IsNaN(size.x)) size = Vector2.zero;
                // 가로 중앙, 아래쪽 기준으로 머리 위에 붙임
                var pos = SnapSolver.RoundToPixel(new Vector2(p.x - size.x * 0.5f, p.y - size.y));
                e.plate.style.translate = new Translate(pos.x, pos.y);
                e.screenY = p.y;
            }

            if (UITKConfig.Active.worldSortByScreenY && (++m_Frame % 10) == 0) SortByScreenY();
        }

        static readonly System.Comparison<Entry> s_ByY = (a, b) => a.screenY.CompareTo(b.screenY);

        void SortByScreenY()
        {
            // 패널 y가 클수록(화면 아래 = 앞) 나중에 그려 위로 오게
            m_Entries.Sort(s_ByY);
            var root = m_Manager.worldRoot;
            for (int i = 0; i < m_Entries.Count; i++)
            {
                var plate = m_Entries[i].plate;
                if (root.IndexOf(plate) == i) continue;
                if (i == 0) plate.SendToBack();
                else plate.PlaceInFront(m_Entries[i - 1].plate);
            }
        }
    }
}
