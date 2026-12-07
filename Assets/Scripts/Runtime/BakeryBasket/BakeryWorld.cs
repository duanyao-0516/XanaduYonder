using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using XanaduYonder.Core.BakeryBasket;
using Object = UnityEngine.Object;

namespace XanaduYonder.Runtime.BakeryBasket
{
    internal sealed class BakeryWorld : IDisposable
    {
        internal const int ViewWidth = 656;
        internal const int ViewHeight = 880;
        internal const int ReserveTop = 706;
        internal const int ReserveHeight = 58;
        internal const int ReserveWidth = 76;
        internal const int ReservePitch = 85;
        internal const int ReserveLeft = (ViewWidth - ReserveWidth - (BakeryRound.ReserveSlotCount - 1) * ReservePitch) / 2;
        internal const int TrayTop = 794;
        internal const int SlotWidth = 80;
        internal const int SlotHeight = 72;
        internal const int SlotPitch = 88;
        internal const int TrayLeft = 24;
        internal const float PickBottom = 1 - (ReserveTop - 7f) / ViewHeight;
        private const float PreviousViewHeight = 784;
        internal const float Step = 1f / 90;
        private const int StageLayer = 29;
        private const int DisplayLayer = 28;
        private const int ShadowResolution = 768;
        private const float CellDepth = 2f;
        private readonly float entranceSpread;
        private readonly float entranceFlight;
        private static readonly int ShadowsOn = Shader.PropertyToID("_BakeryShadowsOn");
        private readonly bool marketCrate;
        private readonly float smallBottom;
        private const float OuterLimit = 3.75f;
        private static readonly Vector3 Origin = new Vector3(0, -300, 0);
        private static readonly Vector3 KeyDirection = new Vector3(-.54f, .77f, -.34f).normalized;
        private readonly Vector3 keyDirection;
        private const float ContactOffset = .0045f;
        private const int MinimumOpeningSteps = 210;
        private const int MaximumOpeningSteps = 450;
        private const int QuietOpeningSteps = 15;
        private const float OpeningRestSpeed = .11f;
        private const float OpeningRestSpin = .80f;
        private const int DropColumns = 12;
        private const float GoldenAngle = 2.399963f;
        private static readonly Quaternion TrayRotation = Quaternion.Euler(10, -30, 0);
        private readonly Scene scene;
        private readonly PhysicsScene physics;
        private readonly GameObject stage;
        private readonly Camera camera;
        private readonly Camera shadowCamera;
        private readonly RawImage image;
        private readonly RenderTexture texture;
        private readonly RenderTexture shadowMap;
        private readonly Transform basket;
        private readonly MeshCollider bowlCollider;
        private readonly MeshCollider containmentRim;
        private readonly BakeryMesh basketMesh;
        private readonly Material outlineMaterial;
        private readonly Shader surfaceShader;
        private readonly Shader shadowShader;
        private readonly BakeryModelCache modelCache;
        private readonly bool ownsModelCache;
        private readonly List<Object> owned = new List<Object>();
        private readonly List<Material> litMaterials = new List<Material>();
        private readonly Dictionary<Color, Material> modelMaterials = new Dictionary<Color, Material>();
        private readonly Bounds[] pickBounds;
        private readonly List<MeshRenderer> selectedOutlines = new List<MeshRenderer>();
        private readonly MaterialPropertyBlock selection = new MaterialPropertyBlock();
        private int selected = -1;
        private bool disposed;
        private bool pickBoundsCurrent;
        private bool pileNeedsWake;
        private Bounds removedSupports;
        private bool shadowDirty = true;
        private float entranceElapsed = -1;
        private int entranceFrame;

        internal sealed class Piece
        {
            public int Kind;
            public float Length;
            public Rigidbody Rigidbody;
            public Transform Root;
            public Transform Visual;
            public Vector3 Centered, EntranceOffset, EntranceUp, LongAxis, Dimensions;
            public MeshCollider[] Contacts;
            public float ModelScale, StartDelay;
            public MeshFilter[] Surfaces;
            public MeshRenderer[] Renderers;
            public bool InBasket = true;
            public bool InFlight;
            public bool IsSmall;
        }

        internal Piece[] Pieces { get; }
        internal RenderTexture Texture => texture;
        internal int Selected => selected;
        internal float FloorRadius { get; }
        internal float Depth { get; }
        internal int Recoveries { get; private set; }
        internal int LastShuffleChangedPieces { get; private set; }
        internal bool IsEntering => entranceElapsed >= 0;

#if UNITY_EDITOR
        internal static Action<Scene> ScenePrepared;
#endif

