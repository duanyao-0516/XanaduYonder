using System;
using System.Collections.Generic;
using UnityEngine;

namespace XanaduYonder.Runtime.BakeryBasket
{
    internal static partial class BakeryFood
    {
        internal static readonly string[] ProduceNames =
        {
            "白萝卜", "藕段", "红甜椒", "青尖椒", "长山药", "带棱绿瓜", "红圆果", "胡萝卜", "茄子", "西兰花", "浅帽菇",
            "扁豆荚", "葱", "玉米", "白身灰尾鹅", "绿菜球鹅", "土豆", "姜", "白菜", "长斑皮瓜", "南瓜鹅", "紫洋葱鹅"
        };

        private static readonly Color ProduceLeafDark = UiFactory.Hex("397644");
        private static readonly Color ProduceLeafLight = UiFactory.Hex("A0C565");
        private static readonly Color ProduceStem = UiFactory.Hex("805B31");

        internal static Shape CreateProduce(int kind)
        {
            switch (kind)
            {
                case 0: return MarketDaikon();
                case 1: return MarketLotus();
                case 2: return ProducePepper();
                case 3: return MarketGreenPepper();
                case 4: return MarketYam();
                case 5: return MarketGourd(false);
                case 6: return ProduceApple();
                case 7: return ProduceCarrot();
                case 8: return ProduceEggplant();
                case 9: return MarketBroccoli();
                case 10: return ProduceMushroom();
                case 11: return MarketBean();
                case 12: return MarketScallion();
                case 13: return ProduceCorn();
                case 14: return MarketGoose(GooseCoat.White);
                case 15: return MarketGoose(GooseCoat.Cabbage);
                case 16: return MarketPotato();
                case 17: return MarketGinger();
                case 18: return MarketCabbage();
                case 19: return MarketGourd(true);
                case 20: return MarketGoose(GooseCoat.Pumpkin);
                case 21: return MarketGoose(GooseCoat.Onion);
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static Shape ProduceApple()
        {
            Vector3[] profile = Profile(.006f,-.38f, .20f,-.427f, .35f,-.375f, .44f,-.25f, .499f,-.05f,
                .51f,.18f, .46f,.33f, .32f,.415f, .18f,.406f, .006f,.315f);
            Color scarlet = UiFactory.Hex("AE364A");
            Color red = UiFactory.Hex("EC6470");
            Color blush = UiFactory.Hex("FA9A86");
            Vector3 Point(float u, float v) => Flute(Turn(profile, u, v, 1, .93f), u, v, 5, .063f);
            Color Paint(float u, float v, Vector3 p)
            {
                float falloff = .48f + .25f * Mathf.Sin(u * Tau + .35f) + .18f * Mathf.InverseLerp(-.25f, .38f, p.y);
                float streak = Mathf.Pow(.5f + .5f * Mathf.Cos(u * Tau * 14 + .9f * Mathf.Sin(v * 10)), 7);
                return Finish(Color.Lerp(Color.Lerp(scarlet, red, falloff), blush, streak * .11f), .34f);
            }
            var stem = ProduceStalk(new Vector3(0,.325f,0), new Vector3(.05f,.57f,-.016f), .032f, ProduceStem);
            var leaf = ProduceLeaf(new Vector3(.026f,.48f,0), new Vector3(.31f,.525f,.135f), .089f, .047f, true);
            return Assemble(new[] { Surface(27, 15, Point, Paint, true), stem, leaf },
                new[] { Surface(12, 9, Point, null, true) });
        }

        private static Shape ProduceEggplant()
        {
            Vector3[] profile = Profile(.002f,-.67f, .19f,-.64f, .32f,-.54f, .373f,-.39f, .352f,-.20f,
                .29f,.02f, .23f,.23f, .19f,.40f, .135f,.52f, .002f,.56f);
            Color plum = UiFactory.Hex("592057");
            Color purple = UiFactory.Hex("B83D99");
            Color calyx = UiFactory.Hex("87A755");
            Vector3 Point(float u, float v)
            {
                var p = Turn(profile, u, v, 1, .87f);
                p.x += .18f * Mathf.Pow(Mathf.InverseLerp(-.37f, .52f, p.y), 1.65f);
                return p;
            }
            Color Paint(float u, float v, Vector3 p)
            {
                float sheen = .23f + .48f * Mathf.Pow(.5f + .5f * Mathf.Cos(u * Tau - .75f), 1.7f);
                float sepals = .365f + .095f * Mathf.Cos(u * Tau * 6 + .4f);
                float cap = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(sepals - .026f, sepals + .025f, p.y));
                return Finish(Color.Lerp(Color.Lerp(plum, purple, sheen), calyx, cap), Mathf.Lerp(.89f, .29f, cap));
            }
            var stem = ProduceStalk(new Vector3(.18f,.51f,0), new Vector3(.28f,.722f,-.078f), .051f, calyx);
            return Assemble(new[] { Surface(27, 16, Point, Paint, true), stem },
                new[] { Surface(12, 8, Point, null, true) });
        }

        private static Shape ProduceCorn()
        {
            Color shade = UiFactory.Hex("D7A64C");
            Color kernel = UiFactory.Hex("FCE0A0");
            Color tip = UiFactory.Hex("FFF1C6");
            Vector3[] profile = Profile(.002f,-.57f, .16f,-.55f, .245f,-.44f, .256f,-.12f, .24f,.18f,
                .211f,.40f, .143f,.55f, .002f,.59f);
            float Kernels(float u, float y)
            {
                float along = .5f + .5f * Mathf.Cos((y * 9.5f + .045f * Mathf.Sin(u * Tau * 5)) * Tau);
                float across = .5f + .5f * Mathf.Cos(u * Tau * 11);
                return Mathf.Pow(along * across, .41f);
            }
            Vector3 Point(float u, float v)
            {
                var p = Turn(profile, u, v, 1, .9f);
                float swell = .94f + .19f * Kernels(u, p.y);
                return new Vector3(p.x * swell, p.y, p.z * swell);
            }
            Color Paint(float u, float v, Vector3 p)
            {
                var color = Color.Lerp(shade, kernel, .16f + .84f * Kernels(u, p.y));
                return Finish(Color.Lerp(color, tip, Mathf.InverseLerp(.32f, .58f, p.y) * .57f), .57f);
            }
            var husk1 = ProduceLeaf(new Vector3(.035f,-.57f,.015f), new Vector3(.257f,.25f,.115f), .132f, .10f, true);
            var husk2 = ProduceLeaf(new Vector3(-.017f,-.57f,-.02f), new Vector3(-.263f,.072f,-.126f), .135f, .109f, false);
            return Assemble(new[] { Surface(44, 32, Point, Paint, true), husk1, husk2 },
                new[] { Surface(12, 8, (u, v) => Turn(profile, u, v, 1.05f, .96f), null, true) });
        }

        private static Shape ProduceMushroom()
        {
            Vector3[] top = Profile(.002f,.009f, .24f,.016f, .366f,-.041f, .47f,-.055f, .51f,.025f,
                .48f,.145f, .36f,.245f, .20f,.296f, .002f,.321f);
            Vector3[] stalk = Profile(.002f,-.387f, .13f,-.38f, .18f,-.297f, .145f,-.15f, .119f,-.016f, .002f,.05f);
            Color chestnut = UiFactory.Hex("AC7955");
            Color beige = UiFactory.Hex("F0D1A9");
            Color gills = UiFactory.Hex("A57F66");
            Color cream = UiFactory.Hex("FAE5CD");
            Vector3 Cap(float u, float v) => Flute(Turn(top, u, v, 1, .91f), u + .07f, v, 9, .042f);
            Color CapPaint(float u, float v, Vector3 p)
            {
                float fibers = .5f + .5f * Mathf.Cos(u * Tau * 16);
                Color underside = Color.Lerp(gills, cream, .16f + .59f * fibers);
                float dapple = .53f + .08f * Mathf.Sin(u * Tau * 7 + v * 10) + .26f * Mathf.InverseLerp(.07f, .31f, p.y);
                return Finish(Color.Lerp(underside, Color.Lerp(chestnut, beige, dapple), Mathf.InverseLerp(.37f, .51f, v)), .25f);
            }
            Vector3 Stalk(float u, float v) => Turn(stalk, u, v, 1, .85f) + new Vector3(.032f - .070f * v, 0, .017f);
            Color StalkPaint(float u, float v, Vector3 p) => Finish(Color.Lerp(beige, cream,
                .38f + .4f * v + .16f * Mathf.Sin(u * Tau * 7)), .16f);
            return Assemble(new[] { Surface(32, 14, Cap, CapPaint, true), Surface(18, 9, Stalk, StalkPaint, true) },
                new[] { Surface(12, 8, Cap, null, true), Surface(10, 6, Stalk, null, true) });
        }

        private static Shape ProduceCarrot()
        {
            Vector3[] profile = Profile(.002f,-.72f, .053f,-.61f, .103f,-.39f, .161f,-.14f, .224f,.12f,
                .264f,.32f, .26f,.48f, .221f,.55f, .14f,.576f, .002f,.579f);
            Color shade = UiFactory.Hex("DC6028");
            Color orange = UiFactory.Hex("FFA044");
            Color groove = UiFactory.Hex("BA6733");
            float Rings(float u, float v)
            {
                float band = Mathf.Pow(.5f + .5f * Mathf.Cos(v * Tau * 8 + .8f * Mathf.Sin(u * Tau * 3)), 15);
                return band * Mathf.Pow(.5f + .5f * Mathf.Cos(u * Tau * 3 - v * Tau * 5), 2);
            }
            Vector3 Point(float u, float v)
            {
                var p = Flute(Turn(profile, u, v, 1, .91f), u, v, 5, .052f);
                float scale = 1 - .062f * Rings(u, v);
                return new Vector3(p.x * scale + .119f * (1 - v) * (1 - v), p.y, p.z * scale);
            }
            Color Paint(float u, float v, Vector3 p)
            {
                float tint = .49f + .31f * Mathf.Sin(u * Tau + .4f) + .16f * v;
                return Finish(Color.Lerp(Color.Lerp(shade, orange, tint), groove, Rings(u, v) * .55f), .24f);
            }
            var mesh = new List<Mesh> { Surface(27, 20, Point, Paint, true) };
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Tau / 5;
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                mesh.Add(ProduceLeaf(Vector3.up * .555f + direction * .034f,
                    Vector3.up * (.78f + .06f * Mathf.Cos(i * 2.3f)) + direction * (.155f + .04f * Mathf.Sin(i * 2)),
                    .041f, .035f, i % 2 == 0));
            }
            return Assemble(mesh.ToArray(), new[] { Surface(12, 8, Point, null, true) });
        }

