using System;
using System.Collections.Generic;
using UnityEngine;
using QuestSuite;

namespace ZenGarden
{
    /// <summary>
    /// Zen Garden: Kyoto Pavilion v6.0.0 — LIVING WORLDS Meta Quest 3S VR Edition.
    ///   - Real GPU Gerstner Animated Koi Pond (QuestWater, 28x28) + Cascading Stone Waterfall Curtain + Sunlit Caustics Pond Bed
    ///   - 8 GPU Spine-Flexing Nishikigoi Koi Fish (QMesh.SpawnLivingModel animMode: 2) gliding &amp; dashing toward tossed pellets
    ///   - Photogrammetry Hero Sanctuary Furnishings (ph_screen, ph_tea_table, ph_stool, ph_diya, ph_chandelier, ph_pier, ph_boulder)
    ///     all grounded with QuestShadowBlob contact AO shadows (QMesh.SpawnContactShadow)
    ///   - Wind-Swept Living Botanical Garden (QMesh.SpawnLivingModel animMode: 1): ph_fir_tree, ph_fern, autumn_tree,
    ///     bamboo_clump &amp; bamboo_stalk swaying organically in the Kyoto mountain breeze
    ///   - Working Animated Bamboo Shishi-odoshi (Kyoto Deer-Scarer Fountain): live pouring water stream fills the hinged bamboo
    ///     tube -> every 11s tilts forward, dumps a GPU splash burst + turquoise ripples into the pond, rocks back &amp; clacks on stone
    ///   - Interactive Lantern &amp; Brass Diya Oil Lamp Lighting (10 total): touch or hold either hand near any courtyard zen_lantern
    ///     or ph_diya to ignite/toggle its warm flickering flame (QMesh.SetPointLight3) &amp; summon dancing golden fireflies
    ///   - Continuous GPU Sakura Cherry Blossom Petals &amp; Dusk Golden Pollen (QMesh.SpawnAmbientParticles) + Translucent QuestHoloGlass UI
    /// </summary>
    public class ZenGardenApp : QuestRigBase
    {
        class Stone
        {
            public Transform T;
            public Vector3 Pos, Vel;
            public float Radius, HalfH;
            public bool Resting, HeldL, HeldR, Splashed;
        }

        class Koi
        {
            public Transform T;
            public Transform BodyPivot;
            public Material Mat;
            public Vector3 Ctr, Pos, Dir;
            public float R, Speed, CurSpeed, Phase, SizeScale;
        }

        class KoiPellet
        {
            public Transform T;
            public Vector3 Pos, Vel;
            public float Age, BobPhase;
            public bool Active, Floating;
        }

        class WaterRipple
        {
            public Transform T;
            public Material Mat;
            public Vector3 Pos;
            public float Age, Duration, MaxRadius;
            public bool Active;
        }

        class SkyLantern
        {
            public Transform T;
            public Vector3 BasePos;
            public float Y, RiseSpeed, SwayAmp, SwayFreq, Phase;
        }

        class ShimmerRing
        {
            public Transform T;
            public Material Mat;
            public Vector3 StartPos, TargetPos;
            public Color BaseEm;
            public float Age, Duration, MaxRadius;
            public bool Active;
        }

        class SteamWisp
        {
            public Transform T;
            public Material Mat;
            public Vector3 Origin;
            public float Age, Life, Phase, DriftX, DriftZ, RiseSpeed, BaseScale;
        }

        class Firefly
        {
            public Transform T;
            public Vector3 HomePos, Pos;
            public float OrbitR, OrbitSpeed, Phase, BobFreq;
            public float ForceVisibleTimer;
        }

        class InteractiveLamp
        {
            public Transform Root;
            public Transform FlameT;
            public Material BodyMat;
            public Material FlameMat;
            public Vector3 LightPos;
            public Color BaseEm;
            public float BaseFlameScale;
            public float Phase;
            public float Cooldown;
            public float IgniteFlash;
            public float HoldNearTimer;
            public bool IsLit;
            public bool IsDiya;
            public bool HandNearL;
            public bool HandNearR;
        }

        const int MaxSandTrail = 96;
        const int MaxPhysicalRidges = 96;
        const int MaxShimmerRings = 6;
        const int MaxKoiPellets = 10;
        const int MaxWaterRipples = 16;
        const int FireflyCount = 34;
        const int KoiCount = 8;
        const float TableTopY = 0.87f;
        const float PondWaterY = 0.078f;
        const float PondHalfSize = 4.40f;
        const float ShishiCycleSec = 11.0f;
        const string BestCairnPrefKey = "ZenBestCairn";

        static readonly Vector3 SpawnPos = new Vector3(0f, 0.42f, -1.65f);
        static readonly Vector3 BowlPos = new Vector3(1.16f, 0.765f, -0.35f);
        static readonly Vector3 BellFramePos = new Vector3(2.42f, 0.42f, -0.18f);
        static readonly Vector3 PondCenter = new Vector3(2.80f, 0.00f, 6.40f);
        static readonly Vector3 PierCenter = new Vector3(1.25f, 0.00f, 3.12f);
        static readonly Vector3 ShishiPos = new Vector3(-1.74f, 0.00f, 4.88f);
        static readonly Vector3 PlaquePos = new Vector3(-1.58f, 1.38f, 0.05f);
        static readonly Vector3 PlaqueEuler = new Vector3(0f, -28f, 0f);
        static readonly Vector3 RakeRestPos = new Vector3(1.62f, 0.77f, 0.30f);
        static readonly Vector3 RakeRestEuler = new Vector3(31f, -14f, 0f);
        static readonly Vector3 RockIslandCenter = new Vector3(-4.65f, 0f, 6.55f);
        static readonly Vector3 ChandelierPos = new Vector3(0f, 2.74f, -1.42f);
        static readonly Vector3 GardenLanternLightPos = new Vector3(-2.35f, 1.05f, 4.25f);

        static readonly Color BowlBaseEm = new Color(0.10f, 0.06f, 0.01f, 1f);
        static readonly Color BellBaseEm = new Color(0.06f, 0.05f, 0.02f, 1f);
        static readonly Color ShimmerGoldEm = new Color(2.4f, 1.78f, 0.46f, 1f);
        static readonly Color ShimmerJadeEm = new Color(0.85f, 2.15f, 1.35f, 1f);
        static readonly Color RippleBaseEm = new Color(0.42f, 1.85f, 1.92f, 1f);

        static readonly Vector3[] BlossomCanopyOrigins =
        {
            new Vector3(-6.8f, 3.9f, 4.8f),
            new Vector3( 8.2f, 4.1f, 4.6f),
            new Vector3(-8.4f, 4.4f, 16.5f),
            new Vector3( 7.8f, 4.2f, 15.2f),
            new Vector3( 1.2f, 4.5f, 19.6f),
            new Vector3(-3.2f, 4.1f, 21.0f)
        };

        readonly List<Stone> _stones = new List<Stone>();
        readonly List<Koi> _kois = new List<Koi>();
        readonly List<KoiPellet> _koiPellets = new List<KoiPellet>();
        readonly List<WaterRipple> _waterRipples = new List<WaterRipple>();
        readonly List<Firefly> _fireflies = new List<Firefly>();
        readonly List<SkyLantern> _skyLanterns = new List<SkyLantern>();
        readonly List<Transform> _sandPool = new List<Transform>();
        readonly List<Transform> _ridgePool = new List<Transform>();
        readonly List<ShimmerRing> _shimmerRings = new List<ShimmerRing>();
        readonly List<SteamWisp> _steamWisps = new List<SteamWisp>();
        readonly List<InteractiveLamp> _lamps = new List<InteractiveLamp>();

        readonly int[] _cairnOrder = new int[8];
        readonly int[] _cairnDepth = new int[8];

        Material _skyMat;
        Material _waterMat;
        Material _bowlMat;
        Material _bellMat;
        Material _rakeGripMat;
        Material _breathCoreMat;
        Material _breathHaloMat;
        Material _chandelierGlowMat;

        Transform _chandelierPivot;
        Transform _breathRoot;
        Transform _breathOrb;
        Transform _breathHalo;
        TextMesh _breathPrompt;

        Transform _shishiRoot;
        Transform _bambooTipper;
        Transform _shishiMouthPoint;
        Transform _shishiStrikePoint;
        Transform _shishiStreamT;
        float _shishiCycle = 6.2f;
        bool _shishiDumped;
        bool _shishiClacked;
        float _shishiPokeCooldown;
        float _shishiDripTimer;
        float _waterfallMistTimer;

        Transform _rakeCursor;
        Transform _rakeRoot;
        Transform _rakeTineCenter;
        Transform _malletRoot;
        Transform _malletTip;
        Transform _bellPivot;
        Transform _bellHitPoint;
        TextMesh _zenHud;

        DockButton _btnSky;
        DockButton _btnBreath;
        DockButton _btnFeed;
        DockButton _btnClear;
        DockButton _btnReset;
        DockButton _btnBell;
        DockButton _btnMusic;
        DockButton _btnTurn;

        AudioSource _musicSrc, _sfxSrc;
        AudioClip _sandClip;

        InteractiveLamp _activeLight3Lamp;
        int _litLampCount;
        int _fireflyRallyIdx;

        int _timeOfDay = 1; // 0=DAWN, 1=GOLDEN SUNSET, 2=MOONLIT NIGHT
        int _breathMode = 1; // 0=OFF, 1=3 MIN, 2=5 MIN, 3=10 MIN
        float _breathRemaining = 180f;
        float _breathElapsed;
        int _lastBreathPhase = -1;
        int _lastBreathDisplaySec = -1;
        bool _breathCompletedBanner;
        float _breathBannerTimer;

        bool _musicOn = true;
        bool _lastSmoothTurn = true;
        bool _handNearBowlL, _handNearBowlR, _malletNearBowl;
        bool _handNearBellL, _handNearBellR, _malletNearBell;

        float _bowlCooldown;
        float _bowlGlowTimer;
        float _bowlHapticTimer;
        float _bowlHapticPulse;
        bool _bowlHapticLeft;

        float _bellCooldown;
        float _bellGlowTimer;
        float _bellSwingAngle;
        float _bellSwingVel;

        float _feedCooldown;
        float _petalBurstTimer = 0.8f;
        int _petalBurstIdx;

        int _shimmerHead;
        int _rippleHead;
        int _sandHead;
        int _ridgeHead;
        bool _hasLastRake;
        Vector3 _lastRakePos;

        int _rakeHeldBy; // 0=resting, 1=Left hand, 2=Right hand
        bool _hasLastPhysRake;
        Vector3 _lastPhysRakePos;

        int _cairnCount = 1;
        int _bestCairn = 1;
        int _koiFedCount;
        int _hudCairn = -1;
        int _hudBest = -1;
        int _hudTod = -1;
        int _hudKoiFed = -1;
        int _hudLitLamps = -1;
        int _hudBreathMode = -1;
        int _hudBreathSec = -1;
        bool _hudMusic;
        bool _hudSmooth;
        bool _hudDirty = true;

        Stone _heldL, _heldR;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (UnityEngine.Object.FindAnyObjectByType<ZenGardenApp>() != null) return;
            var go = new GameObject("ZenGardenApp");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<ZenGardenApp>();
        }

        void Awake()
        {
            InitRig(new Color(0.16f, 0.12f, 0.22f), 320f);
            _skyMat = AttachSkybox360("zen_skybox_360", Color.white, 1.0f, 0.0008f);

            _bestCairn = Mathf.Max(1, PlayerPrefs.GetInt(BestCairnPrefKey, 1));
            _lastSmoothTurn = SmoothTurn;

            BuildKyotoGarden();
            BuildZenHands();
            BuildRiverStones();
            BuildAudio();

            SetupPauseMenu(
                "ZEN GARDEN v6.0",
                "TOUCH LANTERNS / DIYAS: Ignite Flames & Fireflies\nL-STICK: Walk Veranda, Stone Path & Pond Pier\nR-HAND MALLET / POKE: Singing Bowl, Bell & Shishi-odoshi\nR-TRIG near Sand: Rake Zen Gravel Arcs\nL-TRIG: Toss Koi Food Pellets into Rippling Pond\nGRIP: Grab Bamboo Rake or Stack River Stones",
                ResetGarden);

            RecountLitLamps();
            ApplyTimeOfDay();
            ApplyBreathMode(_breathMode, false);
            SyncControlPlaqueLabels();
            UpdateCairnRecord(false);
            RefreshZenHud();

            SetRigPos(SpawnPos);
            SetRigYaw(0f);
        }

        void BuildKyotoGarden()
        {
            var g = new GameObject("KyotoPavilion").transform;
            var rng = new System.Random(1603);

            // Real Poly Haven 1K ORM PBR Architectural Material Suite
            var matCedar = QMesh.MatPbr("ph_japanese_cedar",
                new Color(0.95f, 0.88f, 0.78f), Color.black, new Color(0.86f, 0.66f, 0.42f),
                0.42f, 1.15f, true);
            var matCedarDark = QMesh.MatPbr("ph_japanese_cedar",
                new Color(0.54f, 0.40f, 0.28f), Color.black, new Color(0.75f, 0.56f, 0.36f),
                0.50f, 1.10f, true);
            var matTatami = QMesh.MatPbr("ph_tatami",
                new Color(0.96f, 0.94f, 0.85f), Color.black, new Color(0.86f, 0.82f, 0.64f),
                0.55f, 1.08f, true);
            var matStone = QMesh.MatPbr("ph_japanese_stone",
                new Color(0.88f, 0.87f, 0.84f), Color.black, new Color(0.72f, 0.74f, 0.76f),
                0.38f, 1.20f, true);
            var matSand = QMesh.MatPbr("ph_coast_sand",
                new Color(0.96f, 0.94f, 0.89f), Color.black, new Color(0.95f, 0.90f, 0.82f),
                0.32f, 1.25f, true);
            var matSandRidge = QMesh.MatPbr("ph_coast_sand",
                new Color(1.00f, 0.98f, 0.93f), new Color(0.05f, 0.04f, 0.02f), new Color(1.00f, 0.98f, 0.92f),
                0.78f, 1.32f, true);

            var matHeri = QMesh.Mat(new Color(0.11f, 0.16f, 0.14f), Color.black, new Color(0.32f, 0.44f, 0.36f), 0.04f, 0.76f, 0.22f);
            var matBamboo = QMesh.Mat(new Color(0.28f, 0.52f, 0.22f), Color.black, new Color(0.55f, 0.78f, 0.35f), 0.06f, 0.42f, 0.30f);
            var matBrassChain = QMesh.Mat(new Color(0.36f, 0.28f, 0.16f), Color.black, new Color(0.96f, 0.80f, 0.40f), 0.82f, 0.28f, 0.45f);
            _chandelierGlowMat = QMesh.Mat(new Color(1.0f, 0.88f, 0.56f), new Color(2.4f, 1.52f, 0.46f), Color.yellow, 0f, 0.16f, 1.0f, 0f, 0f, 1.9f);

            // 1. Hinoki Cedar Kyoto Tea Pavilion Veranda & Woven Tatami Floor Deck (Y = 0.42m, Z = -3.9..+0.5)
            QMesh.Spawn("VerandaDeck", g, QMesh.Box(9.4f, 0.42f, 4.4f), matCedar, new Vector3(0f, 0.21f, -1.7f));
            QMesh.Spawn("VerandaStep", g, QMesh.Box(2.6f, 0.20f, 0.36f), matCedarDark, new Vector3(0f, 0.10f, 0.66f));
            QMesh.SpawnContactShadow(g, new Vector3(0f, 0.015f, 0.66f), 1.65f, 0.45f);
            QMesh.Spawn("PavRoof", g, QMesh.Box(10.6f, 0.26f, 5.4f), matCedarDark, new Vector3(0f, 3.38f, -1.9f), new Vector3(8f, 0f, 0f));
            QMesh.Spawn("PavBeamF", g, QMesh.Box(9.6f, 0.16f, 0.18f), matCedar, new Vector3(0f, 3.04f, 0.25f));
            QMesh.Spawn("PavBeamB", g, QMesh.Box(9.6f, 0.16f, 0.18f), matCedar, new Vector3(0f, 3.04f, -3.62f));
            QMesh.Spawn("PavBeamCenter", g, QMesh.Box(9.6f, 0.14f, 0.16f), matCedarDark, new Vector3(0f, 3.22f, -1.42f));

            // 4 Inlaid Poly Haven Tatami Tea Mats with dark woven heri brocade borders
            Vector3[] tatamiCenters =
            {
                new Vector3(-1.55f, 0.424f, -1.10f),
                new Vector3( 1.55f, 0.424f, -1.10f),
                new Vector3(-1.55f, 0.424f, -2.55f),
                new Vector3( 1.55f, 0.424f, -2.55f)
            };
            for (int i = 0; i < tatamiCenters.Length; i++)
            {
                var tc = tatamiCenters[i];
                QMesh.Spawn("TatamiMat_" + i, g, QMesh.Box(3.04f, 0.012f, 1.40f), matTatami, tc);
                QMesh.Spawn("TatamiHeriT_" + i, g, QMesh.Box(3.08f, 0.014f, 0.042f), matHeri, tc + new Vector3(0f, 0.001f,  0.70f));
                QMesh.Spawn("TatamiHeriB_" + i, g, QMesh.Box(3.08f, 0.014f, 0.042f), matHeri, tc + new Vector3(0f, 0.001f, -0.70f));
                QMesh.Spawn("TatamiHeriL_" + i, g, QMesh.Box(0.042f, 0.014f, 1.44f), matHeri, tc + new Vector3(-1.52f, 0.001f, 0f));
                QMesh.Spawn("TatamiHeriR_" + i, g, QMesh.Box(0.042f, 0.014f, 1.44f), matHeri, tc + new Vector3( 1.52f, 0.001f, 0f));
            }

            // Cedar Pillars & Photogrammetry Carved Folding Screens (ph_screen) replacing boxy walls
            for (int x = -1; x <= 1; x += 2)
            {
                QMesh.Spawn("PostF_" + x, g, QMesh.Box(0.20f, 3.0f, 0.20f), matCedar, new Vector3(x * 4.30f, 1.90f, 0.25f));
                QMesh.Spawn("PostB_" + x, g, QMesh.Box(0.20f, 3.0f, 0.20f), matCedar, new Vector3(x * 4.30f, 1.90f, -3.62f));
                QMesh.SpawnContactShadow(g, new Vector3(x * 4.30f, 0.435f, 0.25f), 0.34f, 0.48f);
                QMesh.SpawnContactShadow(g, new Vector3(x * 4.30f, 0.435f, -3.62f), 0.34f, 0.48f);
            }

            // 4 Photogrammetry Carved Folding Screens (ph_screen) framing the Kyoto Tea Room
            Vector3[] screenPos =
            {
                new Vector3(-2.78f, 0.42f, -3.44f),
                new Vector3( 0.00f, 0.42f, -3.52f),
                new Vector3( 2.78f, 0.42f, -3.44f),
                new Vector3(-4.18f, 0.42f, -1.78f)
            };
            float[] screenYaw = { 8f, 0f, -8f, 88f };
            Vector3[] screenScales =
            {
                new Vector3(2.95f, 2.52f, 1.95f),
                new Vector3(3.15f, 2.58f, 2.05f),
                new Vector3(2.95f, 2.52f, 1.95f),
                new Vector3(2.70f, 2.40f, 1.85f)
            };
            for (int i = 0; i < screenPos.Length; i++)
            {
                QMesh.SpawnModel("CarvedFoldingScreen_" + i, g, "ph_screen",
                    screenPos[i], new Vector3(0f, screenYaw[i], 0f), screenScales[i],
                    new Color(0.97f, 0.93f, 0.86f), new Color(0.06f, 0.04f, 0.02f), new Color(0.98f, 0.84f, 0.56f),
                    0.08f, 0.48f, 0.28f, 0f, () => QMesh.Box(2.2f, 2.4f, 0.14f));
                QMesh.SpawnContactShadow(g, screenPos[i] + new Vector3(0f, 0.015f, 0f), 1.35f, 0.46f);
            }

            // Hanging Photogrammetry Kyoto Pavilion Chandelier (ph_chandelier) gently swaying overhead
            var chanPivot = new GameObject("KyotoChandelierPivot").transform;
            chanPivot.SetParent(g, false);
            chanPivot.localPosition = new Vector3(ChandelierPos.x, 3.22f, ChandelierPos.z);
            _chandelierPivot = chanPivot;
            QMesh.Spawn("ChandelierRod", chanPivot, QMesh.Cylinder(0.014f, 0.014f, 0.34f, 10), matBrassChain, new Vector3(0f, -0.17f, 0f));
            QMesh.SpawnModel("PavilionChandelier", chanPivot, "ph_chandelier",
                new Vector3(0f, -0.56f, 0f), new Vector3(0f, 15f, 0f), Vector3.one * 1.02f,
                new Color(1.0f, 0.94f, 0.82f), new Color(0.32f, 0.20f, 0.06f), new Color(1.0f, 0.84f, 0.46f),
                0.58f, 0.32f, 0.52f, 0f, () => QMesh.Sphere(0.36f, 12, 16));
            QMesh.Spawn("ChandelierCandleCore", chanPivot, QMesh.Sphere(0.11f, 10, 14), _chandelierGlowMat, new Vector3(0f, -0.60f, 0f));

            // Main Veranda Photogrammetry Carved Tea Table (ph_tea_table, top cleanly aligned at TableTopY = 0.87m!)
            // ph_tea_table bounds: X[-0.5..0.5], Y[0..0.385], Z[-0.099..0.099] -> scale (1.60, 1.1688, 4.15) => 1.60m x 0.45m x 0.82m
            QMesh.SpawnModel("CarvedTeaTable", g, "ph_tea_table",
                new Vector3(0f, 0.42f, -0.35f), Vector3.zero, new Vector3(1.60f, 1.1688f, 4.15f),
                new Color(0.95f, 0.89f, 0.80f), Color.black, new Color(0.92f, 0.74f, 0.46f),
                0.12f, 0.42f, 0.28f, 0f, () => QMesh.Box(1.52f, 0.45f, 0.82f));
            QMesh.SpawnContactShadow(g, new Vector3(0f, 0.436f, -0.35f), 1.05f, 0.54f);

            // Rear Ceremonial Photogrammetry Console Table (ph_tea_table at natural console proportion)
            // Y = 0.42 + 0.385 * 1.98 = 1.182f
            QMesh.SpawnModel("RearTeaConsole", g, "ph_tea_table",
                new Vector3(0f, 0.42f, -3.02f), Vector3.zero, new Vector3(2.25f, 1.98f, 2.35f),
                new Color(0.92f, 0.86f, 0.78f), Color.black, new Color(0.90f, 0.72f, 0.44f),
                0.14f, 0.42f, 0.28f, 0f, () => QMesh.Box(2.2f, 0.76f, 0.46f));
            QMesh.SpawnContactShadow(g, new Vector3(0f, 0.436f, -3.02f), 1.18f, 0.52f);

            // Ornamental Ceramic tea_vase centerpiece on the rear console + veranda corner carved ph_stool stand
            QMesh.SpawnModel("ConsoleCenterVase", g, "tea_vase",
                new Vector3(0f, 1.182f, -3.02f), new Vector3(0f, 12f, 0f), new Vector3(0.46f, 0.50f, 0.46f),
                new Color(0.97f, 0.94f, 0.88f), Color.black, new Color(0.92f, 0.82f, 0.64f),
                0.16f, 0.26f, 0.38f, 0f, () => QMesh.Cylinder(0.14f, 0.09f, 0.48f, 16));
            QMesh.SpawnContactShadow(g, new Vector3(0f, 1.192f, -3.02f), 0.20f, 0.44f);

            QMesh.SpawnModel("CornerVaseStool", g, "ph_stool",
                new Vector3(3.55f, 0.42f, -2.62f), new Vector3(0f, -24f, 0f), new Vector3(0.56f, 0.52f, 0.56f),
                new Color(0.92f, 0.86f, 0.76f), Color.black, new Color(0.88f, 0.70f, 0.44f),
                0.10f, 0.46f, 0.26f, 0f, () => QMesh.Cylinder(0.24f, 0.22f, 0.52f, 16));
            QMesh.SpawnContactShadow(g, new Vector3(3.55f, 0.436f, -2.62f), 0.42f, 0.50f);
            QMesh.SpawnModel("VerandaTeaVase", g, "tea_vase",
                new Vector3(3.55f, 0.94f, -2.62f), new Vector3(0f, -35f, 0f), new Vector3(0.62f, 0.68f, 0.62f),
                new Color(0.95f, 0.92f, 0.88f), Color.black, new Color(0.88f, 0.82f, 0.72f),
                0.14f, 0.28f, 0.36f, 0f, () => QMesh.Cylinder(0.16f, 0.10f, 0.65f, 16));
            QMesh.SpawnContactShadow(g, new Vector3(3.55f, 0.952f, -2.62f), 0.24f, 0.44f);

            // Photogrammetry Carved Meditation Stools (ph_stool) seated around the Veranda Tea Room
            Vector3[] verandaStools =
            {
                new Vector3(-1.12f, 0.42f, -1.22f),
                new Vector3( 1.06f, 0.42f, -1.28f),
                new Vector3(-2.65f, 0.42f, -1.85f),
                new Vector3( 2.85f, 0.42f, -1.55f)
            };
            float[] verandaStoolYaw = { 28f, -32f, 52f, -48f };
            for (int i = 0; i < verandaStools.Length; i++)
            {
                QMesh.SpawnModel("MeditationStool_" + i, g, "ph_stool",
                    verandaStools[i], new Vector3(0f, verandaStoolYaw[i], 0f), new Vector3(0.46f, 0.44f, 0.46f),
                    new Color(0.94f, 0.88f, 0.78f), Color.black, new Color(0.90f, 0.72f, 0.46f),
                    0.08f, 0.48f, 0.26f, 0f, () => QMesh.Cylinder(0.22f, 0.20f, 0.44f, 16));
                QMesh.SpawnContactShadow(g, verandaStools[i] + new Vector3(0f, 0.016f, 0f), 0.38f, 0.50f);
            }

            // 1a. Clickable Wooden & Translucent HoloGlass Zen Control Plaque on Left Veranda Post
            BuildControlPlaque(g, matCedar, matCedarDark);

            // 1b. Real Poly Haven Ceramic tea_vase + Steaming Matcha Tea Cup on left side of carved tea table
            BuildMatchaTeaSet(g, rng);

            // 1c. Real Poly Haven Hammered Brass Tibetan Singing Bowl (singing_pot) atop carved ph_stool pedestal
            BuildSingingBowl(g);

            // 1d. Real Strikeable Swinging Bronze Temple Bell (temple_bell) in Cedar Shoro Frame
            BuildTempleBell(g, matCedar, matCedarDark);

            // 1e. Physical Grab-able Bamboo Zen Rake resting beside right veranda edge
            BuildBambooZenRake(g, matCedar, matBamboo);

            // 2. Dry Karesansui Raked Sand Courtyard + Stone Courtyard Walls, Stepping Stones & Photogrammetry Pond Pier
            QMesh.Spawn("ZenSandBed", g, QMesh.Box(28f, 0.2f, 26f), matSand, new Vector3(0f, -0.10f, 13.0f));
            BuildCourtyardWallsAndPier(g, matStone, matCedarDark);

            // 2a. Real GPU Gerstner Animated Koi Pond (QuestWater, 28x28) + Underwater Caustics Pebble Bed + Waterfall
            BuildLivingKoiPond(g);

            // Pooled Karesansui Sand Rake Trails (raised 3-furrow ph_coast_sand Zen gravel ridges)
            BuildSandRakePool(g, matSandRidge);

            // 2b. Photogrammetry Centerpiece Boulders (ph_boulder) + Mossy Pond Rocks (moss_rock_a) + Grounded Contact Shadows
            BuildMossRocks(g, matSandRidge, rng);

            // 3. 8 GPU Spine-Flexing Nishikigoi Koi Fish (animMode: 2) + Blossom Feeding Pellets & Turquoise Ripple Pool
            BuildKoiAndFeeding(g);

            // 4. Interactive Courtyard zen_lantern (4) & Photogrammetry ph_diya Brass Oil Lamps (6) + Working Bamboo Shishi-odoshi
            BuildLanternsDiyasAndShishiOdoshi(g, matStone, matBamboo);

            // 5. Wind-Swept Living Kyoto Sanctuary Flora (animMode: 1):
            //    zen_gazebo (+ chandelier), wood_bench (x2), ph_fir_tree (x7), autumn_tree (x6),
            //    bamboo_clump (x8), bamboo_stalk (x10), ph_fern (x18) + GPU Ambient Sakura Petals & Dusk Pollen
            BuildSanctuaryLandscape(g, rng);

            // 6. Distant Misty Kyoto Cedar Mountains + Palm & Lamp-Attracted Fireflies + Floating Sky Lanterns + Breathing Lotus
            var matMtn = QMesh.Mat(new Color(0.12f, 0.16f, 0.22f), Color.black, new Color(0.45f, 0.35f, 0.55f), 0f, 0.92f, 0.25f);
            for (int m = -3; m <= 3; m++)
                QMesh.Spawn("KyotoMtn_" + m, g, QMesh.Cylinder(18f, 1.5f, 22f + Mathf.Abs(m) * 4f, 6), matMtn, new Vector3(m * 22f, 10f, 58f + (m % 2) * 14f));

            BuildFireflies(g, rng);
            BuildSkyLanterns(g, rng);
            BuildBreathingLotus(g);

            // 7. Sleek Translucent QuestHoloGlass Zen HUD Plaque framed with Hinoki Cedar Finials
            var hudBorder = new Color(0.95f, 0.74f, 0.32f, 1f);
            _zenHud = QMesh.HoloPanelLabel("ZenHUD", g, new Vector3(0f, 2.58f, 1.85f), Vector3.zero,
                2.68f, 0.48f, 36, 0.0170f, new Color(0.99f, 0.95f, 0.82f),
                "ZEN GARDEN v6.0  ·  CAIRN: 1 (BEST 1)  ·  KOI FED: 0", hudBorder);
            if (_zenHud != null && _zenHud.transform.parent != null)
            {
                Transform hudRoot = _zenHud.transform.parent;
                QMesh.Spawn("CedarSideL", hudRoot, QMesh.Box(0.055f, 0.52f, 0.045f), matCedar, new Vector3(-1.365f, 0f, 0.014f));
                QMesh.Spawn("CedarSideR", hudRoot, QMesh.Box(0.055f, 0.52f, 0.045f), matCedar, new Vector3( 1.365f, 0f, 0.014f));
            }
        }