        internal BakeryWorld(RawImage target, BakeryRound round, int seed, BakeryTheme theme,
            bool bake = false, bool animateOpening = false, BakeryModelCache models = null)
        {
            bool market = marketCrate = theme == BakeryTheme.Produce;
            keyDirection = market ? new Vector3(-.19f, .97f, -.15f).normalized : KeyDirection;
            smallBottom = market ? 1.65f : .48f;
            entranceSpread = market ? 1.18f : .18f;
            entranceFlight = market ? .76f : .45f;
            Pieces = new Piece[round.PieceCount];
            pickBounds = new Bounds[round.PieceCount];
            image = target;
            ownsModelCache = models == null;
            try
            {
                modelCache = models ?? new BakeryModelCache(BakeryThemeCatalog.Get(theme));
                surfaceShader = Resources.Load<Shader>("BakeryBasket/BakerySurface");
                outlineMaterial = Own(new Material(Resources.Load<Shader>("BakeryBasket/BakeryOutline")));
                scene = SceneManager.CreateScene("Bakery basket " + Guid.NewGuid().ToString("N"),
                    new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                physics = scene.GetPhysicsScene();
                stage = new GameObject("Bakery 3D stage") { layer = StageLayer };
                SceneManager.MoveGameObjectToScene(stage, scene);
                stage.transform.position = Origin;
                shadowShader = Resources.Load<Shader>("BakeryBasket/BakeryShadowDepth");
                shadowMap = Own(new RenderTexture(ShadowResolution, ShadowResolution, 24,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "Bakery shadow map", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                });
                shadowCamera = Child(stage.transform, "Bakery key shadow camera").gameObject.AddComponent<Camera>();
                shadowCamera.transform.SetLocalPositionAndRotation(Vector3.up * (market ? BakeryBasketGeometry.MarketDepth * .55f : 2.8f) + keyDirection * (market ? 24 : 11),
                    Quaternion.LookRotation(-keyDirection));
                shadowCamera.enabled = false;
                shadowCamera.orthographic = true;
                shadowCamera.orthographicSize = market ? 8.8f : 5.4f;
                shadowCamera.aspect = 1;
                shadowCamera.nearClipPlane = .1f;
                shadowCamera.farClipPlane = market ? 46 : 20;
                shadowCamera.cullingMask = 1 << StageLayer;
                shadowCamera.useOcclusionCulling = false;
                shadowCamera.clearFlags = CameraClearFlags.SolidColor;
                shadowCamera.backgroundColor = Color.white;
                shadowCamera.allowHDR = false;
                shadowCamera.allowMSAA = false;
                shadowCamera.targetTexture = shadowMap;
                basket = Child(stage.transform, "Bakery basket");
                // The basket and rim share the same fixed contact body used to bake the opening.
                var support = basket.gameObject.AddComponent<Rigidbody>();
                support.isKinematic = true;
                support.useGravity = false;
                Depth = market ? BakeryBasketGeometry.MarketDepth : BakeryBasketGeometry.TaperedDepth;
                FloorRadius = market ? BakeryBasketGeometry.MarketFloor : BakeryBasketGeometry.TaperedBottom;
                Mesh geometry = Own(market ? BakeryBasketGeometry.MarketCrate() : BakeryBasketGeometry.Create());
                basketMesh = new BakeryMesh(geometry);
                basket.gameObject.AddComponent<MeshFilter>().sharedMesh = geometry;
                basket.gameObject.AddComponent<MeshRenderer>().sharedMaterials = market ? new[]
                {
                    MakePaint(UiFactory.Hex("333B43"), 0, .18f), MakePaint(UiFactory.Hex("53616A"), 0, .22f),
                    MakePaint(UiFactory.Hex("24292E"), 0, .10f), MakePaint(UiFactory.Hex("3D464C"), 0, .12f),
                    MakePaint(UiFactory.Hex("BDD2E0"), 0, .02f), MakePaint(UiFactory.Hex("7496B2"), 0, .02f),
                    MakePaint(UiFactory.Hex("BC8790"), 0, .02f)
                } : new[]
                {
                    MakePaint(UiFactory.Hex("63422F"), .06f, .15f), MakePaint(UiFactory.Hex("A87B54"), 0, .22f),
                    MakePaint(UiFactory.Hex("483124"), 0, .13f), MakePaint(UiFactory.Hex("69482E"), 0, .12f)
                };
                var contact = Own(new PhysicsMaterial("Bakery contact")
                {
                    staticFriction = market ? .32f : .44f,
                    dynamicFriction = market ? .25f : .33f,
                    bounciness = .075f
                });
                bowlCollider = basket.gameObject.AddComponent<MeshCollider>();
                bowlCollider.sharedMesh = market ? Own(BakeryBasketGeometry.MarketContact()) : geometry;
                bowlCollider.sharedMaterial = contact;
                bowlCollider.contactOffset = ContactOffset;
                containmentRim = Child(basket, "Containment rim").gameObject.AddComponent<MeshCollider>();
                // Keep the drop zone covered when a tall piece slides off another near the rim.
                containmentRim.sharedMesh = Own(BakeryBasketGeometry.RetainingWall(Depth, market));
                containmentRim.sharedMaterial = contact;
                containmentRim.contactOffset = ContactOffset;

                var cameraRoot = Child(stage.transform, "Bakery camera");
                Quaternion view = Quaternion.Euler(market ? 89.6f : 69, 0, 0);
                float distance = market ? BakeryBasketGeometry.MarketCameraDistance : 15f;
                float originalSize = market ? 4.32f : 4.75f;
                float size = originalSize * ViewHeight / PreviousViewHeight;
                float verticalOffset = theme == BakeryTheme.Desk ? .17f : -.12f;
                verticalOffset -= size - originalSize;
                var focus = new Vector3(0, market ? Depth : 1.14f, 0) + view * Vector3.up * verticalOffset;
                cameraRoot.SetLocalPositionAndRotation(focus + view * Vector3.back * distance, view);
                camera = cameraRoot.gameObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = !market;
                camera.orthographicSize = size;
                camera.fieldOfView = 2 * Mathf.Atan(size / distance) * Mathf.Rad2Deg;
                camera.nearClipPlane = market ? .85f : .1f;
                camera.farClipPlane = market ? distance + Depth + 5 : 44;
                camera.cullingMask = (1 << StageLayer) | (1 << DisplayLayer);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.allowHDR = false;
                camera.allowMSAA = true;
                texture = Own(new RenderTexture(ViewWidth, ViewHeight, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Bakery basket view", antiAliasing = 2, filterMode = FilterMode.Bilinear
                });
                camera.targetTexture = texture;
                image.texture = texture;
#if UNITY_EDITOR
                ScenePrepared?.Invoke(scene);
#endif
                var opening = bake ? null : BakeryOpeningPoses.Get(seed, theme);
                if (opening != null && opening.Length != round.PieceCount) opening = null;
                Spawn(round, seed, contact, theme, opening);
                if (opening == null) SettleOpening(MaximumOpeningSteps);
                if (animateOpening) BeginEntrance();
                else Render();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void BeginEntrance()
        {
            entranceElapsed = 0;
            entranceFrame = -1;
            foreach (var material in litMaterials) material.SetFloat(ShadowsOn, 0);
            var origin = Origin + Vector3.up * .55f;
            foreach (var piece in Pieces)
            {
                piece.StartDelay = entranceSpread * Mathf.InverseLerp(.15f, Depth + 1.9f, piece.Root.position.y - Origin.y);
                piece.EntranceOffset = piece.Root.InverseTransformVector(origin - piece.Root.position);
                piece.EntranceUp = piece.Root.InverseTransformVector(Vector3.up);
                piece.Visual.gameObject.SetActive(false);
            }
            AdvanceEntrance(0, true);
        }

        internal void AdvanceEntrance(float delta, bool render)
        {
            entranceElapsed += delta;
            if (entranceElapsed >= entranceSpread + entranceFlight)
            {
                FinishEntrance(render);
                return;
            }
            int frame = (int)(entranceElapsed * 30);
            if (!render || frame == entranceFrame) return;
            entranceFrame = frame;
            foreach (var piece in Pieces)
            {
                float time = (entranceElapsed - piece.StartDelay) / entranceFlight;
                if (time < 0) continue;
                float progress = Mathf.Clamp01(time);
                float spread = Mathf.SmoothStep(0, 1, progress);
                piece.Visual.localPosition = piece.Centered + piece.EntranceOffset * (1 - spread) +
                    piece.EntranceUp * (Mathf.Sin(progress * Mathf.PI) * .92f);
                piece.Visual.localScale = Vector3.one * (piece.ModelScale * Mathf.Lerp(.24f, 1, spread));
                if (!piece.Visual.gameObject.activeSelf) piece.Visual.gameObject.SetActive(true);
            }
            camera.Render();
        }

        internal void FinishEntrance(bool render = true)
        {
            if (!IsEntering) return;
            entranceElapsed = -1;
            foreach (var piece in Pieces)
            {
                piece.Visual.localPosition = piece.Centered;
                piece.Visual.localScale = Vector3.one * piece.ModelScale;
                piece.Visual.gameObject.SetActive(true);
            }
            foreach (var material in litMaterials) material.SetFloat(ShadowsOn, 1);
            pickBoundsCurrent = false;
            shadowDirty = true;
            if (render) Render();
        }

        private void SettleOpening(int maximumSteps)
        {
            int quiet = 0;
            for (int step = 1; step <= maximumSteps; step++)
            {
                Simulate();
                if (step < MinimumOpeningSteps) continue;
                quiet = IsOpeningQuiet() ? quiet + 1 : 0;
                if (quiet < QuietOpeningSteps) continue;
                foreach (var piece in Pieces) piece.Rigidbody.Sleep();
                return;
            }
        }

        private bool IsOpeningQuiet()
        {
            foreach (var piece in Pieces)
            {
                var body = piece.Rigidbody;
                if (body.linearVelocity.sqrMagnitude > OpeningRestSpeed * OpeningRestSpeed ||
                    body.angularVelocity.sqrMagnitude > OpeningRestSpin * OpeningRestSpin) return false;
            }
            return true;
        }

        private void Spawn(BakeryRound round, int seed, PhysicsMaterial contact, BakeryTheme theme, Pose[] opening)
        {
            bool pastry = theme == BakeryTheme.Pastry;
            var models = BakeryThemeCatalog.Get(theme);
            var names = models.Names;
            var lengths = models.Lengths;
            var rng = new System.Random(seed);
            var shapes = modelCache.Shapes;
            var hulls = modelCache.Hulls;
            var glaze = pastry ? MakePaint(Color.white, .11f, 0, true) : null;
            if (pastry) glaze.SetFloat("_Sprinkles", 1);
            Material painted;
            if (theme == BakeryTheme.Jade)
            {
                painted = MakeLitMaterial(Resources.Load<Shader>("BakeryBasket/BakeryJade"));
            }
            else
            {
                painted = MakePaint(Color.white, pastry ? .11f : 0, 0, true);
                if (!pastry) painted.SetFloat("_Grain", 0);
                if (theme == BakeryTheme.Produce) painted.SetFloat("_FillLight", .11f);
            }
            var order = new int[Pieces.Length];
            var dropOrder = new float[Pieces.Length];
            var kindOccurrences = new int[round.KindCount];
            for (int id = 0; id < order.Length; id++)
            {
                order[id] = id;
                int kind = round.KindOf(id);
                dropOrder[id] = theme == BakeryTheme.Produce
                    ? 100 - MarketPickupRanks[kind][kindOccurrences[kind]++] + Range(rng, -3, 3)
                    : lengths[kind] * .29f + Range(rng, 0, 1);
            }
            Array.Sort(dropOrder, order);

            for (int index = 0; index < order.Length; index++)
            {
                int id = order[index];
                int kind = round.KindOf(id);
                bool imported = shapes[kind] == null;
                Transform root = Child(stage.transform, names[kind] + " " + id);
                Transform pivot = Child(root, "Centered model");
                if (imported)
                {
                    var model = Object.Instantiate(modelCache.Prefabs[kind], pivot, false);
                    foreach (var node in model.GetComponentsInChildren<Transform>()) node.gameObject.layer = StageLayer;
                }
                else
                {
                    var shape = Child(pivot, "Piece mesh");
                    shape.gameObject.AddComponent<MeshFilter>().sharedMesh = shapes[kind].Surface;
                    shape.gameObject.AddComponent<MeshRenderer>().sharedMaterial = pastry && kind == BakeryFood.Doughnut ? glaze : painted;
                }
                var surfaces = pivot.GetComponentsInChildren<MeshFilter>();
                var renderers = new MeshRenderer[surfaces.Length];
                Bounds bounds = modelCache.Bounds[kind] ??= ModelBounds(surfaces, root);
                Vector3 size = bounds.size;
                float length = lengths[kind];
                float factor = length / Mathf.Max(size.x, size.y, size.z);
                pivot.localScale = Vector3.one * factor;
                pivot.localPosition = -bounds.center * factor;
                for (int i = 0; i < surfaces.Length; i++)
                {
                    var filter = surfaces[i];
                    if (!modelCache.Picks.ContainsKey(filter.sharedMesh))
                        modelCache.Picks.Add(filter.sharedMesh, new BakeryMesh(filter.sharedMesh));
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (imported)
                    {
                        var materials = renderer.sharedMaterials;
                        for (int m = 0; m < materials.Length; m++) materials[m] = ImportedPaint(kind, materials[m]);
                        renderer.sharedMaterials = materials;
                    }
                    renderers[i] = renderer;
                }

                Vector3 localSize = size * factor;
                bool thinImport = imported && Mathf.Min(localSize.x, Mathf.Min(localSize.y, localSize.z)) <= .24f;
                var body = root.gameObject.AddComponent<Rigidbody>();
                body.mass = Mathf.Clamp(localSize.x * localSize.y * localSize.z * .52f, .07f, .9f);
                body.linearDamping = .20f;
                body.angularDamping = thinImport ? 1.12f : .28f;
                body.maxDepenetrationVelocity = thinImport ? 1.65f : 3.5f;
                if (thinImport) body.sleepThreshold = .014f;
                body.solverIterations = thinImport ? 16 : 8;
                body.solverVelocityIterations = thinImport ? 6 : 3;
                if (hulls[kind] == null)
                    hulls[kind] = shapes[kind] == null
                        ? new[] { modelCache.Own(MakeHullSource(surfaces, root)) }
                        : BakeContacts(shapes[kind].ContactParts, bounds.center, factor);
                foreach (var mesh in hulls[kind])
                {
                    var hull = root.gameObject.AddComponent<MeshCollider>();
                    hull.convex = true;
                    hull.sharedMesh = mesh;
                    hull.sharedMaterial = contact;
                    hull.contactOffset = thinImport ? .0025f : ContactOffset;
                }

                Vector3 longAxis = localSize.x >= localSize.y && localSize.x >= localSize.z ? Vector3.right :
                    localSize.y >= localSize.z ? Vector3.up : Vector3.forward;
                if (marketCrate && localSize.y > 1.3f * Mathf.Max(localSize.x, localSize.z))
                {
                    // A long root is heavier along its lower flank. This lets it roll onto
                    // its side as its support is removed instead of resting on its nose.
                    body.centerOfMass += Vector3.back * (localSize.z * .15f);
                }
                Pieces[id] = new Piece
                {
                    Kind = kind, Length = length, LongAxis = longAxis, Dimensions = localSize, Contacts = root.GetComponents<MeshCollider>(), IsSmall = length <= (theme == BakeryTheme.Produce ? 1.35f : .88f),
                    Root = root, Visual = pivot, Centered = pivot.localPosition,
                    ModelScale = factor, Rigidbody = body, Surfaces = surfaces, Renderers = renderers
                };
                if (opening != null)
                {
                    var pose = opening[id];
                    root.SetPositionAndRotation(Origin + pose.position, pose.rotation);
                    body.position = root.position;
                    body.rotation = pose.rotation;
                    body.Sleep();
                    continue;
                }

                int layer = index / DropColumns;
                int column = index % DropColumns;
                float angle = column * GoldenAngle + layer * .61f + Range(rng, -.13f, .13f);
                float spread = (column + .65f) / DropColumns;
                float radius = theme == BakeryTheme.Produce
                    ? MarketDropRadius(index / (float)order.Length, spread)
                    : Mathf.Sqrt(spread) * 2.47f;
                radius += Range(rng, -.10f, .10f);
                var at = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                Quaternion rotation = Quaternion.Euler(Range(rng, -30, 30), Range(rng, 0, 360), Range(rng, -33, 33));
                float height = Depth + 1.25f + layer * .12f + column * .055f;
                if (theme == BakeryTheme.Produce)
                {
                    // The long vegetables go into the lower layers on their side. Drop close
                    // to the actual supporting surface so they do not spear into a narrow gap.
                    var turn = Quaternion.Euler(Range(rng, -13, 13), Range(rng, 0, 360), Range(rng, -14, 14));
                    rotation = turn * Quaternion.FromToRotation(longAxis, Vector3.right) * Quaternion.AngleAxis(Range(rng, -60, 60), longAxis);
                    var xAxis = rotation * (Vector3.right * (localSize.x * .5f));
                    var yAxis = rotation * (Vector3.up * (localSize.y * .5f));
                    var zAxis = rotation * (Vector3.forward * (localSize.z * .5f));
                    var extents = Abs(xAxis) + Abs(yAxis) + Abs(zAxis);
                    const float insideLip = BakeryBasketGeometry.MouthRadius - .16f;
                    at.x = Mathf.Clamp(at.x, -insideLip + extents.x, insideLip - extents.x);
                    at.z = Mathf.Clamp(at.z, -insideLip + extents.z, insideLip - extents.z);
                    // On the steep shoulders the side of a horizontal root can sit much
                    // higher than its center. Check the whole delivery footprint.
                    height = HeightBelow(at);
                    for (int x = -1; x <= 1; x += 2)
                        for (int z = -1; z <= 1; z += 2)
                            height = Mathf.Max(height, HeightBelow(at + new Vector3(x * extents.x, 0, z * extents.z)));
                    height += extents.y + .42f;
                }
                // Load poses on both the transform and rigidbody before manual simulation;
                // a collider created this frame can still have a pending transform sync.
                var position = Origin + new Vector3(at.x, height, at.z);
                root.SetPositionAndRotation(position, rotation);
                body.position = position;
                body.rotation = rotation;
                if (theme == BakeryTheme.Produce || column == DropColumns - 1)
                {
                    // A fresh vegetable must be falling or at rest before measuring the
                    // support for the next one; simultaneous tall deliveries form false ledges.
                    int steps = theme == BakeryTheme.Produce ? 45 : 13;
                    for (int step = 0; step < steps; step++) physics.Simulate(Step);
                }
            }
        }

        // The observed median pick radius grows from 11% of the mouth in the final
        // quarter to 34% in the first. Drop earlier (buried) stock in the center.
        private static float MarketDropRadius(float fill, float quantile)
        {
            float band = Mathf.Clamp(fill * 4 - .5f, 0, 3);
            int lo = Mathf.FloorToInt(band), hi = Mathf.Min(lo + 1, 3);
            return Mathf.Lerp(At(lo), At(hi), band - lo);

            float At(int index)
            {
                Vector2 radii = index switch
                {
                    0 => new Vector2(.78f, 1.50f), 1 => new Vector2(1.13f, 2.05f),
                    2 => new Vector2(1.70f, 2.53f), _ => new Vector2(2.17f, 3.04f)
                };
                return quantile <= .5f ? radii.x * Mathf.Sqrt(quantile * 2) :
                    Mathf.LerpUnclamped(radii.x, radii.y, (quantile - .5f) / .4f);
            }
        }

        private static Vector3 Abs(Vector3 vector) => new Vector3(Mathf.Abs(vector.x), Mathf.Abs(vector.y), Mathf.Abs(vector.z));

        private float HeightBelow(Vector3 point)
        {
            var from = Origin + new Vector3(point.x, Depth + 3, point.z);
            return physics.Raycast(from, Vector3.down, out var hit, Depth + 4, 1 << StageLayer, QueryTriggerInteraction.Ignore)
                ? hit.point.y - Origin.y : 0;
        }

        // Observed pickups as percentages of the continuous market run, sorted within
        // each kind (docs/research/goose-market-items.csv). Late pickups are delivered
        // deeper. Small overlaps in the delivery bands keep the deal freely playable.
        private static readonly byte[][] MarketPickupRanks =
        {
            new byte[] { 0, 0, 1, 7, 8, 8, 10, 10, 11, 11, 11, 12, 32, 32, 32, 40, 41, 41, 45, 45, 46, 52, 52, 53, 53, 53, 59, 87, 87, 88 }, // 白萝卜
            new byte[] { 7, 8, 9, 23, 23, 24, 29, 29, 30, 33, 33, 34, 35, 35, 36, 42, 42, 43, 43, 43, 44, 59, 60, 60, 78, 78, 78 }, // 藕段
            new byte[] { 1, 1, 2, 2, 2, 3, 4, 4, 5, 19, 19, 20, 21, 21, 21, 23, 31, 33, 76, 76, 76, 89, 89, 92 }, // 红甜椒
            new byte[] { 3, 3, 4, 12, 12, 13, 13, 13, 14, 52, 68, 68, 69, 69, 73, 92, 97, 98 }, // 青尖椒
            new byte[] { 5, 5, 6, 6, 6, 7, 28, 28, 29, 34, 34, 35, 39, 40, 40, 75, 75, 75 }, // 长山药
            new byte[] { 14, 14, 15, 25, 25, 26, 26, 26, 27, 55, 55, 55, 69, 70, 70, 90, 91, 91 }, // 带棱绿瓜
            new byte[] { 17, 17, 18, 18, 18, 19, 20, 20, 31, 58, 58, 58, 61, 62, 62, 85, 85, 85 }, // 红圆果
            new byte[] { 27, 27, 28, 37, 37, 38, 47, 47, 48, 59, 60, 61, 79, 80, 80, 95, 95, 100 }, // 胡萝卜
            new byte[] { 22, 22, 22, 24, 24, 25, 30, 30, 31, 66, 66, 66, 92, 97, 97 }, // 茄子
            new byte[] { 36, 36, 37, 38, 38, 39, 51, 67, 68, 80, 81, 81, 93, 93, 93 }, // 西兰花
            new byte[] { 9, 9, 10, 46, 46, 47, 83, 83, 83, 94, 94, 94 }, // 浅帽菇
            new byte[] { 15, 15, 16, 16, 16, 17, 86, 86, 87, 99, 99, 100 }, // 扁豆荚
            new byte[] { 39, 41, 42, 70, 71, 71, 73, 79, 81, 86, 91, 95 }, // 葱
            new byte[] { 44, 44, 45, 74, 74, 74, 98, 98, 99 }, // 玉米
            new byte[] { 48, 48, 49, 56, 56, 56, 71, 72, 72 }, // 白身灰尾鹅
            new byte[] { 49, 49, 50, 62, 63, 63, 65, 65, 65 }, // 绿菜球鹅
            new byte[] { 50, 51, 51, 64, 64, 64, 96, 96, 96 }, // 土豆状圆块
            new byte[] { 77, 77, 77, 84, 84, 84, 89, 90, 90 }, // 姜
            new byte[] { 54, 54, 54, 63, 88, 88 }, // 白菜
            new byte[] { 57, 57, 57, 82, 82, 82 }, // 长斑皮瓜
            new byte[] { 61, 67, 67 }, // 南瓜鹅
            new byte[] { 72, 73, 79 }, // 紫洋葱鹅
        };

        private Mesh[] BakeContacts(Mesh[] pieces, Vector3 center, float factor)
        {
            var result = new Mesh[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                Vector3[] vertices = piece.vertices;
                for (int j = 0; j < vertices.Length; j++) vertices[j] = (vertices[j] - center) * (factor * .988f);
                result[i] = modelCache.Own(new Mesh { name = "Fitted piece contact", vertices = vertices, triangles = piece.triangles });
            }
            return result;
        }

        private static Bounds ModelBounds(MeshFilter[] surfaces, Transform root)
        {
            Bounds bounds = default;
            bool first = true;
            foreach (var surface in surfaces)
            {
                var matrix = root.worldToLocalMatrix * surface.transform.localToWorldMatrix;
                foreach (Vector3 vertex in surface.sharedMesh.vertices)
                {
                    Vector3 point = matrix.MultiplyPoint3x4(vertex);
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }

        private static Mesh MakeHullSource(MeshFilter[] surfaces, Transform root)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var surface in surfaces)
            {
                Matrix4x4 matrix = root.worldToLocalMatrix * surface.transform.localToWorldMatrix;
                int start = vertices.Count;
                foreach (Vector3 point in surface.sharedMesh.vertices) vertices.Add(matrix.MultiplyPoint3x4(point) * .988f);
                foreach (int index in surface.sharedMesh.triangles) triangles.Add(start + index);
            }
            var mesh = new Mesh { name = "Bakery convex hull source" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        internal void Simulate()
        {
            if (pileNeedsWake)
            {
                pileNeedsWake = false;
                if (!marketCrate) WakePile();
                else foreach (var piece in Pieces)
                {
                    if (!piece.InBasket || !piece.Rigidbody.IsSleeping()) continue;
                    float reach = piece.Length * .88f + .06f;
                    if (removedSupports.SqrDistance(piece.Rigidbody.position) <= reach * reach)
                        piece.Rigidbody.WakeUp();
                }
            }
            bool moving = false;
            foreach (var piece in Pieces)
                if (piece.InBasket && !piece.Rigidbody.IsSleeping()) { moving = true; break; }
            if (!moving && marketCrate) return;
            shadowDirty |= moving;
            // The final step before sleep can still change the resting pose.
            pickBoundsCurrent = false;
            physics.Simulate(Step);
            foreach (var piece in Pieces)
            {
                if (!piece.InBasket) continue;
                Vector3 local = piece.Rigidbody.position - Origin;
                bool inside = marketCrate ? Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)) < OuterLimit :
                    local.x * local.x + local.z * local.z < OuterLimit * OuterLimit;
                if (local.y >= -.45f && (inside || local.y > 1.5f)) continue;
#if UNITY_EDITOR
                Debug.Log($"BAKERY_RECOVERY {piece.Root.name}: {local}, speed={piece.Rigidbody.linearVelocity}");
#endif
                piece.Rigidbody.position = Origin + new Vector3(-local.x * .23f, 1.72f, -local.z * .23f);
                piece.Rigidbody.linearVelocity = Vector3.zero;
                piece.Rigidbody.angularVelocity = Vector3.zero;
                Recoveries++;
                shadowDirty = true;
            }
        }

        // Bring buried stock to a supported, pickable seat on top. Only two pieces
        // change supports. The quarter turn preserves every other contact in the crate.
        internal bool ShuffleRemaining()
        {
            LastShuffleChangedPieces = 0;
            var waiting = new List<int>();
            for (int id = 0; id < Pieces.Length; id++)
                if (Pieces[id].InBasket) waiting.Add(id);
            if (waiting.Count < 2 || !waiting.Exists(id => Pieces[id].Kind != Pieces[waiting[0]].Kind)) return false;
            waiting.Sort((a, b) => Pieces[a].Rigidbody.position.y.CompareTo(Pieces[b].Rigidbody.position.y));
            int firstKind = -1;
            int lastReveal = -1;
            for (int i = 0; i < Mathf.Min(waiting.Count, 12) && LastShuffleChangedPieces < 2; i++)
            {
                int id = waiting[i];
                var piece = Pieces[id];
                if (piece.Kind == firstKind) continue;
                // Start from the most deeply supported stock, working outwards if the
                // first seat is occupied. Spread both reveals across the centre.
                if (!BringToSurface(id, LastShuffleChangedPieces, waiting)) continue;
                firstKind = piece.Kind;
                lastReveal = id;
                LastShuffleChangedPieces++;
            }
            if (lastReveal < 0) return false;

            TurnPile(90);
            // The round baskets are seen at an angle. If a neighbour now hides the
            // reveal, keep the two new seats in the orientation where it was pickable.
            if (!TryFindVisiblePoint(lastReveal, out _)) TurnPile(-90);
            foreach (int id in waiting)
            {
                var body = Pieces[id].Rigidbody;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
            shadowDirty = true;
            return true;

            void TurnPile(float degrees)
            {
                var turn = Quaternion.AngleAxis(degrees, Vector3.up);
                foreach (int id in waiting)
                {
                    var piece = Pieces[id];
                    var body = piece.Rigidbody;
                    SetPose(piece, Origin + turn * (body.position - Origin), turn * body.rotation);
                }
                pickBoundsCurrent = false;
            }
        }

        private bool BringToSurface(int id, int seat, List<int> waiting)
        {
            var piece = Pieces[id];
            Vector3 original = piece.Rigidbody.position;
            Quaternion originalRotation = piece.Rigidbody.rotation;
            for (int i = 0; i < 6; i++)
            {
                float angle = (2 * i + seat) * GoldenAngle;
                float radius = i == 4 ? .22f : .82f;
                Vector3 at = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                Quaternion rotation = Quaternion.AngleAxis(-angle * Mathf.Rad2Deg, Vector3.up)
                    * Quaternion.FromToRotation(piece.LongAxis, Vector3.right);
                var half = piece.Dimensions * .5f;
                Vector3 extents = Abs(rotation * (Vector3.right * half.x)) + Abs(rotation * (Vector3.up * half.y))
                    + Abs(rotation * (Vector3.forward * half.z));
                // Sample across the receiving footprint. A single centre ray can pass
                // between the handles of two vegetables and propose a buried seat.
                float top = HeightBelow(at);
                top = Mathf.Max(top, HeightBelow(at + Vector3.right * extents.x * .72f));
                top = Mathf.Max(top, HeightBelow(at - Vector3.right * extents.x * .72f));
                top = Mathf.Max(top, HeightBelow(at + Vector3.forward * extents.z * .72f));
                top = Mathf.Max(top, HeightBelow(at - Vector3.forward * extents.z * .72f));
                Vector3 position = Origin + at + Vector3.up * (top + extents.y + ContactOffset);
                if ((position - original).sqrMagnitude < 1f) continue;
                for (int lift = 0; lift < 3; lift++, position.y += .22f)
                {
                    if (!FitsAt(piece, position, rotation, waiting)) continue;
                    SetPose(piece, position, rotation);
                    pickBoundsCurrent = false;
                    if (TryFindVisiblePoint(id, out _)) return true;
                    SetPose(piece, original, originalRotation);
                    pickBoundsCurrent = false;
                    break;
                }
            }
            return false;
        }

        private static void SetPose(Piece piece, Vector3 position, Quaternion rotation)
        {
            piece.Root.SetPositionAndRotation(position, rotation);
            piece.Rigidbody.position = position;
            piece.Rigidbody.rotation = rotation;
        }

        private bool FitsAt(Piece moving, Vector3 position, Quaternion rotation, List<int> occupied)
        {
            if (Intersects(bowlCollider, basket.position, basket.rotation) ||
                Intersects(containmentRim, containmentRim.transform.position, containmentRim.transform.rotation)) return false;
            foreach (int id in occupied)
            {
                var other = Pieces[id];
                if (other == moving) continue;
                float reach = (moving.Length + other.Length) * .87f;
                Vector3 at = other.Rigidbody.position;
                if ((at - position).sqrMagnitude > reach * reach) continue;
                foreach (var collider in other.Contacts)
                    if (Intersects(collider, at, other.Rigidbody.rotation)) return false;
            }
            return true;

            bool Intersects(Collider other, Vector3 at, Quaternion otherRotation)
            {
                foreach (var hull in moving.Contacts)
                    if (Physics.ComputePenetration(hull, position, rotation, other, at, otherRotation, out _, out float depth)
                        && depth > ContactOffset * 2) return true;
                return false;
            }
        }

        private void WakePile()
        {
            foreach (var piece in Pieces)
                if (piece.InBasket && piece.Rigidbody.IsSleeping()) piece.Rigidbody.WakeUp();
        }

        internal int Pick(Vector2 viewport)
        {
            if (viewport.x < 0 || viewport.x > 1 || viewport.y < PickBottom || viewport.y > 1) return -1;
            RefreshPickBounds();
            Ray ray = camera.ViewportPointToRay(viewport);
            float distance = camera.farClipPlane;
            basketMesh.Intersect(ray, basket, ref distance);
            int front = -1;
            for (int id = 0; id < Pieces.Length; id++)
            {
                var piece = Pieces[id];
                if ((!piece.InBasket && !piece.InFlight) || !pickBounds[id].IntersectRay(ray, out float entry) || entry >= distance) continue;
                foreach (var surface in piece.Surfaces)
                    if (modelCache.Picks[surface.sharedMesh].Intersect(ray, surface.transform, ref distance)) front = piece.InBasket ? id : -1;
            }
            return front;
        }

        private void RefreshPickBounds()
        {
            if (pickBoundsCurrent) return;
            for (int id = 0; id < Pieces.Length; id++)
            {
                var piece = Pieces[id];
                if (!piece.InBasket && !piece.InFlight) continue;
                Bounds bounds = piece.Renderers[0].bounds;
                foreach (var renderer in piece.Renderers) bounds.Encapsulate(renderer.bounds);
                pickBounds[id] = bounds;
            }
            pickBoundsCurrent = true;
        }

        internal List<int> BottomSmall()
        {
            var ids = new List<int>();
            for (int id = 0; id < Pieces.Length; id++)
            {
                var piece = Pieces[id];
                if (piece.InBasket && piece.IsSmall && piece.Root.localPosition.y <= smallBottom) ids.Add(id);
            }
            return ids;
        }

        internal int VisibleCount(List<int> ids)
        {
            int count = 0;
            foreach (int id in ids) if (TryFindVisiblePoint(id, out _)) count++;
            return count;
        }

        internal bool TryFindVisiblePoint(int id, out Vector2 point)
        {
            point = default;
            var piece = Pieces[id];
            if (!piece.InBasket) return false;
            RefreshPickBounds();
            var bounds = pickBounds[id];
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 8; i++)
            {
                var offset = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Vector3 where = camera.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, offset));
                min = Vector2.Min(min, where);
                max = Vector2.Max(max, where);
            }
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 5; x++)
                {
                    var sample = new Vector2(Mathf.Lerp(min.x, max.x, (x + .5f) / 5), Mathf.Lerp(min.y, max.y, (y + .5f) / 5));
                    if (Pick(sample) != id) continue;
                    point = sample;
                    return true;
                }
            return false;
        }

