using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UITK.Element;
using UITK.Manager;

namespace UITK.Tests
{
    public class AdaptiveMathTests
    {
        static readonly Vector2Int Ref = new Vector2Int(1280, 720);

        [TestCase(1280, 720, 1)]
        [TestCase(1920, 1080, 1)]   // 1.5배 → 정수배율 1
        [TestCase(2560, 1440, 2)]
        [TestCase(3840, 2160, 3)]
        [TestCase(1080, 2400, 1)]   // 세로 폰: 짧은 변 기준
        [TestCase(1440, 3200, 2)]
        [TestCase(800, 480, 1)]     // 기준보다 작아도 최소 1
        public void PixelScale_IsIntegerByShortSide(int w, int h, int expected)
        {
            Assert.AreEqual(expected, AdaptiveMath.ComputePixelScale(w, h, Ref));
        }

        [Test]
        public void PixelScale_640x360Reference()
        {
            var r = new Vector2Int(640, 360);
            Assert.AreEqual(2, AdaptiveMath.ComputePixelScale(1280, 720, r));
            Assert.AreEqual(3, AdaptiveMath.ComputePixelScale(1920, 1080, r));
            Assert.AreEqual(6, AdaptiveMath.ComputePixelScale(3840, 2160, r));
        }

        [Test]
        public void Orientation_WiderIsLandscape_TallerIsPortrait_EqualKeepsPrevious()
        {
            Assert.AreEqual(ScreenOrientationMode.Landscape, AdaptiveMath.ResolveOrientation(1920, 1080, ScreenOrientationMode.Portrait));
            Assert.AreEqual(ScreenOrientationMode.Portrait, AdaptiveMath.ResolveOrientation(1080, 1920, ScreenOrientationMode.Landscape));
            Assert.AreEqual(ScreenOrientationMode.Portrait, AdaptiveMath.ResolveOrientation(1000, 1000, ScreenOrientationMode.Portrait));
            Assert.AreEqual(ScreenOrientationMode.Landscape, AdaptiveMath.ResolveOrientation(1000, 1000, ScreenOrientationMode.Landscape));
        }

        [Test]
        public void SafeArea_ConvertsToPanelUnits()
        {
            // 2400x1080, 왼쪽 노치 96px, 아래 48px, 배율 2
            var pad = AdaptiveMath.SafeAreaPadding(new Rect(96, 48, 2400 - 96, 1080 - 48), 2400, 1080, 2f);
            Assert.AreEqual(48f, pad.x, 0.001f);  // left
            Assert.AreEqual(0f, pad.y, 0.001f);   // top
            Assert.AreEqual(0f, pad.z, 0.001f);   // right
            Assert.AreEqual(24f, pad.w, 0.001f);  // bottom
        }
    }

    public class SnapSolverTests
    {
        static readonly Rect Bounds = new Rect(0, 0, 1280, 720);
        const float T = 12f;

        [Test]
        public void SnapsRightEdgeToOtherWindowLeftEdge()
        {
            var other = new Rect(500, 100, 200, 300);
            var moving = new Rect(295, 110, 200, 300); // 오른쪽 끝 495 → 500까지 5px
            var p = SnapSolver.Solve(moving, new List<Rect> { other }, Bounds, T);
            Assert.AreEqual(300f, p.x, 0.001f);
        }

        [Test]
        public void SnapsLeftEdgeToOtherWindowRightEdge_AndAlignsTop()
        {
            var other = new Rect(100, 100, 200, 300);
            var moving = new Rect(306, 106, 150, 200); // 왼쪽 306 → 300, 위 106 → 100
            var p = SnapSolver.Solve(moving, new List<Rect> { other }, Bounds, T);
            Assert.AreEqual(300f, p.x, 0.001f);
            Assert.AreEqual(100f, p.y, 0.001f);
        }

        [Test]
        public void DoesNotSnapWhenFarAway()
        {
            var other = new Rect(500, 100, 200, 300);
            var moving = new Rect(200, 120, 200, 300);
            var p = SnapSolver.Solve(moving, new List<Rect> { other }, Bounds, T);
            Assert.AreEqual(moving.position, p);
        }