        void BuildCourtyardWallsAndPier(Transform parent, Material matStone, Material matCedarDark)
        {
            var wallRoot = new GameObject("KyotoStoneCourtyard").transform;
            wallRoot.SetParent(parent, false);

            // Low Kyoto stone garden perimeter walls with dark cedar coping tiles
            QMesh.Spawn("WallLeft", wallRoot, QMesh.Box(0.45f, 2.05f, 24.4f), matStone, new Vector3(-12.8f, 1.02f, 12.6f));
            QMesh.Spawn("WallLeftCap", wallRoot, QMesh.Box(0.68f, 0.14f, 24.6f), matCedarDark, new Vector3(-12.8f, 2.10f, 12.6f));

            QMesh.Spawn("WallRight", wallRoot, QMesh.Box(0.45f, 2.05f, 24.4f), matStone, new Vector3(12.8f, 1.02f, 12.6f));
            QMesh.Spawn("WallRightCap", wallRoot, QMesh.Box(0.68f, 0.14f, 24.6f), matCedarDark, new Vector3(12.8f, 2.10f, 12.6f));

            QMesh.Spawn("WallBack", wallRoot, QMesh.Box(26.1f, 2.25f, 0.48f), matStone, new Vector3(0f, 1.12f, 24.8f));
            QMesh.Spawn("WallBackCap", wallRoot, QMesh.Box(26.3f, 0.16f, 0.72f), matCedarDark, new Vector3(0f, 2.31f, 24.8f));

            // Tobi-ishi Japanese garden stepping stones from veranda step toward pier, Shishi-odoshi & viewing bench
            Vector3[] stepPos =
            {
                new Vector3( 0.00f, 0.025f, 1.16f),
                new Vector3( 0.42f, 0.025f, 1.56f),
                new Vector3( 0.92f, 0.025f, 1.84f),
                new Vector3(-0.62f, 0.025f, 1.56f),
                new Vector3(-1.32f, 0.025f, 1.94f),
                new Vector3(-2.06f, 0.025f, 2.20f),
                new Vector3(-2.18f, 0.025f, 3.12f),
                new Vector3(-2.08f, 0.025f, 3.85f)
            };
            var stepMesh = QMesh.Cylinder(0.32f, 0.29f, 0.06f, 12);
            for (int i = 0; i < stepPos.Length; i++)
            {
                var st = QMesh.Spawn("SteppingStone_" + i, wallRoot, stepMesh, matStone, stepPos[i], new Vector3(0f, i * 31f, 0f));
                st.transform.localScale = new Vector3(1.15f + (i % 2) * 0.18f, 1f, 0.88f + (i % 3) * 0.10f);
                QMesh.SpawnContactShadow(wallRoot, new Vector3(stepPos[i].x, 0.012f, stepPos[i].z), 0.44f, 0.36f);
            }

            // Photogrammetry Wooden Pond Viewing Deck (ph_pier) projecting cleanly over the near Koi Pond edge!
            // ph_pier bounds: X[-0.5..0.5], Y[0..0.385], Z[-0.5..0.5] -> scale (2.35, 0.98, 2.35) => top deck Y = 0.377m
            QMesh.SpawnModel("KoiViewingPier", wallRoot, "ph_pier",
                PierCenter, new Vector3(0f, 0f, 0f), new Vector3(2.35f, 0.98f, 2.35f),
                new Color(0.95f, 0.88f, 0.78f), Color.black, new Color(0.88f, 0.72f, 0.48f),
                0.08f, 0.56f, 0.26f, 0f, () => QMesh.Box(2.35f, 0.38f, 2.35f));
            QMesh.SpawnContactShadow(wallRoot, new Vector3(PierCenter.x, 0.016f, PierCenter.z), 1.75f, 0.54f);

            // Low cedar transition step onto the pier from the stepping stones
            QMesh.Spawn("PierEntryStep", wallRoot, QMesh.Box(1.50f, 0.18f, 0.36f), matCedarDark, new Vector3(PierCenter.x, 0.09f, PierCenter.z - 1.32f));
            QMesh.SpawnContactShadow(wallRoot, new Vector3(PierCenter.x, 0.014f, PierCenter.z - 1.32f), 0.95f, 0.44f);

            // Carved photogrammetry meditation stool on the pier overlooking the Koi Pond
            Vector3 pierStoolPos = new Vector3(PierCenter.x + 0.68f, 0.377f, PierCenter.z - 0.12f);
            QMesh.SpawnModel("PierMeditationStool", wallRoot, "ph_stool",
                pierStoolPos, new Vector3(0f, -26f, 0f), new Vector3(0.44f, 0.42f, 0.44f),
                new Color(0.94f, 0.88f, 0.78f), Color.black, new Color(0.90f, 0.74f, 0.46f),
                0.08f, 0.48f, 0.26f, 0f, () => QMesh.Cylinder(0.20f, 0.18f, 0.42f, 16));
            QMesh.SpawnContactShadow(wallRoot, pierStoolPos + new Vector3(0f, 0.014f, 0f), 0.34f, 0.48f);
        }

        void BuildLivingKoiPond(Transform parent)
        {
            var pondRoot = new GameObject("LivingKoiPond").transform;
            pondRoot.SetParent(parent, false);

            // 1. Dark sunlit river-pebble pond floor with shimmering GPU underwater caustics beneath the transparent water
            var matPondBed = QMesh.MatPbr("ph_japanese_stone",
                new Color(0.18f, 0.28f, 0.27f), new Color(0.01f, 0.04f, 0.05f), new Color(0.28f, 0.74f, 0.82f),
                0.55f, 1.15f, true, 0.88f);
            QMesh.Spawn("KoiPondBed", pondRoot, QMesh.Box(PondHalfSize * 2f + 0.2f, 0.012f, PondHalfSize * 2f + 0.2f),
                matPondBed, new Vector3(PondCenter.x, 0.006f, PondCenter.z));

            // 2. Real High-Density Animated GPU Gerstner Wave Koi Pond Surface (QuestWater, 28x28)
            var waterGo = QMesh.SpawnWaterPlane("KoiPondWater", pondRoot,
                new Vector3(PondCenter.x, PondWaterY, PondCenter.z),
                PondHalfSize * 2f, PondHalfSize * 2f,
                28, 28,
                new Color(0.02f, 0.15f, 0.22f, 0.60f),
                new Color(0.10f, 0.48f, 0.58f, 0.74f),
                new Color(0.86f, 0.96f, 1.00f, 1.00f),
                waveAmp: 0.025f, waveFreq: 2.2f, waveSpeed: 1.5f, lavaMode: 0f);
            var wmr = waterGo.GetComponent<MeshRenderer>();
            if (wmr != null) _waterMat = wmr.sharedMaterial;

            // 3. Serene Kyoto Garden Waterfall Curtain cascading down far-northeast photogrammetry rockery into the Koi Pond
            Vector3 wfPos = new Vector3(PondCenter.x + 2.85f, 0.82f, PondCenter.z + 3.85f);
            QMesh.SpawnWaterPlane("PondWaterfallCurtain", pondRoot, wfPos,
                1.32f, 1.68f, 12, 14,
                new Color(0.06f, 0.28f, 0.36f, 0.84f),
                new Color(0.24f, 0.68f, 0.78f, 0.88f),
                new Color(0.92f, 0.98f, 1.00f, 1.00f),
                waveAmp: 0.022f, waveFreq: 2.4f, waveSpeed: 2.1f, lavaMode: 2f,
                euler: new Vector3(-76f, -32f, 0f));

            // Stacked photogrammetry ph_boulder rockery behind & flanking the cascading waterfall
            QMesh.SpawnModel("WaterfallBoulderMain", pondRoot, "ph_boulder",
                wfPos + new Vector3(0.45f, -0.82f, 0.75f), new Vector3(0f, 24f, 0f), new Vector3(3.4f, 3.6f, 2.8f),
                new Color(0.84f, 0.90f, 0.84f), Color.black, new Color(0.44f, 0.72f, 0.56f),
                0.04f, 0.74f, 0.26f, 0f, () => QMesh.Sphere(1.2f, 10, 14));
            QMesh.SpawnContactShadow(pondRoot, new Vector3(wfPos.x + 0.45f, 0.016f, wfPos.z + 0.75f), 2.1f, 0.58f);

            QMesh.SpawnModel("WaterfallBoulderL", pondRoot, "ph_boulder",
                wfPos + new Vector3(-0.78f, -0.82f, 0.35f), new Vector3(0f, 118f, 0f), new Vector3(2.2f, 2.5f, 2.1f),
                new Color(0.82f, 0.92f, 0.80f), Color.black, new Color(0.46f, 0.74f, 0.48f),
                0.04f, 0.78f, 0.24f, 0f, () => QMesh.Sphere(0.9f, 10, 14));
            QMesh.SpawnContactShadow(pondRoot, new Vector3(wfPos.x - 0.78f, 0.016f, wfPos.z + 0.35f), 1.45f, 0.54f);

            QMesh.SpawnModel("WaterfallBoulderR", pondRoot, "ph_boulder",
                wfPos + new Vector3(1.18f, -0.82f, -0.15f), new Vector3(0f, 232f, 0f), new Vector3(2.4f, 2.3f, 2.2f),
                new Color(0.88f, 0.90f, 0.86f), Color.black, new Color(0.48f, 0.70f, 0.50f),
                0.04f, 0.78f, 0.24f, 0f, () => QMesh.Sphere(0.9f, 10, 14));
            QMesh.SpawnContactShadow(pondRoot, new Vector3(wfPos.x + 1.18f, 0.016f, wfPos.z - 0.15f), 1.50f, 0.54f);
        }

        void BuildMossRocks(Transform parent, Material matSandRidge, System.Random rng)
        {
            var rockRoot = new GameObject("MossBoulders").transform;
            rockRoot.SetParent(parent, false);

            // Naturalistic Photogrammetry ph_boulder & moss_rock_a Embankment seamlessly hugging the 8.8m x 8.8m Koi Pond
            // (Leaving the near-southwest viewing opening clear for ph_pier!)
            Vector3[] pondShorePoints =
            {
                // South edge (right of pier)
                new Vector3(PondCenter.x + 0.15f, -0.02f, PondCenter.z - 4.42f),
                new Vector3(PondCenter.x + 1.55f, -0.02f, PondCenter.z - 4.46f),
                new Vector3(PondCenter.x + 2.95f, -0.02f, PondCenter.z - 4.38f),
                new Vector3(PondCenter.x + 4.28f, -0.02f, PondCenter.z - 4.22f),
                // South-west corner (left of pier)
                new Vector3(PondCenter.x - 3.05f, -0.02f, PondCenter.z - 4.36f),
                new Vector3(PondCenter.x - 4.32f, -0.02f, PondCenter.z - 4.18f),
                // East edge
                new Vector3(PondCenter.x + 4.46f, -0.02f, PondCenter.z - 2.75f),
                new Vector3(PondCenter.x + 4.44f, -0.02f, PondCenter.z - 1.15f),
                new Vector3(PondCenter.x + 4.48f, -0.02f, PondCenter.z + 0.45f),
                new Vector3(PondCenter.x + 4.42f, -0.02f, PondCenter.z + 2.05f),
                new Vector3(PondCenter.x + 4.35f, -0.02f, PondCenter.z + 3.55f),
                // North edge (framing waterfall)
                new Vector3(PondCenter.x + 1.35f, -0.02f, PondCenter.z + 4.44f),
                new Vector3(PondCenter.x - 0.25f, -0.02f, PondCenter.z + 4.46f),
                new Vector3(PondCenter.x - 1.85f, -0.02f, PondCenter.z + 4.42f),
                new Vector3(PondCenter.x - 3.35f, -0.02f, PondCenter.z + 4.34f),
                new Vector3(PondCenter.x - 4.35f, -0.02f, PondCenter.z + 3.88f),
                // West edge (framing Shishi-odoshi fountain at Z = 4.88)
                new Vector3(PondCenter.x - 4.46f, -0.02f, PondCenter.z + 2.30f),
                new Vector3(PondCenter.x - 4.44f, -0.02f, PondCenter.z + 0.72f),
                new Vector3(PondCenter.x - 4.42f, -0.02f, PondCenter.z - 0.62f),
                new Vector3(PondCenter.x - 4.44f, -0.02f, PondCenter.z - 2.95f)
            };

            for (int i = 0; i < pondShorePoints.Length; i++)
            {
                Vector3 pos = pondShorePoints[i];
                bool usePhBoulder = (i % 2 == 0);
                float yaw = (float)rng.NextDouble() * 360f;
                Color tint = (i % 3 == 0) ? new Color(0.84f, 0.94f, 0.82f) : new Color(0.92f, 0.92f, 0.89f);

                if (usePhBoulder)
                {
                    float sx = 1.65f + (float)rng.NextDouble() * 0.85f;
                    float sy = 1.05f + (float)rng.NextDouble() * 0.65f;
                    float sz = 1.45f + (float)rng.NextDouble() * 0.75f;
                    QMesh.SpawnModel("PondHeroBoulder_" + i, rockRoot, "ph_boulder",
                        pos, new Vector3(0f, yaw, 0f), new Vector3(sx, sy, sz),
                        tint, Color.black, new Color(0.46f, 0.70f, 0.44f), 0.04f, 0.76f, 0.24f, 0f,
                        () => QMesh.Sphere(0.6f, 10, 14));
                    QMesh.SpawnContactShadow(rockRoot, new Vector3(pos.x, 0.015f, pos.z), Mathf.Max(sx, sz) * 0.58f, 0.52f);
                }
                else
                {
                    float sx = 1.75f + (float)rng.NextDouble() * 0.85f;
                    float sy = 0.56f + (float)rng.NextDouble() * 0.36f;
                    float sz = 1.65f + (float)rng.NextDouble() * 0.75f;
                    QMesh.SpawnModel("PondMossRock_" + i, rockRoot, "moss_rock_a",
                        pos, new Vector3(0f, yaw, 0f), new Vector3(sx, sy, sz),
                        tint, Color.black, new Color(0.45f, 0.68f, 0.42f), 0.04f, 0.78f, 0.24f, 0f,
                        () => QMesh.Sphere(0.5f, 10, 14));
                    QMesh.SpawnContactShadow(rockRoot, new Vector3(pos.x, 0.015f, pos.z), Mathf.Max(sx, sz) * 0.48f, 0.48f);
                }
            }

            // Classic Japanese Sanzon-seki (3-boulder Karesansui centerpiece island using real photogrammetry ph_boulder!)
            QMesh.SpawnModel("SanzonMainBoulder", rockRoot, "ph_boulder",
                RockIslandCenter + new Vector3(0f, -0.02f, 0f), new Vector3(0f, 22f, 0f), new Vector3(2.85f, 2.55f, 2.40f),
                new Color(0.88f, 0.94f, 0.86f), Color.black, new Color(0.48f, 0.72f, 0.44f), 0.04f, 0.74f, 0.24f, 0f,
                () => QMesh.Sphere(0.6f, 10, 14));
            QMesh.SpawnContactShadow(rockRoot, RockIslandCenter + new Vector3(0f, 0.016f, 0f), 1.75f, 0.58f);

            QMesh.SpawnModel("SanzonSideBoulderL", rockRoot, "ph_boulder",
                RockIslandCenter + new Vector3(-1.02f, -0.02f, -0.48f), new Vector3(0f, 134f, 0f), new Vector3(1.75f, 1.48f, 1.55f),
                new Color(0.92f, 0.92f, 0.88f), Color.black, new Color(0.55f, 0.68f, 0.48f), 0.04f, 0.78f, 0.22f, 0f,
                () => QMesh.Sphere(0.5f, 10, 14));
            QMesh.SpawnContactShadow(rockRoot, RockIslandCenter + new Vector3(-1.02f, 0.015f, -0.48f), 1.15f, 0.52f);

            QMesh.SpawnModel("SanzonSideBoulderR", rockRoot, "moss_rock_a",
                RockIslandCenter + new Vector3(0.96f, -0.02f, 0.42f), new Vector3(0f, 245f, 0f), new Vector3(1.55f, 0.74f, 1.42f),
                new Color(0.86f, 0.92f, 0.84f), Color.black, new Color(0.48f, 0.68f, 0.44f), 0.04f, 0.80f, 0.22f, 0f,
                () => QMesh.Sphere(0.5f, 10, 14));
            QMesh.SpawnContactShadow(rockRoot, RockIslandCenter + new Vector3(0.96f, 0.015f, 0.42f), 0.92f, 0.48f);

            // Concentric sculpted Karesansui gravel ripple rings around the Sanzon-seki island
            QMesh.Spawn("IslandSandRing1", rockRoot, QMesh.Torus(1.92f, 0.036f, 36, 8), matSandRidge, RockIslandCenter + new Vector3(0f, 0.012f, 0f));
            QMesh.Spawn("IslandSandRing2", rockRoot, QMesh.Torus(2.22f, 0.036f, 40, 8), matSandRidge, RockIslandCenter + new Vector3(0f, 0.012f, 0f));
            QMesh.Spawn("IslandSandRing3", rockRoot, QMesh.Torus(2.52f, 0.036f, 44, 8), matSandRidge, RockIslandCenter + new Vector3(0f, 0.012f, 0f));
        }