        private static Shape ProducePepper()
        {
            Vector3[] profile = Profile(.002f,-.343f, .19f,-.39f, .31f,-.355f, .365f,-.228f, .394f,-.043f,
                .414f,.155f, .342f,.291f, .20f,.323f, .002f,.251f);
            Color red = UiFactory.Hex("A5221F");
            Color scarlet = UiFactory.Hex("F25235");
            Vector3 Point(float u, float v) => Flute(Turn(profile, u, v, 1, .88f), u + .037f * v, v, 4, .177f);
            Color Paint(float u, float v, Vector3 p)
            {
                float lobes = .5f + .5f * Mathf.Cos((u + .037f * v) * Tau * 4);
                return Finish(Color.Lerp(red, scarlet, .29f + .39f * lobes + .15f * Mathf.Sin(u * Tau)), .84f);
            }
            var stem = ProduceStalk(new Vector3(0,.252f,0), new Vector3(.101f,.504f,-.073f), .051f, ProduceLeafDark);
            return Assemble(new[] { Surface(28, 16, Point, Paint, true), stem },
                new[] { Surface(12, 8, Point, null, true) });
        }

        private static Shape MarketDaikon()
        {
            var profile = Profile(.003f,-.64f, .045f,-.55f, .12f,-.35f, .18f,-.05f, .19f,.25f, .16f,.43f, .07f,.50f, .002f,.50f);
            Color white = UiFactory.Hex("F7ECD3"), green = UiFactory.Hex("95B976");
            Vector3 Point(float u, float v)
            {
                var p = Turn(profile, u, v, 1, .92f);
                p.x += .10f * (1 - v) * (1 - v);
                return p;
            }
            Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(white, green,
                Mathf.SmoothStep(0, .84f, Mathf.InverseLerp(.18f, .48f, p.y))), .32f);
            var leaves = new List<Mesh>();
            for (int i = 0; i < 4; i++)
            {
                var dir = new Vector3(Mathf.Cos(i * Tau / 4), 0, Mathf.Sin(i * Tau / 4));
                leaves.Add(ProduceLeaf(Vector3.up * .46f, Vector3.up * (.74f - .035f * i) + dir * .17f, .083f, .055f, i % 2 == 0));
            }
            return MarketProduceBody(Point, Paint, leaves);
        }

