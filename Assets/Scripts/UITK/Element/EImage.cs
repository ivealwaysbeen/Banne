using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace UITK.Element
{
    public enum EFillMethod
    {
        None,
        Horizontal,
        Vertical,
        /// <summary>12시 방향에서 시계 방향으로 채움.</summary>
        Radial360,
    }

    /// <summary>
    /// 채우기(fill)를 지원하는 이미지. 쿨다운·캐스팅 표시용.
    /// 엔진 Image는 그리기를 부분적으로 바꿀 수 없어서 VisualElement에서 직접 메시를 만든다.
    /// 9-slice는 엔진 USS(-unity-slice-*)를 배경 이미지로 사용한다.
    /// </summary>
    [UxmlElement]
    public partial class EImage : VisualElement
    {
        public const string ussClassName = "e-image";

        Texture m_Texture;
        Sprite m_Sprite;
        Color m_Tint = Color.white;
        EFillMethod m_FillMethod = EFillMethod.None;
        float m_FillAmount = 1f;
        bool m_PreserveAspect = true;
        bool m_Invert;

        static readonly List<Vector2> s_Points = new List<Vector2>(16);

        public EImage()
        {
            AddToClassList(ussClassName);
            generateVisualContent += OnGenerate;
        }

        [UxmlAttribute]
        public Texture image
        {
            get => m_Texture;
            set { m_Texture = value; m_Sprite = null; MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public Sprite sprite
        {
            get => m_Sprite;
            set { m_Sprite = value; m_Texture = value != null ? value.texture : null; MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public Color tintColor
        {
            get => m_Tint;
            set { m_Tint = value; MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public EFillMethod fillMethod
        {
            get => m_FillMethod;
            set { m_FillMethod = value; MarkDirtyRepaint(); }
        }

        /// <summary>0~1.</summary>
        [UxmlAttribute]
        public float fillAmount
        {
            get => m_FillAmount;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, m_FillAmount)) return;
                m_FillAmount = value;
                MarkDirtyRepaint();
            }
        }

        /// <summary>true면 남은 부분(1-fill)을 그린다(쿨다운 덮개).</summary>
        [UxmlAttribute]
        public bool invertFill
        {
            get => m_Invert;
            set { m_Invert = value; MarkDirtyRepaint(); }
        }

        [UxmlAttribute]
        public bool preserveAspect
        {
            get => m_PreserveAspect;
            set { m_PreserveAspect = value; MarkDirtyRepaint(); }
        }

        Rect UvRect()
        {
            if (m_Sprite != null && m_Sprite.texture != null)
            {
                var tr = m_Sprite.textureRect;
                float w = m_Sprite.texture.width, h = m_Sprite.texture.height;
                return new Rect(tr.x / w, tr.y / h, tr.width / w, tr.height / h);
            }
            return new Rect(0, 0, 1, 1);
        }

        Rect DrawRect()
        {
            var r = contentRect;
            if (!m_PreserveAspect || m_Texture == null) return r;
            float aspect = m_Sprite != null ? m_Sprite.rect.width / Mathf.Max(1f, m_Sprite.rect.height)
                                             : m_Texture.width / (float)Mathf.Max(1, m_Texture.height);
            float w = r.width, h = r.height;
            if (w / Mathf.Max(0.0001f, h) > aspect) w = h * aspect; else h = w / aspect;
            return new Rect(Mathf.Round(r.x + (r.width - w) * 0.5f), Mathf.Round(r.y + (r.height - h) * 0.5f), w, h);
        }

        void OnGenerate(MeshGenerationContext mgc)
        {
            var rect = DrawRect();
            if (rect.width <= 0 || rect.height <= 0) return;
            float amount = m_FillMethod == EFillMethod.None ? 1f : m_FillAmount;
            if (amount <= 0f) return;

            var uv = UvRect();
            Color32 tint = m_Tint * resolvedStyle.unityBackgroundImageTintColor;
            tint.a = (byte)(tint.a * resolvedStyle.opacity);

            switch (m_FillMethod)
            {
                case EFillMethod.None:
                    Quad(mgc, rect, uv, tint);
                    break;
                case EFillMethod.Horizontal:
                {
                    var r = rect; var u = uv;
                    r.width = rect.width * amount; u.width = uv.width * amount;
                    if (m_Invert) { r.x = rect.xMax - r.width; u.x = uv.xMax - u.width; }
                    Quad(mgc, r, u, tint);
                    break;
                }
                case EFillMethod.Vertical:
                {
                    // 아래에서 위로 채움(UI 좌표는 y가 아래로 증가, UV는 위로 증가)
                    var r = rect; var u = uv;
                    r.height = rect.height * amount; u.height = uv.height * amount;
                    r.y = m_Invert ? rect.y : rect.yMax - r.height;
                    if (m_Invert) u.y = uv.yMax - u.height;
                    Quad(mgc, r, u, tint);
                    break;
                }
                case EFillMethod.Radial360:
                    Radial(mgc, rect, uv, tint, amount);
                    break;
            }
        }

        void Quad(MeshGenerationContext mgc, Rect r, Rect uv, Color32 tint)
        {
            var mesh = mgc.Allocate(4, 6, m_Texture);
            float z = Vertex.nearZ;
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMax, z), tint = tint, uv = new Vector2(uv.xMin, uv.yMin) });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin, r.yMin, z), tint = tint, uv = new Vector2(uv.xMin, uv.yMax) });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMin, z), tint = tint, uv = new Vector2(uv.xMax, uv.yMax) });
            mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMax, r.yMax, z), tint = tint, uv = new Vector2(uv.xMax, uv.yMin) });
            mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
            mesh.SetNextIndex(2); mesh.SetNextIndex(3); mesh.SetNextIndex(0);
        }

        /// <summary>12시에서 시계 방향 부채꼴. invertFill이면 채워지지 않은 쪽을 그린다.</summary>
        void Radial(MeshGenerationContext mgc, Rect r, Rect uv, Color32 tint, float amount)
        {
            float start = m_Invert ? amount : 0f;
            float end = m_Invert ? 1f : amount;
            if (end - start <= 0f) return;

            s_Points.Clear();
            AddArcPoints(r, start, end, s_Points);
            var center = r.center;
            int n = s_Points.Count;
            var mesh = mgc.Allocate(n + 1, (n - 1) * 3, m_Texture);
            float z = Vertex.nearZ;
            mesh.SetNextVertex(MakeVertex(center, r, uv, tint, z));
            for (int i = 0; i < n; i++) mesh.SetNextVertex(MakeVertex(s_Points[i], r, uv, tint, z));
            for (int i = 1; i < n; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)(i + 1));
            }
        }

        static Vertex MakeVertex(Vector2 p, Rect r, Rect uv, Color32 tint, float z)
        {
            float tx = (p.x - r.xMin) / r.width;
            float ty = 1f - (p.y - r.yMin) / r.height;
            return new Vertex { position = new Vector3(p.x, p.y, z), tint = tint, uv = new Vector2(uv.x + uv.width * tx, uv.y + uv.height * ty) };
        }

        /// <summary>비율(0=12시, 시계 방향) 구간의 사각형 테두리 점들. 모서리를 포함한다.</summary>
        internal static void AddArcPoints(Rect r, float from, float to, List<Vector2> points)
        {
            points.Add(PointOnRect(r, from));
            // 모서리 비율: 사각형 중심 기준 각도
            for (int c = 0; c < 4; c++)
            {
                float corner = CornerFraction(r, c);
                if (corner > from && corner < to) points.Add(PointOnRect(r, corner));
            }
            points.Add(PointOnRect(r, to));
        }

        static float CornerFraction(Rect r, int index)
        {
            // 우상, 우하, 좌하, 좌상 순서(시계 방향)
            Vector2 corner = index switch
            {
                0 => new Vector2(r.xMax, r.yMin),
                1 => new Vector2(r.xMax, r.yMax),
                2 => new Vector2(r.xMin, r.yMax),
                _ => new Vector2(r.xMin, r.yMin),
            };
            return AngleFraction(corner - r.center);
        }

        /// <summary>12시=0, 시계 방향 증가, 0~1. (UI 좌표: y 아래로 증가)</summary>
        static float AngleFraction(Vector2 d)
        {
            float a = Mathf.Atan2(d.x, -d.y); // 위쪽 = 0
            if (a < 0) a += Mathf.PI * 2f;
            return a / (Mathf.PI * 2f);
        }

        static Vector2 PointOnRect(Rect r, float fraction)
        {
            float a = fraction * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
            var half = r.size * 0.5f;
            float tx = Mathf.Abs(dir.x) > 1e-5f ? half.x / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 1e-5f ? half.y / Mathf.Abs(dir.y) : float.MaxValue;
            return r.center + dir * Mathf.Min(tx, ty);
        }
    }
}