        void BuildLanternsDiyasAndShishiOdoshi(Transform parent, Material matStone, Material matBamboo)
        {
            var flameMesh = QMesh.Sphere(0.068f, 8, 12);

            // 1. Four Interactive Real Poly Haven zen_lantern Stone/Brass Lanterns (ALL grounded with Contact Shadows!)
            Vector3[] lanPos =
            {
                new Vector3(-3.45f, 0.42f, -0.05f), // Veranda corner lantern
                new Vector3(-2.35f, 0.00f,  4.25f), // Pond-left lantern
                new Vector3( 7.45f, 0.00f,  8.80f), // Pond-right lantern
                new Vector3(-3.95f, 0.00f,  9.80f)  // Gazebo path lantern
            };
            float[] lanScale = { 0.96f, 1.48f, 1.56f, 1.46f };
            float[] lanYaw = { 25f, 15f, -35f, 42f };

            for (int i = 0; i < lanPos.Length; i++)
            {
                float s = lanScale[i];
                Color baseEm = new Color(0.16f, 0.09f, 0.02f, 1f);
                var go = QMesh.SpawnModel("ZenLantern_" + i, parent, "zen_lantern_hq",
                    lanPos[i], new Vector3(0f, lanYaw[i], 0f), Vector3.one * s,
                    new Color(0.95f, 0.92f, 0.86f), baseEm, new Color(1.0f, 0.82f, 0.46f),
                    0.18f, 0.54f, 0.36f, 0f, () => QMesh.LoadModelMesh("zen_lantern") ?? QMesh.Cylinder(0.24f, 0.18f, 1.0f, 8), uniqueMat: true);
                QMesh.SpawnContactShadow(parent, lanPos[i] + new Vector3(0f, 0.015f, 0f), 0.46f * s, 0.56f);

                var fMat = QMesh.Mat(new Color(1f, 0.86f, 0.46f), new Color(2.6f, 1.54f, 0.42f), Color.yellow, 0f, 0.16f, 1f, 0f, 0f, 2.3f);
                Vector3 flamePos = lanPos[i] + new Vector3(0f, 0.64f * s, 0f);
                var flame = QMesh.Spawn("LanternFlame_" + i, parent, flameMesh, fMat, flamePos);
                float fScale = 0.78f * s;
                flame.transform.localScale = Vector3.one * fScale;

                var mr = go.GetComponent<MeshRenderer>();
                var lamp = new InteractiveLamp
                {
                    Root = go.transform,
                    FlameT = flame.transform,
                    BodyMat = mr != null ? mr.sharedMaterial : null,
                    FlameMat = fMat,
                    LightPos = flamePos,
                    BaseEm = baseEm,
                    BaseFlameScale = fScale,
                    Phase = i * 1.47f,
                    IsLit = true,
                    IsDiya = false
                };
                _lamps.Add(lamp);
            }

            // 2. Six Interactive Photogrammetry Brass Oil Lamps (ph_diya) — Touch or hold hand near any lamp to ignite/toggle!
            // v7.0 Warm Golden Morning Kyoto Temple Sunbeams across Sand Garden & Koi Pond
            QMesh.SpawnGodRay("KyotoSunRay1", parent, new Vector3(-2.6f, 5.4f,  4.8f), new Vector3(22f, 0f, -18f), 2.4f, 12.5f, new Color(1.0f, 0.86f, 0.54f), 0.14f, 0.38f);
            QMesh.SpawnGodRay("KyotoSunRay2", parent, new Vector3( 3.2f, 5.8f,  7.4f), new Vector3(20f, 0f, -16f), 2.8f, 13.5f, new Color(1.0f, 0.84f, 0.50f), 0.13f, 0.34f);
            QMesh.SpawnGodRay("KyotoSunRay3", parent, new Vector3(-1.4f, 5.0f, 10.6f), new Vector3(18f, 0f, -14f), 2.6f, 12.0f, new Color(1.0f, 0.88f, 0.58f), 0.12f, 0.40f);
            QMesh.SpawnGodRay("KyotoSunRay4", parent, new Vector3( 5.8f, 5.6f,  3.2f), new Vector3(24f, 0f, -20f), 2.5f, 12.8f, new Color(1.0f, 0.86f, 0.56f), 0.12f, 0.35f);
            Vector3[] diyaPos =
            {
                new Vector3( 0.62f, TableTopY, -0.66f),                 // Right on the Veranda Tea Table (instant reach-and-light!)
                new Vector3( 1.56f, 0.42f,      0.24f),                 // Veranda front-right entrance diya
                new Vector3(-0.74f, 1.182f,    -3.00f),                 // Rear tea console left diya
                new Vector3( 0.74f, 1.182f,    -3.00f),                 // Rear tea console right diya
                new Vector3(PierCenter.x - 0.94f, 0.377f, PierCenter.z + 0.92f), // Wooden pond pier left brass diya
                new Vector3(PierCenter.x + 0.94f, 0.377f, PierCenter.z + 0.92f)  // Wooden pond pier right brass diya
            };
            float[] diyaScale = { 0.30f, 0.56f, 0.38f, 0.38f, 0.52f, 0.52f };
            bool[] diyaStartLit = { true, false, true, true, true, false }; // 2 unlit invitations ready to ignite + all 10 toggleable!

            for (int i = 0; i < diyaPos.Length; i++)
            {
                float s = diyaScale[i];
                bool startLit = diyaStartLit[i];
                Color baseEm = new Color(0.24f, 0.14f, 0.03f, 1f);
                var go = QMesh.SpawnModel("BrassDiya_" + i, parent, "ph_diya",
                    diyaPos[i], new Vector3(0f, i * 48f, 0f), Vector3.one * s,
                    new Color(1.0f, 0.92f, 0.72f), startLit ? baseEm : new Color(0.06f, 0.04f, 0.01f, 1f),
                    new Color(1.0f, 0.84f, 0.42f),
                    0.76f, 0.28f, 0.48f, 0f, () => QMesh.Cylinder(0.14f, 0.08f, 0.95f, 12), uniqueMat: true);
                QMesh.SpawnContactShadow(parent, diyaPos[i] + new Vector3(0f, 0.012f, 0f), 0.30f * s + 0.07f, 0.48f);

                var fMat = QMesh.Mat(new Color(1f, 0.90f, 0.52f), new Color(2.9f, 1.72f, 0.44f), Color.yellow, 0f, 0.14f, 1.0f, 0f, 0f, 2.8f);
                Vector3 flamePos = diyaPos[i] + new Vector3(0f, 0.96f * s + 0.03f, 0f);
                var flame = QMesh.Spawn("DiyaFlame_" + i, parent, flameMesh, fMat, flamePos);
                float fScale = 0.44f * s + 0.22f;
                flame.transform.localScale = new Vector3(fScale * 0.75f, fScale * 1.25f, fScale * 0.75f);
                flame.SetActive(startLit);

                var mr = go.GetComponent<MeshRenderer>();
                var lamp = new InteractiveLamp
                {
                    Root = go.transform,
                    FlameT = flame.transform,
                    BodyMat = mr != null ? mr.sharedMaterial : null,
                    FlameMat = fMat,
                    LightPos = flamePos,
                    BaseEm = baseEm,
                    BaseFlameScale = fScale,
                    Phase = 3.1f + i * 1.23f,
                    IsLit = startLit,
                    IsDiya = true
                };
                _lamps.Add(lamp);
                if (startLit && _activeLight3Lamp == null) _activeLight3Lamp = lamp;
            }
            if (_activeLight3Lamp == null && _lamps.Count > 0) _activeLight3Lamp = _lamps[0];

            // 3. Working Animated Bamboo Shishi-odoshi (Kyoto Deer-Scarer Fountain) beside southwest pond bank
            BuildShishiOdoshi(parent, matStone, matBamboo);
        }

        void BuildShishiOdoshi(Transform parent, Material matStone, Material matBamboo)
        {
            var shishi = new GameObject("ShishiOdoshiFountain").transform;
            shishi.SetParent(parent, false);
            shishi.localPosition = ShishiPos;
            shishi.localEulerAngles = new Vector3(0f, -18f, 0f); // +X aims cleanly over the Koi Pond edge!
            _shishiRoot = shishi;

            var matBambooAged = QMesh.Mat(new Color(0.56f, 0.48f, 0.26f), Color.black, new Color(0.84f, 0.76f, 0.46f), 0.06f, 0.44f, 0.28f);
            var matBambooDark = QMesh.Mat(new Color(0.18f, 0.34f, 0.14f), Color.black, new Color(0.42f, 0.64f, 0.28f), 0.05f, 0.50f, 0.24f);
            var matWaterGlint = QMesh.Mat(new Color(0.22f, 0.76f, 0.86f), new Color(0.14f, 0.46f, 0.56f), Color.white, 0.4f, 0.12f, 0.85f);

            // Stone catch basin & dark river striker stone under the bamboo tail
            QMesh.Spawn("FountainBasin", shishi, QMesh.Cylinder(0.38f, 0.42f, 0.22f, 18), matStone, new Vector3(-0.08f, 0.11f, 0f));
            QMesh.SpawnContactShadow(shishi, new Vector3(-0.08f, 0.014f, 0f), 0.62f, 0.56f);

            QMesh.Spawn("ShishiStrikeStone", shishi, QMesh.Cylinder(0.13f, 0.11f, 0.28f, 12), matStone, new Vector3(-0.36f, 0.16f, 0f));
            QMesh.SpawnContactShadow(shishi, new Vector3(-0.36f, 0.015f, 0f), 0.26f, 0.50f);
            var strikePt = new GameObject("ShishiStrikePoint").transform;
            strikePt.SetParent(shishi, false);
            strikePt.localPosition = new Vector3(-0.36f, 0.30f, 0f);
            _shishiStrikePoint = strikePt;

            // Twin forked bamboo support posts & horizontal hinge axle
            QMesh.Spawn("FountainPostL", shishi, QMesh.Cylinder(0.036f, 0.032f, 0.56f, 10), matBamboo, new Vector3(0f, 0.28f, -0.15f));
            QMesh.Spawn("FountainPostR", shishi, QMesh.Cylinder(0.036f, 0.032f, 0.56f, 10), matBamboo, new Vector3(0f, 0.28f,  0.15f));
            QMesh.Spawn("FountainAxle",  shishi, QMesh.Cylinder(0.016f, 0.016f, 0.36f, 10), matBambooDark, new Vector3(0f, 0.48f, 0f), new Vector3(90f, 0f, 0f));

            // Rear bamboo water-supply standpipe & overhanging delivery spout
            QMesh.Spawn("SpoutRiser", shishi, QMesh.Cylinder(0.044f, 0.040f, 0.94f, 12), matBambooDark, new Vector3(-0.52f, 0.47f, 0f));
            QMesh.Spawn("SpoutPipe",  shishi, QMesh.Cylinder(0.030f, 0.026f, 0.88f, 12), matBamboo, new Vector3(-0.08f, 0.87f, 0f), new Vector3(0f, 0f, 84f));
            QMesh.SpawnContactShadow(shishi, new Vector3(-0.52f, 0.015f, 0f), 0.24f, 0.46f);

            // Real Animated GPU Pouring Water Stream (crossed QuestWater waterfall ribbons lavaMode=2 for 360-deg VR volume)
            var streamRoot = new GameObject("ShishiWaterStreamRoot").transform;
            streamRoot.SetParent(shishi, false);
            streamRoot.localPosition = new Vector3(0.34f, 0.66f, 0f);
            QMesh.SpawnWaterPlane("ShishiWaterStreamA", streamRoot, Vector3.zero,
                0.056f, 0.34f, 6, 10,
                new Color(0.18f, 0.62f, 0.74f, 0.85f),
                new Color(0.48f, 0.88f, 0.96f, 0.92f),
                new Color(0.95f, 0.99f, 1.00f, 1.00f),
                waveAmp: 0.008f, waveFreq: 6.5f, waveSpeed: 4.2f, lavaMode: 2f,
                euler: new Vector3(-90f, 0f, 0f));
            QMesh.SpawnWaterPlane("ShishiWaterStreamB", streamRoot, Vector3.zero,
                0.056f, 0.34f, 6, 10,
                new Color(0.18f, 0.62f, 0.74f, 0.85f),
                new Color(0.48f, 0.88f, 0.96f, 0.92f),
                new Color(0.95f, 0.99f, 1.00f, 1.00f),
                waveAmp: 0.008f, waveFreq: 6.5f, waveSpeed: 4.2f, lavaMode: 2f,
                euler: new Vector3(-90f, 90f, 0f));
            _shishiStreamT = streamRoot;

            // Hinged Bamboo Tipper Tube (+X = beveled water-catching mouth, -X = weighted tail)
            var pivot = new GameObject("ShishiOdoshiPivot").transform;
            pivot.SetParent(shishi, false);
            pivot.localPosition = new Vector3(0f, 0.48f, 0f);
            pivot.localEulerAngles = new Vector3(0f, 0f, 20f);
            _bambooTipper = pivot;

            QMesh.Spawn("BambooTubeBody", pivot, QMesh.Cylinder(0.056f, 0.050f, 0.88f, 14), matBambooAged, new Vector3(0.04f, 0f, 0f), new Vector3(0f, 0f, 90f));
            QMesh.Spawn("BambooNodeCenter", pivot, QMesh.Torus(0.056f, 0.008f, 14, 6), matBambooDark, new Vector3(0.02f, 0f, 0f), new Vector3(0f, 0f, 90f));
            QMesh.Spawn("BambooNodeTail",   pivot, QMesh.Torus(0.058f, 0.008f, 14, 6), matBambooDark, new Vector3(-0.34f, 0f, 0f), new Vector3(0f, 0f, 90f));
            QMesh.Spawn("BambooMouthWater", pivot, QMesh.Cylinder(0.042f, 0.042f, 0.03f, 12), matWaterGlint, new Vector3(0.46f, 0f, 0f), new Vector3(0f, 0f, 90f));

            var mouthPt = new GameObject("ShishiMouthPoint").transform;
            mouthPt.SetParent(pivot, false);
            mouthPt.localPosition = new Vector3(0.48f, 0f, 0f);
            _shishiMouthPoint = mouthPt;
        }

