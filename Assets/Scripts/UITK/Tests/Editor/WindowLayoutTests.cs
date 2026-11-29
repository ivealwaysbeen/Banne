using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UITK.Manager;

namespace UITK.Tests
{
    public class WindowLayoutMathTests
    {
        static readonly Rect Wide = new Rect(0, 0, 1280, 720);
        static readonly Rect Wider = new Rect(0, 0, 1600, 720);
        static readonly Vector2 Size = new Vector2(200, 300);

        static WindowPlacement Drop(Rect rect, Rect bounds, params (string, Rect)[] others) =>
            WindowLayoutMath.FromDrop(rect, bounds, others);

        [Test]
        public void RightWall_StaysAttachedWhenScreenWidens()
        {
            var p = Drop(new Rect(1080, 100, 200, 300), Wide); // 오른쪽 벽에 붙음
            Assert.IsTrue(p.anchorRight);
            Assert.AreEqual(new Vector2(1400, 100), WindowLayoutMath.ResolveAnchored(p, Size, Wider));
        }

        [Test]
        public void BottomWall_StaysAttached()
        {
            var p = Drop(new Rect(300, 420, 200, 300), Wide); // 아래 벽
            Assert.IsTrue(p.anchorBottom);
            Assert.AreEqual(new Vector2(300, 520), WindowLayoutMath.ResolveAnchored(p, Size, new Rect(0, 0, 1280, 820)));
        }

        [Test]
        public void LeftWall_And_FreeWindow_KeepLeftTop()
        {
            var left = Drop(new Rect(0, 50, 200, 300), Wide);
            Assert.IsFalse(left.anchorRight);
            Assert.AreEqual(new Vector2(0, 50), WindowLayoutMath.ResolveAnchored(left, Size, Wider));

            // 벽에 안 붙은 창: 왼쪽/위 기준 좌표 유지(붙었을 때만 방식)
            var free = Drop(new Rect(1000, 100, 200, 300), Wide);
            Assert.IsFalse(free.anchorRight);
            Assert.AreEqual(new Vector2(1000, 100), WindowLayoutMath.ResolveAnchored(free, Size, Wider));
        }

        [Test]
        public void FullWidthWindow_TouchingBothWalls_UsesLeft()
        {
            var p = Drop(new Rect(0, 0, 1280, 300), Wide);
            Assert.IsFalse(p.anchorRight);
        }

        [Test]
        public void Center_StaysCentered()
        {
            Assert.AreEqual(new Vector2(700, 210), WindowLayoutMath.ResolveAnchored(WindowPlacement.Center, Size, Wider));
        }

        [Test]
        public void AttachedToOtherWindow_FollowsPartner()
        {
            var quest = new Rect(500, 64, 330, 400);
            var info = new Rect(830, 80, 260, 400); // 퀘스트 창 오른쪽에 붙음, 16px 아래로 어긋남
            var p = Drop(info, Wide, ("QuestWindow", quest));
            Assert.AreEqual("QuestWindow", p.attachTo);
            Assert.AreEqual(AttachSide.Right, p.attachSide);
            Assert.AreEqual(16f, p.attachAlong, 0.001f);

            var movedQuest = new Rect(100, 200, 330, 400);
            Assert.AreEqual(new Vector2(430, 216), WindowLayoutMath.ResolveAttached(p, info.size, movedQuest));
        }

        [Test]
        public void Attached_KeepsScreenFallback_ForWhenPartnerIsGone()
        {
            // 상대 창이 닫혀 있으면 놓았던 화면 위치로 가야 함(다른 방향에서 정해진 자리 유지 X)
            var info = new Rect(1020, 138, 260, 400);
            var quest = new Rect(690, 138, 330, 400);
            var p = Drop(quest, Wide, ("QuestInfoWindow", info));
            Assert.IsTrue(p.isAttached);
            Assert.IsTrue(p.hasFallback);
            Assert.AreEqual(new Vector2(690, 138), WindowLayoutMath.ResolveAnchored(p, quest.size, Wide));
            Assert.IsFalse(WindowPlacement.AttachedTo("A", AttachSide.Right).hasFallback);
        }

        [Test]
        public void AttachSides_LeftTopBottom()
        {
            var o = new Rect(500, 300, 200, 100);
            Assert.AreEqual(AttachSide.Left, Drop(new Rect(300, 300, 200, 100), Wide, ("A", o)).attachSide);
            Assert.AreEqual(AttachSide.Bottom, Drop(new Rect(520, 400, 100, 100), Wide, ("A", o)).attachSide);
            Assert.AreEqual(AttachSide.Top, Drop(new Rect(520, 200, 100, 100), Wide, ("A", o)).attachSide);
            // 꼭짓점만 닿은 것은 붙음 아님
            Assert.AreEqual(AttachSide.None, Drop(new Rect(700, 400, 100, 100), Wide, ("A", o)).attachSide);
        }

        [Test]
        public void RoundTrip_UndraggedWindowReturnsToSamePlace()
        {
            // 화면 크기와 관계없이 원하는 위치에서 계산하므로, 줄였다 늘려도 같은 자리
            var p = Drop(new Rect(1080, 100, 200, 300), Wide);
            var small = new Rect(0, 0, 900, 720);
            var a = WindowLayoutMath.ResolveAnchored(p, Size, Wide);
            WindowLayoutMath.ResolveAnchored(p, Size, small);
            Assert.AreEqual(a, WindowLayoutMath.ResolveAnchored(p, Size, Wide));
        }

        [Test]
        public void Arrange_MovesOverlappingWindowToFreeSpot()
        {
            var bounds = new Rect(0, 0, 720, 1280);
            var front = new Rect(0, 64, 330, 400);
            var back = new Rect(100, 100, 260, 400); // 겹침
            var r = WindowLayoutMath.Arrange(new List<Rect> { front, back }, bounds, null, 24);
            Assert.AreEqual(front.position, r[0]);
            Assert.IsFalse(WindowLayoutMath.Overlaps(front, new Rect(r[1], back.size)));
            Assert.IsTrue(bounds.Contains(r[1]) && r[1].x + back.width <= bounds.xMax + 0.01f);
        }

        [Test]
        public void Arrange_KeepsNonOverlapping()
        {
            var bounds = new Rect(0, 0, 720, 1280);
            var a = new Rect(0, 0, 300, 300);
            var b = new Rect(300, 0, 300, 300); // 맞닿음 = 겹침 아님
            var r = WindowLayoutMath.Arrange(new List<Rect> { a, b }, bounds, null, 24);
            Assert.AreEqual(b.position, r[1]);
        }

        [Test]
        public void Arrange_AvoidsHudWhenPossible()
        {
            var bounds = new Rect(0, 0, 720, 1280);
            var front = new Rect(0, 0, 400, 400);
            var back = new Rect(50, 50, 300, 300);
            var hud = new List<Rect> { new Rect(400, 0, 320, 400) }; // 오른쪽 위는 HUD
            var r = WindowLayoutMath.Arrange(new List<Rect> { front, back }, bounds, hud, 24);
            Assert.IsFalse(WindowLayoutMath.Overlaps(new Rect(r[1], back.size), hud[0]));
        }

        [Test]
        public void Arrange_CascadesWhenNoSpace()
        {
            var bounds = new Rect(0, 0, 400, 400);
            var front = new Rect(0, 0, 400, 400);
            var back = new Rect(0, 0, 300, 300);
            var r = WindowLayoutMath.Arrange(new List<Rect> { front, back }, bounds, null, 24);
            Assert.AreEqual(new Vector2(24, 24), r[1]);
        }
    }
}