        internal void Mark(int id)
        {
            if (selected == id) return;
            if (selected >= 0)
                foreach (var renderer in Pieces[selected].Renderers) renderer.SetPropertyBlock(null);
            foreach (var renderer in selectedOutlines)
            {
                renderer.enabled = false;
                Object.Destroy(renderer.gameObject);
            }
            selectedOutlines.Clear();
            selected = id;
            if (id < 0) return;
            var piece = Pieces[id];
            selection.SetFloat("_Selected", 1);
            foreach (var renderer in piece.Renderers) renderer.SetPropertyBlock(selection);
            foreach (var surface in piece.Surfaces)
            {
                if (!modelCache.Outlines.TryGetValue(surface.sharedMesh, out var mesh))
                {
                    mesh = modelCache.Own(BakeryMesh.Outline(surface.sharedMesh));
                    modelCache.Outlines.Add(surface.sharedMesh, mesh);
                }
                var outline = Child(surface.transform, "Selection silhouette");
                outline.gameObject.layer = DisplayLayer;
                outline.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = outline.gameObject.AddComponent<MeshRenderer>();
                var paints = new Material[mesh.subMeshCount];
                for (int i = 0; i < paints.Length; i++) paints[i] = outlineMaterial;
                renderer.sharedMaterials = paints;
                selectedOutlines.Add(renderer);
            }
        }