        void BuildSanctuaryLandscape(Transform parent, System.Random rng)
        {
            var landRoot = new GameObject("SanctuaryLandscape").transform;
            landRoot.SetParent(parent, false);

            // 1. Real Sculpted zen_gazebo overlooking the pond & sand courtyard + grounded contact shadow + hanging ph_chandelier
            QMesh.SpawnModel("ZenGazebo", landRoot, "zen_gazebo",
                new Vector3(-6.4f, 0f, 12.2f), new Vector3(0f, 34f, 0f), new Vector3(4.6f, 4.3f, 4.6f),
                new Color(0.95f, 0.90f, 0.84f), Color.black, new Color(0.88f, 0.72f, 0.48f), 0.08f, 0.58f, 0.26f, 0f,
                () => QMesh.Box(3.5f, 3.2f, 3.5f));
            QMesh.SpawnContactShadow(landRoot, new Vector3(-6.4f, 0.016f, 12.2f), 2.85f, 0.60f);
            QMesh.SpawnModel("GazeboChandelier", landRoot, "ph_chandelier",
                new Vector3(-6.4f, 2.75f, 12.2f), new Vector3(0f, 22f, 0f), Vector3.one * 0.82f,
                new Color(1.0f, 0.92f, 0.78f), new Color(0.48f, 0.30f, 0.08f), new Color(1.0f, 0.84f, 0.46f),
                0.55f, 0.32f, 0.55f, 0f, () => QMesh.Sphere(0.30f, 10, 14));

            // 2. Two Real Sculpted wood_bench garden viewing benches (grounded with contact shadows!)
            QMesh.SpawnModel("WoodBench_Left", landRoot, "wood_bench",
                new Vector3(-2.95f, 0f, 2.45f), new Vector3(0f, 26f, 0f), new Vector3(1.55f, 1.15f, 1.35f),
                new Color(0.94f, 0.86f, 0.76f), Color.black, new Color(0.82f, 0.66f, 0.44f), 0.06f, 0.56f, 0.24f, 0f,
                () => QMesh.Box(1.4f, 0.5f, 0.45f));
            QMesh.SpawnContactShadow(landRoot, new Vector3(-2.95f, 0.015f, 2.45f), 0.98f, 0.50f);

            QMesh.SpawnModel("WoodBench_Right", landRoot, "wood_bench",
                new Vector3(8.15f, 0f, 3.85f), new Vector3(0f, -44f, 0f), new Vector3(1.55f, 1.15f, 1.35f),
                new Color(0.94f, 0.86f, 0.76f), Color.black, new Color(0.82f, 0.66f, 0.44f), 0.06f, 0.56f, 0.24f, 0f,
                () => QMesh.Box(1.4f, 0.5f, 0.45f));
            QMesh.SpawnContactShadow(landRoot, new Vector3(8.15f, 0.015f, 3.85f), 0.98f, 0.50f);

            // 3. Wind-Swaying Kyoto Crimson Maples & Sakura Trees (autumn_tree via SpawnLivingModel animMode: 1!)
            Vector3[] treePos =
            {
                new Vector3(-6.8f, 0f,  4.8f),
                new Vector3( 8.8f, 0f,  4.6f),
                new Vector3(-8.4f, 0f, 16.5f),
                new Vector3( 8.2f, 0f, 15.2f),
                new Vector3( 1.2f, 0f, 19.6f),
                new Vector3(-3.2f, 0f, 21.0f)
            };
            float[] treeScale = { 5.6f, 5.8f, 6.4f, 6.2f, 6.6f, 5.9f };
            Color[] treeTints =
            {
                new Color(1.00f, 0.76f, 0.84f), // Sakura blossom pink
                new Color(1.00f, 0.84f, 0.72f), // Golden autumn maple
                new Color(1.00f, 0.74f, 0.58f), // Warm amber momiji
                new Color(1.00f, 0.78f, 0.86f), // Sakura blossom pink
                new Color(0.98f, 0.66f, 0.56f), // Deep Kyoto crimson maple
                new Color(1.00f, 0.80f, 0.88f)  // Soft sakura pink
            };
            for (int i = 0; i < treePos.Length; i++)
            {
                float sc = treeScale[i];
                QMesh.SpawnLivingModel("KyotoTree_" + i, landRoot, "autumn_tree",
                    treePos[i], new Vector3(0f, i * 64f + 18f, 0f), new Vector3(sc * 1.12f, sc, sc * 1.12f),
                    animMode: 1, animAmp: 0.072f, animSpeed: 1.55f + (i % 3) * 0.22f, animFreq: 3.6f,
                    tint: treeTints[i], em: new Color(0.06f, 0.02f, 0.02f), rim: new Color(1.0f, 0.86f, 0.78f),
                    metal: 0.02f, rough: 0.72f, rimStr: 0.34f, caust: 0f,
                    addContactShadow: true, shadowRadius: 2.35f,
                    fallbackMesh: () => QMesh.Sphere(2.0f, 10, 14));
            }

            // 4. Seven Wind-Swaying Photogrammetry Kyoto Mountain Firs (ph_fir_tree via SpawnLivingModel animMode: 1!)
            Vector3[] firPos =
            {
                new Vector3(-9.8f, 0f, 10.6f),
                new Vector3(-9.2f, 0f, 20.6f),
                new Vector3(-0.8f, 0f, 22.8f),
                new Vector3( 5.8f, 0f, 21.6f),
                new Vector3( 9.9f, 0f, 12.6f),
                new Vector3(10.2f, 0f,  7.4f),
                new Vector3( 8.6f, 0f, 19.4f)
            };
            float[] firScale = { 6.8f, 7.6f, 8.2f, 7.4f, 7.1f, 6.4f, 7.9f };
            for (int i = 0; i < firPos.Length; i++)
            {
                float fs = firScale[i];
                QMesh.SpawnLivingModel("KyotoFir_" + i, landRoot, "ph_fir_tree",
                    firPos[i], new Vector3(0f, i * 53f + 9f, 0f), new Vector3(fs * 0.95f, fs, fs * 0.95f),
                    animMode: 1, animAmp: 0.062f, animSpeed: 1.38f + (i % 3) * 0.18f, animFreq: 3.1f,
                    tint: new Color(0.84f, 0.94f, 0.84f), em: Color.black, rim: new Color(0.56f, 0.78f, 0.56f),
                    metal: 0.02f, rough: 0.76f, rimStr: 0.26f, caust: 0f,
                    addContactShadow: true, shadowRadius: 2.55f,
                    fallbackMesh: () => QMesh.Cylinder(0.4f, 0.08f, 6.0f, 8));
            }

            // 5. Wind-Swaying Arashiyama Bamboo Grove (8 bamboo_clump + 10 bamboo_stalk via SpawnLivingModel animMode: 1!)
            Vector3[] clumpPos =
            {
                new Vector3(-10.8f, 0f,  2.8f),
                new Vector3(-11.2f, 0f,  7.6f),
                new Vector3(-10.6f, 0f, 13.8f),
                new Vector3(-10.4f, 0f, 20.4f),
                new Vector3( 10.6f, 0f,  2.6f),
                new Vector3( 11.1f, 0f,  9.8f),
                new Vector3( 10.4f, 0f, 18.2f),
                new Vector3(  4.2f, 0f, 22.4f)
            };
            for (int i = 0; i < clumpPos.Length; i++)
            {
                float h = 4.8f + (i % 3) * 0.75f;
                float w = 3.8f + (i % 2) * 0.8f;
                QMesh.SpawnLivingModel("BambooClump_" + i, landRoot, "bamboo_clump",
                    clumpPos[i], new Vector3(0f, i * 47f, 0f), new Vector3(w, h, w),
                    animMode: 1, animAmp: 0.105f, animSpeed: 2.05f + (i % 3) * 0.25f, animFreq: 4.5f,
                    tint: new Color(0.84f, 0.96f, 0.78f), em: Color.black, rim: new Color(0.56f, 0.82f, 0.42f),
                    metal: 0.04f, rough: 0.52f, rimStr: 0.28f, caust: 0f,
                    addContactShadow: true, shadowRadius: 1.45f,
                    fallbackMesh: () => QMesh.Cylinder(0.18f, 0.14f, 4.5f, 8));
            }

            Vector3[] stalkPos =
            {
                new Vector3(-9.4f, 0f,  1.2f),
                new Vector3(-9.8f, 0f,  5.6f),
                new Vector3(-2.45f, 0f, 5.25f), // Graceful bamboo framing Shishi-odoshi fountain
                new Vector3(-9.6f, 0f, 10.5f),
                new Vector3(-7.4f, 0f, 22.0f),
                new Vector3(-1.4f, 0f, 22.6f),
                new Vector3( 3.2f, 0f, 22.8f),
                new Vector3( 9.5f, 0f,  1.5f),
                new Vector3( 9.8f, 0f,  6.8f),
                new Vector3( 9.6f, 0f, 13.4f)
            };
            for (int i = 0; i < stalkPos.Length; i++)
            {
                float h = (i == 2) ? 3.2f : (4.4f + (i % 4) * 0.65f);
                float xz = (i == 2) ? 1.55f : (2.15f + (i % 3) * 0.35f);
                QMesh.SpawnLivingModel("BambooStalk_" + i, landRoot, "bamboo_stalk",
                    stalkPos[i], new Vector3(0f, i * 39f + 12f, 0f), new Vector3(xz, h, xz),
                    animMode: 1, animAmp: 0.125f, animSpeed: 2.25f + (i % 4) * 0.20f, animFreq: 4.8f,
                    tint: new Color(0.86f, 0.96f, 0.78f), em: Color.black, rim: new Color(0.58f, 0.84f, 0.42f),
                    metal: 0.05f, rough: 0.48f, rimStr: 0.28f, caust: 0f,
                    addContactShadow: true, shadowRadius: 0.78f,
                    fallbackMesh: () => QMesh.Cylinder(0.08f, 0.06f, 4.2f, 8));
            }

            // 6. Eighteen Wind-Swept Photogrammetry Woodland Ferns (ph_fern via SpawnLivingModel animMode: 1!)
            // Note: ph_fern.obj local Y spans [0..0.212], so animAmp=0.90 yields natural visible frond flutter!
            Vector3[] fernPos =
            {
                new Vector3(-2.15f, 0f,  4.65f), // Flanking Shishi-odoshi
                new Vector3(-1.82f, 0f,  5.58f),
                new Vector3(-0.32f, 0f,  2.12f), // Flanking wooden pier approach
                new Vector3( 2.75f, 0f,  1.88f),
                new Vector3( 4.45f, 0f,  1.92f),
                new Vector3( 7.45f, 0f,  2.65f), // Pond east bank ferns
                new Vector3( 7.55f, 0f,  5.45f),
                new Vector3( 7.48f, 0f,  8.10f),
                new Vector3( 6.65f, 0f, 11.15f), // Waterfall rockery lush ferns
                new Vector3( 4.15f, 0f, 11.20f),
                new Vector3( 1.25f, 0f, 11.05f),
                new Vector3(-1.35f, 0f, 10.85f),
                new Vector3(-4.15f, 0f,  9.25f), // Gazebo & lantern ferns
                new Vector3(-4.95f, 0f, 11.20f),
                new Vector3(-7.65f, 0f, 10.65f),
                new Vector3(-5.95f, 0f,  5.25f), // Framing Sanzon-seki & sakura
                new Vector3(-3.35f, 0f,  2.05f), // Beside left viewing bench
                new Vector3( 7.95f, 0f,  4.55f)  // Beside right viewing bench
            };
            for (int i = 0; i < fernPos.Length; i++)
            {
                float fs = 1.25f + (i % 4) * 0.24f;
                QMesh.SpawnLivingModel("KyotoFern_" + i, landRoot, "ph_fern",
                    fernPos[i], new Vector3(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(fs, fs * 1.45f, fs),
                    animMode: 1, animAmp: 0.92f, animSpeed: 2.55f + (i % 3) * 0.35f, animFreq: 7.8f,
                    tint: new Color(0.80f, 0.96f, 0.76f), em: Color.black, rim: new Color(0.54f, 0.84f, 0.44f),
                    metal: 0.02f, rough: 0.62f, rimStr: 0.26f, caust: 0f,
                    addContactShadow: true, shadowRadius: 0.62f * (fs * 0.75f),
                    fallbackMesh: () => QMesh.Box(0.6f, 0.3f, 0.6f));
            }

            // 7. Continuous GPU Falling Pink Sakura Cherry-Blossom Petals & Warm Dusk Golden Atmosphere (QMesh.SpawnAmbientParticles)
            QMesh.SpawnAmbientParticles("SakuraBlossomPetals", landRoot,
                new Vector3(0f, 3.6f, 6.8f), new Vector3(21f, 4.8f, 19f),
                new Color(1.0f, 0.74f, 0.86f, 0.92f),
                maxCount: 150, size: 0.072f, riseSpeed: -0.34f, driftSpeed: 0.58f, life: 7.8f);

            QMesh.SpawnAmbientParticles("KyotoGoldenMotes", landRoot,
                new Vector3(1.2f, 1.8f, 6.2f), new Vector3(16f, 2.8f, 14f),
                new Color(1.0f, 0.88f, 0.50f, 0.58f),
                maxCount: 72, size: 0.042f, riseSpeed: 0.14f, driftSpeed: 0.28f, life: 6.5f);
        }

        void BuildControlPlaque(Transform parent, Material matCedar, Material matCedarDark)
        {
            var plaqueRoot = new GameObject("ZenControlPlaque").transform;
            plaqueRoot.SetParent(parent, false);
            plaqueRoot.localPosition = PlaquePos;
            plaqueRoot.localEulerAngles = PlaqueEuler;

            var matTrim = QMesh.Mat(new Color(0.28f, 0.18f, 0.08f), new Color(0.42f, 0.28f, 0.08f), new Color(0.96f, 0.78f, 0.38f), 0.65f, 0.28f, 0.65f);

            // Grounded Left Veranda Cedar Support Post spanning cleanly from veranda deck into pavilion roof
            QMesh.Spawn("LeftVerandaPost", plaqueRoot, QMesh.Box(0.14f, 2.66f, 0.14f), matCedar, new Vector3(0f, 0.35f, 0.115f));
            QMesh.Spawn("MountBracketTop", plaqueRoot, QMesh.Box(0.32f, 0.036f, 0.08f), matTrim, new Vector3(0f, 0.26f, 0.062f));
            QMesh.Spawn("MountBracketBot", plaqueRoot, QMesh.Box(0.32f, 0.036f, 0.08f), matTrim, new Vector3(0f, -0.26f, 0.062f));

            // Translucent QuestHoloGlass Zen Control Backing inside carved Hinoki Cedar Brass Temple Frame
            QMesh.Spawn("PlaqueGlass", plaqueRoot, QMesh.Quad(0.70f, 0.74f), QMesh.HoloGlassMat(new Color(0.96f, 0.76f, 0.34f, 1f), 0.82f, 1.2f), new Vector3(0f, 0.015f, 0.022f));
            QMesh.Spawn("FrameTop", plaqueRoot, QMesh.Box(0.74f, 0.024f, 0.042f), matTrim, new Vector3(0f,  0.395f, 0.028f));
            QMesh.Spawn("FrameBot", plaqueRoot, QMesh.Box(0.74f, 0.024f, 0.042f), matTrim, new Vector3(0f, -0.365f, 0.028f));
            QMesh.Spawn("FrameL",   plaqueRoot, QMesh.Box(0.024f, 0.78f, 0.042f), matCedarDark, new Vector3(-0.36f, 0.015f, 0.028f));
            QMesh.Spawn("FrameR",   plaqueRoot, QMesh.Box(0.024f, 0.78f, 0.042f), matCedarDark, new Vector3( 0.36f, 0.015f, 0.028f));

            QMesh.Label("PlaqueTitle", plaqueRoot, new Vector3(0f, 0.318f, -0.002f), Vector3.zero,
                38, 0.0088f, new Color(0.98f, 0.87f, 0.58f), "KYOTO SANCTUARY v6.0");

            // 8 Laser & Fingertip-Poke DockButtons cleanly spaced
            const float bw = 0.270f;
            const float bh = 0.082f;
            const float colX = 0.155f;
            const float row0 =  0.215f;
            const float row1 =  0.072f;
            const float row2 = -0.071f;
            const float row3 = -0.214f;

            _btnSky = AddDockButton(plaqueRoot, new Vector3(-colX, row0, 0f), bw, bh, "TIME: SUNSET",
                new Color(0.98f, 0.72f, 0.28f), CycleTimeOfDay);
            if (_btnSky != null && _btnSky.Label != null)
                _btnSky.Label.transform.localScale = Vector3.one * 0.0082f;

            _btnBreath = AddDockButton(plaqueRoot, new Vector3(colX, row0, 0f), bw, bh, "BREATH: 3 MIN",
                new Color(0.46f, 0.94f, 0.76f), CycleBreathTimer);
            if (_btnBreath != null && _btnBreath.Label != null)
                _btnBreath.Label.transform.localScale = Vector3.one * 0.0080f;

            _btnFeed = AddDockButton(plaqueRoot, new Vector3(-colX, row1, 0f), bw, bh, "FEED KOI",
                new Color(1.0f, 0.56f, 0.72f), () => TossKoiPellet(false));

            _btnClear = AddDockButton(plaqueRoot, new Vector3(colX, row1, 0f), bw, bh, "CLEAR SAND",
                new Color(0.90f, 0.84f, 0.66f), ClearSandTrails);

            _btnReset = AddDockButton(plaqueRoot, new Vector3(-colX, row2, 0f), bw, bh, "RESET STONES",
                new Color(0.42f, 0.86f, 0.68f), ResetRiverStones);

            _btnBell = AddDockButton(plaqueRoot, new Vector3(colX, row2, 0f), bw, bh, "CHIME BELL",
                new Color(0.96f, 0.80f, 0.34f), () => StrikeTempleBell(false, 1.0f));

            _btnMusic = AddDockButton(plaqueRoot, new Vector3(-colX, row3, 0f), bw, bh, "MUSIC: ON",
                new Color(0.95f, 0.78f, 0.34f), ToggleMusic);

            _btnTurn = AddDockButton(plaqueRoot, new Vector3(colX, row3, 0f), bw, bh, "TURN: SMOOTH",
                new Color(0.36f, 0.84f, 0.96f), ToggleTurnMode);
            if (_btnTurn != null && _btnTurn.Label != null)
                _btnTurn.Label.transform.localScale = Vector3.one * 0.0082f;
        }

        void BuildMatchaTeaSet(Transform parent, System.Random rng)
        {
            var teaRoot = new GameObject("MatchaTeaSet").transform;
            teaRoot.SetParent(parent, false);
            teaRoot.localPosition = new Vector3(-0.54f, TableTopY, -0.35f);

            var matTray = QMesh.Mat(new Color(0.16f, 0.10f, 0.07f), Color.black, new Color(0.55f, 0.38f, 0.24f), 0.14f, 0.36f, 0.30f);
            var matCup = QMesh.Mat(new Color(0.24f, 0.21f, 0.19f), new Color(0.03f, 0.02f, 0.02f), new Color(0.76f, 0.72f, 0.64f), 0.12f, 0.32f, 0.42f);
            var matMatcha = QMesh.Mat(new Color(0.26f, 0.56f, 0.20f), new Color(0.08f, 0.20f, 0.05f), new Color(0.68f, 0.92f, 0.46f), 0.08f, 0.22f, 0.48f);
            var matTwig = QMesh.Mat(new Color(0.28f, 0.17f, 0.12f), Color.black, new Color(0.50f, 0.36f, 0.24f), 0.02f, 0.80f, 0.16f);
            var matBlossom = QMesh.Mat(new Color(1.0f, 0.72f, 0.82f), new Color(0.28f, 0.10f, 0.16f), Color.white, 0f, 0.55f, 0.48f);

            // Lacquered bamboo tea tray resting cleanly on left side of carved tea table
            QMesh.Spawn("TeaTray", teaRoot, QMesh.Box(0.32f, 0.012f, 0.46f), matTray, new Vector3(0f, 0.006f, 0f));
            QMesh.Spawn("TrayRimL", teaRoot, QMesh.Box(0.012f, 0.020f, 0.46f), matTray, new Vector3(-0.155f, 0.010f, 0f));
            QMesh.Spawn("TrayRimR", teaRoot, QMesh.Box(0.012f, 0.020f, 0.46f), matTray, new Vector3( 0.155f, 0.010f, 0f));

            // Real Poly Haven Ceramic tea_vase with delicate Kyoto Ikebana cherry blossom sprig
            QMesh.SpawnModel("TeaTableVase", teaRoot, "tea_vase",
                new Vector3(-0.02f, 0.012f, -0.10f), new Vector3(0f, 18f, 0f), new Vector3(0.25f, 0.27f, 0.25f),
                new Color(0.96f, 0.94f, 0.90f), Color.black, new Color(0.86f, 0.82f, 0.72f), 0.16f, 0.26f, 0.42f, 0f,
                () => QMesh.Cylinder(0.05f, 0.035f, 0.24f, 16));
            QMesh.Spawn("IkebanaTwig", teaRoot, QMesh.Cylinder(0.004f, 0.003f, 0.20f, 8), matTwig,
                new Vector3(-0.015f, 0.30f, -0.10f), new Vector3(14f, 0f, -18f));
            QMesh.Spawn("IkebanaBloom1", teaRoot, QMesh.Sphere(0.022f, 8, 12), matBlossom, new Vector3(0.018f, 0.37f, -0.075f));
            QMesh.Spawn("IkebanaBloom2", teaRoot, QMesh.Sphere(0.017f, 8, 12), matBlossom, new Vector3(-0.006f, 0.33f, -0.115f));

            // Steaming Ceramic Yunomi Matcha Tea Cup
            var cupRoot = new GameObject("MatchaTeaCup").transform;
            cupRoot.SetParent(teaRoot, false);
            cupRoot.localPosition = new Vector3(0.028f, 0.012f, 0.125f);
            QMesh.Spawn("CupFoot", cupRoot, QMesh.Cylinder(0.026f, 0.030f, 0.012f, 16), matCup, new Vector3(0f, 0.006f, 0f));
            QMesh.Spawn("CupBody", cupRoot, QMesh.Cylinder(0.030f, 0.043f, 0.074f, 18), matCup, new Vector3(0f, 0.044f, 0f));
            QMesh.Spawn("CupRim", cupRoot, QMesh.Torus(0.042f, 0.0038f, 18, 6), matCup, new Vector3(0f, 0.080f, 0f));
            QMesh.Spawn("MatchaTea", cupRoot, QMesh.Cylinder(0.037f, 0.037f, 0.006f, 16), matMatcha, new Vector3(0f, 0.068f, 0f));

            // 14 Gently Rising Translucent Steam Wisps curling from the Matcha Cup
            Vector3 cupSteamOrigin = cupRoot.position + new Vector3(0f, 0.078f, 0f);
            var wispMesh = QMesh.Quad(0.062f, 0.062f);

            for (int i = 0; i < 14; i++)
            {
                var wm = QMesh.GlowMat(new Color(0.92f, 0.97f, 0.94f, 0.22f));
                var go = QMesh.Spawn("TeaSteam_" + i, parent, wispMesh, wm, cupSteamOrigin);
                float life = 2.4f + (float)rng.NextDouble() * 1.4f;
                _steamWisps.Add(new SteamWisp
                {
                    T = go.transform,
                    Mat = wm,
                    Origin = cupSteamOrigin,
                    Age = (float)rng.NextDouble() * life,
                    Life = life,
                    Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                    DriftX = (float)(rng.NextDouble() * 0.055 - 0.0275),
                    DriftZ = (float)(rng.NextDouble() * 0.055 - 0.0275),
                    RiseSpeed = 0.10f + (float)rng.NextDouble() * 0.045f,
                    BaseScale = 0.62f + (float)rng.NextDouble() * 0.44f
                });
            }
        }

        void BuildSingingBowl(Transform parent)
        {
            var bowlRoot = new GameObject("TibetanSingingBowl").transform;
            bowlRoot.SetParent(parent, false);
            bowlRoot.localPosition = BowlPos;

            var matCushion = QMesh.Mat(new Color(0.46f, 0.10f, 0.12f), new Color(0.05f, 0.01f, 0.01f), new Color(0.86f, 0.38f, 0.26f), 0.02f, 0.80f, 0.24f);
            var matCushionGold = QMesh.Mat(new Color(0.88f, 0.68f, 0.26f), new Color(0.14f, 0.09f, 0.02f), Color.white, 0.72f, 0.28f, 0.50f);

            // Photogrammetry carved ph_stool meditation stand from veranda deck (Y=0.42) up to strike height (Y=0.74)
            QMesh.SpawnModel("BowlCarvedStand", bowlRoot, "ph_stool",
                new Vector3(0f, -0.345f, 0f), new Vector3(0f, 18f, 0f), new Vector3(0.46f, 0.325f, 0.46f),
                new Color(0.92f, 0.84f, 0.72f), Color.black, new Color(0.90f, 0.72f, 0.44f),
                0.10f, 0.46f, 0.28f, 0f, () => QMesh.Cylinder(0.20f, 0.18f, 0.32f, 16));
            QMesh.SpawnContactShadow(parent, new Vector3(BowlPos.x, 0.436f, BowlPos.z), 0.38f, 0.52f);

            // Crimson silk meditation cushion with gold brocade trim
            QMesh.Spawn("BowlCushion", bowlRoot, QMesh.Cylinder(0.155f, 0.145f, 0.034f, 22), matCushion, new Vector3(0f, -0.008f, 0f));
            QMesh.Spawn("BowlCushionTrim", bowlRoot, QMesh.Torus(0.150f, 0.007f, 24, 6), matCushionGold, new Vector3(0f, 0.004f, 0f));

            // Real Poly Haven hammered brass singing_pot seated cleanly atop the cushion
            var potGo = QMesh.SpawnModel("SingingPotBrass", bowlRoot, "singing_pot",
                new Vector3(0f, 0.006f, 0f), Vector3.zero, new Vector3(0.30f, 0.24f, 0.30f),
                new Color(1.00f, 0.88f, 0.56f), BowlBaseEm, new Color(1.00f, 0.90f, 0.52f),
                0.86f, 0.22f, 0.65f, 0f,
                () => QMesh.Cylinder(0.10f, 0.15f, 0.20f, 24), true);
            var mr = potGo.GetComponent<MeshRenderer>();
            if (mr != null) _bowlMat = mr.sharedMaterial;

            // Pooled Expanding Acoustic Shimmer Rings (shared between Tibetan Singing Bowl & Bronze Temple Bell)
            var shimmerMesh = QMesh.Torus(1.0f, 0.020f, 40, 8);
            for (int i = 0; i < MaxShimmerRings; i++)
            {
                var sm = QMesh.Mat(new Color(1.0f, 0.86f, 0.38f), ShimmerGoldEm, new Color(1.0f, 0.96f, 0.76f), 0.75f, 0.16f, 1.15f, 0f, 0f, 3.2f);
                var ringGo = QMesh.Spawn("AcousticShimmer_" + i, parent, shimmerMesh, sm, BowlPos + new Vector3(0f, 0.14f, 0f));
                ringGo.SetActive(false);
                _shimmerRings.Add(new ShimmerRing
                {
                    T = ringGo.transform,
                    Mat = sm,
                    StartPos = BowlPos + new Vector3(0f, 0.14f, 0f),
                    TargetPos = new Vector3(PondCenter.x, 0.18f, PondCenter.z),
                    BaseEm = ShimmerGoldEm,
                    Duration = 4.2f,
                    MaxRadius = 5.2f,
                    Active = false
                });
            }
        }

        void BuildTempleBell(Transform parent, Material matCedar, Material matCedarDark)
        {
            var shoro = new GameObject("ShoroTempleBell").transform;
            shoro.SetParent(parent, false);
            shoro.localPosition = BellFramePos;
            shoro.localEulerAngles = new Vector3(0f, -26f, 0f);

            // Carved Hinoki Cedar Shoro Bell Frame on right veranda corner (grounded with Contact Shadow!)
            QMesh.Spawn("BellBasePlinth", shoro, QMesh.Box(1.18f, 0.08f, 0.88f), matCedarDark, new Vector3(0f, 0.04f, 0f));
            QMesh.SpawnContactShadow(parent, new Vector3(BellFramePos.x, 0.436f, BellFramePos.z), 0.88f, 0.54f);
            QMesh.Spawn("BellPostL", shoro, QMesh.Box(0.11f, 1.78f, 0.11f), matCedar, new Vector3(-0.46f, 0.93f, 0f));
            QMesh.Spawn("BellPostR", shoro, QMesh.Box(0.11f, 1.78f, 0.11f), matCedar, new Vector3( 0.46f, 0.93f, 0f));
            QMesh.Spawn("BellCrossBeam", shoro, QMesh.Box(1.24f, 0.12f, 0.16f), matCedarDark, new Vector3(0f, 1.82f, 0f));
            QMesh.Spawn("BellRoofL", shoro, QMesh.Box(1.38f, 0.09f, 0.62f), matCedarDark, new Vector3(0f, 2.02f,  0.22f), new Vector3( 22f, 0f, 0f));
            QMesh.Spawn("BellRoofR", shoro, QMesh.Box(1.38f, 0.09f, 0.62f), matCedarDark, new Vector3(0f, 2.02f, -0.22f), new Vector3(-22f, 0f, 0f));

            // Pendulum pivot under crossbeam so the bronze temple_bell swings physically when struck
            var pivot = new GameObject("BellSwingPivot").transform;
            pivot.SetParent(shoro, false);
            pivot.localPosition = new Vector3(0f, 1.76f, 0f);
            _bellPivot = pivot;

            var matChain = QMesh.Mat(new Color(0.24f, 0.22f, 0.18f), Color.black, new Color(0.75f, 0.68f, 0.50f), 0.78f, 0.34f, 0.35f);
            QMesh.Spawn("BellHanger", pivot, QMesh.Cylinder(0.022f, 0.022f, 0.18f, 10), matChain, new Vector3(0f, -0.09f, 0f));

            // Real CC0 temple_bell suspended cleanly from hanger
            var bellGo = QMesh.SpawnModel("BronzeTempleBell", pivot, "temple_bell",
                new Vector3(0f, -0.84f, 0f), Vector3.zero, new Vector3(0.72f, 0.72f, 0.72f),
                new Color(0.92f, 0.86f, 0.66f), BellBaseEm, new Color(0.98f, 0.84f, 0.42f),
                0.82f, 0.30f, 0.52f, 0f,
                () => QMesh.Cylinder(0.28f, 0.18f, 0.70f, 20), true);
            var mr = bellGo.GetComponent<MeshRenderer>();
            if (mr != null) _bellMat = mr.sharedMaterial;

            var hitPt = new GameObject("BellHitPoint").transform;
            hitPt.SetParent(pivot, false);
            hitPt.localPosition = new Vector3(0f, -0.56f, 0f);
            _bellHitPoint = hitPt;
        }

        void BuildBambooZenRake(Transform parent, Material matCedar, Material matBamboo)
        {
            // Small carved Hinoki cedar rest stand right beside the right veranda edge
            QMesh.Spawn("RakeRestPost", parent, QMesh.Box(0.065f, 0.34f, 0.065f), matCedar, new Vector3(1.62f, 0.59f, 0.32f));
            QMesh.SpawnContactShadow(parent, new Vector3(1.62f, 0.436f, 0.32f), 0.18f, 0.42f);
            QMesh.Spawn("RakeRestForkL", parent, QMesh.Box(0.020f, 0.075f, 0.052f), matCedar, new Vector3(1.585f, 0.775f, 0.32f), new Vector3(0f, 0f, 16f));
            QMesh.Spawn("RakeRestForkR", parent, QMesh.Box(0.020f, 0.075f, 0.052f), matCedar, new Vector3(1.655f, 0.775f, 0.32f), new Vector3(0f, 0f, -16f));

            var matBambooWarm = QMesh.Mat(new Color(0.68f, 0.58f, 0.34f), Color.black, new Color(0.92f, 0.84f, 0.56f), 0.06f, 0.44f, 0.28f);
            var matNodeRing = QMesh.Mat(new Color(0.46f, 0.38f, 0.20f), Color.black, new Color(0.78f, 0.68f, 0.42f), 0.06f, 0.54f, 0.22f);
            _rakeGripMat = QMesh.Mat(new Color(0.32f, 0.20f, 0.11f), new Color(0.14f, 0.09f, 0.02f), new Color(0.96f, 0.78f, 0.36f), 0.12f, 0.58f, 0.48f);

            var root = new GameObject("BambooZenRake").transform;
            root.SetParent(parent, false);
            root.position = RakeRestPos;
            root.eulerAngles = RakeRestEuler;
            _rakeRoot = root;

            QMesh.Spawn("RakeShaft", root, QMesh.Cylinder(0.016f, 0.015f, 1.58f, 10), matBambooWarm, new Vector3(0f, 0f, 0.45f), new Vector3(90f, 0f, 0f));
            QMesh.Spawn("RakeGrip", root, QMesh.Cylinder(0.021f, 0.021f, 0.26f, 12), _rakeGripMat, Vector3.zero, new Vector3(90f, 0f, 0f));
            for (int n = 0; n < 4; n++)
                QMesh.Spawn("BambooNode_" + n, root, QMesh.Torus(0.017f, 0.0038f, 12, 6), matNodeRing, new Vector3(0f, 0f, 0.28f + n * 0.28f), new Vector3(90f, 0f, 0f));

            QMesh.Spawn("RakeHeadBar", root, QMesh.Box(0.46f, 0.040f, 0.042f), matCedar, new Vector3(0f, 0f, 1.24f));
            QMesh.Spawn("RakeBraceL", root, QMesh.Cylinder(0.008f, 0.008f, 0.26f, 8), matBamboo, new Vector3(-0.085f, 0f, 1.135f), new Vector3(90f, -38f, 0f));
            QMesh.Spawn("RakeBraceR", root, QMesh.Cylinder(0.008f, 0.008f, 0.26f, 8), matBamboo, new Vector3( 0.085f, 0f, 1.135f), new Vector3(90f,  38f, 0f));

            var tineMesh = QMesh.Box(0.022f, 0.105f, 0.022f);
            for (int t = -2; t <= 2; t++)
                QMesh.Spawn("RakeTine_" + (t + 2), root, tineMesh, matCedar, new Vector3(t * 0.095f, -0.058f, 1.24f));

            var tineTip = new GameObject("RakeTineCenter").transform;
            tineTip.SetParent(root, false);
            tineTip.localPosition = new Vector3(0f, -0.108f, 1.24f);
            _rakeTineCenter = tineTip;
        }

        void BuildKoiAndFeeding(Transform parent)
        {
            // 8 Living GPU Spine-Flexing Nishikigoi Koi Fish (QMesh.SpawnLivingModel animMode: 2!)
            Color[] koiTints =
            {
                new Color(1.00f, 0.84f, 0.26f), // Yamabuki Gold
                new Color(1.00f, 0.42f, 0.16f), // Kohaku Vermilion
                new Color(1.00f, 0.94f, 0.84f), // Shiro White/Orange
                new Color(0.98f, 0.30f, 0.12f), // Crimson Beni
                new Color(1.00f, 0.76f, 0.22f), // Honey Gold
                new Color(1.00f, 0.56f, 0.24f), // Tangerine Koi
                new Color(0.98f, 0.90f, 0.78f), // Pearl Calico
                new Color(1.00f, 0.68f, 0.18f)  // Imperial Gold
            };

            for (int k = 0; k < KoiCount; k++)
            {
                var kRoot = new GameObject("Koi_" + k).transform;
                kRoot.SetParent(parent, false);

                var bodyPivot = new GameObject("KoiSwimPivot").transform;
                bodyPivot.SetParent(kRoot, false);

                float sz = 0.90f + (k % 4) * 0.10f;
                Color tint = koiTints[k % koiTints.Length];
                Color em = tint * 0.22f;
                var koiGo = QMesh.SpawnLivingModel("KoiMesh_" + k, bodyPivot, "koi_fish",
                    Vector3.zero, Vector3.zero,
                    new Vector3(0.44f * sz, 0.34f * sz, 0.58f * sz),
                    animMode: 2, animAmp: 0.085f, animSpeed: 5.5f, animFreq: 6.5f,
                    tint: tint, em: em, rim: Color.white,
                    metal: 0.12f, rough: 0.22f, rimStr: 0.65f, caust: 0.55f,
                    addContactShadow: false, shadowRadius: 0.35f,
                    fallbackMesh: () => QMesh.Box(0.14f, 0.10f, 0.42f));
                var kmr = koiGo.GetComponent<MeshRenderer>();

                float r = 1.05f + (k % 4) * 0.66f;
                float spd = 0.38f + (k % 3) * 0.12f;
                float phase = k * (Mathf.PI * 2f / KoiCount);
                Vector3 ctr = new Vector3(PondCenter.x + 0.15f, 0.044f, PondCenter.z + 0.25f);
                Vector3 startPos = ctr + new Vector3(Mathf.Cos(phase) * r, 0f, Mathf.Sin(phase) * r);
                Vector3 startDir = new Vector3(-Mathf.Sin(phase), 0f, Mathf.Cos(phase)).normalized;
                kRoot.position = startPos;
                kRoot.rotation = Quaternion.LookRotation(startDir, Vector3.up);

                _kois.Add(new Koi
                {
                    T = kRoot,
                    BodyPivot = bodyPivot,
                    Mat = kmr != null ? kmr.sharedMaterial : null,
                    Ctr = ctr,
                    Pos = startPos,
                    Dir = startDir,
                    R = r,
                    Speed = spd,
                    CurSpeed = spd * r,
                    Phase = phase,
                    SizeScale = sz
                });
            }

            // Pooled Floating Glowing Cherry-Blossom Koi Pellets (10 max, zero runtime allocation)
            var pelletMat = QMesh.Mat(new Color(1.0f, 0.78f, 0.86f), new Color(1.65f, 0.88f, 0.58f), Color.white, 0.08f, 0.24f, 0.95f, 0f, 0f, 2.8f);
            var pelletMesh = QMesh.Sphere(0.044f, 8, 12);
            for (int i = 0; i < MaxKoiPellets; i++)
            {
                var pGo = QMesh.Spawn("KoiPellet_" + i, parent, pelletMesh, pelletMat, Vector3.zero);
                pGo.SetActive(false);
                _koiPellets.Add(new KoiPellet { T = pGo.transform, BobPhase = i * 1.1f });
            }

            // Pooled Expanding Turquoise Water Ripple Rings (16 max, zero runtime allocation)
            var rippleMesh = QMesh.Torus(1.0f, 0.022f, 28, 6);
            for (int i = 0; i < MaxWaterRipples; i++)
            {
                var rm = QMesh.Mat(new Color(0.24f, 0.90f, 0.94f), RippleBaseEm, new Color(0.75f, 1.0f, 1.0f), 0.45f, 0.14f, 1.05f, 0f, 0f, 2.4f);
                var rGo = QMesh.Spawn("WaterRipple_" + i, parent, rippleMesh, rm, Vector3.zero);
                rGo.SetActive(false);
                _waterRipples.Add(new WaterRipple { T = rGo.transform, Mat = rm, Duration = 1.6f, MaxRadius = 1.3f });
            }
        }

        void BuildBreathingLotus(Transform parent)
        {
            var root = new GameObject("GuidedBreathingLotus").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(PondCenter.x, 1.72f, PondCenter.z);
            _breathRoot = root;

            _breathCoreMat = QMesh.Mat(new Color(1f, 0.88f, 0.50f), new Color(1.55f, 1.12f, 0.38f), Color.white, 0.18f, 0.20f, 1.15f);
            var petalMat = QMesh.Mat(new Color(1.0f, 0.78f, 0.86f), new Color(0.65f, 0.34f, 0.48f), new Color(1f, 0.94f, 0.72f), 0.10f, 0.28f, 0.85f);
            _breathHaloMat = QMesh.Mat(new Color(0.72f, 0.96f, 0.86f), new Color(0.60f, 1.35f, 1.05f), Color.white, 0.30f, 0.18f, 1.0f, 0f, 0f, 1.8f);

            var orbPivot = new GameObject("BreathingLotusOrb").transform;
            orbPivot.SetParent(root, false);
            _breathOrb = orbPivot;

            QMesh.Spawn("LotusCore", orbPivot, QMesh.Sphere(0.19f, 16, 24), _breathCoreMat, Vector3.zero);

            // 8 Sculpted Golden-Pink Lotus Petals cradling the breathing orb
            var petalMesh = QMesh.Sphere(0.11f, 8, 12);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var pt = QMesh.Spawn("LotusPetal_" + i, orbPivot, petalMesh, petalMat,
                    new Vector3(Mathf.Cos(a) * 0.20f, -0.05f, Mathf.Sin(a) * 0.20f),
                    new Vector3(0f, -a * Mathf.Rad2Deg, -34f));
                pt.transform.localScale = new Vector3(1.35f, 0.36f, 0.68f);
            }

            _breathHalo = QMesh.Spawn("BreathHaloRing", root, QMesh.Torus(0.42f, 0.012f, 32, 6), _breathHaloMat, Vector3.zero).transform;

            _breathPrompt = QMesh.HoloPanelLabel("BreathPrompt", root, new Vector3(0f, 0.60f, 0f), Vector3.zero,
                1.18f, 0.34f, 38, 0.0145f, new Color(0.99f, 0.95f, 0.82f), "INHALE · 4s\n03:00",
                new Color(0.48f, 0.94f, 0.78f, 1f));
        }

