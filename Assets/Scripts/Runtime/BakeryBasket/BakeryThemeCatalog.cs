using System;
using System.Collections.Generic;
using XanaduYonder.Core.BakeryBasket;

namespace XanaduYonder.Runtime.BakeryBasket
{
    // Values 0 and 1 were saved by the first release of the theme picker.
    internal enum BakeryTheme { Pastry = 0, Jade = 1, Produce = 2, Desk = 3 }

    internal sealed class BakeryThemeCatalog
    {
        // World-space dimensions are calibrated against the visible picks in the 6.34-unit mouth,
        // including the foreshortening of corn, potatoes and ginger deep in the crate.
        private static readonly float[] ProduceLengths =
            { 2.78f, 2.05f, 1.23f, 2.80f, 2.54f, 2.04f, 1.27f, 2.02f, 2.23f, 1.24f, .98f,
              1.90f, 2.64f, 2.19f, 1.40f, 1.74f, 1.86f, 2.13f, 2.13f, 2.32f, 2.35f, 1.76f };

        private static readonly BakeryThemeCatalog[] Entries =
        {
            new BakeryThemeCatalog(BakeryTheme.Pastry, "烘焙", BakeryFood.Names, BakeryFood.Create),
            new BakeryThemeCatalog(BakeryTheme.Jade, "青玉", BakeryFood.JadeNames, BakeryFood.CreateJade),
            new BakeryThemeCatalog(BakeryTheme.Produce, "菜市场", BakeryFood.ProduceNames, BakeryFood.CreateProduce, ProduceLengths),
            new BakeryThemeCatalog(BakeryTheme.Desk, "书桌", BakeryFood.DeskNames, BakeryFood.CreateDesk)
        };

        internal static IReadOnlyList<BakeryThemeCatalog> All { get; } = Array.AsReadOnly(Entries);

        internal static BakeryTheme FromSavedValue(int value) =>
            (uint)value < (uint)Entries.Length ? Entries[value].Theme : BakeryTheme.Pastry;

        internal static BakeryThemeCatalog Get(BakeryTheme theme) => Entries[(int)theme];
        internal BakeryRound CreateRound(int seed) =>
            Theme == BakeryTheme.Produce ? BakeryRound.CreateMarket(seed) : new BakeryRound(seed);

        internal readonly BakeryTheme Theme;
        internal readonly string Title;
        internal readonly string[] Names;
        internal readonly IReadOnlyList<float> Lengths;
        internal readonly Func<int, BakeryFood.Shape> CreateShape;
        private BakeryThemeCatalog(BakeryTheme theme, string title, string[] names, Func<int, BakeryFood.Shape> createShape,
            float[] lengths = null)
        {
            Theme = theme;
            Title = title;
            Names = names;
            CreateShape = createShape;
            Lengths = Array.AsReadOnly(lengths ?? BakeryFood.Lengths);
        }
    }
}