        internal void RemoveFromBasket(int id)
        {
            var piece = Pieces[id];
            if (marketCrate)
            {
                Bounds support = piece.Renderers[0].bounds;
                ReleaseCoveredPiece(piece, support);
                if (pileNeedsWake) removedSupports.Encapsulate(support);
                else removedSupports = support;
            }
            piece.InBasket = false;
            piece.InFlight = true;
            piece.Rigidbody.isKinematic = true;
            piece.Rigidbody.detectCollisions = false;
            pileNeedsWake = true;
            shadowDirty = true;
        }

        private void ReleaseCoveredPiece(Piece removed, Bounds support)
        {
            // Relieve only the contact directly under this pick. A brief nudge and roll
            // let an uncovered item present its side before another item fills the gap.
            // Other contacts still support or block it, including the walls of the crate.
            Piece underneath = null, adjacent = null;
            float best = 0, second = 0;
            foreach (var piece in Pieces)
            {
                if (!piece.InBasket || piece == removed || piece.Length < 1.45f) continue;
                var body = piece.Rigidbody;
                var pos = body.position;
                if (pos.y >= support.center.y || pos.y < support.min.y - piece.Length * .60f ||
                    body.linearVelocity.sqrMagnitude > 1.5f || body.angularVelocity.sqrMagnitude > 9f) continue;
                var bounds = piece.Renderers[0].bounds;
                if (bounds.max.y < support.min.y - .16f) continue;
                float x = Mathf.Min(support.max.x, bounds.max.x) - Mathf.Max(support.min.x, bounds.min.x);
                float z = Mathf.Min(support.max.z, bounds.max.z) - Mathf.Max(support.min.z, bounds.min.z);
                if (x <= 0 || z <= 0) continue;
                float score = x * z / (1 + support.center.y - pos.y);
                if (score > best)
                {
                    second = best;
                    adjacent = underneath;
                    best = score;
                    underneath = piece;
                }
                else if (score > second) { second = score; adjacent = piece; }
            }
            if (underneath == null) return;
            RollIntoGap(underneath, 1);
            if (adjacent != null && second > best * .55f) RollIntoGap(adjacent, .65f);

            void RollIntoGap(Piece piece, float strength)
            {
                var exposed = piece.Rigidbody;
                var inward = Vector3.ProjectOnPlane(Origin - exposed.position, Vector3.up);
                var gap = Vector3.ProjectOnPlane(support.center - exposed.position, Vector3.up);
                var axis = exposed.rotation * piece.LongAxis;
                var side = Vector3.ProjectOnPlane(axis, Vector3.up);
                if (side.sqrMagnitude < .01f) side = inward.sqrMagnitude > .01f ? inward : Vector3.right;
                var release = Vector3.up * 1.45f + Vector3.ClampMagnitude(gap, .65f) + Vector3.ClampMagnitude(inward, 1) * .70f;
                exposed.AddForce(release * strength, ForceMode.VelocityChange);
                exposed.AddTorque(Vector3.Cross(axis, side.normalized) * (3.2f * strength), ForceMode.VelocityChange);
            }
        }