        void BuildFireflies(Transform parent, System.Random rng)
        {
            var ffMat = QMesh.GlowMat(new Color(1.0f, 0.88f, 0.34f, 0.94f));
            var ffMesh = QMesh.Sphere(0.032f, 6, 8);
            for (int f = 0; f < FireflyCount; f++)
            {
                Vector3 home;
                if (f < 14)
                {
                    home = new Vector3(
                        (float)(rng.NextDouble() * 6.4 - 3.2),
                        0.95f + (float)rng.NextDouble() * 1.45f,
                        0.45f + (float)rng.NextDouble() * 5.2f);
                }
                else
                {
                    home = new Vector3(
                        (float)(rng.NextDouble() * 14.0 - 7.0),
                        0.80f + (float)rng.NextDouble() * 2.2f,
                        2.2f + (float)rng.NextDouble() * 10.0f);
                }

                var t = QMesh.Spawn("Firefly_" + f, parent, ffMesh, ffMat, home).transform;
                _fireflies.Add(new Firefly
                {
                    T = t,
                    HomePos = home,
                    Pos = home,
                    OrbitR = 0.14f + (f % 5) * 0.044f,
                    OrbitSpeed = (f % 2 == 0 ? 1f : -1f) * (1.50f + (f % 4) * 0.35f),
                    Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                    BobFreq = 1.6f + (float)rng.NextDouble() * 1.4f,
                    ForceVisibleTimer = 0f
                });
            }
        }

        void BuildSandRakePool(Transform parent, Material matSandRidge)
        {
            var poolRoot = new GameObject("KaresansuiRakeTrails").transform;
            poolRoot.SetParent(parent, false);

            var furrowMesh = QMesh.Box(0.044f, 0.034f, 0.25f);
            for (int i = 0; i < MaxSandTrail; i++)
            {
                var rRoot = new GameObject("RaySandFurrow_" + i).transform;
                rRoot.SetParent(poolRoot, false);
                QMesh.Spawn("F0", rRoot, furrowMesh, matSandRidge, new Vector3(-0.125f, 0f, 0f));
                QMesh.Spawn("F1", rRoot, furrowMesh, matSandRidge, Vector3.zero);
                QMesh.Spawn("F2", rRoot, furrowMesh, matSandRidge, new Vector3( 0.125f, 0f, 0f));
                rRoot.gameObject.SetActive(false);
                _sandPool.Add(rRoot);
            }

            var physFurrowMesh = QMesh.Box(0.042f, 0.032f, 0.24f);
            for (int i = 0; i < MaxPhysicalRidges; i++)
            {
                var rRoot = new GameObject("SandRidge_" + i).transform;
                rRoot.SetParent(poolRoot, false);
                QMesh.Spawn("R0", rRoot, physFurrowMesh, matSandRidge, new Vector3(-0.14f, 0f, 0f));
                QMesh.Spawn("R1", rRoot, physFurrowMesh, matSandRidge, Vector3.zero);
                QMesh.Spawn("R2", rRoot, physFurrowMesh, matSandRidge, new Vector3( 0.14f, 0f, 0f));
                rRoot.gameObject.SetActive(false);
                _ridgePool.Add(rRoot);
            }

            var cursorMat = QMesh.Mat(new Color(1.0f, 0.94f, 0.78f), new Color(0.85f, 0.68f, 0.34f), Color.white, 0.1f, 0.35f, 0.7f, 0f, 0f, 2.5f);
            var cursorGo = QMesh.Spawn("SandRakeCursor", parent, QMesh.Torus(0.16f, 0.013f, 20, 6), cursorMat, new Vector3(0f, 0.02f, 4f));
            cursorGo.SetActive(false);
            _rakeCursor = cursorGo.transform;
        }

        void BuildSkyLanterns(Transform parent, System.Random rng)
        {
            var lanternsRoot = new GameObject("KyotoSkyLanterns").transform;
            lanternsRoot.SetParent(parent, false);

            var matPaper = QMesh.Mat(new Color(1.0f, 0.72f, 0.28f), new Color(2.15f, 1.12f, 0.22f), new Color(1.0f, 0.90f, 0.56f), 0f, 0.44f, 0.85f, 0f, 0f, 1.6f);
            var matRim = QMesh.Mat(new Color(0.24f, 0.14f, 0.08f), Color.black, new Color(0.55f, 0.36f, 0.20f), 0.05f, 0.68f, 0.2f);
            var matFlame = QMesh.GlowMat(new Color(1.0f, 0.88f, 0.44f, 0.92f));

            var bodyMesh = QMesh.Cylinder(0.14f, 0.20f, 0.38f, 10);
            var rimMesh = QMesh.Torus(0.138f, 0.011f, 14, 6);
            var flameMesh = QMesh.Sphere(0.055f, 6, 8);

            for (int i = 0; i < 10; i++)
            {
                var lRoot = new GameObject("SkyLantern_" + i).transform;
                lRoot.SetParent(lanternsRoot, false);
                QMesh.Spawn("LanternPaper", lRoot, bodyMesh, matPaper, Vector3.zero);
                QMesh.Spawn("LanternRim", lRoot, rimMesh, matRim, new Vector3(0f, -0.185f, 0f));
                QMesh.Spawn("LanternFlame", lRoot, flameMesh, matFlame, new Vector3(0f, -0.09f, 0f));

                float bx = -10.5f + i * 2.35f + (float)(rng.NextDouble() * 1.4 - 0.7);
                float bz = 6.5f + (float)(rng.NextDouble() * 14.5);
                float by = 2.0f + i * 1.9f + (float)(rng.NextDouble() * 1.2);

                var sl = new SkyLantern
                {
                    T = lRoot,
                    BasePos = new Vector3(bx, 0f, bz),
                    Y = by,
                    RiseSpeed = 0.34f + (float)(rng.NextDouble() * 0.24),
                    SwayAmp = 0.45f + (float)(rng.NextDouble() * 0.55),
                    SwayFreq = 0.38f + (float)(rng.NextDouble() * 0.32),
                    Phase = (float)(rng.NextDouble() * Mathf.PI * 2.0)
                };
                lRoot.position = new Vector3(bx, by, bz);
                _skyLanterns.Add(sl);
            }
        }

        void BuildZenHands()
        {
            var baseCol = new Color(0.76f, 0.58f, 0.46f);
            var accentCol = new Color(0.94f, 0.74f, 0.34f);
            QMesh.BuildSculptedHand(HandL, true, baseCol, accentCol);
            QMesh.BuildSculptedHand(HandR, false, baseCol, accentCol);

            // Carved Wooden Singing Bowl & Temple Bell Mallet held cleanly by the Right Hand (auto-hides while gripping stones/rake)
            if (HandR != null)
            {
                var matWood = QMesh.MatPbr("ph_japanese_cedar",
                    new Color(0.74f, 0.52f, 0.34f), Color.black, new Color(0.92f, 0.72f, 0.44f),
                    1.2f, 0.85f, true);
                var matSuede = QMesh.Mat(new Color(0.56f, 0.14f, 0.14f), new Color(0.08f, 0.02f, 0.01f), new Color(0.96f, 0.68f, 0.40f), 0.04f, 0.72f, 0.32f);
                var matGoldBand = QMesh.Mat(new Color(0.92f, 0.74f, 0.30f), new Color(0.14f, 0.09f, 0.02f), Color.white, 0.85f, 0.22f, 0.65f);

                var mRoot = new GameObject("RightHandMallet").transform;
                mRoot.SetParent(HandR, false);
                mRoot.localPosition = new Vector3(0.012f, 0.012f, 0.045f);
                mRoot.localEulerAngles = new Vector3(12f, 0f, 0f);
                _malletRoot = mRoot;

                QMesh.Spawn("MalletShaft", mRoot, QMesh.Cylinder(0.010f, 0.013f, 0.19f, 10), matWood, new Vector3(0f, 0f, 0.075f), new Vector3(90f, 0f, 0f));
                QMesh.Spawn("MalletBand", mRoot, QMesh.Torus(0.013f, 0.0025f, 14, 6), matGoldBand, new Vector3(0f, 0f, 0.135f), new Vector3(90f, 0f, 0f));
                QMesh.Spawn("MalletHead", mRoot, QMesh.Cylinder(0.018f, 0.016f, 0.052f, 12), matSuede, new Vector3(0f, 0f, 0.175f), new Vector3(90f, 0f, 0f));

                var tip = new GameObject("MalletTip").transform;
                tip.SetParent(mRoot, false);
                tip.localPosition = new Vector3(0f, 0f, 0.205f);
                _malletTip = tip;
            }
        }

        static Vector3 GetStoneStartPos(int idx, float halfH)
        {
            return new Vector3(-0.16f + (idx % 4) * 0.245f, TableTopY + halfH, -0.50f + (idx / 4) * 0.32f);
        }

        void BuildRiverStones()
        {
            Color[] tints =
            {
                new Color(0.62f, 0.64f, 0.66f),
                new Color(0.76f, 0.72f, 0.66f),
                new Color(0.46f, 0.49f, 0.52f),
                new Color(0.84f, 0.78f, 0.70f)
            };
            var sph = QMesh.Sphere(1f, 12, 18);
            for (int i = 0; i < 8; i++)
            {
                float rad = 0.095f - i * 0.007f;
                float hh = 0.032f - i * 0.0018f;
                var m = QMesh.MatPbr("ph_japanese_stone", tints[i % tints.Length], Color.black, new Color(0.74f, 0.76f, 0.78f), 1.45f, 0.95f, true);
                var pos = GetStoneStartPos(i, hh);
                var go = QMesh.Spawn("RiverStone_" + i, null, sph, m, pos);
                go.transform.localScale = new Vector3(rad, hh, rad * 0.88f);
                _stones.Add(new Stone { T = go.transform, Pos = pos, Radius = rad, HalfH = hh, Resting = true });
            }
        }

        void BuildAudio()
        {
            _musicSrc = gameObject.AddComponent<AudioSource>();
            _musicSrc.loop = true;
            _musicSrc.spatialBlend = 0f;
            _musicSrc.volume = 0.46f;
            _musicSrc.clip = QMesh.LoadAudio("zen_kyoto", BuildKotoZenTrack);
            _musicSrc.Play();
            RegisterMusicSource(_musicSrc, 0.46f);

            _sfxSrc = gameObject.AddComponent<AudioSource>();
            _sfxSrc.spatialBlend = 0f;
            _sfxSrc.volume = 0.62f;

            // Preload real spatial 3D SFX clips into QMesh cache with procedural fallbacks
            QMesh.LoadAudio("sfx_rock_grab", BuildStoneClackClip);
            QMesh.LoadAudio("sfx_zen_click", BuildBambooClackClip);
            QMesh.LoadAudio("sfx_singing_bowl", BuildSingingBowlClip);
            QMesh.LoadAudio("sfx_zen_chime", BuildRecordChimeClip);
            QMesh.LoadAudio("sfx_water_splash", BuildSplashChimeClip);
            _sandClip = BuildSandRakeClip();
        }

        void ResetGarden()
        {
            ResetRiverStones();
            ClearSandTrails();

            _rakeHeldBy = 0;
            _hasLastPhysRake = false;
            if (_rakeRoot != null)
            {
                _rakeRoot.position = RakeRestPos;
                _rakeRoot.eulerAngles = RakeRestEuler;
            }

            for (int i = 0; i < _koiPellets.Count; i++)
            {
                _koiPellets[i].Active = false;
                _koiPellets[i].Floating = false;
                if (_koiPellets[i].T != null) _koiPellets[i].T.gameObject.SetActive(false);
            }

            ApplyBreathMode(_breathMode, false);
            SetRigPos(SpawnPos);
            SetRigYaw(0f);

            QMesh.PlaySfx3D("sfx_zen_chime", SpawnPos + Vector3.forward * 1.2f, 0.72f, 0.04f, 1.04f);
            _hudDirty = true;
            RefreshZenHud();
        }

        void CycleTimeOfDay()
        {
            _timeOfDay = (_timeOfDay + 1) % 3;
            ApplyTimeOfDay();
            SyncControlPlaqueLabels();
            QMesh.PlaySfx3D("sfx_zen_click", PlaquePos, 0.55f, 0.06f, 1.0f);
            Haptic(true, 0.22f, 0.04f);
        }

        void CycleBreathTimer()
        {
            ApplyBreathMode((_breathMode + 1) % 4, true);
            SyncControlPlaqueLabels();
            Haptic(true, 0.20f, 0.04f);
        }

        void ApplyBreathMode(int mode, bool playClick)
        {
            _breathMode = mode;
            _breathElapsed = 0f;
            _lastBreathPhase = -1;
            _lastBreathDisplaySec = -1;
            _breathCompletedBanner = false;
            _breathBannerTimer = 0f;
            _breathRemaining = mode == 1 ? 180f : (mode == 2 ? 300f : (mode == 3 ? 600f : 0f));

            if (playClick)
                QMesh.PlaySfx3D("sfx_zen_click", PlaquePos, 0.55f, 0.05f, mode == 0 ? 0.88f : 1.08f);

            _hudDirty = true;
        }

        void ToggleMusic()
        {
            _musicOn = !_musicOn;
            if (_musicSrc != null) _musicSrc.mute = !_musicOn;
            SyncControlPlaqueLabels();
            QMesh.PlaySfx3D("sfx_zen_click", PlaquePos, 0.50f, 0.05f, _musicOn ? 1.12f : 0.86f);
            _hudDirty = true;
            Haptic(false, 0.22f, 0.04f);
        }

        void ToggleTurnMode()
        {
            SmoothTurn = !SmoothTurn;
            PlayerPrefs.SetInt("QuestSuite_SmoothTurn", SmoothTurn ? 1 : 0);
            PlayerPrefs.Save();
            _lastSmoothTurn = SmoothTurn;
            SyncControlPlaqueLabels();
            QMesh.PlaySfx3D("sfx_zen_click", PlaquePos, 0.50f, 0.05f, 1.0f);
            _hudDirty = true;
            Haptic(false, 0.25f, 0.045f);
        }

        void ResetRiverStones()
        {
            if (_heldL != null) { _heldL.HeldL = false; _heldL = null; }
            if (_heldR != null) { _heldR.HeldR = false; _heldR = null; }

            for (int i = 0; i < _stones.Count; i++)
            {
                var s = _stones[i];
                s.HeldL = false;
                s.HeldR = false;
                s.Splashed = false;
                s.Vel = Vector3.zero;
                s.Resting = true;
                s.Pos = GetStoneStartPos(i, s.HalfH);
                s.T.position = s.Pos;
                s.T.rotation = Quaternion.identity;
            }
            UpdateCairnRecord(false);
            _hudDirty = true;

            QMesh.PlaySfx3D("sfx_rock_grab", new Vector3(0.2f, TableTopY, -0.35f), 0.62f, 0.06f, 1.04f);
            Haptic(true, 0.20f, 0.04f);
            Haptic(false, 0.20f, 0.04f);
        }

        void SyncControlPlaqueLabels()
        {
            if (_btnSky != null)
            {
                _btnSky.Accent = _timeOfDay == 0
                    ? new Color(1.0f, 0.74f, 0.58f)
                    : (_timeOfDay == 1 ? new Color(0.98f, 0.68f, 0.24f) : new Color(0.48f, 0.64f, 1.0f));
                if (_btnSky.Label != null)
                    _btnSky.Label.text = _timeOfDay == 0 ? "TIME: DAWN" : (_timeOfDay == 1 ? "TIME: SUNSET" : "TIME: NIGHT");
            }
            if (_btnBreath != null && _btnBreath.Label != null)
            {
                _btnBreath.Label.text = _breathMode == 0 ? "BREATH: OFF"
                    : (_breathMode == 1 ? "BREATH: 3 MIN" : (_breathMode == 2 ? "BREATH: 5 MIN" : "BREATH: 10 MIN"));
                _btnBreath.Accent = _breathMode == 0
                    ? new Color(0.58f, 0.64f, 0.70f)
                    : new Color(0.46f, 0.94f, 0.76f);
            }
            if (_btnMusic != null && _btnMusic.Label != null)
                _btnMusic.Label.text = _musicOn ? "MUSIC: ON" : "MUSIC: OFF";
            if (_btnTurn != null && _btnTurn.Label != null)
                _btnTurn.Label.text = SmoothTurn ? "TURN: SMOOTH" : "TURN: SNAP";
        }

        void ApplyTimeOfDay()
        {
            if (_timeOfDay == 0) // DAWN — serene peach-rose Kyoto morning mist
            {
                Color bg = new Color(0.56f, 0.50f, 0.62f);
                MainCam.backgroundColor = bg;
                Shader.SetGlobalColor("_QFogCol", bg);
                Shader.SetGlobalColor("_QKeyCol", new Color(1.00f, 0.86f, 0.72f, 1f));
                Shader.SetGlobalColor("_QAmbCol", new Color(0.32f, 0.30f, 0.40f, 1f));
                Shader.SetGlobalVector("_QKeyDir", new Vector4(0.68f, 0.42f, 0.58f, 1f));
                if (_skyMat != null)
                {
                    _skyMat.SetColor("_Tint", new Color(1.12f, 0.94f, 0.88f, 1f));
                    _skyMat.SetFloat("_Exposure", 1.24f);
                }
                if (_waterMat != null)
                {
                    _waterMat.SetColor("_DeepCol", new Color(0.04f, 0.22f, 0.28f, 0.58f));
                    _waterMat.SetColor("_ShallowCol", new Color(0.24f, 0.56f, 0.62f, 0.72f));
                    _waterMat.SetColor("_FoamCol", new Color(1.00f, 0.94f, 0.88f, 1.00f));
                }
            }
            else if (_timeOfDay == 1) // GOLDEN SUNSET — warm Kyoto amber & sakura lavender
            {
                Color bg = new Color(0.24f, 0.14f, 0.24f);
                MainCam.backgroundColor = bg;
                Shader.SetGlobalColor("_QFogCol", bg);
                Shader.SetGlobalColor("_QKeyCol", new Color(1.00f, 0.64f, 0.34f, 1f));
                Shader.SetGlobalColor("_QAmbCol", new Color(0.19f, 0.14f, 0.23f, 1f));
                Shader.SetGlobalVector("_QKeyDir", new Vector4(-0.55f, 0.48f, 0.68f, 1f));
                if (_skyMat != null)
                {
                    _skyMat.SetColor("_Tint", new Color(1.08f, 0.78f, 0.72f, 1f));
                    _skyMat.SetFloat("_Exposure", 0.96f);
                }
                if (_waterMat != null)
                {
                    _waterMat.SetColor("_DeepCol", new Color(0.02f, 0.15f, 0.22f, 0.60f));
                    _waterMat.SetColor("_ShallowCol", new Color(0.16f, 0.44f, 0.54f, 0.74f));
                    _waterMat.SetColor("_FoamCol", new Color(1.00f, 0.88f, 0.72f, 1.00f));
                }
            }
            else // MOONLIT NIGHT — deep indigo sapphire with silver moonlight & warm lantern glow
            {
                Color bg = new Color(0.024f, 0.036f, 0.072f);
                MainCam.backgroundColor = bg;
                Shader.SetGlobalColor("_QFogCol", bg);
                Shader.SetGlobalColor("_QKeyCol", new Color(0.42f, 0.58f, 0.88f, 1f));
                Shader.SetGlobalColor("_QAmbCol", new Color(0.06f, 0.09f, 0.17f, 1f));
                Shader.SetGlobalVector("_QKeyDir", new Vector4(0.35f, 0.76f, 0.54f, 1f));
                if (_skyMat != null)
                {
                    _skyMat.SetColor("_Tint", new Color(0.30f, 0.44f, 0.84f, 1f));
                    _skyMat.SetFloat("_Exposure", 0.48f);
                }
                if (_waterMat != null)
                {
                    _waterMat.SetColor("_DeepCol", new Color(0.01f, 0.06f, 0.14f, 0.66f));
                    _waterMat.SetColor("_ShallowCol", new Color(0.08f, 0.24f, 0.42f, 0.78f));
                    _waterMat.SetColor("_FoamCol", new Color(0.68f, 0.84f, 1.00f, 1.00f));
                }
            }
            Shader.SetGlobalVector("_QFogParams", new Vector4(19f, 95f, 0f, 0f));
            Shader.SetGlobalVector("_QSpotDir", Vector4.zero);
            UpdateLanternCandleLights(Time.time);
            _hudDirty = true;
        }