        [Test]
        public void DoesNotSnapSideBySideWhenVerticallyApart()
        {
            var other = new Rect(500, 0, 200, 100);
            var moving = new Rect(296, 400, 200, 200); // x는 가깝지만 y가 멀다
            var p = SnapSolver.Solve(moving, new List<Rect> { other }, Bounds, T);
            Assert.AreEqual(296f, p.x, 0.001f);
        }

        [Test]
        public void SnapsToScreenEdges()
        {
            var moving = new Rect(7, 300, 200, 200);
            var p = SnapSolver.Solve(moving, null, Bounds, T);
            Assert.AreEqual(0f, p.x, 0.001f);
            var moving2 = new Rect(1075, 515, 200, 200); // 오른쪽 1275, 아래 715
            var p2 = SnapSolver.Solve(moving2, null, Bounds, T);
            Assert.AreEqual(1080f, p2.x, 0.001f);
            Assert.AreEqual(520f, p2.y, 0.001f);
        }

        [Test]
        public void ClampKeepsInsideAndPinsTopLeftWhenTooBig()
        {
            Assert.AreEqual(new Vector2(1080, 0), SnapSolver.Clamp(new Vector2(1500, -50), new Vector2(200, 200), Bounds));
            Assert.AreEqual(new Vector2(0, 0), SnapSolver.Clamp(new Vector2(30, 30), new Vector2(2000, 1000), Bounds));
        }
    }

    public class VirtualRangeTests
    {
        [TestCase(172f, 38f, 2f, 4)]
        [TestCase(158f, 38f, 2f, 4)]  // 4*38 + 3*2 = 158 딱 맞음
        [TestCase(157f, 38f, 2f, 3)]
        [TestCase(10f, 38f, 2f, 1)]   // 최소 1열
        public void Columns(float viewport, float cell, float spacing, int expected)
        {
            Assert.AreEqual(expected, VirtualRange.Columns(viewport, cell, spacing));
        }

        [Test]
        public void Rows_RoundsUp()
        {
            Assert.AreEqual(75, VirtualRange.Rows(300, 4));
            Assert.AreEqual(76, VirtualRange.Rows(301, 4));
            Assert.AreEqual(0, VirtualRange.Rows(0, 4));
        }

        [Test]
        public void VisibleRows_WithBuffer()
        {
            // 행 높이 40, 뷰포트 200, 스크롤 400 → 화면 행 10~15, 버퍼 2 → 8~17
            var (first, last) = VirtualRange.VisibleRows(400f, 200f, 40f, 75, 2);
            Assert.AreEqual(8, first);
            Assert.AreEqual(17, last);
        }

        [Test]
        public void VisibleRows_ClampedAtEdges()
        {
            Assert.AreEqual((0, 7), VirtualRange.VisibleRows(0f, 200f, 40f, 75, 2));
            Assert.AreEqual((70, 74), VirtualRange.VisibleRows(2900f, 200f, 40f, 75, 2));
            Assert.AreEqual((0, -1), VirtualRange.VisibleRows(0f, 200f, 40f, 0, 2));
        }
    }

    public class PointerGestureTrackerTests
    {
        static PointerGestureTracker New(bool drag = false) => new PointerGestureTracker
        {
            longPressTime = 0.5f, doubleClickTime = 0.3f, liftTime = 0.3f, dragThreshold = 8f, dragEnabled = drag,
        };

        static bool Has(GestureEvent e, GestureEvent flag) => (e & flag) == flag;

        [Test]
        public void Click_DownUpInside()
        {
            var t = New();
            Assert.IsTrue(Has(t.PointerDown(0f, Vector2.zero, 0, false), GestureEvent.Down));
            var up = t.PointerUp(0.1f, Vector2.zero, 0, true);
            Assert.IsTrue(Has(up, GestureEvent.Up));
            Assert.IsTrue(Has(up, GestureEvent.Click));
        }