        internal void MoveToTray(int id, int slot, Vector3 from, Quaternion fromRotation, float fromScale, float t)
        {
            var piece = Pieces[id];
            piece.InFlight = t < 1;
            pickBoundsCurrent = false;
            if (piece.Renderers[0].gameObject.layer == StageLayer)
            {
                shadowDirty = true;
                if (t >= .5f)
                    foreach (var renderer in piece.Renderers) renderer.gameObject.layer = DisplayLayer;
            }
            float eased = t * t * (3 - 2 * t);
            var start = camera.WorldToViewportPoint(from);
            var end = camera.WorldToViewportPoint(SlotPosition(slot));
            var path = Vector3.Lerp(start, end, eased);
            path.y += Mathf.Sin(t * Mathf.PI) * .36f / (camera.orthographicSize * 2);
            piece.Root.SetPositionAndRotation(camera.ViewportToWorldPoint(path), Quaternion.Slerp(fromRotation, TrayRotation, eased));
            float projected = Mathf.Lerp(fromScale / ScaleAt(start.z), .690f / piece.Length, eased);
            piece.Root.localScale = Vector3.one * (projected * ScaleAt(path.z));
        }

        internal void PlaceTray(int id, int slot)
        {
            var piece = Pieces[id];
            piece.Root.SetPositionAndRotation(SlotPosition(slot), TrayRotation);
            piece.Root.localScale = Vector3.one * TrayScale(piece);
        }