        void UpdateLanternCandleLights(float t)
        {
            float flicker1 = 1.0f + Mathf.Sin(t * 7.3f) * 0.09f + Mathf.Sin(t * 13.7f) * 0.05f;
            float flicker2 = 1.0f + Mathf.Sin(t * 6.4f + 1.9f) * 0.10f + Mathf.Cos(t * 11.9f) * 0.05f;
            float flicker3 = 1.0f + Mathf.Sin(t * 8.9f + 0.7f) * 0.12f + Mathf.Cos(t * 15.3f) * 0.06f;

            float todMul = _timeOfDay == 0 ? 0.62f : (_timeOfDay == 1 ? 1.05f : 1.58f);

            // Light 1: Pond-side garden lantern (dims cleanly if courtyard lantern #1 is toggled off)
            bool gardenLit = _lamps.Count > 1 ? _lamps[1].IsLit : true;
            float gardenInt = gardenLit ? (2.55f * todMul * flicker1) : 0f;
            Shader.SetGlobalVector("_QPointPos", new Vector4(GardenLanternLightPos.x, GardenLanternLightPos.y, GardenLanternLightPos.z, gardenInt));
            Shader.SetGlobalColor("_QPointCol", new Color(1.00f, 0.68f, 0.24f, 1f));

            // Light 2: Hanging photogrammetry Kyoto Pavilion Chandelier warm overhead glow
            float chanInt = 2.15f * todMul * flicker2;
            QMesh.SetPointLight2(ChandelierPos + new Vector3(0f, -0.18f, 0f), new Color(1.00f, 0.74f, 0.34f, 1f), chanInt);

            // Light 3 (QMesh.SetPointLight3): Dynamically follows the active / most recently ignited zen_lantern or ph_diya!
            if (_activeLight3Lamp != null && _activeLight3Lamp.IsLit)
            {
                float flashBoost = 1.0f + _activeLight3Lamp.IgniteFlash * 1.45f;
                float l3Int = (_activeLight3Lamp.IsDiya ? 2.35f : 3.05f) * todMul * flicker3 * flashBoost;
                QMesh.SetPointLight3(_activeLight3Lamp.LightPos, new Color(1.00f, 0.72f, 0.24f, 1f), l3Int);
            }
            else
            {
                QMesh.SetPointLight3(Vector3.zero, Color.black, 0f);
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float t = Time.time;

            TickRig(dt);
            ApplyTurn(dt);

            if (_lastSmoothTurn != SmoothTurn)
            {
                _lastSmoothTurn = SmoothTurn;
                SyncControlPlaqueLabels();
                _hudDirty = true;
            }

            // Gentle breeze sway for hanging photogrammetry chandelier
            if (_chandelierPivot != null)
            {
                _chandelierPivot.localEulerAngles = new Vector3(
                    Mathf.Sin(t * 0.92f) * 1.6f,
                    0f,
                    Mathf.Cos(t * 0.74f) * 1.9f);
            }

            // Gentle Walk on Pavilion Veranda, Stone Courtyard Paths & Wooden Pond Viewing Pier (ph_pier)
            TickLocomotion(dt);

            bool canInteract = !IsMenuOpen;
            if (canInteract)
            {
                if (BtnXDown) CycleTimeOfDay();
                if (BtnYDown) ClearSandTrails();
                if (BtnBDown) ToggleMusic();
            }

            if (_feedCooldown > 0f) _feedCooldown -= dt;
            if (canInteract && TrigDownL && !IsUiHover) TossKoiPellet(true);

            // Right-hand wooden mallet auto-hides when holding a river stone, bamboo rake, or using pause menu
            bool showMallet = _malletRoot != null && _heldR == null && _rakeHeldBy != 2 && !IsMenuOpen;
            if (_malletRoot != null && _malletRoot.gameObject.activeSelf != showMallet)
                _malletRoot.gameObject.SetActive(showMallet);
            SetHandGripPose(false, showMallet ? HandGripPose.Mallet : HandGripPose.Relaxed);

            // Guided 4-4-6 Breathing Meditation Lotus Orb (OFF / 3 MIN / 5 MIN / 10 MIN)
            TickBreathingLotus(dt, t);

            // Working Animated Bamboo Shishi-odoshi (pouring water -> 11s tilt -> pond splash -> rock back & clack!)
            TickShishiOdoshi(dt, t, canInteract);

            // Far pond waterfall mist droplets
            _waterfallMistTimer -= dt;
            if (_waterfallMistTimer <= 0f)
            {
                _waterfallMistTimer = 0.24f;
                Vector3 baseSplash = new Vector3(PondCenter.x + 2.55f, PondWaterY + 0.08f, PondCenter.z + 3.45f);
                QMesh.SpawnBurst(baseSplash + new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), 0f, UnityEngine.Random.Range(-0.2f, 0.2f)),
                    new Color(0.84f, 0.96f, 1.0f, 0.55f), 3, 0.65f, 0.075f, 0.65f, 0.12f);
            }

            // Interactive Koi Feeding, GPU Spine-Flexing Koi & Turquoise Water Ripple Rings
            TickKoiAndPellets(dt, t);
            TickWaterRipples(dt);

            // Occasional gentle blossom gust bursts from Kyoto tree canopies supplementing continuous GPU ambient petals
            _petalBurstTimer -= dt;
            if (_petalBurstTimer <= 0f)
            {
                _petalBurstTimer = 1.85f;
                Vector3 origin = BlossomCanopyOrigins[_petalBurstIdx % BlossomCanopyOrigins.Length];
                _petalBurstIdx++;
                Color petalCol = (_petalBurstIdx % 2 == 0)
                    ? new Color(1.0f, 0.74f, 0.85f, 0.90f)
                    : new Color(1.0f, 0.82f, 0.68f, 0.88f);
                QMesh.SpawnBurst(origin + new Vector3(UnityEngine.Random.Range(-1.2f, 1.2f), 0f, UnityEngine.Random.Range(-1.2f, 1.2f)),
                    petalCol, 6, 0.65f, 0.052f, 2.6f, 0.042f);
            }

            // Gently Rising Matcha Tea Steam Wisps
            TickTeaSteam(dt, t);

            // Interactive Bronze Tibetan Singing Bowl & Swinging Temple Bell
            bool trigR = canInteract && TrigDownR && !IsUiHover;
            bool bowlTriggeredByTrig = TickSingingBowl(dt, trigR, showMallet);
            bool bellTriggeredByTrig = TickTempleBell(dt, trigR && !bowlTriggeredByTrig, showMallet);

            // Interactive Lantern & Brass Diya Lighting (touch/hold near any zen_lantern or ph_diya + distant ray toggle)
            bool lampTriggeredByTrig = TickInteractiveLamps(dt, t, canInteract, trigR && !bowlTriggeredByTrig && !bellTriggeredByTrig);

            // Dynamic 3-Point Warm Candlelight (Garden Lantern + Chandelier + Active Interactive Lamp PointLight3)
            UpdateLanternCandleLights(t);

            // Interactive Palm & Ignited-Lantern Attracted Golden Fireflies + Floating Sky Lanterns
            bool twilightOrNight = _timeOfDay >= 1;
            TickFireflies(dt, t, twilightOrNight);
            TickSkyLanterns(dt, t, twilightOrNight);

            TickShimmerRings(dt);

            // Physical Grab-able Bamboo Zen Rake (Grip grab + carve raised zen gravel ridges)
            if (canInteract)
                TickBambooRake(dt);

            // Ray-Based Zen Sand Rake Mode (holding Right Trigger while pointing at sand bed)
            TickSandRake(canInteract && TrigR && !IsUiHover && !bowlTriggeredByTrig && !bellTriggeredByTrig && !lampTriggeredByTrig && _rakeHeldBy != 2);

            // Tactile River-Stone Cairn Balancing Physics with ThrowVelL/ThrowVelR & Record Tracking
            TickRiverStones(dt, canInteract);

