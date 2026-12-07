using UnityEngine;
using UnityEngine.UI;

namespace XanaduYonder.Runtime
{
    internal enum UiIconKind { Home, Settings, Notebook, Close, Book, Restart, Back, Undo, Eraser, Pencil, Bell, Lock, Chevron, Star, MagicPencil, Repeat }

    // Small UI symbols are meshes rather than font glyphs, so their shape and centering
    // do not depend on the bundled CJK font or platform font fallback.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class UiIconGraphic : MaskableGraphic
    {
        [SerializeField] private UiIconKind kind;

        public UiIconKind Kind
        {
            get { return kind; }
            set { if (kind == value) return; kind = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds = GetPixelAdjustedRect();
            var size = Mathf.Min(bounds.width, bounds.height);
            if (size <= 0) return;
            var center = bounds.center;
            switch (kind)
            {
                case UiIconKind.Star:
                    RoundedStar(mesh, center, size);
                    break;
                case UiIconKind.Chevron:
                    Stroke(mesh, center, size, new Vector2(-.16f, .29f), new Vector2(.13f, 0));
                    Stroke(mesh, center, size, new Vector2(.13f, 0), new Vector2(-.16f, -.29f));
                    break;
                case UiIconKind.Lock:
                    Path(mesh, center, size, new[] {
                        new Vector2(-.30f, .03f), new Vector2(.30f, .03f),
                        new Vector2(.30f, -.36f), new Vector2(-.30f, -.36f), new Vector2(-.30f, .03f)
                    });
                    Path(mesh, center, size, new[] {
                        new Vector2(-.20f, .03f), new Vector2(-.20f, .24f), new Vector2(-.14f, .34f),
                        new Vector2(0, .39f), new Vector2(.14f, .34f), new Vector2(.20f, .24f), new Vector2(.20f, .03f)
                    });
                    Stroke(mesh, center, size, new Vector2(0, -.10f), new Vector2(0, -.23f));
                    break;
                case UiIconKind.Home:
                    Stroke(mesh, center, size, new Vector2(-.42f, .01f), new Vector2(0, .40f));
                    Stroke(mesh, center, size, new Vector2(0, .40f), new Vector2(.42f, .01f));
                    Path(mesh, center, size, new[]
                    {
                        new Vector2(-.30f, .09f), new Vector2(-.30f, -.36f),
                        new Vector2(-.11f, -.36f), new Vector2(-.11f, -.10f),
                        new Vector2(.11f, -.10f), new Vector2(.11f, -.36f),
                        new Vector2(.30f, -.36f), new Vector2(.30f, .09f)
                    });
                    break;
                case UiIconKind.Settings:
                    Gear(mesh, center, size);
                    break;
                case UiIconKind.Notebook:
                    Path(mesh, center, size, new[]
                    {
                        new Vector2(-.27f, -.41f), new Vector2(.39f, -.41f),
                        new Vector2(.39f, .41f), new Vector2(-.27f, .41f),
                        new Vector2(-.27f, -.41f)
                    });
                    Stroke(mesh, center, size, new Vector2(-.14f, -.41f), new Vector2(-.14f, .41f));
                    for (var i = -1; i <= 1; i++)
                    {
                        Stroke(mesh, center, size, new Vector2(-.39f, i * .25f), new Vector2(-.23f, i * .25f));
                        Stroke(mesh, center, size, new Vector2(-.01f, i * .18f), new Vector2(.25f, i * .18f));
                    }
                    break;
                case UiIconKind.Close:
                    Stroke(mesh, center, size, new Vector2(-.30f, -.30f), new Vector2(.30f, .30f));
                    Stroke(mesh, center, size, new Vector2(-.30f, .30f), new Vector2(.30f, -.30f));
                    break;
                case UiIconKind.Book:
                    Path(mesh, center, size, new[]
                    {
                        new Vector2(0, -.32f), new Vector2(-.18f, -.24f), new Vector2(-.42f, -.24f),
                        new Vector2(-.42f, .34f), new Vector2(-.18f, .34f), new Vector2(0, .26f),
                        new Vector2(.18f, .34f), new Vector2(.42f, .34f), new Vector2(.42f, -.24f),
                        new Vector2(.18f, -.24f), new Vector2(0, -.32f), new Vector2(0, .26f)
                    });
                    for (var i = 0; i < 2; i++)
                    {
                        Stroke(mesh, center, size, new Vector2(-.30f, .16f - i * .16f), new Vector2(-.13f, .12f - i * .16f));
                        Stroke(mesh, center, size, new Vector2(.13f, .12f - i * .16f), new Vector2(.30f, .16f - i * .16f));
                    }
                    break;
                case UiIconKind.Restart:
                    RestartArrow(mesh, center, size);
                    break;
                case UiIconKind.Repeat:
                    CircularArrow(mesh, center, size, 20, 155);
                    CircularArrow(mesh, center, size, 200, 335);
                    break;
                case UiIconKind.Back:
                    Stroke(mesh, center, size, new Vector2(-.36f, 0), new Vector2(.36f, 0));
                    Path(mesh, center, size, new[] {
                        new Vector2(-.08f, .29f), new Vector2(-.37f, 0), new Vector2(-.08f, -.29f)
                    });
                    break;
                case UiIconKind.Undo:
                    Path(mesh, center, size, new[] {
                        new Vector2(-.12f, .38f), new Vector2(-.37f, .14f), new Vector2(-.12f, -.10f)
                    });
                    Path(mesh, center, size, new[] {
                        new Vector2(-.36f, .14f), new Vector2(.10f, .14f), new Vector2(.25f, .10f),
                        new Vector2(.35f, -.01f), new Vector2(.37f, -.16f), new Vector2(.31f, -.29f),
                        new Vector2(.18f, -.35f), new Vector2(-.03f, -.35f)
                    });
                    break;
                case UiIconKind.Eraser:
                    Path(mesh, center, size, new[] {
                        new Vector2(-.38f, -.12f), new Vector2(.10f, .36f), new Vector2(.39f, .07f),
                        new Vector2(-.02f, -.34f), new Vector2(-.16f, -.34f), new Vector2(-.38f, -.12f)
                    });
                    Stroke(mesh, center, size, new Vector2(-.20f, .06f), new Vector2(.09f, -.23f));
                    Stroke(mesh, center, size, new Vector2(-.16f, -.34f), new Vector2(.40f, -.34f));
                    break;
                case UiIconKind.MagicPencil:
                    DrawMagicPencil(mesh, center, size);
                    break;
                case UiIconKind.Pencil:
                    Path(mesh, center, size, new[] {
                        new Vector2(-.38f, -.38f), new Vector2(-.28f, -.09f), new Vector2(.20f, .39f),
                        new Vector2(.39f, .20f), new Vector2(-.09f, -.28f), new Vector2(-.38f, -.38f)
                    });
                    Stroke(mesh, center, size, new Vector2(.08f, .27f), new Vector2(.27f, .08f));
                    Stroke(mesh, center, size, new Vector2(-.28f, -.09f), new Vector2(-.09f, -.28f));
                    break;
                case UiIconKind.Bell:
                    Path(mesh, center, size, new[] {
                        new Vector2(-.37f, -.21f), new Vector2(-.27f, -.08f), new Vector2(-.25f, .14f),
                        new Vector2(-.20f, .27f), new Vector2(-.10f, .34f), new Vector2(.10f, .34f),
                        new Vector2(.20f, .27f), new Vector2(.25f, .14f), new Vector2(.27f, -.08f),
                        new Vector2(.37f, -.21f), new Vector2(-.37f, -.21f)
                    });
                    Stroke(mesh, center, size, new Vector2(0, .34f), new Vector2(0, .43f));
                    Path(mesh, center, size, new[] {
                        new Vector2(-.10f, -.32f), new Vector2(-.06f, -.39f),
                        new Vector2(.06f, -.39f), new Vector2(.10f, -.32f)
                    });
                    break;
            }
        }

        private void Path(VertexHelper mesh, Vector2 center, float size, Vector2[] points)
        {
            for (var i = 1; i < points.Length; i++) Stroke(mesh, center, size, points[i - 1], points[i]);
        }

        private void RestartArrow(VertexHelper mesh, Vector2 center, float size)
        {
            const int segments = 40;
            const float radius = .365f, weight = .102f;
            const float inner = (radius - weight / 2) / radius;
            const float outer = (radius + weight / 2) / radius;
            var start = Vector2.left * radius;
            var previous = start;
            for (int i = 1; i <= segments; i++)
            {
                float angle = Mathf.Lerp(180, 510, i / (float)segments) * Mathf.Deg2Rad;
                var next = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Quad(mesh, center + size * inner * previous, center + size * outer * previous,
                    center + size * outer * next, center + size * inner * next);
                previous = next;
            }
            Cap(mesh, center + size * start, size * weight / 2);
            Stroke(mesh, center, size, previous, previous + new Vector2(.035f, .17f), weight);
            Stroke(mesh, center, size, previous, previous + new Vector2(.17f, 0), weight);
        }

        // The first four points outline the barrel. The next six trace a bolt-shaped
        // opening so the button surface shows through in both enabled and disabled states.
        private static readonly Vector2[] MagicBarrel =
        {
            new Vector2(-.16f, .36f), new Vector2(.16f, .36f),
            new Vector2(.16f, -.35f), new Vector2(-.16f, -.35f),
            new Vector2(-.065f, .29f), new Vector2(.007f, .085f),
            new Vector2(.078f, .154f), new Vector2(.075f, -.25f),
            new Vector2(.006f, -.025f), new Vector2(-.073f, -.095f)
        };
        private static readonly int[] MagicBarrelTriangles =
        {
            3, 7, 8,   3, 8, 9,   0, 3, 9,   9, 4, 0,
            1, 4, 5,   1, 5, 6,   1, 6, 7,   7, 2, 1,
            4, 1, 0,   7, 3, 2
        };

        private void DrawMagicPencil(VertexHelper mesh, Vector2 center, float size)
        {
            // Construct on the pencil's own axes, then rotate towards the upper right.
            Vector2 Point(float x, float y) => center + new Vector2(x + y, y - x) * (size * .70710678f);
            int first = mesh.currentVertCount;
            foreach (var point in MagicBarrel)
                mesh.AddVert(Point(point.x, point.y), color, Vector2.zero);
            for (int i = 0; i < MagicBarrelTriangles.Length; i += 3)
                mesh.AddTriangle(first + MagicBarrelTriangles[i], first + MagicBarrelTriangles[i + 1],
                    first + MagicBarrelTriangles[i + 2]);

            // Outline the exposed wood and fill the graphite tip.
            Quad(mesh, Point(-.16f, -.35f), Point(-.125f, -.35f), Point(-.044f, -.555f), Point(0, -.655f));
            Quad(mesh, Point(.125f, -.35f), Point(.16f, -.35f), Point(0, -.655f), Point(.044f, -.555f));
            first = mesh.currentVertCount;
            mesh.AddVert(Point(-.055f, -.55f), color, Vector2.zero);
            mesh.AddVert(Point(.055f, -.55f), color, Vector2.zero);
            mesh.AddVert(Point(0, -.655f), color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);

            // A gap separates the rounded eraser from the solid barrel.
            Quad(mesh, Point(-.16f, .402f), Point(.16f, .402f), Point(.16f, .445f), Point(-.16f, .445f));
            first = mesh.currentVertCount;
            mesh.AddVert(Point(0, .445f), color, Vector2.zero);
            const int steps = 16;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.PI * i / steps;
                mesh.AddVert(Point(.16f * Mathf.Cos(angle), .445f + .16f * Mathf.Sin(angle)), color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(first, first + i, first + i + 1);
            }
        }

        private void CircularArrow(VertexHelper mesh, Vector2 center, float size, float start, float end)
        {
            const int steps = 18;
            const float radius = .34f;
            var previous = new Vector2(Mathf.Cos(start * Mathf.Deg2Rad), Mathf.Sin(start * Mathf.Deg2Rad)) * radius;
            for (var i = 1; i <= steps; i++)
            {
                var angle = Mathf.Lerp(start, end, (float)i / steps) * Mathf.Deg2Rad;
                var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                Stroke(mesh, center, size, previous, point);
                previous = point;
            }
            var direction = new Vector2(-Mathf.Sin(end * Mathf.Deg2Rad), Mathf.Cos(end * Mathf.Deg2Rad));
            var normal = new Vector2(-direction.y, direction.x);
            Stroke(mesh, center, size, previous, previous - direction * .17f + normal * .12f);
            Stroke(mesh, center, size, previous, previous - direction * .17f - normal * .12f);
        }

        private void Stroke(VertexHelper mesh, Vector2 center, float size, Vector2 start, Vector2 end, float weight = .07f)
        {
            var a = center + start * size;
            var b = center + end * size;
            var delta = b - a;
            var radius = size * weight * .5f;
            var normal = new Vector2(-delta.y, delta.x).normalized * radius;
            Quad(mesh, a - normal, a + normal, b + normal, b - normal);
            Cap(mesh, a, radius);
            Cap(mesh, b, radius);
        }

        private void Cap(VertexHelper mesh, Vector2 center, float radius)
        {
            const int segments = 10;
            var first = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            for (var i = 0; i < segments; i++)
            {
                var angle = i * Mathf.PI * 2 / segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color, Vector2.zero);
            }
            for (var i = 0; i < segments; i++) mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % segments);
        }