        internal void SlideTray(int id, int fromSlot, int toSlot, float t)
        {
            var piece = Pieces[id];
            piece.Root.SetPositionAndRotation(Vector3.Lerp(SlotPosition(fromSlot), SlotPosition(toSlot),
                Mathf.SmoothStep(0, 1, t)), TrayRotation);
            piece.Root.localScale = Vector3.one * TrayScale(piece);
        }

        internal void PlaceReserve(int id, int slot)
        {
            var piece = Pieces[id];
            piece.Root.SetPositionAndRotation(CellPosition(
                ReserveLeft + slot * ReservePitch + ReserveWidth * .5f, ReserveTop + ReserveHeight * .5f), TrayRotation);
            piece.Root.localScale = Vector3.one * (.49f / piece.Length * ScaleAt(CellDepth));
        }

        internal void ShrinkMatch(int id, float t)
        {
            var piece = Pieces[id];
            piece.Root.localScale = Vector3.one * TrayScale(piece) * Mathf.Lerp(1.10f, .04f, t);
            if (t >= 1) piece.Root.gameObject.SetActive(false);
        }

        private Vector3 SlotPosition(int slot) =>
            CellPosition(TrayLeft + slot * SlotPitch + SlotWidth * .5f, TrayTop + SlotHeight * .5f);

