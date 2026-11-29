using System.Collections.Generic;
using UnityEngine;

namespace UITK.Manager
{
    /// <summary>
    /// 창 스냅 위치 계산(순수 함수). 위치만 정렬하며 도킹(그룹 이동)은 없다.
    /// 대상: 다른 창/HUD 요소의 모서리(옆에 붙이기 + 가장자리 맞추기), 화면 가장자리(안쪽).
    /// </summary>
    public static class SnapSolver
    {
        public static Vector2 Solve(Rect moving, IReadOnlyList<Rect> targets, Rect bounds, float threshold)
        {
            float bestDx = float.MaxValue;
            float bestDy = float.MaxValue;

            void TryX(float delta) { if (Mathf.Abs(delta) <= threshold && Mathf.Abs(delta) < Mathf.Abs(bestDx)) bestDx = delta; }
            void TryY(float delta) { if (Mathf.Abs(delta) <= threshold && Mathf.Abs(delta) < Mathf.Abs(bestDy)) bestDy = delta; }

            // 화면 가장자리(안쪽)
            TryX(bounds.xMin - moving.xMin);
            TryX(bounds.xMax - moving.xMax);
            TryY(bounds.yMin - moving.yMin);
            TryY(bounds.yMax - moving.yMax);

            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    bool overlapY = RangesNear(moving.yMin, moving.yMax, t.yMin, t.yMax, threshold);
                    bool overlapX = RangesNear(moving.xMin, moving.xMax, t.xMin, t.xMax, threshold);

                    if (overlapY)
                    {
                        // 옆에 붙이기: 내 오른쪽 ↔ 대상 왼쪽, 내 왼쪽 ↔ 대상 오른쪽
                        TryX(t.xMin - moving.xMax);
                        TryX(t.xMax - moving.xMin);
                    }
                    if (overlapX)
                    {
                        // 위아래로 붙이기
                        TryY(t.yMin - moving.yMax);
                        TryY(t.yMax - moving.yMin);
                    }

                    // 붙어 있는 축의 반대 축은 가장자리 맞추기(위끼리/왼쪽끼리 정렬)
                    bool adjacentX = Mathf.Abs(t.xMin - moving.xMax) <= threshold || Mathf.Abs(t.xMax - moving.xMin) <= threshold;
                    bool adjacentY = Mathf.Abs(t.yMin - moving.yMax) <= threshold || Mathf.Abs(t.yMax - moving.yMin) <= threshold;
                    if (adjacentX && overlapY)
                    {
                        TryY(t.yMin - moving.yMin);
                        TryY(t.yMax - moving.yMax);
                    }
                    if (adjacentY && overlapX)
                    {
                        TryX(t.xMin - moving.xMin);
                        TryX(t.xMax - moving.xMax);
                    }
                }
            }

            var pos = moving.position;
            if (bestDx != float.MaxValue) pos.x += bestDx;
            if (bestDy != float.MaxValue) pos.y += bestDy;
            return pos;
        }

        /// <summary>창이 영역 밖으로 나가지 않게. 창이 영역보다 크면 왼쪽/위를 맞춘다.</summary>
        public static Vector2 Clamp(Vector2 position, Vector2 size, Rect bounds)
        {
            float maxX = bounds.xMax - size.x;
            float maxY = bounds.yMax - size.y;
            position.x = maxX < bounds.xMin ? bounds.xMin : Mathf.Clamp(position.x, bounds.xMin, maxX);
            position.y = maxY < bounds.yMin ? bounds.yMin : Mathf.Clamp(position.y, bounds.yMin, maxY);
            return position;
        }

        public static Vector2 RoundToPixel(Vector2 p) => new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));

        static bool RangesNear(float aMin, float aMax, float bMin, float bMax, float threshold)
            => aMin <= bMax + threshold && bMin <= aMax + threshold;
    }
}