        [Test]
        public void UpOutside_NoClick()
        {
            var t = New();
            t.PointerDown(0f, Vector2.zero, 0, false);
            var up = t.PointerUp(0.1f, new Vector2(100, 0), 0, false);
            Assert.IsTrue(Has(up, GestureEvent.Up));
            Assert.IsFalse(Has(up, GestureEvent.Click));
        }

        [Test]
        public void DoubleClick_WithinWindow_ClickNotDelayed()
        {
            var t = New();
            t.PointerDown(0f, Vector2.zero, 0, false);
            Assert.IsTrue(Has(t.PointerUp(0.05f, Vector2.zero, 0, true), GestureEvent.Click));
            t.PointerDown(0.15f, Vector2.zero, 0, false);
            var second = t.PointerUp(0.2f, Vector2.zero, 0, true);
            Assert.IsTrue(Has(second, GestureEvent.Click));
            Assert.IsTrue(Has(second, GestureEvent.DoubleClick));
            // 세 번째는 새로운 첫 클릭
            t.PointerDown(0.25f, Vector2.zero, 0, false);
            Assert.IsFalse(Has(t.PointerUp(0.28f, Vector2.zero, 0, true), GestureEvent.DoubleClick));
        }

        [Test]
        public void DoubleClick_TooSlow()
        {
            var t = New();
            t.PointerDown(0f, Vector2.zero, 0, false);
            t.PointerUp(0.05f, Vector2.zero, 0, true);
            t.PointerDown(0.5f, Vector2.zero, 0, false);
            Assert.IsFalse(Has(t.PointerUp(0.55f, Vector2.zero, 0, true), GestureEvent.DoubleClick));
        }

        [Test]
        public void LongPress_FiresOnce_AndSuppressesClick()
        {
            var t = New();
            t.PointerDown(0f, Vector2.zero, 0, true);
            Assert.AreEqual(GestureEvent.None, t.Update(0.3f));
            Assert.IsTrue(Has(t.Update(0.5f), GestureEvent.LongPress));
            Assert.AreEqual(GestureEvent.None, t.Update(0.7f));
            Assert.IsFalse(Has(t.PointerUp(0.8f, Vector2.zero, 0, true), GestureEvent.Click));
        }

        [Test]
        public void RightClick()
        {
            var t = New();
            t.PointerDown(0f, Vector2.zero, 1, false);
            Assert.IsTrue(Has(t.PointerUp(0.1f, Vector2.zero, 1, true), GestureEvent.RightClick));
            t.PointerDown(0.2f, Vector2.zero, 1, false);
            Assert.IsFalse(Has(t.PointerUp(0.3f, Vector2.zero, 1, false), GestureEvent.RightClick));
        }

        [Test]
        public void Mouse_DragStartsAfterThreshold()
        {
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, false);
            Assert.AreEqual(GestureEvent.None, t.PointerMove(0.05f, new Vector2(4, 0)));
            Assert.IsTrue(Has(t.PointerMove(0.06f, new Vector2(9, 0)), GestureEvent.DragStart));
            Assert.IsTrue(Has(t.PointerMove(0.07f, new Vector2(20, 0)), GestureEvent.DragMove));
            var up = t.PointerUp(0.1f, new Vector2(20, 0), 0, false);
            Assert.IsTrue(Has(up, GestureEvent.DragEnd));
            Assert.IsFalse(Has(up, GestureEvent.Click));
        }

        [Test]
        public void Touch_QuickMoveIsScroll_NoDrag()
        {
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            Assert.IsFalse(Has(t.PointerMove(0.05f, new Vector2(0, 20)), GestureEvent.DragStart));
            Assert.AreEqual(GestureEvent.None, t.Update(0.6f)); // 움직였으면 집기/롱프레스 없음
            Assert.IsFalse(Has(t.PointerUp(0.7f, new Vector2(0, 20), 0, true), GestureEvent.Click));
        }