        private Vector3 CellPosition(float x, float y) =>
            camera.ViewportToWorldPoint(new Vector3(x / ViewWidth, 1 - y / ViewHeight, CellDepth));
        private float ScaleAt(float depth) => camera.orthographic ? 1 : depth * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) / camera.orthographicSize;
        private float TrayScale(Piece piece) => .690f / piece.Length * ScaleAt(CellDepth);
        internal void RenderWhenChanged(bool animated)
        {
            if (animated || shadowDirty || !shadowMap.IsCreated() || !texture.IsCreated()) Render();
        }

        internal void Render()
        {
            if (shadowDirty || !shadowMap.IsCreated())
            {
                shadowCamera.RenderWithShader(shadowShader, string.Empty);
                shadowDirty = false;
            }
            camera.Render();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (stage != null)
            {
                stage.SetActive(false);
                if (stage.scene != scene) Object.Destroy(stage);
            }
            if (camera != null) camera.targetTexture = null;
            if (shadowCamera != null) shadowCamera.targetTexture = null;
            if (image != null && image.texture == texture) image.texture = null;
            if (texture != null) texture.Release();
            if (shadowMap != null) shadowMap.Release();
            foreach (Object item in owned) if (item != null) Object.Destroy(item);
            if (ownsModelCache) modelCache?.Dispose();
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name) { layer = StageLayer };
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private Material MakePaint(Color tint, float cavity, float gloss, bool vertexPaint = false)
        {
            var material = MakeLitMaterial(surfaceShader);
            material.color = tint;
            material.SetFloat("_Cavity", cavity);
            material.SetFloat("_Gloss", gloss);
            material.SetFloat("_VertexPaint", vertexPaint ? 1 : 0);
            material.SetFloat("_Grain", vertexPaint ? .21f : 0);
            return material;
        }

