using System;
using System.IO;
using UnityEngine;

namespace XanaduYonder.Runtime.BakeryBasket
{
    internal static class BakeryOpeningPoses
    {
        internal const int Seed = 47;
        internal const int Format = 3;
        internal const string ResourcePath = "BakeryBasket/OpeningPoses";
        private static readonly Lazy<Pose[][]> Openings = new Lazy<Pose[][]>(Load);

        internal static Pose[] Get(int seed, BakeryTheme theme) =>
            seed == Seed ? Openings.Value?[(int)theme] : null;

        internal static int LayoutSignature(BakeryTheme theme)
        {
            // Bump the recipe when shape generation or the delivery algorithm changes.
            int hash = theme == BakeryTheme.Produce ? 202612062 : 1;
            void Add(int value) => hash = unchecked((hash ^ value) * 16777619);
            Add((int)theme);
            Add(BakeryBasketGeometry.PhysicalSignature(theme == BakeryTheme.Produce));
            var catalog = BakeryThemeCatalog.Get(theme);
            foreach (var length in catalog.Lengths) Add(Mathf.RoundToInt(length * 1000));
            var round = catalog.CreateRound(Seed);
            for (int id = 0; id < round.PieceCount; id++) Add(round.KindOf(id));
            return hash;
        }

        private static Pose[][] Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || asset.dataSize < 3 * sizeof(int)) return null;
            using var stream = new MemoryStream(asset.bytes, false);
            using var reader = new BinaryReader(stream);
            int themeCount = BakeryThemeCatalog.All.Count;
            if (reader.ReadInt32() != Format || reader.ReadInt32() != Seed || reader.ReadInt32() != themeCount) return null;
            var layouts = new Pose[themeCount][];
            for (int index = 0; index < themeCount; index++)
            {
                if (stream.Length - stream.Position < 3 * sizeof(int)) return null;
                int theme = reader.ReadInt32();
                int count = reader.ReadInt32();
                int signature = reader.ReadInt32();
                if ((uint)theme >= (uint)themeCount || layouts[theme] != null || signature != LayoutSignature((BakeryTheme)theme) || count <= 0 ||
                    count > (stream.Length - stream.Position) / (7 * sizeof(float))) return null;
                float heightLimit = theme == (int)BakeryTheme.Produce ? BakeryBasketGeometry.MarketDepth + 5 : 10;
                var poses = new Pose[count];
                for (int id = 0; id < poses.Length; id++)
                {
                    var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    if (!(Mathf.Abs(position.x) < 4 && Mathf.Abs(position.z) < 4 && position.y > -.45f && position.y < heightLimit &&
                        Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1) < .01f)) return null;
                    poses[id] = new Pose(position, rotation);
                }
                layouts[theme] = poses;
            }
            return stream.Position == stream.Length ? layouts : null;
        }
    }
}
