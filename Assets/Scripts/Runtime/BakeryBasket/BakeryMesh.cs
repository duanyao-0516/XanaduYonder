using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XanaduYonder.Runtime.BakeryBasket
{
    // A ray uses the same triangles as the camera, independent of the broad physics hulls.
    internal sealed class BakeryMesh
    {
        private const float ParallelToleranceSquared = .000000000001f;
        private const int LeafSize = 12;
        private readonly Triangle[] triangles;
        private readonly Node[] nodes;

        private readonly struct Triangle
        {
            public readonly Vector3 A, Edge1, Edge2;
            public readonly Bounds Bounds;

            public Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                A = a;
                Edge1 = b - a;
                Edge2 = c - a;
                var bounds = new Bounds(a, Vector3.zero);
                bounds.Encapsulate(b);
                bounds.Encapsulate(c);
                Bounds = bounds;
            }
        }

        private struct Node
        {
            public Bounds Bounds;
            public int Start, Count, Left, Right;
        }

        public BakeryMesh(Mesh mesh)
        {
            var positions = mesh.vertices;
            var indices = mesh.triangles;
            triangles = new Triangle[indices.Length / 3];
            for (int i = 0; i < triangles.Length; i++)
                triangles[i] = new Triangle(positions[indices[i*3]], positions[indices[i*3+1]], positions[indices[i*3+2]]);
            var tree = new List<Node>();
            BuildNode(tree, 0, triangles.Length);
            nodes = tree.ToArray();
        }

        private int BuildNode(List<Node> tree, int first, int count)
        {
            var node = new Node { Start = first, Count = count, Bounds = triangles[first].Bounds };
            for (int i = first + 1; i < first + count; i++) node.Bounds.Encapsulate(triangles[i].Bounds);
            int index = tree.Count;
            tree.Add(node);
            if (count <= LeafSize) return index;
            Vector3 size = node.Bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            float midpoint = node.Bounds.center[axis];
            int left = first;
            int right = first + count - 1;
            while (left <= right)
            {
                if (triangles[left].Bounds.center[axis] < midpoint) { left++; continue; }
                (triangles[left], triangles[right]) = (triangles[right], triangles[left]);
                right--;
            }
            int split = left - first;
            // Keep the tree bounded for meshes with many coincident centroids.
            if (split < count / 8 || count - split < count / 8) split = count / 2;
            node.Count = 0;
            node.Left = BuildNode(tree, first, split);
            node.Right = BuildNode(tree, first + split, count - split);
            tree[index] = node;
            return index;
        }

        public bool Intersect(Ray ray, Transform surface, ref float distance)
        {
            Matrix4x4 inverse = surface.worldToLocalMatrix;
            Vector3 direction = inverse.MultiplyVector(ray.direction);
            var boundsRay = new Ray(inverse.MultiplyPoint3x4(ray.origin), direction);
            return IntersectNode(0, boundsRay, direction, ref distance);
        }

        private bool IntersectNode(int index, Ray ray, Vector3 direction, ref float distance)
        {
            Node node = nodes[index];
            if (!node.Bounds.IntersectRay(ray)) return false;
            if (node.Count == 0)
            {
                bool left = IntersectNode(node.Left, ray, direction, ref distance);
                return IntersectNode(node.Right, ray, direction, ref distance) || left;
            }
            bool hit = false;
            for (int i = node.Start; i < node.Start + node.Count; i++)
            {
                Triangle triangle = triangles[i];
                Vector3 perpendicular = Vector3.Cross(direction, triangle.Edge2);
                float determinant = Vector3.Dot(triangle.Edge1, perpendicular);
                // Baked FBX units vary, so the parallel test uses the angle rather than triangle area.
                if (determinant <= 0 || determinant * determinant <=
                    ParallelToleranceSquared * triangle.Edge1.sqrMagnitude * perpendicular.sqrMagnitude) continue;
                Vector3 offset = ray.origin - triangle.A;
                float u = Vector3.Dot(offset, perpendicular) / determinant;
                if (u < 0 || u > 1) continue;
                Vector3 cross = Vector3.Cross(offset, triangle.Edge1);
                float v = Vector3.Dot(direction, cross) / determinant;
                if (v < 0 || u + v > 1) continue;
                float depth = Vector3.Dot(triangle.Edge2, cross) / determinant;
                if (depth <= 0 || depth >= distance) continue;
                distance = depth;
                hit = true;
            }
            return hit;
        }

        public static Mesh Outline(Mesh source)
        {
            var shell = Object.Instantiate(source);
            var points = shell.vertices;
            var normals = shell.normals;
            // Imported material seams may duplicate vertices. Weld the normals for the outline only.
            var smoothing = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < points.Length; i++)
            {
                smoothing.TryGetValue(points[i], out var normal);
                smoothing[points[i]] = normal + normals[i];
            }
            for (int i = 0; i < points.Length; i++) normals[i] = smoothing[points[i]].normalized;
            shell.normals = normals;
            return shell;
        }
    }

    internal static class BakeryBasketGeometry
    {
        internal const float MouthRadius = 3.17f;
        internal const float TaperedBottom = .84f;
        internal const float TaperedDepth = 2.9f;
        private const int Sides = 36;

        public static Mesh Create()
        {
            const float bottom = TaperedBottom;
            const float depth = TaperedDepth;
            var points = new List<Vector3>();
            var triangles = new List<int>[4] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            var mesh = new Mesh { name = "Tapered basket" };
            Ring(bottom, 0, MouthRadius, depth, true, 0);
            Ring(MouthRadius, depth, MouthRadius + .07f, depth + .055f, true, 1);
            Ring(MouthRadius + .07f, depth + .055f, MouthRadius + .15f, depth, true, 1);
            Ring(bottom + .13f, -.12f, MouthRadius + .15f, depth, false, 2);
            int floor = points.Count;
            points.Add(Vector3.zero);
            for (int i = 0; i < Sides; i++) points.Add(Point(i, bottom, 0));
            for (int i = 0; i < Sides; i++)
                triangles[3].AddRange(new[] { floor, floor + 1 + i, floor + 1 + (i + 1) % Sides });
            mesh.SetVertices(points);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            void Ring(float lowRadius, float lowY, float highRadius, float highY, bool reverse, int material)
            {
                int index = points.Count;
                for (int i = 0; i < Sides; i++)
                {
                    points.Add(Point(i, lowRadius, lowY));
                    points.Add(Point(i, highRadius, highY));
                }
                for (int i = 0; i < Sides; i++)
                {
                    int a = index + 2 * i;
                    int b = index + 2 * ((i + 1) % Sides);
                    if (reverse) triangles[material].AddRange(new[] { a, b + 1, b, a, a + 1, b + 1 });
                    else triangles[material].AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
            }
        }

        public static Mesh RetainingWall(float depth, bool market)
        {
            int sides = market ? MarketSegments : Sides;
            var points = new Vector3[sides * 2];
            var triangles = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                int a = 2 * i;
                int b = 2 * ((i + 1) % sides);
                points[a] = market ? MarketPoint(i, MouthRadius, depth - .01f) : Point(i, MouthRadius, depth - .01f);
                points[a + 1] = market ? MarketPoint(i, MouthRadius + .15f, depth + 6) : Point(i, MouthRadius + .23f, depth + 4.25f);
                int t = i * 6;
                triangles[t] = a;
                triangles[t + 1] = b + 1;
                triangles[t + 2] = b;
                triangles[t + 3] = a;
                triangles[t + 4] = a + 1;
                triangles[t + 5] = b + 1;
            }
            return new Mesh { name = "Basket containment mesh", vertices = points, triangles = triangles };
        }

        internal const float MarketFloor = 1.05f;
        internal const float MarketDepth = 30.6f;
        internal const float MarketCameraDistance = 176f;
        private const float KneeRadius = 1.50f;
        private const float KneeHeight = 8.3f;
        private const float ShoulderRadius = 1.86f;
        private const float ShoulderHeight = 18.7f;
        private const float GrateRadius = 2.65f;
        private const float GrateHeight = 27.0f;
        private const int MarketSegments = 56;

        internal static int PhysicalSignature(bool market)
        {
            int hash = Mathf.RoundToInt(MouthRadius * 1000);
            foreach (var dimension in market
                ? new[] { MarketFloor, KneeRadius, KneeHeight, ShoulderRadius, ShoulderHeight, GrateRadius, GrateHeight, MarketDepth }
                : new[] { TaperedBottom, TaperedDepth })
                hash = unchecked((hash ^ Mathf.RoundToInt(dimension * 1000)) * 16777619);
            return hash;
        }

        // One rounded rectangle describes the contact bowl, visible ribs and retaining lip.
        private static Vector3 MarketPoint(int index, float r, float y)
        {
            const int sideSteps = MarketSegments / 4;
            int side = index % MarketSegments / sideSteps;
            int step = index % sideSteps;
            float corner = MarketCorner(r);
            float edge = r - corner;
            float x, z;
            if (step < 10)
            {
                x = Mathf.Lerp(-edge, edge, step / 10f);
                z = r;
            }
            else
            {
                float angle = (step - 10) * Mathf.PI / 8;
                x = edge + corner * Mathf.Sin(angle);
                z = edge + corner * Mathf.Cos(angle);
            }
            return side switch
            {
                0 => new Vector3(x, y, z), 1 => new Vector3(z, y, -x),
                2 => new Vector3(-x, y, -z), _ => new Vector3(-z, y, x)
            };
        }

        private static float MarketCorner(float radius)
        {
            // The square mouth gives way to a rounded well. Pieces at equal depth can roll
            // towards the middle instead of hanging in four full-depth square corners.
            if (radius <= GrateRadius) return radius * .90f;
            if (radius >= MouthRadius) return radius * .095f;
            return Mathf.Lerp(GrateRadius * .90f, MouthRadius * .095f,
                Mathf.InverseLerp(GrateRadius, MouthRadius, radius));
        }

        private static float MarketSpan(float radius, float across)
        {
            float corner = MarketCorner(radius), edge = radius - corner;
            float distance = Mathf.Max(0, Mathf.Abs(across) - edge);
            return edge + Mathf.Sqrt(Mathf.Max(0, corner * corner - distance * distance));
        }

        private static float GrateY(float x, float z)
        {
            float lo = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)), hi = GrateRadius;
            for (int i = 0; i < 13; i++)
            {
                float radius = (lo + hi) * .5f;
                if (Mathf.Abs(z) > MarketSpan(radius, x)) lo = radius;
                else hi = radius;
            }
            return hi <= KneeRadius ? KneeHeight * Mathf.InverseLerp(MarketFloor, KneeRadius, hi) :
                hi <= ShoulderRadius ? Mathf.Lerp(KneeHeight, ShoulderHeight, Mathf.InverseLerp(KneeRadius, ShoulderRadius, hi)) :
                Mathf.Lerp(ShoulderHeight, GrateHeight, Mathf.InverseLerp(ShoulderRadius, GrateRadius, hi));
        }

        internal static Mesh MarketContact()
        {
            var mesh = new CrateMesh(1);
            for (int i = 0; i < MarketSegments; i++)
            {
                int j = i + 1;
                mesh.Triangle(Vector3.zero, MarketPoint(i, MarketFloor, 0), MarketPoint(j, MarketFloor, 0), 0);
                mesh.Band(i, MarketFloor, 0, KneeRadius, KneeHeight, 0);
                mesh.Band(i, KneeRadius, KneeHeight, ShoulderRadius, ShoulderHeight, 0);
                mesh.Band(i, ShoulderRadius, ShoulderHeight, GrateRadius, GrateHeight, 0);
                mesh.Band(i, GrateRadius, GrateHeight, MouthRadius, MarketDepth, 0);
            }
            return mesh.Build("Market crate contact");
        }

        internal static Mesh MarketCrate()
        {
            var mesh = new CrateMesh(7);
            for (int i = 0; i < MarketSegments; i++)
            {
                mesh.Band(i, GrateRadius - .04f, GrateHeight - .07f, GrateRadius + .015f, GrateHeight + .035f, 0);
                for (int rail = 0; rail <= 3; rail++)
                {
                    float lower = rail * .287f, upper = lower + .087f;
                    mesh.Band(i, Mathf.Lerp(GrateRadius, MouthRadius, lower), Mathf.Lerp(GrateHeight, MarketDepth, lower),
                        Mathf.Lerp(GrateRadius, MouthRadius, upper), Mathf.Lerp(GrateHeight, MarketDepth, upper), 0);
                }
                // Cross posts occupy a fraction of each straight section and the whole rounded corner.
                float fraction = i % 14 >= 10 ? 1 : .24f;
                var a = MarketPoint(i, GrateRadius, GrateHeight);
                var b = MarketPoint(i, MouthRadius, MarketDepth);
                mesh.Quad(a, b, Vector3.Lerp(b, MarketPoint(i + 1, MouthRadius, MarketDepth), fraction),
                    Vector3.Lerp(a, MarketPoint(i + 1, GrateRadius, GrateHeight), fraction), 2);
                mesh.Band(i, MouthRadius - .02f, MarketDepth - .09f, MouthRadius, MarketDepth, 0);
                mesh.Band(i, MouthRadius, MarketDepth, MouthRadius + .115f, MarketDepth + .025f, 1);
                mesh.Band(i, MouthRadius + .115f, MarketDepth + .025f, MouthRadius + .14f, MarketDepth - .065f, 0);
            }

            // The gaps show the cloth below. Contacts bridge the narrow slots so thin stems
            // cannot fall through. Picking still intersects the actual visible slats and models.
            for (int strip = -12; strip <= 12; strip++)
                Slat(strip * (GrateRadius / 12.5f), .066f, false);
            for (int strip = -5; strip <= 5; strip++)
                Slat(strip * (GrateRadius / 5.4f), .06f, true);
            const float clothHalf = (MouthRadius + .10f) * (1 + MarketDepth / MarketCameraDistance);
            const int checks = 14;
            for (int z = 0; z < checks; z++)
                for (int x = 0; x < checks; x++)
                {
                    float x0 = Mathf.Lerp(-clothHalf, clothHalf, x / (float)checks);
                    float x1 = Mathf.Lerp(-clothHalf, clothHalf, (x + 1) / (float)checks);
                    float z0 = Mathf.Lerp(-clothHalf, clothHalf, z / (float)checks);
                    float z1 = Mathf.Lerp(-clothHalf, clothHalf, (z + 1) / (float)checks);
                    int color = (x % 6 == 1 || z % 6 == 1) ? 6 : (x + z) % 2 == 0 ? 4 : 5;
                    mesh.Quad(new Vector3(x0, -.18f, z0), new Vector3(x0, -.18f, z1),
                        new Vector3(x1, -.18f, z1), new Vector3(x1, -.18f, z0), color);
                }
            return mesh.Build("Slotted market crate");

            void Slat(float offset, float halfWidth, bool cross)
            {
                // The slats bend along the same square funnel as the contact surface.
                const int sections = 40;
                for (int j = 0; j < sections; j++)
                {
                    float near = j / (float)sections, far = (j + 1) / (float)sections;
                    Vector3 a = Vertex(-halfWidth, near), b = Vertex(-halfWidth, far);
                    Vector3 c = Vertex(halfWidth, far), d = Vertex(halfWidth, near);
                    mesh.Quad(a, b, c, d, cross ? 2 : 3);
                    var under = Vector3.down * .065f;
                    mesh.Quad(b, a, a + under, b + under, 2);
                    mesh.Quad(d, c, c + under, d + under, 2);
                }
                Vector3 Vertex(float side, float along)
                {
                    float across = offset + side;
                    along = (2 * along - 1) * MarketSpan(GrateRadius, across);
                    float height = GrateY(across, along);
                    if (cross) height -= .04f;
                    return cross ? new Vector3(along, height, -across) : new Vector3(across, height, along);
                }
            }
        }

        private sealed class CrateMesh
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int>[] faces;

            internal CrateMesh(int paints)
            {
                faces = new List<int>[paints];
                for (int i = 0; i < paints; i++) faces[i] = new List<int>();
            }

            internal void Band(int i, float lowRadius, float lowY, float highRadius, float highY, int paint)
                => Quad(MarketPoint(i, lowRadius, lowY), MarketPoint(i, highRadius, highY),
                    MarketPoint(i + 1, highRadius, highY), MarketPoint(i + 1, lowRadius, lowY), paint);

            internal void Triangle(Vector3 a, Vector3 b, Vector3 c, int paint)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                faces[paint].Add(n); faces[paint].Add(n + 1); faces[paint].Add(n + 2);
            }

            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int paint)
            {
                Triangle(a, b, c, paint);
                Triangle(a, c, d, paint);
            }

            internal Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.subMeshCount = faces.Length;
                for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static Vector3 Point(int index, float radius, float y)
        {
            float angle = index * Mathf.PI * 2 / Sides;
            return new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius);
        }
    }
}