        // Round the outer tips and inner corners of the same five-point silhouette.
        private void RoundedStar(VertexHelper mesh, Vector2 center, float size)
        {
            var first = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            const int steps = 4;
            for (var i = 0; i < 10; i++)
            {
                var corner = StarPoint(i);
                var start = Vector2.Lerp(corner, StarPoint(i - 1), .23f);
                var end = Vector2.Lerp(corner, StarPoint(i + 1), .23f);
                for (var j = 0; j <= steps; j++)
                {
                    var t = j / (float)steps;
                    var point = Vector2.Lerp(Vector2.Lerp(start, corner, t), Vector2.Lerp(corner, end, t), t);
                    mesh.AddVert(center + (point + new Vector2(0, -.045f)) * size, color, Vector2.zero);
                }
            }
            var count = 10 * (steps + 1);
            for (var i = 0; i < count; i++) mesh.AddTriangle(first, first + i + 1, first + (i + 1) % count + 1);
        }

        private static Vector2 StarPoint(int i)
        {
            var angle = (90 - 36 * i) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ((i & 1) == 0 ? .5f : .245f);
        }

        private void Gear(VertexHelper mesh, Vector2 center, float size)
        {
            const int segments = 64;
            for (var i = 0; i < segments; i++)
            {
                var next = (i + 1) % segments;
                var angle = i * Mathf.PI * 2 / segments;
                var nextAngle = next * Mathf.PI * 2 / segments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var nextDirection = new Vector2(Mathf.Cos(nextAngle), Mathf.Sin(nextAngle));
                var radius = i % 8 < 2 || i % 8 > 5 ? .35f : .47f;
                var nextRadius = next % 8 < 2 || next % 8 > 5 ? .35f : .47f;
                Quad(mesh, center + direction * (size * .17f), center + direction * (size * radius),
                    center + nextDirection * (size * nextRadius), center + nextDirection * (size * .17f));
            }
        }

        private void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var first = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