        private Material MakeLitMaterial(Shader shader)
        {
            var material = Own(new Material(shader));
            material.SetTexture("_BakeryShadowMap", shadowMap);
            material.SetMatrix("_BakeryLightProjection", shadowCamera.projectionMatrix * shadowCamera.worldToCameraMatrix);
            material.SetVector("_BakeryKey", keyDirection);
            material.SetFloat(ShadowsOn, 1);
            litMaterials.Add(material);
            return material;
        }

        private Material ImportedPaint(int kind, Material source)
        {
            Color original = source.HasProperty("_Color") ? source.color.gamma : Color.white;
            Color tint = kind == BakeryFood.Toast
                ? (original.grayscale > .42f ? UiFactory.Hex("FFE6AF") : UiFactory.Hex("CA7535"))
                : Color.Lerp(UiFactory.Hex("542B25"), UiFactory.Hex("A86240"), Mathf.InverseLerp(.28f, .75f, original.grayscale));
            if (!modelMaterials.TryGetValue(tint, out var material))
            {
                material = MakePaint(tint, .11f, kind == BakeryFood.Toast ? .10f : .42f);
                modelMaterials.Add(tint, material);
            }
            return material;
        }

        private T Own<T>(T item) where T : Object { owned.Add(item); return item; }
        private static float Range(System.Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
