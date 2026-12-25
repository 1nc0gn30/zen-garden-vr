using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace QuestSuite
{
    public enum HandGripPose { Relaxed, Saber, Pistol, Joystick, Mallet, ClimbLatch, Torch, Camera, OpenPalm }

    /// <summary>
    /// QuestRigBase v4.0 — Studio-Grade Standalone Meta Quest 3 / 3S Foundation:
    ///   - 6DOF CenterEye tracking in Update() & Application.onBeforeRender + Floor/Seated Height Calibration
    ///   - Dual XRNode + InputDeviceCharacteristics controller discovery & validated head-relative hand rest poses
    ///   - 6-frame rolling hand velocity buffer (ThrowVelL / ThrowVelR) for natural throws & climbing flings
    ///   - Dynamic Stereo Comfort Vignette (OFF / LOW / MED) driven by locomotion & yaw velocity
    ///   - Universal In-VR Pause / Comfort & Controls Menu (Left Menu / Y-hold / Left Wrist Pill)
    ///   - Interactive 3D Laser Pointer + Direct Fingertip Poke Dock Buttons + Haptic Envelopes
    ///   - Real CC0 3D Model Loader (QMesh.SpawnModel), Pooled 3D Spatial Audio (QMesh.PlaySfx3D), GPU Particles (QMesh.SpawnBurst)
    /// </summary>
    public class QuestRigBase : MonoBehaviour
    {
        public static QuestRigBase ActiveRig { get; private set; }
        public Transform XrOrigin { get; private set; }
        public Transform CamOffset { get; private set; }
        public Transform Head { get; private set; }
        public Camera MainCam { get; private set; }
        public Transform HandL { get; private set; }
        public Transform HandR { get; private set; }

        public InputDevice DevL { get; private set; }
        public InputDevice DevR { get; private set; }
        public bool HandTrackedL { get; private set; }
        public bool HandTrackedR { get; private set; }
        public Vector3 VelL { get; private set; }
        public Vector3 VelR { get; private set; }
        public Vector3 ThrowVelL { get; private set; }
        public Vector3 ThrowVelR { get; private set; }

        public Vector3 RigPos { get; protected set; }
        public float RigYaw { get; protected set; }
        public bool SmoothTurn = true;
        public float SmoothTurnSpeed = 105f;
        public float SnapTurnAngle = 30f;
        public int VignetteLevel = 1; // 0=OFF, 1=LOW, 2=MED
        public bool SeatedMode = false;
        public bool IsUiHover { get; private set; }
        public bool IsMenuOpen { get; private set; }

        // Per-frame debounced controller buttons
        public bool TrigL { get; private set; }
        public bool TrigR { get; private set; }
        public bool TrigDownL { get; private set; }
        public bool TrigDownR { get; private set; }
        public bool GripL { get; private set; }
        public bool GripR { get; private set; }
        public bool GripDownL { get; private set; }
        public bool GripDownR { get; private set; }
        public bool BtnXDown { get; private set; }
        public bool BtnYDown { get; private set; }
        public bool BtnADown { get; private set; }
        public bool BtnBDown { get; private set; }
        public bool MenuBtnDown { get; private set; }

        bool _pTrigL, _pTrigR, _pGripL, _pGripR, _pX, _pY, _pA, _pB, _pRClick, _pMenu;
        float _yHoldTimer;
        InputDevice _hmd;
        float _devRefresh = -10f;
        Vector3 _prevL, _prevR, _prevRigPos;
        float _prevRigYaw;
        bool _hasVel;
        bool _snapReady = true;
        Transform _skyDome;

        // 6-frame rolling velocity ring buffers for crisp throwing & climbing flings
        const int VEL_BUF = 6;
        readonly Vector3[] _velRingL = new Vector3[VEL_BUF];
        readonly Vector3[] _velRingR = new Vector3[VEL_BUF];
        int _velRingIdx;

        // Comfort Vignette quad attached to Head
        MeshRenderer _vigMr;
        Material _vigMat;
        float _vigCur;

        // Registered background music source for Pause Menu Volume control
        AudioSource _musicSrc;
        QuestAvatarRig _avatarRig;
        float _musicBaseVol = 0.28f;
        float _musicVolScale = 1.0f;

        // Interactive 3D Laser + Fingertip-Poke Button Registry
        public class DockButton
        {
            public Transform Root;
            public TextMesh Label;
            public Material PlateMat;
            public Vector3 BaseLocal;
            public float HalfW, HalfH;
            public Color Accent;
            public Action OnClick;
            public float Cooldown;
            public float Press;
            public bool IsMenuButton;
        }
        readonly List<DockButton> _dockBtns = new List<DockButton>();
        LineRenderer _uiLaser;
        AudioSource _uiClickSrc;
        AudioClip _uiClickClip, _uiHoverClip, _uiOpenClip, _uiCloseClip;
        DockButton _lastHovered;

        // Universal In-VR Pause / Settings Menu
        GameObject _pauseRoot;
        TextMesh _pauseTurnLbl, _pauseVigLbl, _pauseHeightLbl, _pauseMusicLbl, _pauseSfxLbl;
        int _turnPreset = 0; // 0=SMOOTH 105, 1=SMOOTH 145, 2=SNAP 30, 3=SNAP 45
        int _musicStep = 2;  // 0=OFF, 1=50%, 2=100%
        int _sfxStep = 2;    // 0=OFF, 1=50%, 2=100%
        Action _onMenuRestart;

        public void InitRig(Color clearCol, float farClip = 450f)
        {
            ActiveRig = this;
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            try { XRSettings.eyeTextureResolutionScale = 1.38f; } catch { }
            ApplyQuestFoveation(0.65f);

            ConfigureFloorOrigin();

            var ex = GameObject.Find("XR Origin");
            if (ex != null)
            {
                XrOrigin = ex.transform;
                MainCam = Camera.main;
                if (MainCam != null)
                {
                    Head = MainCam.transform;
                    CamOffset = Head.parent != null && Head.parent != XrOrigin ? Head.parent : null;
                    if (CamOffset != null) CamOffset.localPosition = Vector3.zero;
                    var comps = MainCam.GetComponents<MonoBehaviour>();
                    for (int i = 0; i < comps.Length; i++)
                        if (comps[i] != null && comps[i].GetType().Name.Contains("TrackedPoseDriver"))
                            comps[i].enabled = false;
                }
            }
            if (XrOrigin == null)
            {
                var orig = new GameObject("XR Origin");
                XrOrigin = orig.transform;
                var off = new GameObject("Camera Offset");
                off.transform.SetParent(XrOrigin, false);
                CamOffset = off.transform;
                var cgo = new GameObject("Main Camera");
                cgo.tag = "MainCamera";
                cgo.transform.SetParent(CamOffset, false);
                cgo.transform.localPosition = new Vector3(0f, 1.60f, 0f);
                MainCam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
                Head = cgo.transform;
            }

            RigPos = XrOrigin.position;
            RigYaw = XrOrigin.eulerAngles.y;
            _prevRigPos = RigPos;
            _prevRigYaw = RigYaw;

            MainCam.clearFlags = CameraClearFlags.SolidColor;
            MainCam.backgroundColor = clearCol;
            MainCam.nearClipPlane = 0.04f;
            MainCam.farClipPlane = farClip;
            MainCam.stereoTargetEye = StereoTargetEyeMask.Both;

            Transform handParent = CamOffset != null ? CamOffset : XrOrigin;
            HandL = new GameObject("QuestHandL").transform;
            HandL.SetParent(handParent, false);
            HandL.localPosition = new Vector3(-0.24f, 1.15f, 0.35f);

            HandR = new GameObject("QuestHandR").transform;
            HandR.SetParent(handParent, false);
            HandR.localPosition = new Vector3( 0.24f, 1.15f, 0.35f);

            // Stereo Comfort Vignette quad mounted cleanly in front of Head
            var vsh = Shader.Find("QuestSuite/Vignette");
            if (vsh != null && Head != null)
            {
                _vigMat = new Material(vsh);
                _vigMat.SetFloat("_Intensity", 0f);
                _vigMat.SetFloat("_Radius", 0.48f);
                _vigMat.SetFloat("_Softness", 0.28f);
                var vgo = QMesh.Spawn("ComfortVignette", Head, QMesh.Quad(0.32f, 0.32f), _vigMat, new Vector3(0f, 0f, 0.11f));
                _vigMr = vgo.GetComponent<MeshRenderer>();
                _vigMr.enabled = false;
            }

            // Built-in Laser Pointer for clicking Control Docks & Pause Menu
            var lGo = new GameObject("QuestUiLaser");
            lGo.transform.SetParent(XrOrigin, false);
            _uiLaser = lGo.AddComponent<LineRenderer>();
            _uiLaser.positionCount = 2;
            _uiLaser.startWidth = 0.0055f;
            _uiLaser.endWidth = 0.002f;
            _uiLaser.useWorldSpace = true;
            var sh = Shader.Find("Sprites/Default");
            if (sh != null) _uiLaser.material = new Material(sh);
            _uiLaser.startColor = new Color(0.18f, 0.94f, 1f, 0.92f);
            _uiLaser.endColor   = new Color(1.0f, 0.84f, 0.28f, 0.92f);
            _uiLaser.enabled = false;

            _uiClickSrc = gameObject.AddComponent<AudioSource>();
            _uiClickSrc.spatialBlend = 0f;
            _uiClickSrc.volume = 0.45f;
            _uiClickClip = QMesh.LoadAudio("sfx_ui_click", BuildUiClickClip);
            _uiHoverClip = QMesh.LoadAudio("sfx_ui_hover", BuildUiClickClip);
            _uiOpenClip  = QMesh.LoadAudio("sfx_ui_open",  BuildUiClickClip);
            _uiCloseClip = QMesh.LoadAudio("sfx_ui_close", BuildUiClickClip);

            // Load persisted VR comfort preferences
            _turnPreset    = PlayerPrefs.GetInt("QS4_TurnPreset", PlayerPrefs.GetInt("QuestSuite_SmoothTurn", 1) == 1 ? 0 : 2);
            VignetteLevel  = PlayerPrefs.GetInt("QS4_Vignette", 1);
            SeatedMode     = PlayerPrefs.GetInt("QS4_Seated", 0) == 1;
            _musicStep     = PlayerPrefs.GetInt("QS4_MusicStep", 2);
            _sfxStep       = PlayerPrefs.GetInt("QS4_SfxStep", 2);
            ApplyComfortPrefs();

            Application.onBeforeRender += SyncHeadPose;
            RefreshDevices();
            SyncHeadPose();
        }

        public static void ApplyQuestFoveation(float level = 0.65f)
        {
            try
            {
                var displays = new List<XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(displays);
                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i] != null)
                        displays[i].foveatedRenderingLevel = Mathf.Clamp01(level);
                }
            }
            catch { }
        }

        public void SetHandGripPose(bool isLeft, HandGripPose pose)
        {
            EnsureAvatarRig().SetGripPose(isLeft, pose);
        }

        public void SetBothHandsPose(HandGripPose pose)
        {
            var av = EnsureAvatarRig();
            av.SetGripPose(true, pose);
            av.SetGripPose(false, pose);
        }

        public QuestAvatarRig EnsureAvatarRig()
        {
            if (_avatarRig == null)
            {
                _avatarRig = gameObject.AddComponent<QuestAvatarRig>();
                _avatarRig.BindRig(this);
            }
            return _avatarRig;
        }

        public void RegisterMusicSource(AudioSource src, float baseVol = 0.28f)
        {
            _musicSrc = src;
            _musicBaseVol = baseVol;
            if (_musicSrc != null) _musicSrc.volume = _musicBaseVol * _musicVolScale;
        }

        /// <summary>
        /// Installs the Universal In-VR Pause, Comfort Settings & Controls Quick-Guide Menu.
        /// Accessible anytime via Left Menu Button, holding Left Y (0.65s), or poking the Left Wrist Menu Pill.
        /// </summary>
        public void SetupPauseMenu(string appTitle, string controlsGuide, Action onRestart = null)
        {
            _onMenuRestart = onRestart;
            if (_pauseRoot != null) Destroy(_pauseRoot);

            // Subtle Left Wrist "MENU" pill (ergonomic check-your-watch interaction!)
            if (HandL != null)
            {
                var wristBtn = AddDockButton(HandL, new Vector3(0.0f, 0.042f, -0.055f), 0.088f, 0.032f, "MENU",
                    new Color(0.95f, 0.78f, 0.26f), TogglePauseMenu);
                wristBtn.Root.localEulerAngles = new Vector3(58f, 0f, 0f);
                wristBtn.Label.fontSize = 26;
                wristBtn.Label.transform.localScale = Vector3.one * 0.0052f;
                wristBtn.IsMenuButton = true;
            }

            _pauseRoot = new GameObject("QuestPauseMenu");
            _pauseRoot.transform.SetParent(XrOrigin, false);

            Color gold = new Color(0.96f, 0.78f, 0.26f);
            Color cyan = new Color(0.18f, 0.92f, 1.0f);
            Color mint = new Color(0.28f, 0.96f, 0.62f);

            // Center Designed Glass Console Backplate (1.18m x 0.86m) + High-DPI App Header Crest!
            QMesh.SpawnUiCard("PauseConsoleBg", _pauseRoot.transform, new Vector3(0f, 0.08f, 0.035f), Vector3.zero, 1.18f, 0.88f, "ui_card_bg", gold);
            if (QMesh.LoadUiTex("ui_header") != null)
                QMesh.SpawnUiCard("PauseHdrCrest", _pauseRoot.transform, new Vector3(0f, 0.44f, 0.002f), Vector3.zero, 1.12f, 0.21f, "ui_header", gold);
            else
                QMesh.PanelLabel("PauseHdr", _pauseRoot.transform, new Vector3(0f, 0.44f, 0f), Vector3.zero,
                    1.12f, 0.18f, 44, 0.0095f, gold, appTitle + "  •  VR SETTINGS & COMFORT", gold);

            var bTurn = AddDockButton(_pauseRoot.transform, new Vector3(-0.28f, 0.24f, 0f), 0.50f, 0.11f, TurnLabel(), cyan, () => {
                _turnPreset = (_turnPreset + 1) % 4;
                ApplyComfortPrefs();
                RefreshPauseLabels();
            });
            bTurn.IsMenuButton = true; _pauseTurnLbl = bTurn.Label;

            var bVig = AddDockButton(_pauseRoot.transform, new Vector3(0.28f, 0.24f, 0f), 0.50f, 0.11f, VigLabel(), cyan, () => {
                VignetteLevel = (VignetteLevel + 1) % 3;
                ApplyComfortPrefs();
                RefreshPauseLabels();
            });
            bVig.IsMenuButton = true; _pauseVigLbl = bVig.Label;

            var bHgt = AddDockButton(_pauseRoot.transform, new Vector3(-0.28f, 0.10f, 0f), 0.50f, 0.11f, HeightLabel(), cyan, () => {
                SeatedMode = !SeatedMode;
                ApplyComfortPrefs();
                RefreshPauseLabels();
            });
            bHgt.IsMenuButton = true; _pauseHeightLbl = bHgt.Label;

            var bRec = AddDockButton(_pauseRoot.transform, new Vector3(0.28f, 0.10f, 0f), 0.50f, 0.11f, "RECENTER VIEW", mint, () => {
                if (Head != null)
                {
                    float headYaw = Head.localEulerAngles.y;
                    SetRigYaw(-headYaw);
                }
                Haptic(false, 0.45f, 0.06f);
            });
            bRec.IsMenuButton = true;

            var bMus = AddDockButton(_pauseRoot.transform, new Vector3(-0.28f, -0.04f, 0f), 0.50f, 0.11f, MusicLabel(), gold, () => {
                _musicStep = (_musicStep + 1) % 3;
                ApplyComfortPrefs();
                RefreshPauseLabels();
            });
            bMus.IsMenuButton = true; _pauseMusicLbl = bMus.Label;

            var bSfx = AddDockButton(_pauseRoot.transform, new Vector3(0.28f, -0.04f, 0f), 0.50f, 0.11f, SfxLabel(), gold, () => {
                _sfxStep = (_sfxStep + 1) % 3;
                ApplyComfortPrefs();
                RefreshPauseLabels();
            });
            bSfx.IsMenuButton = true; _pauseSfxLbl = bSfx.Label;

            if (_onMenuRestart != null)
            {
                var bRes = AddDockButton(_pauseRoot.transform, new Vector3(-0.28f, -0.20f, 0f), 0.50f, 0.12f, "RESTART SESSION", new Color(1f, 0.42f, 0.26f), () => {
                    TogglePauseMenu();
                    try { _onMenuRestart(); } catch { }
                });
                bRes.IsMenuButton = true;
            }
            var bClose = AddDockButton(_pauseRoot.transform, new Vector3(_onMenuRestart != null ? 0.28f : 0f, -0.20f, 0f), 0.50f, 0.12f, "RESUME PLAY", mint, TogglePauseMenu);
            bClose.IsMenuButton = true;

            // Angled Left Wing: High-DPI Supersampled Visual Controls Diagram Card!
            if (QMesh.LoadUiTex("ui_controls") != null)
            {
                QMesh.SpawnUiCard("ControlsVisualCard", _pauseRoot.transform,
                    new Vector3(-1.02f, 0.09f, -0.18f), new Vector3(0f, -24f, 0f),
                    0.84f, 0.84f, "ui_controls", cyan);
            }
            else
            {
                var guidePanel = QMesh.PanelLabel("ControlsGuide", _pauseRoot.transform,
                    new Vector3(-0.98f, 0.10f, -0.18f), new Vector3(0f, -24f, 0f),
                    0.76f, 0.78f, 32, 0.0072f, new Color(0.88f, 0.96f, 1.0f),
                    "CONTROLS GUIDE\n────────────────\n" + controlsGuide + "\n\nLEFT MENU / HOLD Y\nToggle This Menu", cyan);
                guidePanel.alignment = TextAlignment.Left;
            }

            _pauseRoot.SetActive(false);
            IsMenuOpen = false;
        }

        public void TogglePauseMenu()
        {
            if (_pauseRoot == null) return;
            IsMenuOpen = !IsMenuOpen;
            _pauseRoot.SetActive(IsMenuOpen);
            if (IsMenuOpen && Head != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(Head.forward, Vector3.up);
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 targetWorld = Head.position + fwd * 1.32f + new Vector3(0f, -0.08f, 0f);
                _pauseRoot.transform.position = targetWorld;
                _pauseRoot.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                RefreshPauseLabels();
                if (_uiClickSrc != null && _uiOpenClip != null) _uiClickSrc.PlayOneShot(_uiOpenClip, 0.65f * QMesh.SfxVolume);
            }
            else if (_uiClickSrc != null && _uiCloseClip != null)
            {
                _uiClickSrc.PlayOneShot(_uiCloseClip, 0.55f * QMesh.SfxVolume);
            }
            Haptic(true, 0.35f, 0.05f);
        }

        void ApplyComfortPrefs()
        {
            SmoothTurn = (_turnPreset == 0 || _turnPreset == 1);
            SmoothTurnSpeed = _turnPreset == 1 ? 145f : 100f;
            SnapTurnAngle = _turnPreset == 3 ? 45f : 30f;
            _musicVolScale = _musicStep == 0 ? 0f : (_musicStep == 1 ? 0.5f : 1.0f);
            QMesh.SfxVolume = _sfxStep == 0 ? 0f : (_sfxStep == 1 ? 0.5f : 1.0f);
            if (_musicSrc != null) _musicSrc.volume = _musicBaseVol * _musicVolScale;

            PlayerPrefs.SetInt("QS4_TurnPreset", _turnPreset);
            PlayerPrefs.SetInt("QuestSuite_SmoothTurn", SmoothTurn ? 1 : 0);
            PlayerPrefs.SetInt("QS4_Vignette", VignetteLevel);
            PlayerPrefs.SetInt("QS4_Seated", SeatedMode ? 1 : 0);
            PlayerPrefs.SetInt("QS4_MusicStep", _musicStep);
            PlayerPrefs.SetInt("QS4_SfxStep", _sfxStep);
            PlayerPrefs.Save();
        }

        string TurnLabel()   => _turnPreset == 0 ? "TURN: SMOOTH 100°" : _turnPreset == 1 ? "TURN: SMOOTH 145°" : _turnPreset == 2 ? "TURN: SNAP 30°" : "TURN: SNAP 45°";
        string VigLabel()    => VignetteLevel == 0 ? "VIGNETTE: OFF" : VignetteLevel == 1 ? "VIGNETTE: LOW" : "VIGNETTE: MED";
        string HeightLabel() => SeatedMode ? "POSTURE: SEATED +0.42m" : "POSTURE: STANDING";
        string MusicLabel()  => _musicStep == 0 ? "MUSIC: OFF" : _musicStep == 1 ? "MUSIC: 50%" : "MUSIC: 100%";
        string SfxLabel()    => _sfxStep == 0 ? "SFX 3D: OFF" : _sfxStep == 1 ? "SFX 3D: 50%" : "SFX 3D: 100%";

        void RefreshPauseLabels()
        {
            if (_pauseTurnLbl != null)   _pauseTurnLbl.text   = TurnLabel();
            if (_pauseVigLbl != null)    _pauseVigLbl.text    = VigLabel();
            if (_pauseHeightLbl != null) _pauseHeightLbl.text = HeightLabel();
            if (_pauseMusicLbl != null)  _pauseMusicLbl.text  = MusicLabel();
            if (_pauseSfxLbl != null)    _pauseSfxLbl.text    = SfxLabel();
        }

        public void SetRigPos(Vector3 worldPos)
        {
            RigPos = worldPos;
            if (XrOrigin != null) XrOrigin.position = RigPos;
        }

        public void SetRigYaw(float yawDeg)
        {
            RigYaw = yawDeg;
            if (XrOrigin != null) XrOrigin.rotation = Quaternion.Euler(0f, RigYaw, 0f);
        }

        public void MoveRig(Vector3 worldDelta)
        {
            RigPos += worldDelta;
            if (XrOrigin != null) XrOrigin.position = RigPos;
        }

        public Material AttachSkybox360(string texResourceName, Color tint, float exposure = 1.05f, float rotSpeed = 0f, float radius = 190f)
        {
            var tex = Resources.Load<Texture2D>("Textures/" + texResourceName);
            var sh = Shader.Find("QuestSuite/Skybox360");
            if (tex == null || sh == null) return null;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8;
            var mat = new Material(sh);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_RotSpeed", rotSpeed);
            if (_skyDome != null) Destroy(_skyDome.gameObject);
            var dome = QMesh.Spawn("QuestSkybox360", null, QMesh.Sphere(radius, 24, 40), mat, Vector3.zero);
            _skyDome = dome.transform;
            return mat;
        }

        public DockButton AddDockButton(Transform parent, Vector3 localPos, float w, float h, string label, Color accent, Action onClick)
        {
            var root = new GameObject("DockBtn_" + label).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;

            var plateMat = QMesh.CrispUiMat("ui_btn_bg", Color.white, accent, 0f);
            QMesh.Spawn("PlateFace", root, QMesh.Quad(w, h), plateMat, new Vector3(0f, 0f, -0.011f));
            var bodyMesh = QMesh.LoadModelMesh("ui_btn_pill") ?? QMesh.Box(1f, 1f, 0.020f);
            var chassisMat = QMesh.Mat(new Color(0.045f, 0.060f, 0.092f), accent * 0.10f, accent, 0.65f, 0.24f, 0.55f);
            chassisMat.SetFloat("_Clearcoat", 0.50f);
            var chassis = QMesh.Spawn("Chassis", root, bodyMesh, chassisMat, new Vector3(0f, 0f, 0.004f));
            chassis.transform.localScale = new Vector3(w, h, 1f);

            var tm = QMesh.Label("Lbl", root, new Vector3(0.004f, 0f, -0.018f), Vector3.zero, 44, 0.0086f, new Color(0.96f, 0.97f, 1.0f), label);
            var btn = new DockButton
            {
                Root = root, Label = tm, PlateMat = plateMat, BaseLocal = localPos,
                HalfW = w * 0.5f, HalfH = h * 0.5f, Accent = accent, OnClick = onClick
            };
            _dockBtns.Add(btn);
            return btn;
        }

        void OnDestroy() { Application.onBeforeRender -= SyncHeadPose; }
        void OnApplicationFocus(bool hasFocus) { AudioListener.pause = !hasFocus; }
        void OnApplicationPause(bool paused) { AudioListener.pause = paused; }

        void ConfigureFloorOrigin()
        {
            var subs = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subs);
            for (int i = 0; i < subs.Count; i++)
                try { subs[i].TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor); } catch { }
        }

        void RefreshDevices()
        {
            _hmd = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            DevL = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            DevR = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (!DevL.isValid)
            {
                var list = new List<InputDevice>();
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | InputDeviceCharacteristics.Left, list);
                if (list.Count > 0) DevL = list[0];
            }
            if (!DevR.isValid)
            {
                var list = new List<InputDevice>();
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | InputDeviceCharacteristics.Right, list);
                if (list.Count > 0) DevR = list[0];
            }
        }

        public void SyncHeadPose()
        {
            if (Head == null) return;
            if (!_hmd.isValid) _hmd = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (_hmd.isValid)
            {
                Vector3 hp = Vector3.zero;
                Quaternion hq = Quaternion.identity;
                if (_hmd.TryGetFeatureValue(CommonUsages.centerEyePosition, out hp))
                {
                    Head.localPosition = hp;
                    if (CamOffset != null)
                    {
                        float lift = hp.y < 0.35f ? 1.48f : (SeatedMode ? 0.42f : 0f);
                        CamOffset.localPosition = new Vector3(0f, lift, 0f);
                    }
                }
                if (_hmd.TryGetFeatureValue(CommonUsages.centerEyeRotation, out hq))
                    Head.localRotation = hq;
            }
            if (_skyDome != null) _skyDome.position = Head.position;
        }

        public void TickRig(float dt)
        {
            if (XrOrigin != null && (XrOrigin.position - RigPos).sqrMagnitude > 1e-6f)
                RigPos = XrOrigin.position;

            if (Time.time - _devRefresh > 0.9f || !DevL.isValid || !DevR.isValid)
            {
                _devRefresh = Time.time;
                RefreshDevices();
                ConfigureFloorOrigin();
                ApplyQuestFoveation(0.65f);
            }

            SyncHeadPose();
            HandTrackedL = UpdateHandSafe(DevL, HandL, -1f);
            HandTrackedR = UpdateHandSafe(DevR, HandR,  1f);

            if (_hasVel && dt > 0.0001f)
            {
                Vector3 instL = (HandL.position - _prevL) / dt;
                Vector3 instR = (HandR.position - _prevR) / dt;
                VelL = Vector3.Lerp(VelL, instL, Mathf.Clamp01(dt * 22f));
                VelR = Vector3.Lerp(VelR, instR, Mathf.Clamp01(dt * 22f));

                _velRingL[_velRingIdx] = instL;
                _velRingR[_velRingIdx] = instR;
                _velRingIdx = (_velRingIdx + 1) % VEL_BUF;
                Vector3 sumL = Vector3.zero, sumR = Vector3.zero;
                for (int i = 0; i < VEL_BUF; i++) { sumL += _velRingL[i]; sumR += _velRingR[i]; }
                ThrowVelL = sumL / VEL_BUF;
                ThrowVelR = sumR / VEL_BUF;
            }
            _prevL = HandL.position;
            _prevR = HandR.position;
            _hasVel = true;

            // Sample debounced button states once per frame
            TrigL = Btn(DevL, CommonUsages.triggerButton) || Axis(DevL, CommonUsages.trigger) > 0.55f;
            TrigR = Btn(DevR, CommonUsages.triggerButton) || Axis(DevR, CommonUsages.trigger) > 0.55f;
            GripL = Btn(DevL, CommonUsages.gripButton)    || Axis(DevL, CommonUsages.grip) > 0.55f;
            GripR = Btn(DevR, CommonUsages.gripButton)    || Axis(DevR, CommonUsages.grip) > 0.55f;
            bool bx = Btn(DevL, CommonUsages.primaryButton);
            bool by = Btn(DevL, CommonUsages.secondaryButton);
            bool ba = Btn(DevR, CommonUsages.primaryButton);
            bool bb = Btn(DevR, CommonUsages.secondaryButton);
            bool rc = Btn(DevR, CommonUsages.primary2DAxisClick);
            bool mb = Btn(DevL, CommonUsages.menuButton);

            TrigDownL   = TrigL && !_pTrigL; _pTrigL = TrigL;
            TrigDownR   = TrigR && !_pTrigR; _pTrigR = TrigR;
            GripDownL   = GripL && !_pGripL; _pGripL = GripL;
            GripDownR   = GripR && !_pGripR; _pGripR = GripR;
            BtnXDown    = bx && !_pX; _pX = bx;
            BtnYDown    = by && !_pY; _pY = by;
            BtnADown    = ba && !_pA; _pA = ba;
            BtnBDown    = bb && !_pB; _pB = bb;
            MenuBtnDown = mb && !_pMenu; _pMenu = mb;

            // Open/close Pause Menu via Left Menu OR holding Left Y (0.65s)
            if (by)
            {
                _yHoldTimer += dt;
                if (_yHoldTimer >= 0.65f && _yHoldTimer - dt < 0.65f) TogglePauseMenu();
            }
            else _yHoldTimer = 0f;
            if (MenuBtnDown) TogglePauseMenu();

            if (rc && !_pRClick)
            {
                _turnPreset = (_turnPreset + 1) % 4;
                ApplyComfortPrefs();
                RefreshPauseLabels();
                Haptic(false, 0.35f, 0.05f);
            }
            _pRClick = rc;

            // Update Comfort Vignette smoothly based on locomotion & yaw velocity
            UpdateComfortVignette(dt);

            if (_avatarRig != null) _avatarRig.TickAvatar(dt);
            TickDockButtons(dt);
        }

        void UpdateComfortVignette(float dt)
        {
            if (_vigMat == null || _vigMr == null) return;
            float speed = dt > 0.0001f ? (RigPos - _prevRigPos).magnitude / dt : 0f;
            float yawRate = dt > 0.0001f ? Mathf.Abs(Mathf.DeltaAngle(_prevRigYaw, RigYaw)) / dt : 0f;
            _prevRigPos = RigPos;
            _prevRigYaw = RigYaw;

            float target = 0f;
            if (VignetteLevel > 0 && !IsMenuOpen)
            {
                float moveFactor = Mathf.Clamp01((speed - 0.65f) / 4.2f);
                float turnFactor = Mathf.Clamp01((yawRate - 28f) / 115f);
                float baseVig = Mathf.Max(moveFactor, turnFactor);
                target = baseVig * (VignetteLevel == 1 ? 0.52f : 0.85f);
            }
            _vigCur = Mathf.Lerp(_vigCur, target, Mathf.Clamp01(dt * 11f));
            bool show = _vigCur > 0.015f;
            if (_vigMr.enabled != show) _vigMr.enabled = show;
            if (show) _vigMat.SetFloat("_Intensity", _vigCur);
        }

        void TickDockButtons(float dt)
        {
            IsUiHover = false;
            if (_dockBtns.Count == 0)
            {
                if (_uiLaser != null) _uiLaser.enabled = false;
                return;
            }

            DockButton hovered = null;
            Vector3 hitPt = Vector3.zero;
            bool laserLeft = false;
            float bestDist = 7.5f;

            for (int handIdx = 0; handIdx < 2; handIdx++)
            {
                Transform h = handIdx == 0 ? HandR : HandL;
                if (h == null) continue;
                Vector3 ro = h.position;
                Vector3 rd = h.forward;
                for (int i = 0; i < _dockBtns.Count; i++)
                {
                    var b = _dockBtns[i];
                    if (b.Root == null || !b.Root.gameObject.activeInHierarchy) continue;
                    if (IsMenuOpen && !b.IsMenuButton) continue;
                    Vector3 n = b.Root.forward;
                    float denom = Vector3.Dot(rd, n);
                    if (Mathf.Abs(denom) < 0.05f) continue;
                    float t = Vector3.Dot(b.Root.position - ro, n) / denom;
                    if (t < 0.04f || t > bestDist) continue;
                    Vector3 wp = ro + rd * t;
                    Vector3 lp = b.Root.InverseTransformPoint(wp);
                    if (Mathf.Abs(lp.x) <= b.HalfW + 0.015f && Mathf.Abs(lp.y) <= b.HalfH + 0.015f)
                    {
                        bestDist = t;
                        hovered = b;
                        hitPt = wp;
                        laserLeft = (handIdx == 1);
                    }
                }
                if (hovered != null) break;
            }

            if (hovered != _lastHovered && hovered != null)
            {
                Haptic(laserLeft, 0.14f, 0.02f);
                if (_uiClickSrc != null && _uiHoverClip != null) _uiClickSrc.PlayOneShot(_uiHoverClip, 0.28f * QMesh.SfxVolume);
            }
            _lastHovered = hovered;

            if (hovered != null && _uiLaser != null)
            {
                IsUiHover = true;
                Transform h = laserLeft ? HandL : HandR;
                _uiLaser.enabled = true;
                _uiLaser.SetPosition(0, h.position);
                _uiLaser.SetPosition(1, hitPt);
            }
            else if (_uiLaser != null)
            {
                _uiLaser.enabled = false;
            }

            for (int i = 0; i < _dockBtns.Count; i++)
            {
                var b = _dockBtns[i];
                if (b.Root == null || !b.Root.gameObject.activeInHierarchy) continue;
                if (b.Cooldown > 0f) b.Cooldown -= dt;
                bool isHov = (b == hovered);

                // Direct physical fingertip poke (ignore left-hand self-poke on wrist menu button!)
                bool isWrist = b.Root.parent == HandL;
                bool pokeL = !isWrist && HandL != null && Vector3.Distance(HandL.position, b.Root.position) < Mathf.Max(b.HalfW, 0.075f);
                bool pokeR = HandR != null && Vector3.Distance(HandR.position, b.Root.position) < (isWrist ? 0.068f : Mathf.Max(b.HalfW, 0.075f));
                bool laserClick = isHov && (laserLeft ? TrigDownL : TrigDownR);

                if ((pokeL || pokeR || laserClick) && b.Cooldown <= 0f)
                {
                    b.Cooldown = 0.36f;
                    b.Press = 1f;
                    Haptic(pokeL || (laserClick && laserLeft), 0.42f, 0.05f);
                    if (_uiClickSrc != null && _uiClickClip != null) _uiClickSrc.PlayOneShot(_uiClickClip, 0.6f * QMesh.SfxVolume);
                    try { if (b.OnClick != null) b.OnClick(); } catch { }
                }

                b.Press = Mathf.MoveTowards(b.Press, 0f, dt * 6f);
                float liftZ = isHov ? -0.009f : 0f;
                b.Root.localPosition = Vector3.Lerp(b.Root.localPosition, b.BaseLocal + new Vector3(0f, 0f, liftZ + b.Press * 0.018f), Mathf.Clamp01(dt * 18f));
                if (b.PlateMat != null)
                {
                    if (b.PlateMat.HasProperty("_Hover"))
                        b.PlateMat.SetFloat("_Hover", Mathf.Lerp(b.PlateMat.GetFloat("_Hover"), isHov ? 1f : 0f, Mathf.Clamp01(dt * 14f)));
                    else if (b.PlateMat.HasProperty("_Emission"))
                        b.PlateMat.SetColor("_Emission", b.Accent * (isHov ? 0.62f : 0.14f));
                }
            }
        }

        bool UpdateHandSafe(InputDevice d, Transform t, float side)
        {
            if (t == null || Head == null) return false;
            bool good = false;
            if (d.isValid)
            {
                Vector3 p; Quaternion q;
                if (d.TryGetFeatureValue(CommonUsages.devicePosition, out p) &&
                    d.TryGetFeatureValue(CommonUsages.deviceRotation, out q))
                {
                    Transform parent = t.parent != null ? t.parent : XrOrigin;
                    Vector3 world = parent.TransformPoint(p);
                    float fromOrigin = p.magnitude;
                    float fromHead = Vector3.Distance(world, Head.position);
                    good = fromOrigin > 0.03f && fromHead > 0.04f && fromHead < 1.95f;
                    if (good)
                    {
                        t.localPosition = p;
                        t.localRotation = q;
                    }
                }
            }
            if (!good)
            {
                t.position = Head.position + Head.rotation * new Vector3(0.26f * side, -0.34f, 0.28f);
                t.rotation = Head.rotation * Quaternion.Euler(-22f, 0f, 0f);
            }
            return good;
        }

        public void ApplyTurn(float dt)
        {
            if (IsMenuOpen) return;
            Vector2 rs = Stick(DevR);
            if (SmoothTurn)
            {
                float ax = Mathf.Abs(rs.x);
                if (ax > 0.22f)
                {
                    float norm = (ax - 0.22f) / 0.78f;
                    RigYaw += Mathf.Sign(rs.x) * norm * SmoothTurnSpeed * dt;
                    if (XrOrigin != null) XrOrigin.rotation = Quaternion.Euler(0f, RigYaw, 0f);
                }
            }
            else
            {
                if (Mathf.Abs(rs.x) < 0.25f) _snapReady = true;
                else if (_snapReady && Mathf.Abs(rs.x) > 0.62f)
                {
                    _snapReady = false;
                    RigYaw += rs.x > 0f ? SnapTurnAngle : -SnapTurnAngle;
                    if (XrOrigin != null) XrOrigin.rotation = Quaternion.Euler(0f, RigYaw, 0f);
                }
            }
        }

        public void ApplySnapTurn() { ApplyTurn(Mathf.Min(Time.deltaTime, 0.05f)); }

        public Vector3 FlatMoveVector()
        {
            if (IsMenuOpen) return Vector3.zero;
            Vector2 ls = Stick(DevL);
            if (ls.magnitude < 0.16f || Head == null) return Vector3.zero;
            Vector3 f = Vector3.ProjectOnPlane(Head.forward, Vector3.up).normalized;
            Vector3 r = Vector3.ProjectOnPlane(Head.right, Vector3.up).normalized;
            return f * ls.y + r * ls.x;
        }

        public void Haptic(bool left, float amp, float dur)
        {
            var d = left ? DevL : DevR;
            if (!d.isValid) return;
            HapticCapabilities caps;
            if (d.TryGetHapticCapabilities(out caps) && caps.supportsImpulse)
                d.SendHapticImpulse(0u, Mathf.Clamp01(amp), Mathf.Clamp(dur, 0.01f, 0.35f));
        }

        public static Vector2 Stick(InputDevice d) { Vector2 v = Vector2.zero; if (d.isValid) d.TryGetFeatureValue(CommonUsages.primary2DAxis, out v); return v; }
        public static float Axis(InputDevice d, InputFeatureUsage<float> u) { float v = 0f; if (d.isValid) d.TryGetFeatureValue(u, out v); return v; }
        public static bool Btn(InputDevice d, InputFeatureUsage<bool> u) { bool b = false; if (d.isValid) d.TryGetFeatureValue(u, out b); return b; }

        static AudioClip BuildUiClickClip()
        {
            const int sr = 22050; int len = (int)(sr * 0.06f); var d = new float[len];
            for (int i = 0; i < len; i++) { float t = i / (float)sr; d[i] = Mathf.Sin(2f * Mathf.PI * (1180f + t * 2400f) * t) * Mathf.Exp(-t * 75f) * 0.55f; }
            var c = AudioClip.Create("UiClick", len, 1, sr, false); c.SetData(d, 0); return c;
        }
    }


    /// <summary>
    /// QuestAvatarRig v6.0 — High-Poly Sculpted Blender Anatomical Hands + 3-Phalanx Finger Curl +
    /// Gimbal-Free 2-Bone Analytical Shoulder->Elbow->Wrist IK + 55% Anatomical Forearm Roll Twist.
    /// Automatically upgraded whenever any QuestCore app calls QMesh.BuildSculptedHand(...).
    /// </summary>
    public class QuestAvatarRig : MonoBehaviour
    {
        public class ArmSide
        {
            public bool IsLeft;
            public Transform Hand;
            public Transform UpperArm, Forearm, Elbow, WristDecor;
            public Transform[] Prox = new Transform[5];
            public Transform[] Mid  = new Transform[5];
            public Transform[] Dist = new Transform[5];
            public float[] Curl = new float[5];
            public Quaternion[] ThumbBaseRot = new Quaternion[1];
            public bool Built;
            public HandGripPose Pose = HandGripPose.Relaxed;
        }

        QuestRigBase _rig;
        readonly ArmSide _left  = new ArmSide { IsLeft = true };
        readonly ArmSide _right = new ArmSide { IsLeft = false };
        float _torsoYaw;
        bool _torsoInit;

        const float UpperLen = 0.295f;
        const float ForeLen  = 0.265f;

        public void BindRig(QuestRigBase rig) { _rig = rig; }

        public void SetGripPose(bool isLeft, HandGripPose pose)
        {
            (isLeft ? _left : _right).Pose = pose;
        }

        public void BuildSide(Transform hand, bool isLeft, Color baseCol, Color accentCol)
        {
            if (hand == null) return;
            ArmSide side = isLeft ? _left : _right;
            if (side.Built) return;
            side.Hand = hand;
            side.Built = true;

            // Detect realistic material archetype automatically from the app's baseCol!
            bool isSkin    = baseCol.r > 0.52f && baseCol.g > 0.36f && (baseCol.r - baseCol.b) > 0.12f;
            bool isLeather = !isSkin && baseCol.r > 0.20f && (baseCol.r - baseCol.b) > 0.04f;
            bool isOcean   = !isSkin && !isLeather && baseCol.b > baseCol.r + 0.03f && baseCol.g > 0.14f;

            string handTex   = isSkin ? "vr_avatar_skin" : isLeather ? "vr_avatar_leather" : isOcean ? "vr_avatar_neoprene" : "vr_avatar_carbon";
            string sleeveTex = isSkin ? "vr_avatar_linen" : isLeather ? "vr_avatar_skin" : isOcean ? "vr_avatar_neoprene" : "vr_avatar_metal";

            Color handTint   = isSkin ? new Color(0.98f, 0.94f, 0.90f) : isLeather ? new Color(0.92f, 0.85f, 0.78f) : Color.Lerp(baseCol * 2.1f, Color.white, 0.38f);
            Color sleeveTint = isSkin ? new Color(0.75f, 0.78f, 0.86f) : isLeather ? new Color(0.95f, 0.90f, 0.86f) : Color.Lerp(baseCol * 1.7f, new Color(0.45f, 0.50f, 0.58f), 0.32f);

            var matHand = QMesh.MatTex(handTex + "_alb", handTex + "_nor", handTint, Color.black, accentCol,
                isSkin ? 0.02f : (isLeather ? 0.06f : 0.42f),
                isSkin ? 0.48f : (isLeather ? 0.58f : 0.30f),
                isSkin ? 0.14f : 0.34f, 1.0f, 0.85f, false, 0f, 0f, 0f, handTex + "_orm");
            if (isSkin) { matHand.SetFloat("_SSS", 0.65f); }
            else if (!isLeather) { matHand.SetFloat("_Clearcoat", 0.45f); }

            var matSleeve = QMesh.MatTex(sleeveTex + "_alb", sleeveTex + "_nor", sleeveTint, Color.black, accentCol,
                (isSkin || isLeather) ? 0.04f : 0.55f,
                isSkin ? 0.82f : (isLeather ? 0.48f : 0.32f),
                0.22f, 1.2f, 0.90f, false, 0f, 0f, 0f, sleeveTex + "_orm");
            if (isLeather) matSleeve.SetFloat("_SSS", 0.58f);

            var matAccent = QMesh.Mat(accentCol * 0.32f, accentCol * 0.95f, Color.white, 0.65f, 0.20f, 0.85f);
            matAccent.SetFloat("_Clearcoat", 0.65f);
            var matWatchMetal = QMesh.Mat(new Color(0.86f, 0.70f, 0.34f), new Color(0.06f, 0.04f, 0.01f), Color.white, 0.90f, 0.18f, 0.45f);
            matWatchMetal.SetFloat("_Clearcoat", 0.80f);

            // Load Blender sculpted meshes (with clean fallbacks)
            Mesh mPalm   = QMesh.LoadModelMesh(isLeft ? "vr_palm_L" : "vr_palm_R") ?? QMesh.Box(0.076f, 0.024f, 0.084f);
            Mesh mFProx  = QMesh.LoadModelMesh("vr_finger_prox") ?? QMesh.Cylinder(0.0085f, 0.0075f, 0.039f, 10);
            Mesh mFMid   = QMesh.LoadModelMesh("vr_finger_mid")  ?? QMesh.Cylinder(0.0075f, 0.0066f, 0.026f, 10);
            Mesh mFDist  = QMesh.LoadModelMesh("vr_finger_dist") ?? QMesh.Cylinder(0.0066f, 0.0052f, 0.023f, 10);
            Mesh mTProx  = QMesh.LoadModelMesh("vr_thumb_prox")  ?? QMesh.Cylinder(0.0105f, 0.0090f, 0.031f, 10);
            Mesh mTDist  = QMesh.LoadModelMesh("vr_thumb_dist")  ?? QMesh.Cylinder(0.0090f, 0.0072f, 0.027f, 10);
            Mesh mFore   = QMesh.LoadModelMesh("vr_forearm")     ?? QMesh.Cylinder(0.042f, 0.028f, 1.0f, 14);
            Mesh mUpper  = QMesh.LoadModelMesh("vr_upper_arm")   ?? QMesh.Cylinder(0.052f, 0.042f, 1.0f, 14);
            Mesh mElbow  = QMesh.LoadModelMesh("vr_elbow_joint") ?? QMesh.Sphere(0.042f, 10, 12);
            Mesh mWrist  = QMesh.LoadModelMesh(isSkin ? "vr_wrist_watch" : "vr_wrist_cuff");

            // 1. Sculpted Anatomical Palm attached to Hand
            QMesh.Spawn("SculptPalm", hand, mPalm, matHand, Vector3.zero);

            // Wrist Watch (Left hand on organic/skin themes) or Sleek Cyber Wrist Cuff (Action/Sci-fi)
            if (mWrist != null && (isLeft || !isSkin))
            {
                side.WristDecor = QMesh.Spawn(isSkin ? "LuxuryWatch" : "WristCuff", hand, mWrist,
                    isSkin ? matWatchMetal : matSleeve, new Vector3(0f, 0f, -0.026f)).transform;
                if (!isSkin)
                    QMesh.Spawn("WristRingGlow", side.WristDecor, QMesh.Torus(0.035f, 0.0028f, 20, 6), matAccent, new Vector3(0f, 0f, 0.014f), new Vector3(90f, 0f, 0f));
            }

            // 2. 5 Individual 3-Phalanx Articulated Fingers (Thumb, Index, Middle, Ring, Pinky)
            // Left hand medial/thumb side = +X; Right hand medial/thumb side = -X
            float s = isLeft ? 1f : -1f;
            Vector3[] mcpPos = {
                new Vector3( s * 0.034f, -0.008f, 0.022f), // Thumb CMC
                new Vector3( s * 0.026f,  0.002f, 0.076f), // Index MCP
                new Vector3( s * 0.008f,  0.004f, 0.080f), // Middle MCP
                new Vector3(-s * 0.011f,  0.002f, 0.076f), // Ring MCP
                new Vector3(-s * 0.028f, -0.002f, 0.068f), // Pinky MCP
            };
            float[] scaleF = { 1.00f, 0.98f, 1.06f, 0.96f, 0.80f };
            float[] splayY = { 0f, s * 4.5f, s * 0.5f, -s * 3.5f, -s * 8.0f };

            for (int f = 0; f < 5; f++)
            {
                var pT = new GameObject("F" + f + "_Prox").transform;
                pT.SetParent(hand, false);
                pT.localPosition = mcpPos[f];
                if (f == 0)
                {
                    pT.localRotation = Quaternion.Euler(14f, s * 44f, -s * 34f);
                    side.ThumbBaseRot[0] = pT.localRotation;
                    var pMesh = QMesh.Spawn("Mesh", pT, mTProx, matHand, Vector3.zero);
                    pMesh.transform.localScale = Vector3.one * scaleF[f];

                    var dT = new GameObject("F0_Dist").transform;
                    dT.SetParent(pT, false);
                    dT.localPosition = new Vector3(0f, 0f, 0.030f * scaleF[f]);
                    var dMesh = QMesh.Spawn("Mesh", dT, mTDist, matHand, Vector3.zero);
                    dMesh.transform.localScale = Vector3.one * scaleF[f];

                    side.Prox[0] = pT;
                    side.Mid[0]  = dT;
                    side.Dist[0] = dT;
                }
                else
                {
                    pT.localEulerAngles = new Vector3(6f, splayY[f], 0f);
                    var pMesh = QMesh.Spawn("Mesh", pT, mFProx, matHand, Vector3.zero);
                    pMesh.transform.localScale = Vector3.one * scaleF[f];

                    var mT = new GameObject("F" + f + "_Mid").transform;
                    mT.SetParent(pT, false);
                    mT.localPosition = new Vector3(0f, 0f, 0.037f * scaleF[f]);
                    var mMesh = QMesh.Spawn("Mesh", mT, mFMid, matHand, Vector3.zero);
                    mMesh.transform.localScale = Vector3.one * scaleF[f];

                    var dT = new GameObject("F" + f + "_Dist").transform;
                    dT.SetParent(mT, false);
                    dT.localPosition = new Vector3(0f, 0f, 0.025f * scaleF[f]);
                    var dMesh = QMesh.Spawn("Mesh", dT, mFDist, matHand, Vector3.zero);
                    dMesh.transform.localScale = Vector3.one * scaleF[f];

                    side.Prox[f] = pT;
                    side.Mid[f]  = mT;
                    side.Dist[f] = dT;
                }
            }

            // 3. Analytical 2-Bone IK Arm Segments mounted in XrOrigin space (never detached broomsticks!)
            Transform armParent = hand.parent != null ? hand.parent : hand;
            side.UpperArm = new GameObject(isLeft ? "ArmUpper_L" : "ArmUpper_R").transform;
            side.UpperArm.SetParent(armParent, false);
            var uGo = QMesh.Spawn("Mesh", side.UpperArm, mUpper, matSleeve, Vector3.zero);
            uGo.transform.localScale = new Vector3(1f, 1f, UpperLen);

            side.Elbow = new GameObject(isLeft ? "ArmElbow_L" : "ArmElbow_R").transform;
            side.Elbow.SetParent(armParent, false);
            QMesh.Spawn("Mesh", side.Elbow, mElbow, matSleeve, Vector3.zero);

            side.Forearm = new GameObject(isLeft ? "ArmFore_L" : "ArmFore_R").transform;
            side.Forearm.SetParent(armParent, false);
            var fGo = QMesh.Spawn("Mesh", side.Forearm, mFore, matSleeve, Vector3.zero);
            fGo.transform.localScale = new Vector3(1f, 1f, ForeLen);
        }

        public void TickAvatar(float dt)
        {
            if (_rig == null || _rig.Head == null) return;
            Transform head = _rig.Head;

            // Smooth anatomical torso yaw following Head with natural 26-degree deadzone
            Vector3 flatFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flatFwd.sqrMagnitude > 0.001f)
            {
                float headYaw = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;
                if (!_torsoInit) { _torsoYaw = headYaw; _torsoInit = true; }
                float delta = Mathf.DeltaAngle(_torsoYaw, headYaw);
                if (Mathf.Abs(delta) > 22f)
                    _torsoYaw = Mathf.MoveTowardsAngle(_torsoYaw, headYaw, (Mathf.Abs(delta) - 18f) * Mathf.Clamp01(dt * 6f));
                else
                    _torsoYaw = Mathf.LerpAngle(_torsoYaw, headYaw, Mathf.Clamp01(dt * 1.8f));
            }

            Quaternion torsoRot = Quaternion.Euler(0f, _torsoYaw, 0f);
            float breath = Mathf.Sin(Time.time * 1.55f) * 0.006f;

            if (_left.Built)  UpdateArmSide(_left,  _rig.DevL, head.position, torsoRot, breath, _rig.IsUiHover, dt);
            if (_right.Built) UpdateArmSide(_right, _rig.DevR, head.position, torsoRot, breath, _rig.IsUiHover, dt);
        }

        void UpdateArmSide(ArmSide side, InputDevice dev, Vector3 headPos, Quaternion torsoRot, float breath, bool uiHover, float dt)
        {
            if (side.Hand == null) return;
            float s = side.IsLeft ? -1f : 1f;

            // 1. Live Quest Touch Plus 3-Phalanx Analog Finger Articulation
            float trig = QuestRigBase.Axis(dev, CommonUsages.trigger);
            float grip = QuestRigBase.Axis(dev, CommonUsages.grip);
            bool thumbTouch = QuestRigBase.Btn(dev, CommonUsages.primaryTouch) || QuestRigBase.Btn(dev, CommonUsages.secondaryTouch) || QuestRigBase.Btn(dev, CommonUsages.primary2DAxisTouch);
            bool indexTouch = trig > 0.04f;

            float[] targetCurl = new float[5];
            switch (side.Pose)
            {
                case HandGripPose.Saber:
                case HandGripPose.Joystick:
                case HandGripPose.Torch:
                    targetCurl[0] = Mathf.Clamp01(0.68f + grip * 0.25f);
                    targetCurl[1] = Mathf.Clamp01(0.84f + trig * 0.16f);
                    targetCurl[2] = Mathf.Clamp01(0.88f + grip * 0.12f);
                    targetCurl[3] = Mathf.Clamp01(0.90f + grip * 0.10f);
                    targetCurl[4] = Mathf.Clamp01(0.92f + grip * 0.08f);
                    break;
                case HandGripPose.Pistol:
                    targetCurl[0] = 0.62f;
                    targetCurl[1] = Mathf.Clamp01(0.24f + trig * 0.72f); // index rests on trigger!
                    targetCurl[2] = 0.90f;
                    targetCurl[3] = 0.92f;
                    targetCurl[4] = 0.94f;
                    break;
                case HandGripPose.Camera:
                    targetCurl[0] = 0.52f;
                    targetCurl[1] = Mathf.Clamp01(0.22f + trig * 0.65f); // shutter button finger!
                    targetCurl[2] = 0.78f;
                    targetCurl[3] = 0.82f;
                    targetCurl[4] = 0.85f;
                    break;
                case HandGripPose.Mallet:
                    targetCurl[0] = 0.60f;
                    targetCurl[1] = 0.76f;
                    targetCurl[2] = 0.82f;
                    targetCurl[3] = 0.84f;
                    targetCurl[4] = 0.86f;
                    break;
                case HandGripPose.ClimbLatch:
                    targetCurl[0] = 0.78f;
                    targetCurl[1] = 0.92f;
                    targetCurl[2] = 0.94f;
                    targetCurl[3] = 0.95f;
                    targetCurl[4] = 0.96f;
                    break;
                case HandGripPose.OpenPalm:
                    targetCurl[0] = Mathf.Clamp01(0.08f + grip * 0.72f);
                    targetCurl[1] = Mathf.Clamp01(0.06f + trig * 0.82f);
                    targetCurl[2] = Mathf.Clamp01(0.08f + grip * 0.84f);
                    targetCurl[3] = Mathf.Clamp01(0.10f + grip * 0.84f);
                    targetCurl[4] = Mathf.Clamp01(0.12f + grip * 0.82f);
                    break;
                default:
                    targetCurl[0] = Mathf.Clamp01((thumbTouch ? 0.55f : 0.12f) + grip * 0.42f);
                    targetCurl[1] = Mathf.Clamp01(0.14f + trig * 0.86f + (indexTouch ? 0.08f : 0f));
                    targetCurl[2] = Mathf.Clamp01(0.18f + grip * 0.82f);
                    targetCurl[3] = Mathf.Clamp01(0.22f + grip * 0.80f);
                    targetCurl[4] = Mathf.Clamp01(0.26f + grip * 0.78f);
                    break;
            }
            if (uiHover)
            {
                targetCurl[0] = 0.52f;
                targetCurl[1] = 0.04f; // crisp index finger UI pointer override
                targetCurl[2] = 0.84f;
                targetCurl[3] = 0.88f;
                targetCurl[4] = 0.92f;
            }

            float idleWave = Mathf.Sin(Time.time * 1.9f + (side.IsLeft ? 0f : 1.3f)) * 0.025f;
            float sm = Mathf.Clamp01(dt * 18f);
            float sSign = side.IsLeft ? 1f : -1f;
            float[] splayY = { 0f, sSign * 4.5f, sSign * 0.5f, -sSign * 3.5f, -sSign * 8.0f };

            for (int f = 0; f < 5; f++)
            {
                side.Curl[f] = Mathf.Lerp(side.Curl[f], Mathf.Clamp01(targetCurl[f] + idleWave), sm);
                float c = side.Curl[f];
                if (f == 0)
                {
                    if (side.Prox[0] != null)
                        side.Prox[0].localRotation = side.ThumbBaseRot[0] * Quaternion.Euler(c * 32f, -sSign * c * 18f, 0f);
                    if (side.Dist[0] != null)
                        side.Dist[0].localRotation = Quaternion.Euler(c * 46f, 0f, 0f);
                }
                else
                {
                    if (side.Prox[f] != null) side.Prox[f].localEulerAngles = new Vector3(8f + c * 68f, splayY[f], 0f);
                    if (side.Mid[f]  != null) side.Mid[f].localEulerAngles  = new Vector3(6f + c * 74f, 0f, 0f);
                    if (side.Dist[f] != null) side.Dist[f].localEulerAngles = new Vector3(4f + c * 52f, 0f, 0f);
                }
            }

            // 2. Gimbal-Free 2-Bone Analytical Shoulder -> Elbow -> Wrist IK
            Vector3 shoulder = headPos + torsoRot * new Vector3(s * 0.195f, -0.22f + breath, -0.045f);
            // Wrist target slightly behind palm origin so forearm connects cleanly into wrist joint
            Vector3 wrist = side.Hand.position - side.Hand.forward * 0.022f;

            // Subtle anatomical clavicle lift when reaching overhead
            float reachUp = Mathf.Clamp01((wrist.y - shoulder.y) * 1.4f);
            shoulder += torsoRot * new Vector3(-s * 0.022f * reachUp, 0.042f * reachUp, 0.025f * reachUp);

            Vector3 toWrist = wrist - shoulder;
            float dist = toWrist.magnitude;
            float maxReach = (UpperLen + ForeLen) * 0.992f;
            float minReach = Mathf.Abs(UpperLen - ForeLen) + 0.055f;
            float clampedD = Mathf.Clamp(dist, minReach, maxReach);
            Vector3 axis = dist > 0.001f ? (toWrist / dist) : (torsoRot * Vector3.forward);

            // Law of cosines for exact elbow angle
            float cosA = Mathf.Clamp((UpperLen * UpperLen + clampedD * clampedD - ForeLen * ForeLen) / (2f * UpperLen * clampedD), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

            // Natural anatomical elbow pole vector (down, slightly back & outward, rotating smoothly as hand rises!)
            Vector3 pole = torsoRot * new Vector3(s * (0.48f + 0.35f * reachUp), -0.82f + 0.35f * reachUp, -0.35f);
            Vector3 bendDir = Vector3.ProjectOnPlane(pole, axis);
            if (bendDir.sqrMagnitude < 0.0001f) bendDir = Vector3.ProjectOnPlane(Vector3.down + torsoRot * (Vector3.right * s), axis);
            bendDir.Normalize();

            Vector3 elbow = shoulder + axis * (UpperLen * cosA) + bendDir * (UpperLen * sinA);

            // Orient Upper Arm (Shoulder -> Elbow)
            Vector3 upDir = (elbow - shoulder).normalized;
            Vector3 upHint = Vector3.Cross(upDir, torsoRot * Vector3.right * s).normalized;
            if (upHint.sqrMagnitude < 0.001f) upHint = Vector3.up;
            side.UpperArm.position = shoulder;
            side.UpperArm.rotation = Quaternion.LookRotation(upDir, upHint);

            // Orient Elbow Joint
            side.Elbow.position = elbow;
            side.Elbow.rotation = side.UpperArm.rotation;

            // Orient Forearm (Elbow -> Wrist) WITH 55% Anatomical Pronation/Supination Roll Twist!
            Vector3 foreDir = (wrist - elbow).normalized;
            Quaternion baseFore = Quaternion.LookRotation(foreDir, upHint);
            Vector3 handUpProj = Vector3.ProjectOnPlane(side.Hand.up, foreDir);
            if (handUpProj.sqrMagnitude > 0.001f)
            {
                handUpProj.Normalize();
                float twistDeg = Vector3.SignedAngle(baseFore * Vector3.up, handUpProj, foreDir);
                baseFore = Quaternion.AngleAxis(twistDeg * 0.55f, foreDir) * baseFore;
            }
            side.Forearm.position = elbow;
            side.Forearm.rotation = baseFore;
            // Scale forearm length smoothly if player's real arms are slightly longer/shorter than 56cm
            float actualFore = Mathf.Clamp(Vector3.Distance(elbow, wrist), ForeLen * 0.85f, ForeLen * 1.28f);
            side.Forearm.localScale = new Vector3(1f, 1f, actualFore / ForeLen);
        }
    }

    public static class QMesh
    {
        static Shader _pbr, _glow;
        static Font _uiFont;
        public static float SfxVolume = 1.0f;

        static readonly Dictionary<string, Mesh> _modelMeshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> _modelMatCache = new Dictionary<string, Material>();
        static readonly Dictionary<string, AudioClip> _sfxCache = new Dictionary<string, AudioClip>();
        static AudioSource[] _sfxPool;
        static int _sfxPoolIdx;
        static ParticleSystem _burstPs;

        public static Font UiFont
        {
            get
            {
                if (_uiFont == null)
                {
                    _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (_uiFont == null)
                        _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "DejaVu Sans", "Liberation Sans", "Arial" }, 64);
                }
                return _uiFont;
            }
        }

        
        
        static Shader _crispUiSh;
        static readonly Dictionary<string, Texture2D> _uiTexCache = new Dictionary<string, Texture2D>();

        public static Texture2D LoadUiTex(string resName)
        {
            if (string.IsNullOrEmpty(resName)) return null;
            Texture2D t;
            if (_uiTexCache.TryGetValue(resName, out t) && t != null) return t;
            t = Resources.Load<Texture2D>("UI/" + resName);
            if (t != null)
            {
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                t.anisoLevel = 8;
                _uiTexCache[resName] = t;
            }
            return t;
        }

        public static Material CrispUiMat(string uiTexName, Color tint, Color accent, float hover = 0f)
        {
            if (_crispUiSh == null) _crispUiSh = Shader.Find("QuestSuite/CrispUI");
            var tex = LoadUiTex(uiTexName);
            if (_crispUiSh != null && tex != null)
            {
                var m = new Material(_crispUiSh);
                m.SetTexture("_MainTex", tex);
                m.SetColor("_Color", tint);
                m.SetColor("_Accent", accent);
                m.SetFloat("_Hover", hover);
                return m;
            }
            return HoloGlassMat(accent, 0.86f, 1.2f);
        }

        public static GameObject SpawnUiCard(string name, Transform parent, Vector3 pos, Vector3 euler, float w, float h, string uiTexName, Color accent)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localEulerAngles = euler;
            var mat = CrispUiMat(uiTexName, Color.white, accent, 0f);
            Spawn("Face", root, Quad(w, h), mat, Vector3.zero);
            Mesh bezel = LoadModelMesh("ui_panel_frame");
            if (bezel != null)
            {
                var bMat = Mat(new Color(0.06f, 0.08f, 0.12f), accent * 0.08f, accent, 0.72f, 0.24f, 0.45f);
                bMat.SetFloat("_Clearcoat", 0.55f);
                var frame = Spawn("Bezel", root, bezel, bMat, new Vector3(0f, 0f, 0.014f));
                frame.transform.localScale = new Vector3(w * 1.015f, h * 1.02f, 1f);
            }
            return root.gameObject;
        }

        static Shader _waterSh, _holoSh, _shadowSh, _godRaySh, _planetAtmoSh;

        /// <summary>Spawns a stereo-safe volumetric QuestSuite/GodRay light shaft using Blender godray_shaft.obj.</summary>
        public static GameObject SpawnGodRay(string name, Transform parent, Vector3 localPos, Vector3 euler,
            float widthScale, float heightScale, Color col, float intensity = 0.22f, float speed = 0.65f)
        {
            if (_godRaySh == null) _godRaySh = Shader.Find("QuestSuite/GodRay");
            if (_godRaySh == null) return null;
            Mesh mesh = LoadModelMesh("godray_shaft") ?? Cylinder(1.4f, 0.35f, 1.0f, 18);
            var mat = new Material(_godRaySh);
            mat.SetColor("_Color", col);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Speed", speed);
            mat.SetFloat("_Softness", 1.75f);
            var go = Spawn(name, parent, mesh, mat, localPos, euler);
            go.transform.localScale = new Vector3(widthScale, heightScale, widthScale);
            return go;
        }

        /// <summary>Wraps a planet Transform with a Rayleigh atmospheric scattering & animated cloud-swirl shell.</summary>
        public static GameObject SpawnPlanetAtmoShell(Transform planetParent, float planetRadius,
            Color atmoCol, Color cloudCol, float cloudSpeed = 0.24f, float cloudDensity = 0.42f, float rimStr = 1.15f)
        {
            if (_planetAtmoSh == null) _planetAtmoSh = Shader.Find("QuestSuite/PlanetAtmo");
            if (_planetAtmoSh == null || planetParent == null) return null;
            var mat = new Material(_planetAtmoSh);
            mat.SetColor("_AtmoCol", atmoCol);
            mat.SetColor("_CloudCol", cloudCol);
            mat.SetFloat("_CloudSpeed", cloudSpeed);
            mat.SetFloat("_CloudDensity", cloudDensity);
            mat.SetFloat("_RimPow", 2.7f);
            mat.SetFloat("_RimStr", rimStr);
            return Spawn("AtmoShell", planetParent, Sphere(planetRadius * 1.065f, 16, 28), mat, Vector3.zero);
        }
        static Mesh _unitQuadXZ;

        public static void SetPointLight3(Vector3 worldPos, Color col, float intensity)
        {
            Shader.SetGlobalVector("_QPoint3Pos", new Vector4(worldPos.x, worldPos.y, worldPos.z, intensity));
            Shader.SetGlobalColor("_QPoint3Col", col);
        }

        public static void SetHitFlash(GameObject go, float flash01)
        {
            if (go == null) return;
            var mrs = go.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < mrs.Length; i++)
                if (mrs[i] != null && mrs[i].material != null)
                    mrs[i].material.SetFloat("_HitFlash", Mathf.Clamp01(flash01));
        }

        /// <summary>Spawns a real CC0/Photogrammetry 3D model with GPU vertex animation (1=Wind Sway, 2=Fish Swim, 3=Energy Flow) and optional contact shadow.</summary>
        public static GameObject SpawnLivingModel(string name, Transform parent, string resName, Vector3 pos, Vector3 euler, Vector3 scale,
            int animMode, float animAmp = 0.07f, float animSpeed = 2.4f, float animFreq = 5.0f,
            Color tint = default, Color em = default, Color rim = default,
            float metal = 0.16f, float rough = 0.44f, float rimStr = 0.25f, float caust = 0f,
            bool addContactShadow = false, float shadowRadius = 0.8f, Func<Mesh> fallbackMesh = null)
        {
            var go = SpawnModel(name, parent, resName, pos, euler, scale, tint, em, rim, metal, rough, rimStr, caust, fallbackMesh, uniqueMat: true);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null)
            {
                mr.sharedMaterial.SetFloat("_AnimMode", (float)animMode);
                mr.sharedMaterial.SetFloat("_AnimAmp", animAmp);
                mr.sharedMaterial.SetFloat("_AnimSpeed", animSpeed);
                mr.sharedMaterial.SetFloat("_AnimFreq", animFreq);
                mr.sharedMaterial.SetFloat("_AnimPhase", UnityEngine.Random.Range(0f, 6.283f));
            }
            if (addContactShadow && parent != null)
                SpawnContactShadow(parent, new Vector3(pos.x, pos.y + 0.015f, pos.z), shadowRadius);
            return go;
        }

        /// <summary>Places a soft grounded contact AO shadow disc beneath any model or structure so nothing appears floating.</summary>
        public static GameObject SpawnContactShadow(Transform parent, Vector3 localPos, float radius = 0.9f, float darkness = 0.56f)
        {
            if (_shadowSh == null) _shadowSh = Shader.Find("QuestSuite/ShadowBlob");
            if (_shadowSh == null) return null;
            if (_unitQuadXZ == null)
            {
                var m = new Mesh();
                m.vertices = new[] { new Vector3(-1,0,-1), new Vector3(1,0,-1), new Vector3(1,0,1), new Vector3(-1,0,1) };
                m.normals  = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                m.uv       = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
                m.triangles= new[] { 0, 2, 1, 0, 3, 2 };
                m.RecalculateBounds();
                _unitQuadXZ = m;
            }
            var mat = new Material(_shadowSh);
            mat.SetFloat("_Darkness", darkness);
            var go = Spawn("ContactShadow", parent, _unitQuadXZ, mat, localPos);
            go.transform.localScale = new Vector3(radius, 1f, radius);
            return go;
        }

        /// <summary>Creates a subdivided real-time GPU Gerstner wave plane (0=Water, 1=Flowing Lava, 2=Waterfall Curtain).</summary>
        public static GameObject SpawnWaterPlane(string name, Transform parent, Vector3 localPos, float width, float depth,
            int segsX, int segsZ, Color deepCol, Color shallowCol, Color foamCol,
            float waveAmp = 0.055f, float waveFreq = 1.3f, float waveSpeed = 1.8f, float lavaMode = 0f, Vector3 euler = default)
        {
            if (_waterSh == null) _waterSh = Shader.Find("QuestSuite/Water");
            var mat = _waterSh != null ? new Material(_waterSh) : Mat(deepCol, shallowCol * 0.25f, foamCol, 0.1f, 0.12f, 0.6f);
            if (_waterSh != null)
            {
                mat.SetColor("_DeepCol", deepCol);
                mat.SetColor("_ShallowCol", shallowCol);
                mat.SetColor("_FoamCol", foamCol);
                mat.SetFloat("_WaveAmp", waveAmp);
                mat.SetFloat("_WaveFreq", waveFreq);
                mat.SetFloat("_WaveSpeed", waveSpeed);
                mat.SetFloat("_LavaMode", lavaMode);
            }
            int sx = Mathf.Clamp(segsX, 4, 48), sz = Mathf.Clamp(segsZ, 4, 48);
            var verts = new Vector3[(sx + 1) * (sz + 1)];
            var norms = new Vector3[verts.Length];
            var uvs   = new Vector2[verts.Length];
            var tris  = new int[sx * sz * 6];
            int vi = 0;
            for (int z = 0; z <= sz; z++)
            {
                float vz = z / (float)sz;
                for (int x = 0; x <= sx; x++)
                {
                    float vx = x / (float)sx;
                    verts[vi] = new Vector3((vx - 0.5f) * width, 0f, (vz - 0.5f) * depth);
                    norms[vi] = Vector3.up;
                    uvs[vi]   = new Vector2(vx, vz);
                    vi++;
                }
            }
            int ti = 0, stride = sx + 1;
            for (int z = 0; z < sz; z++)
                for (int x = 0; x < sx; x++)
                {
                    int a = z * stride + x, b = a + stride;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = b; tris[ti++] = b + 1; tris[ti++] = a + 1;
                }
            var mesh = new Mesh();
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateBounds();
            return Spawn(name, parent, mesh, mat, localPos, euler);
        }

        /// <summary>Creates a sleek frosted translucent VisionOS/Sci-Fi holographic glass panel with animated scanlines.</summary>
        public static Material HoloGlassMat(Color accent, float alpha = 0.78f, float scanSpeed = 1.5f)
        {
            if (_holoSh == null) _holoSh = Shader.Find("QuestSuite/HoloGlass");
            if (_holoSh == null) return Mat(new Color(0.015f, 0.025f, 0.045f), Color.black, accent, 0.35f, 0.25f, 0.55f);
            var m = new Material(_holoSh);
            m.SetColor("_Tint", new Color(0.012f, 0.022f, 0.042f, alpha));
            m.SetColor("_Accent", accent);
            m.SetFloat("_ScanSpeed", scanSpeed);
            return m;
        }

        public static TextMesh HoloPanelLabel(string name, Transform parent, Vector3 pos, Vector3 euler, float w, float h, int fontSize, float textScale, Color col, string text, Color borderCol = default)
        {
            if (borderCol.a < 0.01f) borderCol = new Color(0.18f, 0.92f, 1f, 1f);
            var root = new GameObject(name + "_HoloPanel").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localEulerAngles = euler;
            Spawn("Glass", root, Quad(w, h), CrispUiMat("ui_card_bg", new Color(0.95f, 0.98f, 1.0f, 0.92f), borderCol, 0.22f), new Vector3(0f, 0f, 0.012f));
            var bMat = Mat(borderCol * 0.3f, borderCol * 1.15f, Color.white, 0.45f, 0.18f, 0.9f);
            Spawn("BarT", root, Box(w * 0.36f, 0.008f, 0.012f), bMat, new Vector3(0f,  h * 0.495f, 0.008f));
            return Label(name, root, Vector3.zero, Vector3.zero, fontSize, textScale, col, text);
        }

        /// <summary>Spawns a continuous GPU ambient atmosphere particle field (embers, rain, sakura, plankton, stardust, pollen).</summary>
        public static ParticleSystem SpawnAmbientParticles(string name, Transform parent, Vector3 localPos, Vector3 boxSize,
            Color col, int maxCount = 120, float size = 0.07f, float riseSpeed = 0.6f, float driftSpeed = 0.45f, float life = 5.5f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxCount;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.65f, life * 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size * 1.25f);
            main.startColor = col;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = maxCount / Mathf.Max(1f, life);
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-driftSpeed, driftSpeed);
            vel.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.7f, riseSpeed * 1.3f);
            vel.z = new ParticleSystem.MinMaxCurve(-driftSpeed, driftSpeed);
            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(col.a, 0.18f), new GradientAlphaKey(col.a, 0.80f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;
            var ren = go.GetComponent<ParticleSystemRenderer>();
            ren.renderMode = ParticleSystemRenderMode.Billboard;
            var shd = Shader.Find("Sprites/Default");
            if (shd != null) { var pm = new Material(shd); pm.color = Color.white; ren.sharedMaterial = pm; }
            ps.Play();
            return ps;
        }

        public static void SetPointLight2(Vector3 worldPos, Color col, float intensity)
        {
            Shader.SetGlobalVector("_QPoint2Pos", new Vector4(worldPos.x, worldPos.y, worldPos.z, intensity));
            Shader.SetGlobalColor("_QPoint2Col", col);
        }

        public static Material Mat(Color col, Color em, Color rim, float metal = 0.25f, float rough = 0.32f, float rimStr = 0.35f, float grid = 0f, float caust = 0f, float pulse = 0f)
        {
            if (_pbr == null) _pbr = Shader.Find("QuestSuite/StereoPBR");
            var m = new Material(_pbr);
            m.SetColor("_Color", col);
            m.SetColor("_Emission", em);
            m.SetColor("_RimCol", rim);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Roughness", rough);
            m.SetFloat("_RimStr", rimStr);
            m.SetFloat("_Grid", grid);
            m.SetFloat("_Caustics", caust);
            m.SetFloat("_Pulse", pulse);
            m.SetFloat("_UseTex", 0f);
            m.SetFloat("_UseOrm", 0f);
            m.SetFloat("_BumpStr", 0f);
            m.SetFloat("_Triplanar", 0f);
            return m;
        }

        public static Material MatTex(string albedoRes, string normalRes, Color tint, Color em, Color rim,
            float metal = 0.2f, float rough = 0.35f, float rimStr = 0.3f,
            float tile = 1.0f, float bumpStr = 1.0f, bool triplanar = true,
            float grid = 0f, float caust = 0f, float pulse = 0f, string ormRes = null)
        {
            var m = Mat(tint, em, rim, metal, rough, rimStr, grid, caust, pulse);
            if (!string.IsNullOrEmpty(albedoRes))
            {
                var t = Resources.Load<Texture2D>("Textures/" + albedoRes);
                if (t != null)
                {
                    t.wrapMode = TextureWrapMode.Repeat;
                    t.anisoLevel = 8;
                    m.SetTexture("_MainTex", t);
                    m.SetFloat("_UseTex", 1f);
                }
            }
            if (!string.IsNullOrEmpty(normalRes) && bumpStr > 0.001f)
            {
                var n = Resources.Load<Texture2D>("Textures/" + normalRes);
                if (n != null)
                {
                    n.wrapMode = TextureWrapMode.Repeat;
                    n.anisoLevel = 8;
                    m.SetTexture("_BumpMap", n);
                    m.SetFloat("_BumpStr", bumpStr);
                }
            }
            // Auto-discover Poly Haven *_orm map if ormRes omitted!
            string ormKey = !string.IsNullOrEmpty(ormRes) ? ormRes : (!string.IsNullOrEmpty(albedoRes) ? albedoRes + "_orm" : null);
            if (!string.IsNullOrEmpty(ormKey))
            {
                var orm = Resources.Load<Texture2D>("Textures/" + ormKey);
                if (orm != null)
                {
                    orm.wrapMode = TextureWrapMode.Repeat;
                    orm.anisoLevel = 4;
                    m.SetTexture("_OrmMap", orm);
                    m.SetFloat("_UseOrm", 1f);
                }
            }
            m.SetFloat("_TexTile", tile);
            m.SetFloat("_Triplanar", triplanar ? 1f : 0f);
            return m;
        }

        /// <summary>Loads a real Poly Haven 1K PBR Texture Set (Albedo + Normal + ORM) from Resources/Textures/.</summary>
        public static Material MatPbr(string phBaseName, Color tint, Color em, Color rim,
            float tile = 0.25f, float bumpStr = 1.05f, bool triplanar = true, float caust = 0f)
        {
            return MatTex(phBaseName, phBaseName + "_normal", tint, em, rim, 0.15f, 0.55f, 0.22f, tile, bumpStr, triplanar, 0f, caust, 0f, phBaseName + "_orm");
        }

        /// <summary>Loads a real optimized CC0 .obj Mesh from Resources/Models/ (cached).</summary>
        public static Mesh LoadModelMesh(string resName)
        {
            if (string.IsNullOrEmpty(resName)) return null;
            Mesh cached;
            if (_modelMeshCache.TryGetValue(resName, out cached) && cached != null) return cached;
            Mesh m = Resources.Load<Mesh>("Models/" + resName);
            if (m == null)
            {
                var prefab = Resources.Load<GameObject>("Models/" + resName);
                if (prefab != null)
                {
                    var mf = prefab.GetComponentInChildren<MeshFilter>();
                    if (mf != null) m = mf.sharedMesh;
                }
            }
            if (m != null) _modelMeshCache[resName] = m;
            return m;
        }

        /// <summary>Builds/caches a QuestStereoPBR v4.0 Material wired to the model's baked _alb + _orm (+ optional _nor) atlas.</summary>
        public static Material LoadModelMat(string resName, Color tint = default, Color em = default, Color rim = default,
            float metal = 0.18f, float rough = 0.44f, float rimStr = 0.26f, float caust = 0f, bool uniqueInstance = false)
        {
            if (tint.a < 0.01f) tint = Color.white;
            if (rim.a < 0.01f) rim = new Color(0.55f, 0.85f, 1.0f, 1f);
            string cacheKey = resName + "_" + ColorUtility.ToHtmlStringRGB(tint) + "_" + ColorUtility.ToHtmlStringRGB(em) + "_" + caust.ToString("F1");
            Material cached;
            if (!uniqueInstance && _modelMatCache.TryGetValue(cacheKey, out cached) && cached != null) return cached;

            var m = Mat(tint, em, rim, metal, rough, rimStr, 0f, caust, 0f);
            var alb = Resources.Load<Texture2D>("Models/" + resName + "_alb");
            if (alb != null)
            {
                alb.wrapMode = TextureWrapMode.Clamp;
                alb.anisoLevel = 8;
                m.SetTexture("_MainTex", alb);
                m.SetFloat("_UseTex", 1f);
                m.SetFloat("_TexTile", 1f);
                m.SetFloat("_Triplanar", 0f);
            }
            var orm = Resources.Load<Texture2D>("Models/" + resName + "_orm");
            if (orm != null)
            {
                orm.wrapMode = TextureWrapMode.Clamp;
                m.SetTexture("_OrmMap", orm);
                m.SetFloat("_UseOrm", 1f);
            }
            var nor = Resources.Load<Texture2D>("Models/" + resName + "_nor");
            if (nor != null)
            {
                nor.wrapMode = TextureWrapMode.Clamp;
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpStr", 0.9f);
            }
            if (!uniqueInstance) _modelMatCache[cacheKey] = m;
            return m;
        }

        /// <summary>Spawns a real CC0 3D model with baked PBR+ORM texture atlas in 1 draw call (safe fallback if missing).</summary>
        public static GameObject SpawnModel(string name, Transform parent, string resName, Vector3 pos, Vector3 euler, Vector3 scale,
            Color tint = default, Color em = default, Color rim = default,
            float metal = 0.18f, float rough = 0.44f, float rimStr = 0.26f, float caust = 0f,
            Func<Mesh> fallbackMesh = null, bool uniqueMat = false)
        {
            Mesh mesh = LoadModelMesh(resName);
            Material mat;
            if (mesh != null)
            {
                mat = LoadModelMat(resName, tint, em, rim, metal, rough, rimStr, caust, uniqueMat);
            }
            else
            {
                mesh = fallbackMesh != null ? fallbackMesh() : Box(0.8f, 0.8f, 0.8f);
                mat = Mat(tint.a > 0.01f ? tint : Color.gray, em, rim.a > 0.01f ? rim : Color.cyan, metal, rough, rimStr, 0f, caust, 0f);
            }
            var go = Spawn(name, parent, mesh, mat, pos, euler);
            go.transform.localScale = scale;
            return go;
        }

        public static AudioClip LoadAudio(string resName, Func<AudioClip> fallback = null)
        {
            AudioClip clip;
            if (_sfxCache.TryGetValue(resName, out clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>("Audio/" + resName);
            if (clip == null && fallback != null) clip = fallback();
            if (clip != null) _sfxCache[resName] = clip;
            return clip;
        }

        static void EnsureSfxPool()
        {
            if (_sfxPool != null && _sfxPool.Length > 0 && _sfxPool[0] != null) return;
            var root = new GameObject("QuestSfx3DPool");
            _sfxPool = new AudioSource[18];
            for (int i = 0; i < _sfxPool.Length; i++)
            {
                var go = new GameObject("V_" + i);
                go.transform.SetParent(root.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1.0f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = 2.0f;
                s.maxDistance = 75.0f;
                s.dopplerLevel = 0.15f;
                _sfxPool[i] = s;
            }
        }

        /// <summary>Plays a pooled true-3D spatialized sound effect at worldPos with natural pitch randomization.</summary>
        public static void PlaySfx3D(string resName, Vector3 worldPos, float volume = 0.8f, float pitchVar = 0.07f, float basePitch = 1.0f)
        {
            if (SfxVolume <= 0.001f) return;
            var clip = LoadAudio(resName);
            if (clip == null) return;
            EnsureSfxPool();
            var s = _sfxPool[_sfxPoolIdx];
            _sfxPoolIdx = (_sfxPoolIdx + 1) % _sfxPool.Length;
            s.transform.position = worldPos;
            s.spatialBlend = 1.0f;
            s.pitch = Mathf.Clamp(basePitch + UnityEngine.Random.Range(-pitchVar, pitchVar), 0.5f, 1.85f);
            s.PlayOneShot(clip, Mathf.Clamp01(volume * SfxVolume));
        }

        public static void PlaySfx2D(string resName, float volume = 0.7f, float pitchVar = 0.04f, float basePitch = 1.0f)
        {
            if (SfxVolume <= 0.001f) return;
            var clip = LoadAudio(resName);
            if (clip == null) return;
            EnsureSfxPool();
            var s = _sfxPool[_sfxPoolIdx];
            _sfxPoolIdx = (_sfxPoolIdx + 1) % _sfxPool.Length;
            s.spatialBlend = 0.0f;
            s.pitch = Mathf.Clamp(basePitch + UnityEngine.Random.Range(-pitchVar, pitchVar), 0.5f, 1.85f);
            s.PlayOneShot(clip, Mathf.Clamp01(volume * SfxVolume));
        }

        /// <summary>Emits a silky GPU ParticleSystem burst at worldPos (sparks, debris, bubbles, petals, plasma).</summary>
        public static void SpawnBurst(Vector3 worldPos, Color col, int count = 18, float speed = 4.2f, float size = 0.09f, float lifetime = 0.55f, float gravity = 0.35f)
        {
            if (_burstPs == null)
            {
                var go = new GameObject("QuestGpuBurstFX");
                _burstPs = go.AddComponent<ParticleSystem>();
                var main = _burstPs.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 600;
                main.startLifetime = 0.55f;
                main.startSpeed = 4.0f;
                main.startSize = 0.09f;
                var em = _burstPs.emission; em.enabled = false;
                var sh = _burstPs.shape; sh.enabled = false;
                var sol = _burstPs.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
                var ren = go.GetComponent<ParticleSystemRenderer>();
                ren.renderMode = ParticleSystemRenderMode.Billboard;
                var shd = Shader.Find("Sprites/Default");
                if (shd != null)
                {
                    var pm = new Material(shd);
                    pm.color = Color.white;
                    ren.sharedMaterial = pm;
                }
            }
            var m = _burstPs.main;
            m.gravityModifier = gravity;
            var ep = new ParticleSystem.EmitParams();
            ep.startColor = col;
            ep.startLifetime = lifetime;
            ep.startSize = size;
            for (int i = 0; i < count; i++)
            {
                ep.position = worldPos + UnityEngine.Random.insideUnitSphere * (size * 0.7f);
                ep.velocity = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(speed * 0.35f, speed);
                _burstPs.Emit(ep, 1);
            }
        }

        public static void BuildSculptedHand(Transform hand, bool isLeft, Color baseCol, Color accentCol)
        {
            var rig = QuestRigBase.ActiveRig;
            if (rig != null)
            {
                rig.EnsureAvatarRig().BuildSide(hand, isLeft, baseCol, accentCol);
                return;
            }
            // Fallback only if called outside QuestRigBase
            var mBody = Mat(baseCol, Color.black, accentCol, 0.38f, 0.34f, 0.45f);
            Spawn("Palm", hand, LoadModelMesh(isLeft ? "vr_palm_L" : "vr_palm_R") ?? Box(0.072f, 0.022f, 0.082f), mBody, Vector3.zero);
        }

        public static Material GlowMat(Color col)
        {
            if (_glow == null) _glow = Shader.Find("QuestSuite/SoftGlow");
            var m = new Material(_glow);
            m.SetColor("_Color", col);
            return m;
        }

        public static GameObject Spawn(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        public static TextMesh Label(string name, Transform parent, Vector3 pos, Vector3 euler, int size, float scale, Color col, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = Vector3.one * scale;
            var tm = go.AddComponent<TextMesh>();
            Font f = UiFont;
            if (f != null) tm.font = f;
            tm.fontSize = size;
            tm.characterSize = 0.22f;
            tm.lineSpacing = 1.12f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (f != null && f.material != null) mr.sharedMaterial = f.material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            // v7.0 Crisp Drop-Shadow child for high-contrast VR legibility over bright scenes
            var shGo = new GameObject("Shadow");
            shGo.transform.SetParent(go.transform, false);
            shGo.transform.localPosition = new Vector3(0.032f, -0.032f, 0.045f);
            shGo.transform.localScale = Vector3.one;
            var stm = shGo.AddComponent<TextMesh>();
            if (f != null) stm.font = f;
            stm.fontSize = size;
            stm.characterSize = 0.22f;
            stm.lineSpacing = 1.12f;
            stm.anchor = TextAnchor.MiddleCenter;
            stm.alignment = TextAlignment.Center;
            stm.color = new Color(0.01f, 0.015f, 0.025f, 0.72f);
            stm.text = text;
            var smr = shGo.GetComponent<MeshRenderer>();
            if (smr != null)
            {
                if (f != null && f.material != null) smr.sharedMaterial = f.material;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }
            var sync = go.AddComponent<LabelShadowSync>();
            sync.Bind(tm, stm);
            return tm;
        }

        public static TextMesh PanelLabel(string name, Transform parent, Vector3 pos, Vector3 euler, float w, float h, int fontSize, float textScale, Color col, string text, Color borderCol = default)
        {
            if (borderCol.a < 0.01f) borderCol = new Color(0.18f, 0.90f, 1f, 1f);
            var root = new GameObject(name + "_Panel").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localEulerAngles = euler;
            var pMat = CrispUiMat("ui_card_bg", Color.white, borderCol, 0.15f);
            Spawn("Back", root, Quad(w, h), pMat, new Vector3(0f, 0f, 0.012f));
            var bezel = LoadModelMesh("ui_panel_frame");
            if (bezel != null)
            {
                var fMat = Mat(new Color(0.05f, 0.07f, 0.10f), borderCol * 0.16f, borderCol, 0.65f, 0.24f, 0.55f);
                var fGo = Spawn("Frame", root, bezel, fMat, new Vector3(0f, 0f, 0.022f));
                fGo.transform.localScale = new Vector3(w * 1.01f, h * 1.015f, 1f);
            }
            return Label(name, root, Vector3.zero, Vector3.zero, fontSize, textScale, col, text);
        }

        public static Mesh Box(float w, float h, float d)
        {
            float hx = w * 0.5f, hy = h * 0.5f, hz = d * 0.5f;
            var v = new Vector3[24]; var n = new Vector3[24]; var u = new Vector2[24]; var t = new int[36];
            int vi = 0, ti = 0;
            Action<Vector3, Vector3, Vector3, Vector3, Vector3> f = (a, b, c, e, nm) => {
                int s = vi;
                v[vi]=a; n[vi]=nm; u[vi]=new Vector2(0,0); vi++;
                v[vi]=b; n[vi]=nm; u[vi]=new Vector2(1,0); vi++;
                v[vi]=c; n[vi]=nm; u[vi]=new Vector2(1,1); vi++;
                v[vi]=e; n[vi]=nm; u[vi]=new Vector2(0,1); vi++;
                t[ti++]=s; t[ti++]=s+2; t[ti++]=s+1; t[ti++]=s; t[ti++]=s+3; t[ti++]=s+2;
            };
            f(new Vector3(-hx,hy,-hz), new Vector3(hx,hy,-hz), new Vector3(hx,hy,hz), new Vector3(-hx,hy,hz), Vector3.up);
            f(new Vector3(-hx,-hy,hz), new Vector3(hx,-hy,hz), new Vector3(hx,-hy,-hz), new Vector3(-hx,-hy,-hz), Vector3.down);
            f(new Vector3(hx,-hy,hz), new Vector3(-hx,-hy,hz), new Vector3(-hx,hy,hz), new Vector3(hx,hy,hz), Vector3.forward);
            f(new Vector3(-hx,-hy,-hz), new Vector3(hx,-hy,-hz), new Vector3(hx,hy,-hz), new Vector3(-hx,hy,-hz), Vector3.back);
            f(new Vector3(hx,-hy,-hz), new Vector3(hx,-hy,hz), new Vector3(hx,hy,hz), new Vector3(hx,hy,-hz), Vector3.right);
            f(new Vector3(-hx,-hy,hz), new Vector3(-hx,-hy,-hz), new Vector3(-hx,hy,-hz), new Vector3(-hx,hy,hz), Vector3.left);
            var m = new Mesh(); m.vertices = v; m.normals = n; m.uv = u; m.triangles = t; m.RecalculateBounds(); return m;
        }

        public static Mesh Sphere(float r, int rings = 14, int segs = 22)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            for (int y = 0; y <= rings; y++)
            {
                float vy = y / (float)rings, phi = vy * Mathf.PI, sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                for (int x = 0; x <= segs; x++)
                {
                    float ux = x / (float)segs, th = ux * Mathf.PI * 2f;
                    Vector3 nm = new Vector3(sp * Mathf.Cos(th), cp, sp * Mathf.Sin(th));
                    v.Add(nm * r); n.Add(nm); u.Add(new Vector2(ux, 1f - vy));
                }
            }
            int st = segs + 1;
            for (int y = 0; y < rings; y++) for (int x = 0; x < segs; x++) { int a = y*st+x, b = a+st; t.Add(a); t.Add(a+1); t.Add(b); t.Add(b); t.Add(a+1); t.Add(b+1); }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        public static Mesh Cylinder(float rBot, float rTop, float h, int segs = 20)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            float hh = h * 0.5f;
            for (int i = 0; i <= segs; i++)
            {
                float ux = i / (float)segs, a = ux * Mathf.PI * 2f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                Vector3 nm = new Vector3(ca, (rBot - rTop) / Mathf.Max(0.001f, h), sa).normalized;
                v.Add(new Vector3(ca * rBot, -hh, sa * rBot)); n.Add(nm); u.Add(new Vector2(ux, 0));
                v.Add(new Vector3(ca * rTop,  hh, sa * rTop)); n.Add(nm); u.Add(new Vector2(ux, 1));
            }
            for (int i = 0; i < segs; i++) { int b = i * 2; t.Add(b); t.Add(b+1); t.Add(b+3); t.Add(b); t.Add(b+3); t.Add(b+2); }
            int topC = v.Count; v.Add(new Vector3(0, hh, 0)); n.Add(Vector3.up); u.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segs; i++) { float a = i/(float)segs*Mathf.PI*2f; v.Add(new Vector3(Mathf.Cos(a)*rTop, hh, Mathf.Sin(a)*rTop)); n.Add(Vector3.up); u.Add(Vector2.zero); }
            for (int i = 0; i < segs; i++) { t.Add(topC); t.Add(topC+2+i); t.Add(topC+1+i); }
            int botC = v.Count; v.Add(new Vector3(0, -hh, 0)); n.Add(Vector3.down); u.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segs; i++) { float a = i/(float)segs*Mathf.PI*2f; v.Add(new Vector3(Mathf.Cos(a)*rBot, -hh, Mathf.Sin(a)*rBot)); n.Add(Vector3.down); u.Add(Vector2.zero); }
            for (int i = 0; i < segs; i++) { t.Add(botC); t.Add(botC+1+i); t.Add(botC+2+i); }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        public static Mesh Torus(float majR, float minR, int majS = 28, int minS = 10)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= majS; i++)
            {
                float a = i / (float)majS * Mathf.PI * 2f;
                Vector3 c = new Vector3(Mathf.Cos(a) * majR, 0f, Mathf.Sin(a) * majR);
                Vector3 rad = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= minS; j++)
                {
                    float b = j / (float)minS * Mathf.PI * 2f;
                    Vector3 nm = (rad * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b)).normalized;
                    v.Add(c + nm * minR); n.Add(nm); u.Add(new Vector2(i / (float)majS, j / (float)minS));
                }
            }
            int st = minS + 1;
            for (int i = 0; i < majS; i++) for (int j = 0; j < minS; j++) { int a = i*st+j, b = a+st; t.Add(a); t.Add(b); t.Add(a+1); t.Add(b); t.Add(b+1); t.Add(a+1); }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        public static Mesh Quad(float w, float h)
        {
            float hx = w * 0.5f, hy = h * 0.5f;
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-hx,-hy,0), new Vector3(hx,-hy,0), new Vector3(hx,hy,0), new Vector3(-hx,hy,0) };
            m.normals  = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv       = new[] { new Vector2(0,0), new Vector2(1,0), new Vector2(1,1), new Vector2(0,1) };
            m.triangles= new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds(); return m;
        }
    }

    public class LabelShadowSync : MonoBehaviour
    {
        TextMesh _src, _shadow;
        string _lastText;
        TextAlignment _lastAlign;
        TextAnchor _lastAnchor;
        public void Bind(TextMesh src, TextMesh shadow)
        {
            _src = src; _shadow = shadow;
            if (_src != null) { _lastText = _src.text; _lastAlign = _src.alignment; _lastAnchor = _src.anchor; }
        }
        void LateUpdate()
        {
            if (_src == null || _shadow == null) return;
            if (_src.text != _lastText) { _lastText = _src.text; _shadow.text = _lastText; }
            if (_src.alignment != _lastAlign) { _lastAlign = _src.alignment; _shadow.alignment = _lastAlign; }
            if (_src.anchor != _lastAnchor) { _lastAnchor = _src.anchor; _shadow.anchor = _lastAnchor; }
        }
    }
}