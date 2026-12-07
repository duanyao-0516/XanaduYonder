using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace XanaduYonder.Runtime.BakeryBasket
{
    // Meshes, pick trees and collider hulls are shared across all pieces of a theme.
    internal sealed class BakeryModelCache : IDisposable
    {
        internal readonly GameObject[] Prefabs;
        internal readonly BakeryFood.Shape[] Shapes;
        internal readonly Bounds?[] Bounds;
        internal readonly Mesh[][] Hulls;
        internal readonly Dictionary<Mesh, BakeryMesh> Picks = new Dictionary<Mesh, BakeryMesh>();
        internal readonly Dictionary<Mesh, Mesh> Outlines = new Dictionary<Mesh, Mesh>();
        private readonly List<Mesh> owned = new List<Mesh>();

        internal BakeryModelCache(BakeryThemeCatalog catalog)
        {
            int count = catalog.Names.Length;
            Prefabs = new GameObject[count];
            Shapes = new BakeryFood.Shape[count];
            Bounds = new Bounds?[count];
            Hulls = new Mesh[count][];
            try { Load(catalog); }
            catch { Dispose(); throw; }
        }

        private void Load(BakeryThemeCatalog catalog)
        {
            for (int kind = 0; kind < Shapes.Length; kind++)
            {
                if (catalog.Theme == BakeryTheme.Pastry && BakeryFood.IsImported(kind))
                {
                    Prefabs[kind] = Resources.Load<GameObject>("BakeryBasket/Models/" + catalog.Names[kind]);
                    continue;
                }
                var shape = catalog.CreateShape(kind);
                Shapes[kind] = shape;
                Own(shape.Surface);
                owned.AddRange(shape.ContactParts);
            }
        }

        internal Mesh Own(Mesh mesh)
        {
            owned.Add(mesh);
            return mesh;
        }

        public void Dispose()
        {
            foreach (var mesh in owned) Object.Destroy(mesh);
            owned.Clear();
        }
    }
}