        private static Shape MarketLotus()
        {
            // The two cut faces carry the seed channels; the sides have constricted nodes.
            var profile = Profile(.002f,-.49f, .18f,-.49f, .215f,-.47f, .25f,-.35f, .25f,-.11f,
                .20f,-.035f, .22f,.015f, .255f,.18f, .25f,.35f, .21f,.49f, .002f,.49f);
            Color skin = UiFactory.Hex("B78F65"), flesh = UiFactory.Hex("F8E8C9"), channel = UiFactory.Hex("543D32");
            Vector3 Point(float u, float v) => Turn(profile, u, v, 1, .92f);
            Color Paint(float u, float v, Vector3 p)
            {
                float cutFace = Mathf.InverseLerp(.463f,.489f,Mathf.Abs(p.y));
                float grain = .5f + .5f * Mathf.Sin(11 * u * Tau + v * 31);
                return Finish(Color.Lerp(skin, flesh, Mathf.Lerp(.28f + .21f * grain, 1, cutFace)), .25f);
            }
            var markings = new List<Mesh>();
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Tau / 6;
                    Vector3 pos = new Vector3(.115f * Mathf.Cos(angle), side * .491f, .102f * Mathf.Sin(angle));
                    markings.Add(ProduceOval(pos, new Vector3(.044f,.003f,.035f), channel, skin, .12f, 8, 4));
                }
                markings.Add(ProduceOval(Vector3.up * (side * .491f), new Vector3(.029f,.003f,.029f), channel, skin, .12f, 8, 4));
            }
            return MarketProduceBody(Point, Paint, markings);
        }

        private static Shape MarketGreenPepper()
        {
            var profile = Profile(.003f,-.59f, .032f,-.49f, .078f,-.32f, .117f,-.05f, .153f,.22f, .145f,.40f,
                .089f,.46f, .003f,.46f);
            Color shadow = UiFactory.Hex("3F792B"), lime = UiFactory.Hex("99C848");
            Vector3 Point(float u, float v)
            {
                var p = Flute(Turn(profile, u, v), u, v, 3, .08f);
                p.x += .30f * (1 - v) * (1 - v);
                return p;
            }
            Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(shadow, lime, .43f + .28f * Mathf.Cos(u * Tau) + .12f * v), .65f);
            return MarketProduceBody(Point, Paint, new List<Mesh> {
                ProduceStalk(Vector3.up * .42f, new Vector3(-.063f,.58f,.035f), .037f, ProduceLeafDark)
            });
        }

        private static Shape MarketYam()
        {
            var profile = Profile(.002f,-.62f, .071f,-.62f, .082f,-.53f, .098f,-.24f, .086f,-.03f,
                .092f,.21f, .11f,.49f, .095f,.61f, .002f,.61f);
            Color skin = UiFactory.Hex("BA9978"), rootMarks = UiFactory.Hex("715442"), flesh = UiFactory.Hex("FAF4E8");
            Vector3 Point(float u, float v)
            {
                var p = Turn(profile, u, v);
                p.x += .046f * Mathf.Sin(v * Mathf.PI * 1.6f);
                return p;
            }
            Color Paint(float u, float v, Vector3 p)
            {
                float flecks = Mathf.PerlinNoise(21 + (p.x + p.z) * 39, 17 + p.y * 22);
                float mark = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.52f, .74f, flecks));
                float cut = Mathf.InverseLerp(.59f, .608f, Mathf.Abs(p.y));
                return Finish(Color.Lerp(Color.Lerp(skin, rootMarks, mark), flesh, cut), .22f);
            }
            return MarketProduceBody(Point, Paint);
        }

        private static Shape MarketGourd(bool melon)
        {
            var profile = melon
                ? Profile(.003f,-.58f, .24f,-.56f, .34f,-.41f, .35f,-.18f, .32f,.08f, .29f,.36f, .23f,.54f, .05f,.61f, .002f,.61f)
                : Profile(.003f,-.61f, .104f,-.60f, .147f,-.53f, .18f,-.29f, .174f,.03f, .15f,.32f, .107f,.54f, .035f,.60f, .002f,.60f);
            Color green = UiFactory.Hex(melon ? "5C5B37" : "5C9E39");
            Color stripe = UiFactory.Hex(melon ? "BFB78B" : "ABD662");
            Vector3 Point(float u, float v)
            {
                var p = Flute(Turn(profile, u, v, 1, .94f), u + .032f * v, v, melon ? 7 : 9, melon ? .023f : .095f);
                p.x += .105f * v * v;
                return p;
            }
            Color Paint(float u, float v, Vector3 p)
            {
                if (melon)
                {
                    float grain = Mathf.PerlinNoise(33 + (p.x + p.z) * 19, 11 + p.y * 23);
                    float mottling = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.43f, .71f, grain));
                    return Finish(Color.Lerp(green, stripe, .11f + .84f * mottling), .24f);
                }
                float ribs = .5f + .5f * Mathf.Cos(u * Tau * 9 + .7f * Mathf.Sin(v * 8));
                return Finish(Color.Lerp(green, stripe, .14f + .60f * ribs), .34f);
            }
            return MarketProduceBody(Point, Paint, new List<Mesh> {
                ProduceStalk(new Vector3(.10f,.57f,0),new Vector3(.13f,.67f,.03f),.035f,ProduceStem)
            });
        }

        private static Shape MarketBean()
        {
            // The flat edge, seed bulges and sweep distinguish this pod from the long green pepper.
            var profile = Profile(.002f,-.56f, .06f,-.46f, .11f,-.25f, .103f,-.12f, .135f,.04f, .118f,.20f,
                .098f,.36f, .043f,.48f, .002f,.56f);
            Color edge = UiFactory.Hex("569644"), face = UiFactory.Hex("A6CD70");
            Vector3 Point(float u, float v)
            {
                var p = Turn(profile, u, v, 1, .43f);
                p.x += .15f * Mathf.Sin(v * Mathf.PI);
                return p;
            }
            Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(edge, face, .23f + .70f * Mathf.Abs(Mathf.Sin(u * Tau))), .34f);
            return MarketProduceBody(Point, Paint);
        }

        private static Shape MarketScallion()
        {
            var profile = Profile(.002f,-.65f, .055f,-.64f, .070f,-.54f, .047f,-.33f, .044f,-.04f, .036f,.17f, .002f,.23f);
            Color white = UiFactory.Hex("F2E5C2"), green = UiFactory.Hex("56934B");
            Vector3 Point(float u, float v) => Turn(profile, u, v);
            Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(white, green, Mathf.InverseLerp(-.30f,.15f,p.y)), .27f);
            var leaves = new List<Mesh>();
            for (int i = 0; i < 3; i++)
            {
                var start = new Vector3(.012f * i, -.025f, 0);
                var tip = new Vector3((i - 1) * .136f, .64f - .07f * i, i == 1 ? -.12f : .06f);
                leaves.Add(ProduceStalk(start, tip, .046f, i == 0 ? ProduceLeafDark : green));
            }
            var mesh = Surface(15, 9, Point, Paint, true);
            leaves.Add(mesh);
            var stemHull = Surface(8, 6, Point, null, true);
            var leafHull = ProduceOval(Vector3.up * .30f, new Vector3(.10f,.34f,.076f), Color.white, Color.white, 0, 8, 6);
            return Assemble(leaves.ToArray(), new[] { stemHull, leafHull });
        }

        private static Shape MarketBroccoli()
        {
            var stalk = Profile(.002f,-.44f, .108f,-.43f, .108f,-.31f, .133f,-.06f, .23f,.13f, .002f,.17f);
            Color stem = UiFactory.Hex("8AB265"), bud = UiFactory.Hex("3E763F"), light = UiFactory.Hex("89AF59");
            Vector3 Stem(float u, float v) => Turn(stalk, u, v);
            var mesh = new List<Mesh> { Surface(15, 8, Stem, (u,v,p) => Finish(stem, .17f), true) };
            for (int i = 0; i < 7; i++)
            {
                float angle = i * Tau / 6;
                var center = i == 6 ? Vector3.up * .27f : new Vector3(.235f * Mathf.Cos(angle), .16f, .212f * Mathf.Sin(angle));
                float radius = i == 6 ? .258f : .208f;
                Vector3 Head(float u, float v)
                {
                    float latitude = (v - .5f) * (Mathf.PI - .008f);
                    float bumps = 1 + .073f * Mathf.Sin(u * 8 * Tau + v * 12) * Mathf.Cos(v * 5 * Tau);
                    return center + radius * bumps * new Vector3(Mathf.Cos(u * Tau) * Mathf.Cos(latitude),
                        .86f * Mathf.Sin(latitude), Mathf.Sin(u * Tau) * Mathf.Cos(latitude));
                }
                Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(bud, light, .25f + .20f * v +
                    .23f * Mathf.Cos(u * 8 * Tau + v * 12) * Mathf.Cos(v * 5 * Tau)), .18f);
                mesh.Add(Surface(20, 12, Head, Paint, true));
            }
            return Assemble(mesh.ToArray(), new[] { Surface(9, 5, Stem, null, true),
                ProduceOval(Vector3.up * .20f, new Vector3(.43f,.275f,.42f), Color.white, Color.white, 0, 12, 7) });
        }

        private static Shape MarketPotato()
        {
            var profile = Profile(.003f,-.40f, .21f,-.38f, .32f,-.24f, .38f,-.04f, .37f,.16f, .28f,.32f, .14f,.39f, .002f,.41f);
            Color skin = UiFactory.Hex("A77643"), tan = UiFactory.Hex("E5BC7E");
            Vector3 Point(float u, float v)
            {
                var p = Flute(Turn(profile, u, v, 1, .80f), u + .3f * v, v, 3, .08f);
                p.x += .062f * Mathf.Sin(v * Mathf.PI);
                return p;
            }
            Color Paint(float u, float v, Vector3 p)
            {
                float pit = Mathf.Pow(Mathf.Abs(Mathf.Sin(u * 4 * Tau + v * 9) * Mathf.Cos(v * 13)), 6);
                return Finish(Color.Lerp(skin, tan, .72f - .42f * pit), .23f);
            }
            return MarketProduceBody(Point, Paint);
        }

        private static Shape MarketGinger()
        {
            Color skin = UiFactory.Hex("A47C4D"), tint = UiFactory.Hex("DFC597");
            var lobes = new[] {
                new Vector3(0, -.04f, 0), new Vector3(.04f,.23f,0),
                new Vector3(-.20f,.08f,.028f), new Vector3(.235f,-.14f,-.012f)
            };
            var size = new[] {
                new Vector3(.19f,.29f,.16f), new Vector3(.15f,.20f,.14f),
                new Vector3(.14f,.15f,.125f), new Vector3(.16f,.12f,.111f)
            };
            var parts = new Mesh[lobes.Length];
            var hulls = new Mesh[lobes.Length];
            for (int i = 0; i < lobes.Length; i++)
            {
                parts[i] = ProduceOval(lobes[i], size[i], skin, tint, .24f);
                hulls[i] = ProduceOval(lobes[i], size[i], Color.white, Color.white, 0, 8, 5);
            }
            return Assemble(parts, hulls);
        }

        private static Shape MarketCabbage()
        {
            var profile = Profile(.002f,-.50f, .14f,-.51f, .21f,-.43f, .24f,-.27f, .26f,-.04f, .30f,.21f,
                .27f,.43f, .17f,.54f, .002f,.56f);
            Color white = UiFactory.Hex("F0EED8"), pale = UiFactory.Hex("A1C67C"), green = UiFactory.Hex("568D4B");
            Vector3 Point(float u, float v)
            {
                var p = Flute(Turn(profile, u, v, 1, .83f), u + .04f * v, v, 6, .13f);
                p.y += .04f * Mathf.Cos(u * 6 * Tau) * Mathf.Clamp01((v - .6f) * 2);
                return p;
            }
            Color Paint(float u, float v, Vector3 p)
            {
                // Branches climb outwards from the midrib on each of the six folded leaves.
                float acrossLeaf = 2 * Mathf.Abs(Mathf.Repeat((u + .04f * v) * 6 + .5f, 1) - .5f);
                float midrib = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .29f, acrossLeaf));
                float branchPhase = Mathf.Repeat((v - .18f * acrossLeaf) * 4 + .5f, 1) - .5f;
                float branch = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .22f, Mathf.Abs(branchPhase)));
                float veins = Mathf.Max(midrib, branch * (1 - .65f * acrossLeaf));
                float leaf = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.41f, .20f, p.y));
                return Finish(Color.Lerp(white, Color.Lerp(pale, green, v), leaf * (1 - .85f * veins)), .27f);
            }
            return MarketProduceBody(Point, Paint);
        }

        private enum GooseCoat { White, Cabbage, Pumpkin, Onion }

        private static Shape MarketGoose(GooseCoat coat)
        {
            Color feather = UiFactory.Hex("F8F0DA"), shade = UiFactory.Hex("D6CFB7");
            Color low, high;
            Vector3 size;
            switch (coat)
            {
                case GooseCoat.Cabbage: low = UiFactory.Hex("487F3B"); high = UiFactory.Hex("A9C96A"); size = new Vector3(.40f,.33f,.36f); break;
                case GooseCoat.Pumpkin: low = UiFactory.Hex("CE661D"); high = UiFactory.Hex("F6AC42"); size = new Vector3(.48f,.37f,.43f); break;
                case GooseCoat.Onion: low = UiFactory.Hex("A04C85"); high = UiFactory.Hex("F0C5DB"); size = new Vector3(.37f,.38f,.35f); break;
                default: low = shade; high = feather; size = new Vector3(.43f,.25f,.28f); break;
            }
            Vector3 Body(float u, float v)
            {
                float a = u * Tau, lat = (v - .5f) * (Mathf.PI - .008f);
                float r = Mathf.Cos(lat);
                if (coat == GooseCoat.Pumpkin) r *= 1 + .085f * Mathf.Cos(a * 9);
                if (coat == GooseCoat.Onion) r *= 1.24f - .55f * v;
                if (coat == GooseCoat.Cabbage) r *= 1 + .040f * Mathf.Cos((u + .14f * v) * Tau * 7);
                return Vector3.Scale(size, new Vector3(Mathf.Cos(a) * r,Mathf.Sin(lat),Mathf.Sin(a) * r));
            }
            Color BodyPaint(float u, float v, Vector3 p)
            {
                if (coat == GooseCoat.White) return Finish(Color.Lerp(GooseTail, high, Mathf.InverseLerp(-.34f,-.13f,p.x)), .34f);
                float bands = .5f + .5f * Mathf.Cos((u + (coat == GooseCoat.Cabbage ? .14f * v : 0)) * Tau *
                    (coat == GooseCoat.Onion ? 14 : coat == GooseCoat.Cabbage ? 7 : 9));
                float tint = coat == GooseCoat.Onion
                    ? .10f + .82f * bands
                    : .22f + .48f * bands + .13f * v;
                return Finish(Color.Lerp(low, high, tint), .32f);
            }
            var mesh = new List<Mesh> { Surface(36, 16, Body, BodyPaint, true) };
            Vector3 Neck(float t) => new Vector3(.24f + .085f * Mathf.Sin(t * Mathf.PI * 1.25f), .07f + t * .40f, .012f);
            // A vertical tangent still needs a stable cross section, so the neck uses rings in the horizontal plane.
            Vector3 NeckPoint(float u, float v)
            {
                float width = .060f + .041f * (1 - v);
                return Neck(v) + new Vector3(width * Mathf.Cos(u * Tau),0,width * Mathf.Sin(u * Tau));
            }
            mesh.Add(Surface(14, 9, NeckPoint, (u,v,p) => Finish(feather,.28f), true));
            var head = Neck(1) + new Vector3(.033f,.028f,0);
            mesh.Add(ProduceOval(head, new Vector3(.132f,.112f,.102f), shade, feather,.28f));
            Color orange = UiFactory.Hex("ED982F");
            mesh.Add(ProduceOval(head + new Vector3(.137f,-.020f,0), new Vector3(.079f,.041f,.056f), orange, orange,.36f,12,6));
            for (int side = -1; side <= 1; side += 2)
            {
                var eye = head + new Vector3(.060f,.025f,side * .084f);
                mesh.Add(ProduceOval(eye, Vector3.one * .017f, Color.black, Color.black, .65f, 8, 5));
                var foot = new Vector3(.035f, -size.y * .90f, side * size.z * .60f);
                mesh.Add(ProduceOval(foot, new Vector3(.101f,.032f,.065f), orange, orange, .24f, 10, 5));
            }
            return Assemble(mesh.ToArray(), new[] { Surface(12,8,Body,null,true),
                ProduceOval(new Vector3(.264f,.37f,.01f),new Vector3(.128f,.222f,.098f),Color.white,Color.white,0,9,6) });
        }

        private static readonly Color GooseTail = UiFactory.Hex("73787B");

        private static Shape MarketProduceBody(Func<float,float,Vector3> point, Func<float,float,Vector3,Color> paint,
            List<Mesh> accents = null)
        {
            var parts = accents ?? new List<Mesh>();
            parts.Add(Surface(28, 17, point, paint, true));
            return Assemble(parts.ToArray(), new[] { Surface(12, 8, point, null, true) });
        }

        private static Mesh ProduceOval(Vector3 center, Vector3 size, Color baseColor, Color highlight,
            float gloss, int columns = 16, int rows = 10)
        {
            Vector3 Point(float u, float v)
            {
                float angle = u * Tau;
                float latitude = (v - .5f) * (Mathf.PI - .008f);
                float radius = Mathf.Cos(latitude);
                return center + Vector3.Scale(size, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(latitude), Mathf.Sin(angle) * radius));
            }
            Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(baseColor, highlight,
                .18f + .58f * Mathf.Pow(.5f + .5f * Mathf.Cos(u * Tau - .45f), 2) * Mathf.Sin(v * Mathf.PI)), gloss);
            return Surface(columns, rows, Point, Paint, true);
        }

        private static Mesh ProduceStalk(Vector3 start, Vector3 end, float width, Color color)
        {
            float length = (end - start).magnitude;
            var rotation = Quaternion.FromToRotation(Vector3.up, end - start);
            Vector3[] profile = Profile(.002f,0, width,0, width * .79f,length * .38f,
                width * .73f,length * .81f, width * .8f,length, .002f,length);
            Vector3 Point(float u, float v)
            {
                var p = Turn(profile, u, v);
                p.x += width * .57f * Mathf.Sin(v * Mathf.PI);
                return start + rotation * p;
            }
            Color Paint(float u, float v, Vector3 p) => Finish(Color.Lerp(color, ProduceLeafLight,
                .20f + .14f * Mathf.Cos(u * Tau * 3) + .15f * v), .20f);
            return Surface(12, 8, Point, Paint, true);
        }

        private static Mesh ProduceLeaf(Vector3 start, Vector3 end, float width, float bow, bool light)
        {
            var axis = end - start;
            Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
            Vector3 normal = Vector3.Cross(axis.normalized, side);
            Vector3 Point(float u, float v)
            {
                float taper = Mathf.Pow(Mathf.Max(0, Mathf.Sin(u * Mathf.PI)), .82f);
                float cross = v * Tau;
                float span = Mathf.Cos(cross);
                var bend = normal * (bow * taper * (.83f + .17f * Mathf.Cos(u * Mathf.PI)));
                var edge = side * (span * (.001f + width * taper));
                var fold = normal * (taper * width * (.11f * Mathf.Sin(cross) - .25f * Mathf.Abs(span)));
                return start + axis * u + bend + edge + fold;
            }
            Color Paint(float u, float v, Vector3 p)
            {
                float span = Mathf.Abs(Mathf.Cos(v * Tau));
                float vein = Mathf.Pow(.5f + .5f * Mathf.Cos((u * 7 - span * .69f) * Tau), 12) * (1 - span);
                float midrib = 1 - Mathf.InverseLerp(.07f, .27f, span);
                float tone = (light ? .49f : .28f) + .19f * Mathf.Sin(v * Tau) + .14f * vein + .24f * midrib;
                return Finish(Color.Lerp(ProduceLeafDark, ProduceLeafLight, tone), .29f);
            }
            return Surface(9, 8, Point, Paint, false, true);
        }
    }
}