        [Test]
        public void Touch_LiftThenMove_StartsDrag()
        {
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            Assert.IsTrue(Has(t.Update(0.31f), GestureEvent.Lift));
            Assert.IsTrue(t.isLifted);
            Assert.IsTrue(Has(t.PointerMove(0.4f, new Vector2(10, 0)), GestureEvent.DragStart));
        }

        [Test]
        public void DuplicateDown_WhilePressed_DoesNotResetLiftOrDrag()
        {
            // Device Simulator는 같은 터치가 움직이기 시작할 때 PointerDown을 한 번 더 보낸다
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            t.Update(0.31f);
            Assert.IsTrue(t.isLifted);
            Assert.AreEqual(GestureEvent.None, t.PointerDown(0.35f, new Vector2(1, 0), 0, true));
            Assert.IsTrue(t.isLifted);
            Assert.IsTrue((t.PointerMove(0.4f, new Vector2(12, 0)) & GestureEvent.DragStart) != 0);
            Assert.AreEqual(GestureEvent.None, t.PointerDown(0.45f, new Vector2(12, 0), 0, true));
            Assert.IsTrue(t.isDragging);
            Assert.IsTrue((t.PointerUp(0.5f, new Vector2(30, 0), 0, true) & GestureEvent.DragEnd) != 0);
        }

        [Test]
        public void OwnsPointer_OnlyWhenLiftedOrDragging()
        {
            // 집었거나(터치) 드래그 중일 때만 이동 이벤트를 독점 → 부모 ScrollView가 스크롤하지 않음
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            Assert.IsFalse(t.ownsPointer);            // 막 눌렀을 때: 스크롤에 양보
            t.Update(0.31f);
            Assert.IsTrue(t.ownsPointer);             // 집음
            t.PointerMove(0.4f, new Vector2(10, 0));
            Assert.IsTrue(t.ownsPointer);             // 드래그 중
            t.PointerUp(0.5f, new Vector2(10, 0), 0, false);
            Assert.IsFalse(t.ownsPointer);

            var scroll = New(drag: true);
            scroll.PointerDown(0f, Vector2.zero, 0, true);
            scroll.PointerMove(0.05f, new Vector2(0, 20)); // 바로 움직임 = 스크롤
            Assert.IsFalse(scroll.ownsPointer);

            var noDrag = New(drag: false);
            noDrag.PointerDown(0f, Vector2.zero, 0, true);
            noDrag.Update(0.6f);
            Assert.IsFalse(noDrag.ownsPointer);       // 드래그 소스가 아니면 독점 안 함
        }

        [Test]
        public void Touch_LiftThenRelease_NoClick()
        {
            // 퀵슬롯: 집었다가 그대로 떼면 툴팁(Release 모드)만, 즉시 사용(클릭)은 없음
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            t.Update(0.35f);
            Assert.IsFalse(Has(t.PointerUp(0.4f, Vector2.zero, 0, true), GestureEvent.Click));
        }

        [Test]
        public void Touch_QuickTap_IsClick()
        {
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            t.Update(0.1f);
            Assert.IsTrue(Has(t.PointerUp(0.15f, Vector2.zero, 0, true), GestureEvent.Click));
        }

        [Test]
        public void Touch_LiftThenHold_LongPress()
        {
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, true);
            t.Update(0.31f);
            Assert.IsTrue(Has(t.Update(0.51f), GestureEvent.LongPress));
        }

        [Test]
        public void ExternalClick_SuppressedAfterLongPress()
        {
            var t = New();
            t.PointerDown(0f, Vector2.zero, 0, false);
            t.Update(0.6f);
            Assert.AreEqual(GestureEvent.None, t.ExternalClick(0.7f));
        }

        [Test]
        public void Cancel_EndsDrag()
        {
            var t = New(drag: true);
            t.PointerDown(0f, Vector2.zero, 0, false);
            t.PointerMove(0.1f, new Vector2(20, 0));
            var c = t.Cancel();
            Assert.IsTrue(Has(c, GestureEvent.DragEnd));
            Assert.IsFalse(t.isPressed);
        }
    }
}