            if (_hudDirty) RefreshZenHud();
        }

        void TickLocomotion(float dt)
        {
            Vector3 move = FlatMoveVector();
            if (move.sqrMagnitude <= 0.0001f) return;

            Vector3 next = RigPos + move * (1.90f * dt);
            next.x = Mathf.Clamp(next.x, -4.35f, 4.35f);
            next.z = Mathf.Clamp(next.z, -3.05f, 5.15f);

            bool onPier = IsOnPier(next.x, next.z);
            bool inWater = !onPier && next.x > (PondCenter.x - PondHalfSize + 0.12f) && next.x < (PondCenter.x + PondHalfSize - 0.12f)
                && next.z > (PondCenter.z - PondHalfSize + 0.12f) && next.z < (PondCenter.z + PondHalfSize - 0.12f);

            if (inWater)
            {
                // Slide smoothly along pond bank or pier edge instead of entering water
                Vector3 tryX = new Vector3(next.x, RigPos.y, RigPos.z);
                Vector3 tryZ = new Vector3(RigPos.x, RigPos.y, next.z);
                bool badX = !IsOnPier(tryX.x, tryX.z) && tryX.x > (PondCenter.x - PondHalfSize + 0.12f) && tryX.z > (PondCenter.z - PondHalfSize + 0.12f);
                bool badZ = !IsOnPier(tryZ.x, tryZ.z) && tryZ.x > (PondCenter.x - PondHalfSize + 0.12f) && tryZ.z > (PondCenter.z - PondHalfSize + 0.12f);
                if (!badX) next.z = RigPos.z;
                else if (!badZ) next.x = RigPos.x;
                else { next.x = RigPos.x; next.z = RigPos.z; }
                onPier = IsOnPier(next.x, next.z);
            }

            float targetY;
            if (next.z < 0.55f) targetY = 0.42f;
            else if (next.z < 0.88f && Mathf.Abs(next.x) < 1.35f) targetY = 0.22f;
            else if (onPier) targetY = 0.38f;
            else targetY = 0.02f;

            next.y = Mathf.Lerp(RigPos.y, targetY, Mathf.Clamp01(dt * 12f));
            MoveRig(next - RigPos);
        }

        static bool IsOnPier(float x, float z)
        {
            return x >= (PierCenter.x - 1.12f) && x <= (PierCenter.x + 1.12f)
                && z >= (PierCenter.z - 1.35f) && z <= (PierCenter.z + 1.08f);
        }

        void TickShishiOdoshi(float dt, float t, bool canInteract)
        {
            if (_bambooTipper == null) return;

            if (_shishiPokeCooldown > 0f) _shishiPokeCooldown -= dt;

            // Interactive touch: reaching out & poking the bamboo tube tips it early on demand!
            if (canInteract && _shishiPokeCooldown <= 0f && _shishiCycle < 8.4f)
            {
                Vector3 tipWorld = _bambooTipper.position;
                bool pokeL = HandL != null && Vector3.Distance(HandL.position, tipWorld) < 0.48f;
                bool pokeR = HandR != null && Vector3.Distance(HandR.position, tipWorld) < 0.48f;
                bool pokeMallet = _malletTip != null && _malletRoot != null && _malletRoot.gameObject.activeSelf
                    && Vector3.Distance(_malletTip.position, tipWorld) < 0.45f;
                if (pokeL || pokeR || pokeMallet)
                {
                    _shishiCycle = 8.85f;
                    _shishiPokeCooldown = 2.6f;
                    Haptic(pokeL, 0.24f, 0.05f);
                }
            }

            _shishiCycle += dt;
            if (_shishiCycle >= ShishiCycleSec)
            {
                _shishiCycle -= ShishiCycleSec;
                _shishiDumped = false;
                _shishiClacked = false;
            }

            // Subtle shimmer pulse on the pouring water stream ribbon
            if (_shishiStreamT != null)
            {
                float sx = 1.0f + Mathf.Sin(t * 14f) * 0.12f;
                _shishiStreamT.localScale = new Vector3(sx, 1f, 1f);
            }

            // Gentle continuous droplets entering the filling bamboo mouth
            _shishiDripTimer -= dt;
            if (_shishiDripTimer <= 0f && _shishiCycle < 8.8f && _shishiMouthPoint != null)
            {
                _shishiDripTimer = 0.28f;
                QMesh.SpawnBurst(_shishiMouthPoint.position + Vector3.up * 0.03f,
                    new Color(0.76f, 0.96f, 1.0f, 0.72f), 2, 0.45f, 0.026f, 0.26f, 0.85f);
            }

            // Physical 11-second Bamboo Shishi-odoshi Kinematics:
            //   0.00..8.80s: Filling (slowly creeps from +20 deg down toward +10 deg as water fills)
            //   8.80..9.60s: Gravity tip forward (+10 -> -34 deg) dumping a GPU splash burst into the Koi Pond!
            //   9.60..10.22s: Empty tail swings back (-34 -> +20 deg) & CLACKS on the base stone!
            //  10.22..11.00s: Natural damped micro-bounce settling on stone (+20 deg)
            float angleZ;
            if (_shishiCycle < 8.80f)
            {
                float fillU = _shishiCycle / 8.80f;
                angleZ = Mathf.Lerp(20f, 10f, fillU * fillU * fillU);
            }
            else if (_shishiCycle < 9.60f)
            {
                float u = (_shishiCycle - 8.80f) / 0.80f;
                float ease = u * u * (3f - 2f * u);
                angleZ = Mathf.Lerp(10f, -34f, ease);
                if (!_shishiDumped && u >= 0.46f)
                {
                    _shishiDumped = true;
                    Vector3 dumpPt = _shishiMouthPoint != null ? _shishiMouthPoint.position : (ShishiPos + new Vector3(0.55f, 0.24f, 0.12f));
                    Vector3 pondHit = new Vector3(dumpPt.x + 0.28f, PondWaterY + 0.02f, dumpPt.z + 0.08f);
                    QMesh.SpawnBurst(dumpPt, new Color(0.74f, 0.96f, 1.0f, 0.95f), 22, 2.3f, 0.048f, 0.58f, 1.15f);
                    QMesh.SpawnBurst(pondHit + Vector3.up * 0.04f, new Color(0.86f, 0.98f, 1.0f, 0.90f), 14, 1.6f, 0.042f, 0.50f, 0.90f);
                    SpawnWaterRipple(pondHit, 1.38f, 1.75f);
                    SpawnWaterRipple(pondHit, 0.82f, 1.15f);
                    QMesh.PlaySfx3D("sfx_water_splash", pondHit, 0.72f, 0.08f, 1.06f);
                }
            }
            else if (_shishiCycle < 10.22f)
            {
                float u = (_shishiCycle - 9.60f) / 0.62f;
                angleZ = Mathf.Lerp(-34f, 20f, u * u);
            }
            else
            {
                if (!_shishiClacked)
                {
                    _shishiClacked = true;
                    Vector3 strikeWorld = _shishiStrikePoint != null ? _shishiStrikePoint.position : (ShishiPos + new Vector3(-0.34f, 0.28f, 0f));
                    QMesh.PlaySfx3D("sfx_rock_grab", strikeWorld, 0.82f, 0.05f, 0.86f);
                    QMesh.PlaySfx3D("sfx_zen_click", strikeWorld, 0.56f, 0.05f, 0.76f);
                    QMesh.SpawnBurst(strikeWorld, new Color(0.95f, 0.92f, 0.82f, 0.75f), 7, 0.75f, 0.026f, 0.34f, 0.75f);
                }
                float b = (_shishiCycle - 10.22f) / 0.78f;
                angleZ = 20f - Mathf.Abs(Mathf.Sin(b * Mathf.PI * 2f)) * Mathf.Exp(-b * 4.5f) * 5.2f;
            }

            _bambooTipper.localEulerAngles = new Vector3(0f, 0f, angleZ);
        }

        bool TickInteractiveLamps(float dt, float t, bool canInteract, bool trigPressedR)
        {
            bool triggeredByTrig = false;
            bool countChanged = false;

            for (int i = 0; i < _lamps.Count; i++)
            {
                var lamp = _lamps[i];
                if (lamp.Cooldown > 0f) lamp.Cooldown -= dt;
                if (lamp.IgniteFlash > 0f) lamp.IgniteFlash = Mathf.Max(0f, lamp.IgniteFlash - dt * 0.75f);

                // Animate flickering golden flame scale & emission when lit
                if (lamp.IsLit && lamp.FlameT != null)
                {
                    float flick = 1.0f + Mathf.Sin(t * 10.5f + lamp.Phase) * 0.11f + Mathf.Cos(t * 16.2f + lamp.Phase) * 0.06f;
                    float fs = lamp.BaseFlameScale * flick * (1.0f + lamp.IgniteFlash * 0.35f);
                    if (lamp.IsDiya)
                        lamp.FlameT.localScale = new Vector3(fs * 0.75f, fs * 1.28f, fs * 0.75f);
                    else
                        lamp.FlameT.localScale = Vector3.one * fs;
                }

                if (!canInteract) continue;

                float touchRadius = lamp.IsDiya ? 0.34f : 0.44f;
                float distL = HandL != null ? Vector3.Distance(HandL.position, lamp.LightPos) : 99f;
                float distR = HandR != null ? Vector3.Distance(HandR.position, lamp.LightPos) : 99f;
                bool nearL = distL < touchRadius;
                bool nearR = distR < touchRadius;

                bool toggle = false;
                bool isLeftTrigger = false;

                if (lamp.Cooldown <= 0f)
                {
                    if (nearL && !lamp.HandNearL)
                    {
                        toggle = true;
                        isLeftTrigger = true;
                    }
                    else if (nearR && !lamp.HandNearR)
                    {
                        toggle = true;
                        isLeftTrigger = false;
                    }
                    else if ((nearL || nearR) && !lamp.IsLit)
                    {
                        lamp.HoldNearTimer += dt;
                        if (lamp.HoldNearTimer >= 0.35f)
                        {
                            toggle = true;
                            isLeftTrigger = nearL;
                            lamp.HoldNearTimer = 0f;
                        }
                    }
                    else if (trigPressedR && !triggeredByTrig && IsRayNearPoint(HandR, lamp.LightPos, lamp.IsDiya ? 0.24f : 0.38f, 7.5f))
                    {
                        toggle = true;
                        isLeftTrigger = false;
                        triggeredByTrig = true;
                    }
                }

                if (!nearL && !nearR) lamp.HoldNearTimer = 0f;
                lamp.HandNearL = nearL;
                lamp.HandNearR = nearR;

                if (toggle)
                {
                    SetLampLit(lamp, !lamp.IsLit, isLeftTrigger);
                    countChanged = true;
                }
            }

            if (countChanged)
            {
                RecountLitLamps();
                _hudDirty = true;
            }

            return triggeredByTrig;
        }

        void SetLampLit(InteractiveLamp lamp, bool lit, bool isLeftHand)
        {
            lamp.IsLit = lit;
            lamp.Cooldown = 0.55f;
            if (lamp.FlameT != null) lamp.FlameT.gameObject.SetActive(lit);
            if (lamp.BodyMat != null)
                lamp.BodyMat.SetColor("_Emission", lit ? lamp.BaseEm : new Color(0.03f, 0.02f, 0.01f, 1f));

            if (lit)
            {
                lamp.IgniteFlash = 1.0f;
                _activeLight3Lamp = lamp;
                QMesh.PlaySfx3D("sfx_zen_chime", lamp.LightPos, 0.72f, 0.06f, lamp.IsDiya ? 1.24f : 1.04f);
                QMesh.SpawnBurst(lamp.LightPos, new Color(1.0f, 0.84f, 0.34f, 0.96f), 20, 1.45f, 0.042f, 0.95f, -0.22f);
                QMesh.SpawnBurst(lamp.LightPos + Vector3.up * 0.06f, new Color(1.0f, 0.94f, 0.62f, 0.90f), 10, 0.95f, 0.034f, 1.40f, -0.14f);
                SummonFirefliesToLamp(lamp.LightPos);
                Haptic(isLeftHand, 0.30f, 0.07f);
            }
            else
            {
                lamp.IgniteFlash = 0f;
                QMesh.PlaySfx3D("sfx_zen_click", lamp.LightPos, 0.48f, 0.06f, 0.82f);
                QMesh.SpawnBurst(lamp.LightPos, new Color(0.84f, 0.86f, 0.90f, 0.45f), 8, 0.55f, 0.045f, 0.85f, -0.18f);
                if (_activeLight3Lamp == lamp)
                {
                    _activeLight3Lamp = null;
                    for (int j = 0; j < _lamps.Count; j++)
                        if (_lamps[j].IsLit) { _activeLight3Lamp = _lamps[j]; break; }
                }
                Haptic(isLeftHand, 0.16f, 0.04f);
            }
        }

        void SummonFirefliesToLamp(Vector3 lampPos)
        {
            if (_fireflies.Count == 0) return;
            for (int n = 0; n < 4; n++)
            {
                var ff = _fireflies[_fireflyRallyIdx % _fireflies.Count];
                _fireflyRallyIdx++;
                float ang = n * (Mathf.PI * 0.5f) + UnityEngine.Random.Range(0f, 0.5f);
                ff.HomePos = lampPos + new Vector3(Mathf.Cos(ang) * 0.32f, 0.16f + n * 0.08f, Mathf.Sin(ang) * 0.32f);
                ff.ForceVisibleTimer = 18.0f;
            }
        }

        void RecountLitLamps()
        {
            int c = 0;
            for (int i = 0; i < _lamps.Count; i++)
                if (_lamps[i].IsLit) c++;
            _litLampCount = c;
        }

        void TickBreathingLotus(float dt, float t)
        {
            if (_breathOrb == null || _breathRoot == null) return;

            float bob = Mathf.Sin(t * 0.9f) * 0.06f;
            _breathRoot.position = new Vector3(PondCenter.x, 1.72f + bob, PondCenter.z);
            if (_breathPrompt != null && _breathPrompt.transform.parent != null && Head != null)
            {
                Transform panelRoot = _breathPrompt.transform.parent;
                Vector3 look = panelRoot.position - Head.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f)
                    panelRoot.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }

            if (_breathBannerTimer > 0f)
            {
                _breathBannerTimer -= dt;
                if (_breathBannerTimer <= 0f) _breathCompletedBanner = false;
            }

            if (_breathMode == 0)
            {
                float idle = 0.5f + 0.5f * Mathf.Sin(t * 0.75f);
                _breathOrb.localScale = Vector3.one * Mathf.Lerp(0.84f, 1.02f, idle);
                _breathOrb.Rotate(0f, 12f * dt, 0f);
                if (_breathHalo != null)
                {
                    _breathHalo.localScale = Vector3.one * Mathf.Lerp(0.86f, 1.04f, idle);
                    _breathHalo.Rotate(0f, -16f * dt, 0f);
                }
                if (_breathCoreMat != null)
                    _breathCoreMat.SetColor("_Emission", Color.Lerp(new Color(0.85f, 0.62f, 0.24f), new Color(1.35f, 0.98f, 0.36f), idle));
                if (_breathPrompt != null)
                    _breathPrompt.text = _breathCompletedBanner ? "SESSION COMPLETE\nNAMASTE" : "4-4-6 LOTUS\nDOCK TO BEGIN";
                return;
            }

            _breathElapsed += dt;
            _breathRemaining = Mathf.Max(0f, _breathRemaining - dt);

            float cycle = _breathElapsed % 14f;
            int phase;
            float breath01;
            int phaseSecLeft;
            string phaseName;
            Color phaseEm;

            if (cycle < 4f)
            {
                phase = 0;
                breath01 = Mathf.SmoothStep(0f, 1f, cycle / 4f);
                phaseSecLeft = Mathf.Clamp(Mathf.CeilToInt(4f - cycle), 1, 4);
                phaseName = "INHALE";
                phaseEm = Color.Lerp(new Color(0.85f, 0.62f, 0.24f), new Color(0.62f, 1.65f, 1.12f), breath01);
            }
            else if (cycle < 8f)
            {
                phase = 1;
                breath01 = 1.0f;
                phaseSecLeft = Mathf.Clamp(Mathf.CeilToInt(8f - cycle), 1, 4);
                phaseName = "HOLD";
                phaseEm = new Color(1.95f, 1.48f, 0.48f);
            }
            else
            {
                phase = 2;
                breath01 = 1f - Mathf.SmoothStep(0f, 1f, (cycle - 8f) / 6f);
                phaseSecLeft = Mathf.Clamp(Mathf.CeilToInt(14f - cycle), 1, 6);
                phaseName = "EXHALE";
                phaseEm = Color.Lerp(new Color(0.85f, 0.56f, 0.28f), new Color(1.65f, 1.24f, 0.44f), breath01);
            }

            if (phase != _lastBreathPhase)
            {
                _lastBreathPhase = phase;
                QMesh.PlaySfx3D("sfx_zen_click", _breathRoot.position, 0.20f, 0.02f, phase == 0 ? 1.14f : (phase == 1 ? 1.0f : 0.84f));
                if (phase == 1)
                {
                    QMesh.SpawnBurst(_breathRoot.position, new Color(1.0f, 0.88f, 0.46f, 0.85f), 10, 0.9f, 0.042f, 0.9f, -0.10f);
                }
            }

            _breathOrb.localScale = Vector3.one * Mathf.Lerp(0.76f, 1.56f, breath01);
            _breathOrb.Rotate(0f, (16f + breath01 * 18f) * dt, 0f);
            if (_breathHalo != null)
            {
                _breathHalo.localScale = Vector3.one * Mathf.Lerp(0.74f, 1.68f, breath01);
                _breathHalo.Rotate(0f, -20f * dt, 0f);
            }
            if (_breathCoreMat != null)
                _breathCoreMat.SetColor("_Emission", phaseEm);

            int remSec = Mathf.CeilToInt(_breathRemaining);
            if (remSec != _lastBreathDisplaySec)
            {
                _lastBreathDisplaySec = remSec;
                _hudDirty = true;
            }
            if (_breathPrompt != null)
            {
                int mins = remSec / 60;
                int secs = remSec % 60;
                _breathPrompt.text = phaseName + "  ·  " + phaseSecLeft + "s\n" + mins.ToString("00") + ":" + secs.ToString("00");
            }

            if (_breathRemaining <= 0f)
            {
                _breathMode = 0;
                _breathCompletedBanner = true;
                _breathBannerTimer = 6.5f;
                SyncControlPlaqueLabels();
                QMesh.PlaySfx3D("sfx_singing_bowl", _breathRoot.position, 0.88f, 0.02f, 1.02f);
                QMesh.SpawnBurst(_breathRoot.position, new Color(1.0f, 0.88f, 0.42f, 0.95f), 28, 2.2f, 0.06f, 1.4f, -0.06f);
                SpawnShimmerRing(_breathRoot.position, new Vector3(PondCenter.x, 0.25f, PondCenter.z), ShimmerGoldEm, 5.4f, 4.4f);
                Haptic(true, 0.28f, 0.12f);
                Haptic(false, 0.28f, 0.12f);
                _hudDirty = true;
            }
        }

        void TossKoiPellet(bool fromLeftHand)
        {
            if (_feedCooldown > 0f || _koiPellets.Count == 0) return;
            _feedCooldown = 0.20f;

            KoiPellet chosen = null;
            float oldestAge = -1f;
            for (int i = 0; i < _koiPellets.Count; i++)
            {
                if (!_koiPellets[i].Active)
                {
                    chosen = _koiPellets[i];
                    break;
                }
                if (_koiPellets[i].Age > oldestAge)
                {
                    oldestAge = _koiPellets[i].Age;
                    chosen = _koiPellets[i];
                }
            }
            if (chosen == null) return;

            Vector3 start;
            if (fromLeftHand && HandL != null)
                start = HandL.position + HandL.forward * 0.08f;
            else if (Head != null)
                start = Head.position + Head.forward * 0.38f - Vector3.up * 0.16f;
            else
                start = new Vector3(0.4f, 1.25f, 0.25f);

            float floatY = PondWaterY + 0.024f;
            Vector3 target = new Vector3(
                PondCenter.x + UnityEngine.Random.Range(-2.9f, 2.9f),
                floatY,
                PondCenter.z + UnityEngine.Random.Range(-2.1f, 2.8f));

            if (fromLeftHand && HandL != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(HandL.forward, Vector3.up);
                if (fwd.sqrMagnitude > 0.01f)
                {
                    Vector3 biased = PondCenter + fwd.normalized * UnityEngine.Random.Range(-1.2f, 2.0f)
                        + new Vector3(UnityEngine.Random.Range(-1.1f, 1.1f), 0f, UnityEngine.Random.Range(-1.1f, 1.1f));
                    target = new Vector3(
                        Mathf.Clamp(biased.x, PondCenter.x - 3.35f, PondCenter.x + 3.35f),
                        floatY,
                        Mathf.Clamp(biased.z, PondCenter.z - 2.35f, PondCenter.z + 3.25f));
                }
            }

            const float flightTime = 0.88f;
            Vector3 delta = target - start;
            Vector3 vel = new Vector3(
                delta.x / flightTime,
                (delta.y + 0.5f * 9.81f * flightTime * flightTime) / flightTime,
                delta.z / flightTime);

            chosen.Pos = start;
            chosen.Vel = vel;
            chosen.Age = 0f;
            chosen.Active = true;
            chosen.Floating = false;
            chosen.T.position = start;
            chosen.T.gameObject.SetActive(true);

            Haptic(fromLeftHand, 0.18f, 0.035f);
        }

        void SpawnWaterRipple(Vector3 pos, float maxRadius, float duration)
        {
            if (_waterRipples.Count == 0) return;
            var r = _waterRipples[_rippleHead];
            _rippleHead = (_rippleHead + 1) % _waterRipples.Count;

            r.Pos = new Vector3(pos.x, PondWaterY + 0.018f, pos.z);
            r.Age = 0f;
            r.Duration = duration;
            r.MaxRadius = maxRadius;
            r.Active = true;
            r.T.position = r.Pos;
            r.T.localScale = new Vector3(0.08f, 0.85f, 0.08f);
            r.Mat.SetColor("_Emission", RippleBaseEm);
            r.Mat.SetFloat("_RimStr", 1.05f);
            r.T.gameObject.SetActive(true);
        }

        void TickKoiAndPellets(float dt, float t)
        {
            float floatY = PondWaterY + 0.024f;

            // 1. Update ballistic flight & pond floating of blossom pellets
            for (int i = 0; i < _koiPellets.Count; i++)
            {
                var p = _koiPellets[i];
                if (!p.Active) continue;
                p.Age += dt;
                if (p.Age > 26f)
                {
                    p.Active = false;
                    p.T.gameObject.SetActive(false);
                    continue;
                }

                if (!p.Floating)
                {
                    p.Vel.y -= 9.81f * dt;
                    p.Pos += p.Vel * dt;
                    if (p.Pos.y <= floatY)
                    {
                        p.Pos.y = floatY;
                        p.Pos.x = Mathf.Clamp(p.Pos.x, PondCenter.x - 3.55f, PondCenter.x + 3.55f);
                        p.Pos.z = Mathf.Clamp(p.Pos.z, PondCenter.z - 2.65f, PondCenter.z + 3.45f);
                        p.Vel = Vector3.zero;
                        p.Floating = true;
                        SpawnWaterRipple(p.Pos, 0.84f, 1.38f);
                        QMesh.PlaySfx3D("sfx_water_splash", p.Pos, 0.56f, 0.10f, 1.18f);
                        QMesh.SpawnBurst(p.Pos + Vector3.up * 0.04f, new Color(0.72f, 0.96f, 1.0f, 0.90f), 14, 1.9f, 0.042f, 0.48f, 0.95f);
                    }
                    p.T.position = p.Pos;
                }
                else
                {
                    float bobY = floatY + Mathf.Sin(t * 3.0f + p.BobPhase) * 0.015f;
                    p.T.position = new Vector3(p.Pos.x, bobY, p.Pos.z);
                    p.T.Rotate(0f, 38f * dt, 0f);
                }
            }

            // 2. Steer all 8 GPU Spine-Flexing Nishikigoi Koi toward closest floating pellet or serene pond orbit
            for (int i = 0; i < _kois.Count; i++)
            {
                var k = _kois[i];
                KoiPellet closest = null;
                float bestSq = float.MaxValue;

                for (int j = 0; j < _koiPellets.Count; j++)
                {
                    var p = _koiPellets[j];
                    if (!p.Active || !p.Floating) continue;
                    float dx = p.Pos.x - k.Pos.x;
                    float dz = p.Pos.z - k.Pos.z;
                    float sq = dx * dx + dz * dz;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        closest = p;
                    }
                }

                Vector3 desiredDir;
                float targetSpeed;

                if (closest != null)
                {
                    Vector3 toPellet = new Vector3(closest.Pos.x - k.Pos.x, 0f, closest.Pos.z - k.Pos.z);
                    float dist = toPellet.magnitude;
                    if (dist < 0.38f)
                    {
                        Vector3 eatPos = closest.Pos;
                        closest.Active = false;
                        closest.Floating = false;
                        closest.T.gameObject.SetActive(false);

                        _koiFedCount++;
                        _hudDirty = true;

                        SpawnWaterRipple(eatPos, 1.56f, 1.85f);
                        SpawnWaterRipple(eatPos, 0.92f, 1.22f);
                        QMesh.PlaySfx3D("sfx_water_splash", eatPos, 0.86f, 0.10f, 0.96f);
                        QMesh.SpawnBurst(eatPos + Vector3.up * 0.05f, new Color(0.75f, 0.98f, 1.0f, 0.95f), 22, 2.5f, 0.052f, 0.62f, 1.05f);
                        QMesh.SpawnBurst(eatPos + Vector3.up * 0.06f, new Color(1.0f, 0.86f, 0.56f, 0.90f), 8, 1.6f, 0.036f, 0.55f, 0.35f);
                        Haptic(true, 0.16f, 0.045f);
                        desiredDir = k.Dir;
                        targetSpeed = k.Speed * k.R;
                    }
                    else
                    {
                        desiredDir = toPellet / Mathf.Max(0.001f, dist);
                        targetSpeed = 1.72f + (i % 3) * 0.24f;
                    }
                }
                else
                {
                    float a = t * k.Speed + k.Phase;
                    Vector3 orbitTarget = k.Ctr + new Vector3(Mathf.Cos(a) * k.R, 0f, Mathf.Sin(a) * k.R);
                    Vector3 orbitTan = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)).normalized;
                    Vector3 toOrbit = orbitTarget - k.Pos;
                    toOrbit.y = 0f;
                    desiredDir = (orbitTan * 0.85f + toOrbit * 0.95f).normalized;
                    targetSpeed = Mathf.Lerp(k.Speed * k.R, 1.22f, Mathf.Clamp01(toOrbit.magnitude * 0.35f));
                }

                if (desiredDir.sqrMagnitude > 0.0001f)
                    k.Dir = Vector3.RotateTowards(k.Dir, desiredDir, (closest != null ? 4.4f : 2.6f) * dt, 0f).normalized;
                k.CurSpeed = Mathf.Lerp(k.CurSpeed, targetSpeed, Mathf.Clamp01(dt * 3.8f));
                k.Pos += k.Dir * (k.CurSpeed * dt);
                k.Pos.y = 0.044f + Mathf.Sin(t * 2.1f + k.Phase) * 0.008f;

                // Keep all Koi smoothly inside the stone-framed pond basin
                k.Pos.x = Mathf.Clamp(k.Pos.x, PondCenter.x - 3.65f, PondCenter.x + 3.65f);
                k.Pos.z = Mathf.Clamp(k.Pos.z, PondCenter.z - 2.95f, PondCenter.z + 3.55f);

                // GPU vertex spine-flexing (animMode: 2) drives the body/tail swish; boost swim frequency when darting to pellets!
                if (k.Mat != null)
                {
                    float burst01 = Mathf.Clamp01((k.CurSpeed - 0.65f) / 1.35f);
                    k.Mat.SetFloat("_AnimSpeed", Mathf.Lerp(5.5f, 9.6f, burst01));
                    k.Mat.SetFloat("_AnimAmp", Mathf.Lerp(0.085f, 0.115f, burst01));
                }

                k.T.position = k.Pos;
                k.T.rotation = Quaternion.LookRotation(k.Dir, Vector3.up);
                if (k.BodyPivot != null)
                {
                    float roll = Mathf.Sin(t * (3.2f + k.CurSpeed * 1.8f) + k.Phase) * 4.5f;
                    k.BodyPivot.localEulerAngles = new Vector3(0f, 0f, roll);
                }
            }
        }

        void TickWaterRipples(float dt)
        {
            for (int i = 0; i < _waterRipples.Count; i++)
            {
                var r = _waterRipples[i];
                if (!r.Active) continue;

                r.Age += dt;
                if (r.Age >= r.Duration)
                {
                    r.Active = false;
                    r.T.gameObject.SetActive(false);
                    continue;
                }

                float u = r.Age / r.Duration;
                float ease = 1f - (1f - u) * (1f - u);
                float rad = Mathf.Lerp(0.08f, r.MaxRadius, ease);
                float fade = (1f - u) * (1f - u);

                r.T.localScale = new Vector3(rad, Mathf.Lerp(0.85f, 0.04f, u), rad);
                r.Mat.SetColor("_Emission", RippleBaseEm * fade);
                r.Mat.SetFloat("_RimStr", 1.05f * fade);
            }
        }

        void TickTeaSteam(float dt, float t)
        {
            Vector3 headPos = Head != null ? Head.position : new Vector3(0f, 1.6f, -1.6f);
            for (int i = 0; i < _steamWisps.Count; i++)
            {
                var w = _steamWisps[i];
                w.Age += dt;
                if (w.Age >= w.Life) w.Age -= w.Life;

                float u = w.Age / w.Life;
                float rise = w.Age * w.RiseSpeed;
                float curlX = Mathf.Sin(t * 1.45f + w.Phase + u * 3.2f) * (0.016f + u * 0.028f) + w.DriftX * u;
                float curlZ = Mathf.Cos(t * 1.20f + w.Phase + u * 2.8f) * (0.016f + u * 0.028f) + w.DriftZ * u;

                Vector3 pos = w.Origin + new Vector3(curlX, rise, curlZ);
                w.T.position = pos;

                Vector3 toHead = headPos - pos;
                if (toHead.sqrMagnitude > 0.001f)
                {
                    Vector3 lookDir = -toHead.normalized;
                    Vector3 upVec = Mathf.Abs(lookDir.y) > 0.98f ? Vector3.forward : Vector3.up;
                    w.T.rotation = Quaternion.LookRotation(lookDir, upVec);
                }

                float scale = w.BaseScale * Mathf.Lerp(0.55f, 2.35f, u);
                w.T.localScale = Vector3.one * scale;

                float alpha = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.35f) * 0.26f;
                w.Mat.SetColor("_Color", new Color(0.92f, 0.97f, 0.94f, alpha));
            }
        }

        void TickFireflies(float dt, float t, bool twilightOrNight)
        {
            bool extL = HandL != null && Head != null && Vector3.Distance(HandL.position, Head.position) > 0.30f;
            bool extR = HandR != null && Head != null && Vector3.Distance(HandR.position, Head.position) > 0.30f;

            for (int i = 0; i < _fireflies.Count; i++)
            {
                var ff = _fireflies[i];
                if (ff.ForceVisibleTimer > 0f) ff.ForceVisibleTimer = Mathf.Max(0f, ff.ForceVisibleTimer - dt);

                bool visible = twilightOrNight || ff.ForceVisibleTimer > 0f;
                if (ff.T.gameObject.activeSelf != visible)
                    ff.T.gameObject.SetActive(visible);
                if (!visible) continue;

                float wanderScale = ff.ForceVisibleTimer > 0f ? 0.28f : 0.72f;
                Vector3 targetPos = ff.HomePos + new Vector3(
                    Mathf.Sin(t * 1.15f + ff.Phase) * wanderScale,
                    Mathf.Cos(t * 1.35f + ff.Phase * 1.7f) * (wanderScale * 0.55f),
                    Mathf.Sin(t * 0.92f + ff.Phase * 2.3f) * wanderScale);

                Transform attractHand = null;
                if (ff.ForceVisibleTimer <= 0f)
                {
                    float reachLimit = (i < 14) ? 9.0f : 5.5f;
                    float dL = extL ? Vector3.Distance(ff.Pos, HandL.position) : 999f;
                    float dR = extR ? Vector3.Distance(ff.Pos, HandR.position) : 999f;

                    if (extL && extR)
                    {
                        if ((i % 2 == 0 && dL < reachLimit) || dL < dR * 0.7f)
                            attractHand = dL < reachLimit ? HandL : (dR < reachLimit ? HandR : null);
                        else if (dR < reachLimit)
                            attractHand = HandR;
                    }
                    else if (extL && dL < reachLimit)
                        attractHand = HandL;
                    else if (extR && dR < reachLimit)
                        attractHand = HandR;
                }

                float lerpRate = ff.ForceVisibleTimer > 0f ? 2.65f : 1.15f;
                if (attractHand != null)
                {
                    float ang = t * ff.OrbitSpeed + ff.Phase;
                    targetPos = attractHand.position + new Vector3(
                        Mathf.Cos(ang) * ff.OrbitR,
                        0.07f + Mathf.Sin(t * ff.BobFreq + ff.Phase) * 0.065f,
                        Mathf.Sin(ang) * ff.OrbitR);
                    lerpRate = 2.15f;
                }

                ff.Pos = Vector3.Lerp(ff.Pos, targetPos, Mathf.Clamp01(dt * lerpRate));
                ff.T.position = ff.Pos;

                float twinkle = 0.72f + 0.42f * Mathf.Sin(t * 4.6f + ff.Phase);
                ff.T.localScale = Vector3.one * twinkle;
            }
        }

        void TickBambooRake(float dt)
        {
            if (_rakeRoot == null) return;

            bool nearL = HandL != null && _heldL == null && DistanceToRakeHandle(HandL.position) < 0.38f;
            bool nearR = HandR != null && _heldR == null && DistanceToRakeHandle(HandR.position) < 0.38f;

            if (_rakeGripMat != null)
            {
                bool cue = _rakeHeldBy != 0 || nearL || nearR;
                _rakeGripMat.SetColor("_Emission", cue ? new Color(0.45f, 0.30f, 0.08f, 1f) : new Color(0.10f, 0.06f, 0.01f, 1f));
            }

            if (_rakeHeldBy == 0)
            {
                if (GripL && nearL)
                {
                    _rakeHeldBy = 1;
                    _hasLastPhysRake = false;
                    QMesh.PlaySfx3D("sfx_zen_click", _rakeRoot.position, 0.45f, 0.08f, 0.92f);
                    Haptic(true, 0.25f, 0.05f);
                }
                else if (GripR && nearR)
                {
                    _rakeHeldBy = 2;
                    _hasLastPhysRake = false;
                    QMesh.PlaySfx3D("sfx_zen_click", _rakeRoot.position, 0.45f, 0.08f, 0.92f);
                    Haptic(false, 0.25f, 0.05f);
                }
                else
                {
                    _rakeRoot.position = Vector3.Lerp(_rakeRoot.position, RakeRestPos, Mathf.Clamp01(dt * 4.8f));
                    _rakeRoot.rotation = Quaternion.Slerp(_rakeRoot.rotation, Quaternion.Euler(RakeRestEuler), Mathf.Clamp01(dt * 4.8f));
                }
                return;
            }

            bool holding = (_rakeHeldBy == 1) ? GripL : GripR;
            Transform hand = (_rakeHeldBy == 1) ? HandL : HandR;
            if (!holding || hand == null)
            {
                _rakeHeldBy = 0;
                _hasLastPhysRake = false;
                QMesh.PlaySfx3D("sfx_zen_click", _rakeRoot.position, 0.38f, 0.06f, 1.16f);
                return;
            }

            _rakeRoot.position = Vector3.Lerp(_rakeRoot.position, hand.position, Mathf.Clamp01(dt * 28f));
            _rakeRoot.rotation = Quaternion.Slerp(_rakeRoot.rotation, hand.rotation * Quaternion.Euler(22f, 0f, 0f), Mathf.Clamp01(dt * 28f));

            if (_rakeTineCenter == null) return;
            Vector3 tinePos = _rakeTineCenter.position;
            if (tinePos.y <= 0.44f && IsValidSandPoint(tinePos))
            {
                Vector3 groundPt = new Vector3(tinePos.x, 0.015f, tinePos.z);
                if (!_hasLastPhysRake)
                {
                    _lastPhysRakePos = groundPt;
                    _hasLastPhysRake = true;
                }
                else
                {
                    Vector3 delta = groundPt - _lastPhysRakePos;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist >= 0.16f)
                    {
                        var ridge = _ridgePool[_ridgeHead];
                        _ridgeHead = (_ridgeHead + 1) % MaxPhysicalRidges;
                        ridge.position = groundPt;
                        ridge.rotation = Quaternion.LookRotation(delta / dist, Vector3.up);
                        ridge.gameObject.SetActive(true);

                        _lastPhysRakePos = groundPt;
                        Haptic(_rakeHeldBy == 1, 0.14f, 0.03f);
                        QMesh.SpawnBurst(groundPt + Vector3.up * 0.03f, new Color(0.96f, 0.93f, 0.85f, 0.72f), 4, 0.55f, 0.024f, 0.32f, 0.85f);
                        if (_sfxSrc != null && _sandClip != null)
                        {
                            _sfxSrc.pitch = UnityEngine.Random.Range(0.84f, 1.14f);
                            _sfxSrc.PlayOneShot(_sandClip, 0.28f * QMesh.SfxVolume);
                        }
                    }
                }
            }
            else
            {
                _hasLastPhysRake = false;
            }
        }

        float DistanceToRakeHandle(Vector3 worldPt)
        {
            Vector3 a = _rakeRoot.TransformPoint(new Vector3(0f, 0f, -0.34f));
            Vector3 b = _rakeRoot.TransformPoint(new Vector3(0f, 0f, 0.42f));
            Vector3 ab = b - a;
            float abSq = ab.sqrMagnitude;
            if (abSq < 1e-5f) return Vector3.Distance(worldPt, a);
            float u = Mathf.Clamp01(Vector3.Dot(worldPt - a, ab) / abSq);
            return Vector3.Distance(worldPt, a + ab * u);
        }

        void TickSkyLanterns(float dt, float t, bool visible)
        {
            for (int i = 0; i < _skyLanterns.Count; i++)
            {
                var lan = _skyLanterns[i];
                if (lan.T.gameObject.activeSelf != visible)
                    lan.T.gameObject.SetActive(visible);
                if (!visible) continue;

                lan.Y += lan.RiseSpeed * dt;
                if (lan.Y > 24f) lan.Y = 1.4f;

                float swayX = Mathf.Sin(t * lan.SwayFreq + lan.Phase) * lan.SwayAmp;
                float swayZ = Mathf.Cos(t * (lan.SwayFreq * 0.82f) + lan.Phase * 1.3f) * (lan.SwayAmp * 0.7f);
                lan.T.position = new Vector3(lan.BasePos.x + swayX, lan.Y, lan.BasePos.z + swayZ);
                lan.T.localEulerAngles = new Vector3(
                    Mathf.Sin(t * 0.7f + lan.Phase) * 3.5f,
                    t * 10f + lan.Phase * 57.3f,
                    Mathf.Cos(t * 0.6f + lan.Phase) * 3.5f);
            }
        }

        bool TickSingingBowl(float dt, bool trigPressedR, bool malletActive)
        {
            if (_bowlCooldown > 0f) _bowlCooldown -= dt;

            Vector3 bowlCenter = BowlPos + new Vector3(0f, 0.13f, 0f);
            float distL = HandL != null ? Vector3.Distance(HandL.position, bowlCenter) : 99f;
            float distR = HandR != null ? Vector3.Distance(HandR.position, bowlCenter) : 99f;
            float distMallet = (malletActive && _malletTip != null) ? Vector3.Distance(_malletTip.position, bowlCenter) : 99f;

            bool nearL = distL < 0.25f;
            bool nearR = distR < 0.25f;
            bool nearMallet = distMallet < 0.22f;

            bool triggeredByTrigger = false;
            if (_bowlCooldown <= 0f)
            {
                if (nearMallet && !_malletNearBowl)
                {
                    RingSingingBowl(false);
                }
                else if (nearL && !_handNearBowlL)
                {
                    RingSingingBowl(true);
                }
                else if (nearR && !_handNearBowlR)
                {
                    RingSingingBowl(false);
                }
                else if (trigPressedR && (distR < 0.85f || distMallet < 0.85f || IsRayNearPoint(HandR, bowlCenter, 0.34f, 3.2f)))
                {
                    RingSingingBowl(false);
                    triggeredByTrigger = true;
                }
            }
            _handNearBowlL = nearL;
            _handNearBowlR = nearR;
            _malletNearBowl = nearMallet;

            if (_bowlGlowTimer > 0f)
            {
                _bowlGlowTimer = Mathf.Max(0f, _bowlGlowTimer - dt);
                float g = _bowlGlowTimer / 3.0f;
                if (_bowlMat != null)
                    _bowlMat.SetColor("_Emission", Color.Lerp(BowlBaseEm, new Color(1.95f, 1.38f, 0.36f, 1f), g * g));
            }

            if (_bowlHapticTimer > 0f)
            {
                _bowlHapticTimer = Mathf.Max(0f, _bowlHapticTimer - dt);
                _bowlHapticPulse -= dt;
                if (_bowlHapticPulse <= 0f)
                {
                    _bowlHapticPulse = 0.11f;
                    float amp = 0.08f + 0.20f * (_bowlHapticTimer / 0.65f);
                    Haptic(_bowlHapticLeft, amp, 0.075f);
                }
            }

            return triggeredByTrigger;
        }

        bool TickTempleBell(float dt, bool trigPressedR, bool malletActive)
        {
            if (_bellCooldown > 0f) _bellCooldown -= dt;

            if (_bellPivot != null)
            {
                float accel = -14.5f * _bellSwingAngle - 1.35f * _bellSwingVel;
                _bellSwingVel += accel * dt;
                _bellSwingAngle += _bellSwingVel * dt;
                _bellPivot.localEulerAngles = new Vector3(0f, 0f, _bellSwingAngle);
            }

            if (_bellGlowTimer > 0f)
            {
                _bellGlowTimer = Mathf.Max(0f, _bellGlowTimer - dt);
                float g = _bellGlowTimer / 2.8f;
                if (_bellMat != null)
                    _bellMat.SetColor("_Emission", Color.Lerp(BellBaseEm, new Color(1.45f, 1.15f, 0.38f, 1f), g * g));
            }

            if (_bellHitPoint == null) return false;
            Vector3 bellPos = _bellHitPoint.position;
            float distL = HandL != null ? Vector3.Distance(HandL.position, bellPos) : 99f;
            float distR = HandR != null ? Vector3.Distance(HandR.position, bellPos) : 99f;
            float distMallet = (malletActive && _malletTip != null) ? Vector3.Distance(_malletTip.position, bellPos) : 99f;

            bool nearL = distL < 0.38f;
            bool nearR = distR < 0.38f;
            bool nearMallet = distMallet < 0.36f;

            bool triggeredByTrigger = false;
            if (_bellCooldown <= 0f)
            {
                if (nearMallet && !_malletNearBell)
                {
                    float speed = Mathf.Clamp(ThrowVelR.magnitude, 0.8f, 3.0f);
                    StrikeTempleBell(false, speed * 0.55f);
                }
                else if (nearL && !_handNearBellL)
                {
                    StrikeTempleBell(true, 0.95f);
                }
                else if (nearR && !_handNearBellR)
                {
                    StrikeTempleBell(false, 0.95f);
                }
                else if (trigPressedR && (distR < 0.95f || IsRayNearPoint(HandR, bellPos, 0.44f, 4.8f)))
                {
                    StrikeTempleBell(false, 1.0f);
                    triggeredByTrigger = true;
                }
            }
            _handNearBellL = nearL;
            _handNearBellR = nearR;
            _malletNearBell = nearMallet;

            return triggeredByTrigger;
        }

        void TickShimmerRings(float dt)
        {
            for (int i = 0; i < _shimmerRings.Count; i++)
            {
                var ring = _shimmerRings[i];
                if (!ring.Active) continue;

                ring.Age += dt;
                if (ring.Age >= ring.Duration)
                {
                    ring.Active = false;
                    ring.T.gameObject.SetActive(false);
                    continue;
                }

                float u = ring.Age / ring.Duration;
                float ease = 1f - (1f - u) * (1f - u);
                float radius = Mathf.Lerp(0.18f, ring.MaxRadius, ease);
                float heightScale = Mathf.Lerp(0.95f, 0.06f, u);
                float fade = (1f - u) * (1f - u);

                ring.T.position = Vector3.Lerp(ring.StartPos, ring.TargetPos, ease);
                ring.T.localScale = new Vector3(radius, heightScale, radius);
                ring.Mat.SetColor("_Emission", ring.BaseEm * fade);
                ring.Mat.SetFloat("_RimStr", 1.15f * fade);
            }
        }

        void SpawnShimmerRing(Vector3 startPos, Vector3 targetPos, Color baseEm, float maxRadius, float duration)
        {
            if (_shimmerRings.Count == 0) return;
            var ring = _shimmerRings[_shimmerHead];
            _shimmerHead = (_shimmerHead + 1) % _shimmerRings.Count;
            ring.Age = 0f;
            ring.Duration = duration;
            ring.MaxRadius = maxRadius;
            ring.StartPos = startPos;
            ring.TargetPos = targetPos;
            ring.BaseEm = baseEm;
            ring.Active = true;
            ring.T.position = startPos;
            ring.T.localScale = new Vector3(0.18f, 0.95f, 0.18f);
            ring.Mat.SetColor("_Emission", baseEm);
            ring.Mat.SetFloat("_RimStr", 1.15f);
            ring.T.gameObject.SetActive(true);
        }

        static bool IsRayNearPoint(Transform origin, Vector3 targetPos, float radius, float maxDist)
        {
            if (origin == null) return false;
            Vector3 toPt = targetPos - origin.position;
            float along = Vector3.Dot(toPt, origin.forward);
            if (along < 0.05f || along > maxDist) return false;
            Vector3 closest = origin.position + origin.forward * along;
            return (closest - targetPos).sqrMagnitude < radius * radius;
        }

        void RingSingingBowl(bool isLeft)
        {
            _bowlCooldown = 0.85f;
            _bowlGlowTimer = 3.0f;
            _bowlHapticTimer = 0.65f;
            _bowlHapticPulse = 0.09f;
            _bowlHapticLeft = isLeft;

            Vector3 origin = BowlPos + new Vector3(0f, 0.16f, 0f);
            QMesh.PlaySfx3D("sfx_singing_bowl", origin, 0.94f, 0.03f, 1.0f);

            Haptic(isLeft, 0.36f, 0.14f);
            Haptic(!isLeft, 0.14f, 0.08f);

            SpawnShimmerRing(origin, new Vector3(PondCenter.x, 0.18f, PondCenter.z), ShimmerGoldEm, 5.2f, 4.2f);
            QMesh.SpawnBurst(origin, new Color(1.0f, 0.88f, 0.42f, 0.92f), 20, 1.45f, 0.044f, 1.05f, -0.14f);
            QMesh.SpawnBurst(origin + Vector3.up * 0.12f, new Color(1.0f, 0.76f, 0.86f, 0.85f), 8, 0.95f, 0.048f, 1.8f, 0.04f);
        }

        void StrikeTempleBell(bool isLeft, float strength)
        {
            _bellCooldown = 0.95f;
            _bellGlowTimer = 2.8f;
            _bellSwingVel += (isLeft ? -1f : 1f) * Mathf.Clamp(38f * strength, 24f, 68f);

            Vector3 origin = _bellHitPoint != null ? _bellHitPoint.position : (BellFramePos + new Vector3(0f, 1.25f, 0f));
            QMesh.PlaySfx3D("sfx_zen_chime", origin, 0.95f, 0.03f, 0.92f);

            Haptic(isLeft, 0.40f, 0.14f);
            Haptic(!isLeft, 0.18f, 0.09f);

            SpawnShimmerRing(origin, new Vector3(PondCenter.x, 0.45f, PondCenter.z), ShimmerJadeEm, 5.8f, 4.5f);
            QMesh.SpawnBurst(origin, new Color(0.98f, 0.86f, 0.44f, 0.92f), 24, 1.9f, 0.050f, 1.15f, -0.08f);
        }

        void TickSandRake(bool holdingTriggerR)
        {
            if (_heldR != null || _rakeHeldBy == 2 || IsUiHover || IsMenuOpen)
            {
                if (_rakeCursor != null && _rakeCursor.gameObject.activeSelf) _rakeCursor.gameObject.SetActive(false);
                _hasLastRake = false;
                return;
            }

            Vector3 hit;
            bool validSand = TryRaycastSandBed(out hit);
            if (_rakeCursor != null)
            {
                if (_rakeCursor.gameObject.activeSelf != validSand) _rakeCursor.gameObject.SetActive(validSand);
                if (validSand)
                {
                    _rakeCursor.position = new Vector3(hit.x, 0.022f, hit.z);
                    float cs = holdingTriggerR ? 1.28f : 0.94f;
                    _rakeCursor.localScale = new Vector3(cs, 0.5f, cs);
                }
            }

            if (!holdingTriggerR || !validSand)
            {
                _hasLastRake = false;
                return;
            }

            if (!_hasLastRake || (hit - _lastRakePos).sqrMagnitude >= 0.21f * 0.21f)
            {
                var furrow = _sandPool[_sandHead];
                _sandHead = (_sandHead + 1) % MaxSandTrail;

                furrow.position = new Vector3(hit.x, 0.015f, hit.z);
                if (_hasLastRake)
                {
                    Vector3 dir = hit - _lastRakePos;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 1e-4f)
                        furrow.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
                else if (HandR != null)
                {
                    Vector3 fwd = Vector3.ProjectOnPlane(HandR.forward, Vector3.up);
                    furrow.rotation = fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd.normalized, Vector3.up) : Quaternion.identity;
                }
                furrow.gameObject.SetActive(true);

                _lastRakePos = hit;
                _hasLastRake = true;

                Haptic(false, 0.13f, 0.028f);
                QMesh.SpawnBurst(new Vector3(hit.x, 0.04f, hit.z), new Color(0.96f, 0.93f, 0.86f, 0.72f), 4, 0.50f, 0.024f, 0.34f, 0.85f);
                if (_sfxSrc != null && _sandClip != null)
                {
                    _sfxSrc.pitch = UnityEngine.Random.Range(0.90f, 1.14f);
                    _sfxSrc.PlayOneShot(_sandClip, 0.25f * QMesh.SfxVolume);
                }
            }
        }

        bool TryRaycastSandBed(out Vector3 hit)
        {
            hit = Vector3.zero;
            if (HandR != null && TryIntersectSandPlane(HandR.position, HandR.forward, out hit))
                return true;
            if (Head != null && TryIntersectSandPlane(Head.position, Head.forward, out hit))
                return true;
            return false;
        }

        bool TryIntersectSandPlane(Vector3 origin, Vector3 dir, out Vector3 hit)
        {
            hit = Vector3.zero;
            if (dir.y >= -0.04f) return false;
            float tHit = -origin.y / dir.y;
            if (tHit < 0.45f || tHit > 21f) return false;

            Vector3 p = origin + dir * tHit;
            if (!IsValidSandPoint(p)) return false;

            hit = p;
            return true;
        }

        static bool IsValidSandPoint(Vector3 p)
        {
            if (p.x < -12.0f || p.x > 12.0f || p.z < 0.78f || p.z > 23.6f) return false;
            // Exclude animated Koi Pond & mossy shoreline boulders
            if (Mathf.Abs(p.x - PondCenter.x) < (PondHalfSize + 0.85f) && Mathf.Abs(p.z - PondCenter.z) < (PondHalfSize + 0.85f))
                return false;
            // Exclude wooden pond pier deck
            if (IsOnPier(p.x, p.z)) return false;
            // Exclude Sanzon-seki mossy photogrammetry boulder island
            float rx = p.x - RockIslandCenter.x;
            float rz = p.z - RockIslandCenter.z;
            if (rx * rx + rz * rz < 1.85f * 1.85f) return false;
            return true;
        }

        static bool IsOverPond(Vector3 p)
        {
            return Mathf.Abs(p.x - PondCenter.x) < PondHalfSize && Mathf.Abs(p.z - PondCenter.z) < PondHalfSize;
        }

        void ClearSandTrails()
        {
            for (int i = 0; i < _sandPool.Count; i++)
            {
                if (_sandPool[i].gameObject.activeSelf)
                    _sandPool[i].gameObject.SetActive(false);
            }
            for (int i = 0; i < _ridgePool.Count; i++)
            {
                if (_ridgePool[i].gameObject.activeSelf)
                    _ridgePool[i].gameObject.SetActive(false);
            }
            _sandHead = 0;
            _ridgeHead = 0;
            _hasLastRake = false;
            _hasLastPhysRake = false;

            Haptic(true, 0.22f, 0.05f);
            QMesh.PlaySfx3D("sfx_zen_click", PlaquePos, 0.48f, 0.06f, 0.90f);
            if (_sfxSrc != null && _sandClip != null)
            {
                _sfxSrc.pitch = 0.78f;
                _sfxSrc.PlayOneShot(_sandClip, 0.42f * QMesh.SfxVolume);
            }
        }

        void TickRiverStones(float dt, bool canGrab)
        {
            if (canGrab)
            {
                if (_rakeHeldBy != 1)
                    HandleStoneGrab(true, HandL, ThrowVelL, GripL, ref _heldL);
                if (_rakeHeldBy != 2)
                    HandleStoneGrab(false, HandR, ThrowVelR, GripR, ref _heldR);
            }

            bool anySettled = false;
            for (int i = 0; i < _stones.Count; i++)
            {
                var s = _stones[i];
                if (s.HeldL || s.HeldR || s.Resting) continue;
                s.Vel.y -= 9.81f * dt;
                Vector3 p = s.Pos + s.Vel * dt;

                bool overTable = IsOverTable(p);
                bool overPier = !overTable && IsOnPier(p.x, p.z);
                bool overPond = !overTable && !overPier && IsOverPond(p);
                float supportY = overTable ? TableTopY : (overPier ? 0.377f : (p.z < 0.55f ? 0.42f : (overPond ? 0.012f : 0.0f)));

                if (overPond && !s.Splashed && p.y <= PondWaterY + 0.02f)
                {
                    s.Splashed = true;
                    SpawnWaterRipple(p, 1.38f, 1.65f);
                    QMesh.PlaySfx3D("sfx_water_splash", p, 0.78f, 0.12f, 0.92f);
                    QMesh.SpawnBurst(new Vector3(p.x, PondWaterY + 0.03f, p.z), new Color(0.74f, 0.96f, 1.0f, 0.94f), 18, 2.2f, 0.048f, 0.56f, 1.0f);
                    s.Vel *= 0.25f;
                }

                for (int j = 0; j < _stones.Count; j++)
                {
                    if (i == j || _stones[j].HeldL || _stones[j].HeldR) continue;
                    var other = _stones[j];
                    float dx = p.x - other.Pos.x;
                    float dz = p.z - other.Pos.z;
                    float dXZ = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dXZ < (s.Radius + other.Radius) * 0.65f && s.Pos.y >= other.Pos.y)
                        supportY = Mathf.Max(supportY, other.Pos.y + other.HalfH);
                }

                if (p.y <= supportY + s.HalfH)
                {
                    p.y = supportY + s.HalfH;
                    if (Mathf.Abs(s.Vel.y) > 0.35f)
                    {
                        if (!overPond)
                            QMesh.PlaySfx3D("sfx_rock_grab", p, Mathf.Clamp(Mathf.Abs(s.Vel.y) * 0.28f, 0.18f, 0.72f), 0.10f, 1.12f);
                        s.Vel.y = Mathf.Abs(s.Vel.y) * 0.18f;
                        s.Vel.x *= 0.5f;
                        s.Vel.z *= 0.5f;
                    }
                    else
                    {
                        s.Vel = Vector3.zero;
                        s.Resting = true;
                        anySettled = true;
                    }
                }
                s.Pos = p;
                s.T.position = p;
            }

            if (anySettled)
                UpdateCairnRecord(true);
        }

        void HandleStoneGrab(bool isLeft, Transform hand, Vector3 throwVel, bool gripping, ref Stone held)
        {
            if (hand == null) return;
            if (gripping && held == null)
            {
                float bestD = 0.26f;
                for (int i = 0; i < _stones.Count; i++)
                {
                    if (_stones[i].HeldL || _stones[i].HeldR) continue;
                    float d = Vector3.Distance(hand.position, _stones[i].Pos);
                    if (d < bestD) { bestD = d; held = _stones[i]; }
                }
                if (held != null)
                {
                    held.Resting = false;
                    held.Splashed = false;
                    if (isLeft) held.HeldL = true; else held.HeldR = true;
                    WakeStonesAbove(held);
                    UpdateCairnRecord(false);
                    QMesh.PlaySfx3D("sfx_rock_grab", held.Pos, 0.64f, 0.08f, 0.96f);
                    Haptic(isLeft, 0.24f, 0.045f);
                }
            }
            else if (held != null)
            {
                if (!gripping)
                {
                    if (isLeft) held.HeldL = false; else held.HeldR = false;
                    held.Vel = Vector3.ClampMagnitude(throwVel * 0.88f, 6.5f);
                    held = null;
                }
                else
                {
                    held.Pos = Vector3.Lerp(held.Pos, hand.position, 0.55f);
                    held.T.position = held.Pos;
                    held.Vel = Vector3.zero;
                }
            }
        }

        void WakeStonesAbove(Stone removed)
        {
            for (int i = 0; i < _stones.Count; i++)
            {
                var other = _stones[i];
                if (other == removed || other.HeldL || other.HeldR || !other.Resting) continue;
                if (other.Pos.y > removed.Pos.y)
                {
                    float dx = other.Pos.x - removed.Pos.x;
                    float dz = other.Pos.z - removed.Pos.z;
                    float reach = (other.Radius + removed.Radius) * 0.85f;
                    if (dx * dx + dz * dz < reach * reach)
                        other.Resting = false;
                }
            }
        }

        static bool IsOverTable(Vector3 p)
        {
            return p.x > -0.78f && p.x < 0.78f && p.z > -0.76f && p.z < 0.06f;
        }

        void UpdateCairnRecord(bool allowChime)
        {
            int count = _stones.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++) _cairnOrder[i] = i;
            for (int i = 1; i < count; i++)
            {
                int key = _cairnOrder[i];
                float keyY = _stones[key].Pos.y;
                int j = i - 1;
                while (j >= 0 && _stones[_cairnOrder[j]].Pos.y > keyY)
                {
                    _cairnOrder[j + 1] = _cairnOrder[j];
                    j--;
                }
                _cairnOrder[j + 1] = key;
            }

            int tallest = 0;
            for (int oi = 0; oi < count; oi++)
            {
                int idx = _cairnOrder[oi];
                _cairnDepth[idx] = 0;
                var s = _stones[idx];
                if (!s.Resting || s.HeldL || s.HeldR || !IsOverTable(s.Pos)) continue;

                int depth = 0;
                if (Mathf.Abs((s.Pos.y - s.HalfH) - TableTopY) < 0.028f)
                {
                    depth = 1;
                }
                else
                {
                    int bestSupport = 0;
                    for (int oj = 0; oj < oi; oj++)
                    {
                        int jIdx = _cairnOrder[oj];
                        if (_cairnDepth[jIdx] <= 0) continue;
                        var below = _stones[jIdx];
                        float dx = s.Pos.x - below.Pos.x;
                        float dz = s.Pos.z - below.Pos.z;
                        float maxReach = (s.Radius + below.Radius) * 0.72f;
                        if (dx * dx + dz * dz < maxReach * maxReach &&
                            Mathf.Abs((s.Pos.y - s.HalfH) - (below.Pos.y + below.HalfH)) < 0.028f)
                        {
                            if (_cairnDepth[jIdx] > bestSupport) bestSupport = _cairnDepth[jIdx];
                        }
                    }
                    if (bestSupport > 0) depth = bestSupport + 1;
                }

                _cairnDepth[idx] = depth;
                if (depth > tallest) tallest = depth;
            }

            if (tallest != _cairnCount)
            {
                _cairnCount = tallest;
                _hudDirty = true;
            }

            if (_cairnCount > _bestCairn)
            {
                _bestCairn = _cairnCount;
                PlayerPrefs.SetInt(BestCairnPrefKey, _bestCairn);
                PlayerPrefs.Save();
                _hudDirty = true;

                if (allowChime && _cairnCount >= 2)
                {
                    Vector3 tableCenter = new Vector3(0.18f, TableTopY + 0.16f, -0.35f);
                    QMesh.PlaySfx3D("sfx_zen_chime", tableCenter, 0.85f, 0.03f, 1.15f);
                    QMesh.SpawnBurst(tableCenter, new Color(1.0f, 0.86f, 0.36f, 0.92f), 18, 1.35f, 0.038f, 0.85f, -0.10f);
                    Haptic(true, 0.28f, 0.10f);
                    Haptic(false, 0.28f, 0.10f);
                }
            }
        }

        void RefreshZenHud()
        {
            _hudDirty = false;
            if (_zenHud == null) return;

            int bSec = _breathMode == 0 ? 0 : Mathf.CeilToInt(_breathRemaining);
            if (_hudCairn == _cairnCount && _hudBest == _bestCairn && _hudTod == _timeOfDay
                && _hudMusic == _musicOn && _hudSmooth == SmoothTurn && _hudKoiFed == _koiFedCount
                && _hudLitLamps == _litLampCount && _hudBreathMode == _breathMode && _hudBreathSec == bSec)
                return;

            _hudCairn = _cairnCount;
            _hudBest = _bestCairn;
            _hudTod = _timeOfDay;
            _hudMusic = _musicOn;
            _hudSmooth = SmoothTurn;
            _hudKoiFed = _koiFedCount;
            _hudLitLamps = _litLampCount;
            _hudBreathMode = _breathMode;
            _hudBreathSec = bSec;

            string skyLabel = _timeOfDay == 0 ? "DAWN" : (_timeOfDay == 1 ? "GOLDEN SUNSET" : "MOONLIT NIGHT");
            string breathLabel = _breathMode == 0
                ? "BREATH: OFF"
                : ("4-4-6: " + (bSec / 60).ToString("00") + ":" + (bSec % 60).ToString("00"));

            _zenHud.text = "ZEN GARDEN v6.0  ·  CAIRN: " + _cairnCount + " (BEST " + _bestCairn + ")  ·  KOI: " + _koiFedCount + "  ·  LAMPS: " + _litLampCount + "/" + _lamps.Count + "\n"
                + skyLabel + "  ·  " + breathLabel + "  ·  "
                + (SmoothTurn ? "SMOOTH" : "SNAP") + "  ·  "
                + (_musicOn ? "KOTO ON" : "MUTED");
        }

        AudioClip BuildKotoZenTrack()
        {
            const int sr = 22050;
            int len = sr * 16;
            var d = new float[len];
            float[] scale = { 293.66f, 329.63f, 349.23f, 440.00f, 466.16f, 587.33f, 659.25f, 880.00f };
            int[] pattern = { 0, 3, 5, 4, 2, 3, 7, 5, 1, 3, 6, 5, 4, 2, 0, 3 };
            for (int n = 0; n < pattern.Length; n++)
            {
                int start = n * sr;
                float freq = scale[pattern[n]];
                int noteLen = Mathf.Min(sr * 2, len - start);
                for (int k = 0; k < noteLen; k++)
                {
                    float t = k / (float)sr;
                    float env = Mathf.Clamp01(t * 80f) * Mathf.Exp(-t * 2.2f);
                    float pluck = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f
                                + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.28f * Mathf.Exp(-t * 3.5f)
                                + Mathf.Sin(6f * Mathf.PI * freq * t) * 0.14f * Mathf.Exp(-t * 6.0f);
                    d[start + k] = Mathf.Clamp(d[start + k] + pluck * env * 0.45f, -0.9f, 0.9f);
                }
            }
            var c = AudioClip.Create("KyotoKoto", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip BuildSingingBowlClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 5.5f);
            var d = new float[len];
            const float f0 = 220.0f;
            const float twoPi = 2f * Mathf.PI;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float attack = Mathf.Clamp01(t / 0.022f);
                float tailFade = t > 5.05f ? Mathf.Clamp01((5.5f - t) / 0.45f) : 1f;

                float p1 = (Mathf.Sin(twoPi * f0 * t) + 0.52f * Mathf.Sin(twoPi * (f0 + 1.45f) * t)) * Mathf.Exp(-t * 0.54f) * 0.36f;
                float p2 = Mathf.Sin(twoPi * (f0 * 1.5f) * t) * Mathf.Exp(-t * 0.72f) * 0.14f;
                float p3 = (Mathf.Sin(twoPi * (f0 * 2.756f) * t) + 0.45f * Mathf.Sin(twoPi * (f0 * 2.756f + 2.3f) * t)) * Mathf.Exp(-t * 0.88f) * 0.24f;
                float p4 = Mathf.Sin(twoPi * (f0 * 5.404f) * t) * Mathf.Exp(-t * 1.65f) * 0.10f;
                float mallet = Mathf.Sin(twoPi * 960f * t) * Mathf.Exp(-t * 28f) * 0.14f;

                d[i] = Mathf.Clamp((p1 + p2 + p3 + p4 + mallet) * attack * tailFade, -0.92f, 0.92f);
            }
            var c = AudioClip.Create("TibetanSingingBowl", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip BuildRecordChimeClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 1.6f);
            var d = new float[len];
            float[] freqs = { 587.33f, 880.00f, 1174.66f };
            float[] starts = { 0.0f, 0.13f, 0.26f };
            const float twoPi = 2f * Mathf.PI;
            for (int n = 0; n < freqs.Length; n++)
            {
                int sIdx = (int)(starts[n] * sr);
                float f = freqs[n];
                for (int i = sIdx; i < len; i++)
                {
                    float t = (i - sIdx) / (float)sr;
                    float env = Mathf.Clamp01(t * 95f) * Mathf.Exp(-t * 2.8f);
                    float tone = Mathf.Sin(twoPi * f * t) * 0.52f
                               + Mathf.Sin(twoPi * (f * 2.0f) * t) * 0.22f * Mathf.Exp(-t * 4.5f)
                               + Mathf.Sin(twoPi * (f * 3.01f) * t) * 0.10f * Mathf.Exp(-t * 7.0f);
                    d[i] = Mathf.Clamp(d[i] + tone * env * 0.42f, -0.92f, 0.92f);
                }
            }
            var c = AudioClip.Create("ZenRecordChime", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip BuildSplashChimeClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.48f);
            var d = new float[len];
            var rng = new System.Random(108);
            const float twoPi = 2f * Mathf.PI;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.78f + white * 0.22f;
                float splash = lp * Mathf.Exp(-t * 22f) * Mathf.Clamp01(t * 140f) * 0.34f;
                float plopFreq = 420f + t * 1450f;
                float plop = Mathf.Sin(twoPi * plopFreq * t) * Mathf.Exp(-t * 28f) * 0.38f;
                float chime = (Mathf.Sin(twoPi * 1174.66f * t) * 0.24f + Mathf.Sin(twoPi * 1760.0f * t) * 0.14f)
                            * Mathf.Clamp01(t * 90f) * Mathf.Exp(-t * 7.5f);
                d[i] = Mathf.Clamp(splash + plop + chime, -0.88f, 0.88f);
            }
            var c = AudioClip.Create("KoiSplashChime", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip BuildSandRakeClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.14f);
            var d = new float[len];
            var rng = new System.Random(757);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = t / 0.14f;
                float env = Mathf.Sin(u * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.65f + white * 0.35f;
                float grit = (white - lp) * 0.45f + lp * 0.25f;
                d[i] = Mathf.Clamp(grit * env * 0.65f, -0.8f, 0.8f);
            }
            var c = AudioClip.Create("SandRake", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip BuildStoneClackClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.11f);
            var d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 1120f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2460f * t) * 0.4f) * Mathf.Exp(-t * 58f);
            }
            var c = AudioClip.Create("StoneClack", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        AudioClip BuildBambooClackClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.22f);
            var d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 640f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 1290f * t) * 0.35f) * Mathf.Exp(-t * 26f);
            }
            var c = AudioClip.Create("BambooClack", len, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
