using UnityEngine.XR.Hands;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace Skyrelay
{
    public static class SkyrelayBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (UnityEngine.Object.FindAnyObjectByType<SkyrelayGame>() == null)
            {
                GameObject item = new GameObject("Skyrelay Game");
                item.AddComponent<SkyrelayGame>();
            }
        }
    }

    public sealed partial class SkyrelayGame : MonoBehaviour
    {
        sealed class TowerView
        {
            public GameObject Root;
            public Transform Keep, Flag, Compass;
            public SettlementMotion Motion;
            public Vector3 BaseKeepScale, BaseFlagScale;
            public int Owner = -1;
            public int DisplayedUnits = -1;
            public MeshFilter Plate, SignalPlate;
            public readonly MeshFilter[] Charges = new MeshFilter[MatchModel.DispatchLimit];
            public MeshFilter Countdown;
            public string Role, Receipt;
            public float ReceiptUntil;
            public int Produced;
            public BillboardText Units, Signal, FogPin;
            public Rect PinBounds, SignalBounds, KeepBounds;
            public float ScreenScale;
            public bool Warned;
            public bool CriticalDanger;
            public float PulseStart = -10f;
            public float PulseDuration = 0.25f;
            public float PulseStrength;
            public float FlagRiseStart = -10f;
            public float BadgePopStart = -10f;
            public LineRenderer Ring;
            public LineRenderer OwnerRing;
            public LineRenderer Route;
            public int RouteTo = -1;
        }

        sealed class FlightView
        {
            public GameObject Root;
            public Transform[] Soldiers;
            public Vector3[] Offsets;
            public BillboardText Units;
            public int DisplayedUnits;
        }

        static readonly Vector3[] SquadOffsets = {
            new Vector3(0f, 0f, .24f),
            new Vector3(-.34f, -.02f, -.10f),
            new Vector3(.34f, -.02f, -.10f),
            new Vector3(-.60f, -.04f, -.44f),
            new Vector3(.60f, -.04f, -.44f),
            new Vector3(0f, .05f, -.34f),
            new Vector3(-.42f, .07f, -.76f),
            new Vector3(.42f, .07f, -.76f),
            new Vector3(0f, .10f, -.92f),
        };

        static int SquadSize(int units) => units >= 24 ? 9 : units >= 16 ? 7 : units >= 6 ? 5 : units >= 2 ? 3 : 1;

        static int CountBits(int mask)
        {
            int count = 0;
            while (mask != 0)
            {
                mask &= mask - 1;
                count++;
            }
            return count;
        }

        sealed class ButtonView
        {
            public string Action;
            public int Mission = -1;
            public GameObject Root;
            public MeshFilter Face, Icon;
            public BillboardText Label;
            public string Caption = "";
        }

        sealed class HandState
        {
            public XRNode Node;
            public InputDevice Device;
            public Color BaseColor;
            public bool Valid;
            public bool HasPose;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public Vector3 PinchWorldPosition;
            public Vector3 IndexTipWorld;
            public Vector3 DragStartWorld;
            public int SweepSite = -1;
            public float SweepStart;
            public bool Optical, Armed, OpticalPoseSeeded;
            public bool DragMoved, EmptyPinch;
            public float PinchStrength;
            public int Magnet = -1;
            public float Stable;
            public float SwitchGuardUntil;
            public float ButtonCooldownUntil;
            public float PinchCooldownUntil;
            public bool Trigger;
            public bool PreviousTrigger;
            public bool Primary, AddPressed;
            public bool Grip;
            public XRController Controller;
            public PoseControl Aim;
            public SkyrelayHandRig Rig;
            public LineRenderer Beam;
            public Material BeamMaterial;
            public LineRenderer DragArc;
            public int ActiveArcs;
            public readonly Vector3[] ArcPoints = new Vector3[33];
            public readonly LineRenderer[] DragArcs = new LineRenderer[16];
            public GameObject Tip;
            public Material TipMaterial;
            public GameObject PinchOrb;
            public Material PinchMaterial;
            public InteractiveTarget Hover;
            public Vector3 HitPoint;
            public int PressSource = -1;
            public bool PressConsumed;
            public bool RalliedMulti;
            public int HeldCardSlot = -1;
            public CardKind HeldCardKind;
            public bool CardDragging;
            public int CardTargetTower = -1;
            public bool CardGlobalArmed;
        }

        const float InitialBoardScale = 0.095f;
        const float GiantBoardScale = 0.051f;
        const float GiantForwardMeters = 0.505f;
        const float GiantDropMeters = 0.38f;
        // All faces are authored in tabletop coordinates. Only tracking devices and sky use the live eye.
        Quaternion ReadingAngle => Quaternion.Euler(giantTabletop ? 37f : 38f, 0, 0);
        Quaternion TrayAngle => giantTabletop ? Quaternion.Euler(63f, 0, 0) : ReadingAngle;
        bool RequiresTracking => Application.platform == RuntimePlatform.Android || XRSettings.isDeviceActive;
        const float MinBoardScale = 0.036f;
        const float MaxBoardScale = 0.125f;
        const float RayDistance = 4f;
        const float PinchPressThreshold = 0.84f;
        const float PinchReleaseThreshold = 0.42f;
        const float PinchDebounceSeconds = 0.065f;
        const float PinchReleaseDebounceSeconds = 0.022f;
        const float PinchReleaseCooldownSeconds = 0.14f;
        const float ModeSwitchGuardSeconds = 0.25f;
        const float ButtonCooldownSeconds = 0.38f;
        const int XrPoseRequiredStableFrames = 5;

        bool OpticalActive => (leftHand != null && leftHand.Optical) || (rightHand != null && rightHand.Optical);
        bool giantTabletop;
        bool xrBoardCentered;
        int xrPoseStableFrames;
        float xrPoseWaitElapsed;
        float xrStartYaw;
        Vector3 xrLastHeadPos;
        float xrLastCamOffsetY;
        bool xrOriginEventsBound;
        readonly List<XRInputSubsystem> xrInputSubsystems = new List<XRInputSubsystem>();
        int lastActionFrame = -1;
        float lastTestAction = -1;
        float inputTimeOverride = -1f;
        float InputNow => inputTimeOverride >= 0f ? inputTimeOverride : Time.unscaledTime;

        MatchModel match;
        Transform boardRoot;
        TableLayout layout;
        Transform towerRoot;
        Transform flightRoot;
        Transform menuRoot;
        readonly List<TowerView> towerViews = new List<TowerView>();
        readonly Dictionary<FlightState, FlightView> flightViews = new Dictionary<FlightState, FlightView>();
        readonly List<FlightState> stale = new List<FlightState>();
        readonly RaycastHit[] pickHits = new RaycastHit[32];
        readonly List<ButtonView> buttons = new List<ButtonView>();
        readonly List<ButtonView> missionButtons = new List<ButtonView>();
        GameObject medallionRoot;
        Transform medallionDisc;
        Renderer medallionCoreRenderer;
        Material medallionGoldMat, medallionWinMat, medallionLoseMat;
        LineRenderer medallionHalo;
        BillboardText medallionTitle, medallionSub;
        float finishedAt = -10f;
        InteractiveTarget desktopHover;
        readonly Dictionary<int, Material> ownerMaterials = new Dictionary<int, Material>();
        Voyage voyage;
        BattleFx effects;
        readonly List<GameObject> terrain = new List<GameObject>();
        Camera eye;
        float clock;
        Deck deck;
        Material gold, course;
        BillboardText titleText, chapterText, detailText;
        HandState leftHand;
        HandState rightHand;
        HandState activeHand;
        int mission;
        int selected;
        bool collecting;
        DispatchPreview[] routes;
        readonly HandState mouseHand = new HandState();
        int hoverTower = -1;
        bool paused;
        bool menuOpen;
        bool grabbing;
        bool tactical = true, menuTactical;
        Difficulty difficulty = Difficulty.Captain, menuDifficulty;
        SkyrelayAudio battleAudio;
        MatchState lastEndState = MatchState.Ready;
        Vector3 grabStartMiddle;
        Vector3 grabStartVector;
        Vector3 boardStartPosition;
        Quaternion boardStartRotation;
        Vector3 boardStartScale;

        static void RemoveView(UnityEngine.Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }

        void Start()
        {
            Application.targetFrameRate = 72;
            CreateMaterials();
            ConfigureCamera();
            CreateBoard();
            CreateInterface();
            CreateHands();
            CreateAudio();
            BindXrOriginEvents();
            LoadMission(0);
            CheckAutoDemoLaunch();
            if (Application.isPlaying && !autoDemoEnabled && ShouldTrain(TrainingKey))
                BeginTraining(1);
        }

        void BindXrOriginEvents()
        {
            if (xrOriginEventsBound) return;
            xrInputSubsystems.Clear();
            SubsystemManager.GetSubsystems(xrInputSubsystems);
            for (int i = 0; i < xrInputSubsystems.Count; i++)
                if (xrInputSubsystems[i] != null)
                    xrInputSubsystems[i].trackingOriginUpdated += OnTrackingOriginUpdated;
            if (xrInputSubsystems.Count > 0) xrOriginEventsBound = true;
        }

        void UnbindXrOriginEvents()
        {
            for (int i = 0; i < xrInputSubsystems.Count; i++)
                if (xrInputSubsystems[i] != null)
                    xrInputSubsystems[i].trackingOriginUpdated -= OnTrackingOriginUpdated;
            xrInputSubsystems.Clear();
            xrOriginEventsBound = false;
        }

        void OnTrackingOriginUpdated(XRInputSubsystem subsystem)
        {
            if (subsystem.running && RequiresTracking) RequestAlignment();
        }

        // Focus changes, level transitions and ordinary head movement never request placement.
        void RequestAlignment()
        {
            xrBoardCentered = false;
            xrPoseStableFrames = 0;
            xrPoseWaitElapsed = 0;
            grabbing = false;
            ClearSelection();
            foreach (var h in new[] { leftHand, rightHand })
            {
                CancelHeldCard(h, false);
                h.Rig.SetVisible(false);
                h.Beam.gameObject.SetActive(false);
                h.Tip.SetActive(false);
                h.PinchOrb.SetActive(false);
                h.OpticalPoseSeeded = h.Armed = h.Trigger = h.EmptyPinch = false;
                h.PressSource = -1;
                h.SwitchGuardUntil = InputNow + ModeSwitchGuardSeconds;
            }
            boardRoot.gameObject.SetActive(false);
        }

        void CreateMaterials()
        {
            for (int i = 0; i < Voyage.Factions.Length; i++)
                ownerMaterials[i] = Visuals.Unlit(Voyage.Factions[i] * .9f);
            deck = new Deck();
            gold = Visuals.Unlit(new Color(1,.85f,.48f));
            course = new Material(Resources.Load<Shader>("Course"));
            courseStyle = new MaterialPropertyBlock();
        }

        void ConfigureCamera()
        {
            eye = Camera.main;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.nearClipPlane = .025f;
            eye.farClipPlane = 85;
            RenderSettings.fog = false;
            if(!RequiresTracking)
            {
                var driver=eye.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                if(driver) driver.enabled=false;
                eye.transform.position=new Vector3(0,1.99f,.10f);
                eye.transform.LookAt(new Vector3(0,1.005f,1.35f));
                eye.fieldOfView=58;
            }
        }

        void CreateAudio()
        {
            battleAudio = new SkyrelayAudio(gameObject);
        }

        void CreateBoard()
        {
            GameObject board = new GameObject("Skyrelay Table");
            board.transform.position = new Vector3(0f, 0.95f, 1.35f);
            board.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            board.transform.localScale = Vector3.one * InitialBoardScale;
            boardRoot = board.transform;

            GameObject towers = new GameObject("Towers");
            towers.transform.SetParent(boardRoot, false);
            towerRoot = towers.transform;
            GameObject flights = new GameObject("Flights");
            flights.transform.SetParent(boardRoot, false);
            flightRoot = flights.transform;
            effects = new BattleFx(flightRoot);

            voyage = new Voyage(transform, boardRoot);
            if (RequiresTracking) board.SetActive(false);
        }

        void PlaceGiantTabletop(Vector3 headPosition, float headYawDegrees)
        {
            giantTabletop = xrBoardCentered = true;
            voyage.AnchorWeather(headPosition, headYawDegrees);
            boardRoot.gameObject.SetActive(true);
            Quaternion yaw = Quaternion.Euler(0f, headYawDegrees, 0f);
            boardRoot.position = headPosition + yaw * new Vector3(0f, -GiantDropMeters, GiantForwardMeters);
            boardRoot.rotation = yaw; // True horizontal XZ plane: every island & tower stands strictly upright along Vector3.up!
            boardRoot.localScale = Vector3.one * GiantBoardScale;
            if (hudRoot != null) ApplyHudLayout(true);
        }

        void ApplyHudLayout(bool giant)
        {
            hudRoot.localRotation = Quaternion.identity;
            if (giant)
            {
                titleText.transform.localPosition = new Vector3(-5.10f, 4.52f, 5.45f);
                scoreText.transform.localPosition = new Vector3(1.55f, 4.52f, 5.45f);
                goalText.transform.localPosition = new Vector3(0f, 3.80f, 5.15f);
                detailText.transform.localPosition = new Vector3(0f, -0.42f, -5.65f);
                SetButtonPos("group", new Vector3(-5.15f, -0.42f, -5.65f));
                SetButtonPos("difficulty", new Vector3(5.15f, -0.42f, -5.65f));
                SetButtonPos("rules", new Vector3(-5.15f, -0.42f, -5.65f));
                SetButtonPos("pause", new Vector3(-5.85f, -0.76f, -6.75f));
                SetButtonPos("map", new Vector3(-4.15f, -0.76f, -6.75f));
                SetButtonPos("reset", new Vector3(4.15f, -0.76f, -6.75f));
                SetButtonPos("next", new Vector3(5.85f, -0.76f, -6.75f));
                if (medallionRoot != null) medallionRoot.transform.localPosition = new Vector3(0f, 1.55f, -0.85f);
                ApplyCardTrayLayout(true);
                Transform menuTitle = menuRoot.Find("Menu Title");
                if (menuTitle) menuTitle.localPosition = new Vector3(0f, 2.15f, 3.25f);

            }
            else
            {
                titleText.transform.localPosition = new Vector3(-7.26f, 4.25f, 6.25f);
                scoreText.transform.localPosition = new Vector3(-.39f, 4.25f, 6.25f);
                goalText.transform.localPosition = new Vector3(-.39f, 3.43f, 5.85f);
                detailText.transform.localPosition = new Vector3(0f, -.59f, -5.56f);
                SetButtonPos("map", new Vector3(3.9f, 4.25f, 6.25f));
                SetButtonPos("pause", new Vector3(5.75f, 4.25f, 6.25f));
                SetButtonPos("reset", new Vector3(7.6f, 4.25f, 6.25f));
                SetButtonPos("next", new Vector3(9.45f, 4.25f, 6.25f));
                SetButtonPos("group", new Vector3(-5.18f, -.59f, -5.56f));
                SetButtonPos("difficulty", new Vector3(5.18f, -.59f, -5.56f));
                SetButtonPos("rules", new Vector3(-5.18f, -.59f, -5.56f));
                if (medallionRoot != null) medallionRoot.transform.localPosition = new Vector3(0f, 1.95f, -1.35f);
                ApplyCardTrayLayout(false);
                Transform menuTitle = menuRoot.Find("Menu Title");
                if (menuTitle) menuTitle.localPosition = new Vector3(0f, 3.27f, 4f);

            }
            PageLayout(giant);
            Vector3 options = giant ? new Vector3(0,-.76f,-6.75f) : new Vector3(0,-1.32f,-6.78f);
            SetButtonPos("skin", options + Vector3.left*2.05f);
            SetButtonPos("music", options);
            SetButtonPos("align", options + Vector3.right*2.05f);
            var header = giant ? Quaternion.Euler(12, 0, 0) : ReadingAngle;
            titleText.transform.localRotation = scoreText.transform.localRotation = goalText.transform.localRotation = header;
            detailText.transform.localRotation = TrayAngle;
            medallionRoot.transform.localRotation = ReadingAngle;
            chartTitle.transform.localRotation = chartInfo.transform.localRotation = ReadingAngle;
            foreach (var tile in missionButtons)
            {
                tile.Root.transform.localRotation = ReadingAngle;
                tile.Root.transform.localScale = Vector3.one * (giant ? .91f : 1f) * (tile.Mission >= IslandChapter ? 1.2f : 1f);
            }
            foreach (var button in buttons)
                button.Root.transform.localRotation = button.Action is "choiceA" or "choiceB" ? ReadingAngle :
                    giant || button.Root.transform.localPosition.z < 0 ? TrayAngle : ReadingAngle;
            foreach (var v in towerViews)
            {
                v.Units.transform.localRotation = ReadingAngle;
                if (v.FogPin) v.FogPin.transform.localRotation = ReadingAngle;
            }
        }

        void SetButtonPos(string action, Vector3 pos)
        {
            foreach (var b in buttons)
                if (b.Action == action) { b.Root.transform.localPosition = pos; return; }
        }

        void CreateInterface()
        {
            CreateCommandHud();
            CreateButton("map", new Vector3(3.9f, 4.25f, 6.25f), "选关", buttons);
            CreateButton("pause", new Vector3(5.75f, 4.25f, 6.25f), "暂停", buttons);
            CreateButton("reset", new Vector3(7.6f, 4.25f, 6.25f), "重开", buttons);
            CreateButton("next", new Vector3(9.45f, 4.25f, 6.25f), "下一关", buttons);
            CreateButton("group", new Vector3(-5.18f, -.59f, -5.56f), "多选", buttons);
            CreateButton("difficulty", new Vector3(5.18f, -.59f, -5.56f), "标准", buttons);
            CreateButton("rules", new Vector3(-5.18f, -.59f, -5.56f), "战术", buttons);

            CreateButton("gather", Vector3.zero, "合兵", buttons);
            CreateButton("advance", Vector3.zero, "下一关", buttons);
            CreateButton("near", Vector3.zero, "近控", buttons);
            CreateButton("chapter", Vector3.zero, "新群岛", buttons).Root.transform.localScale = Vector3.one * 1.23f;
            CreateButton("music", Vector3.zero, "音乐开", buttons);
            CreateButton("skin", Vector3.zero, "换手", buttons);
            CreateButton("align", Vector3.zero, "复位", buttons);
            CreateButton("choiceA", new Vector3(-1.8f, .22f, -1.2f), "基础", buttons);
            CreateButton("choiceB", new Vector3(1.8f, .22f, -1.2f), "手牌", buttons);

            GameObject menu = new GameObject("Mission Menu");
            menu.transform.SetParent(hudRoot, false);
            menuRoot = menu.transform;
            chartInfo = deck.Text("Lesson notes", menuRoot, new Vector3(0, 1.24f, .68f), "", Ivory, .355f, 6.8f);
            deck.Art(chartInfo.transform, "navy", 0, -.02f, 7.4f, .85f);
            chartTitle = deck.Text("Menu Title", menuRoot, new Vector3(0, 3.27f, 4), "战役航图", Ink, .46f, 3, .12f);
            deck.Art(chartTitle.transform, "order", 0, -.025f, 4.75f, .94f);
            deck.Art(chartTitle.transform, "compass", -1.69f, 0, .76f, .76f, 3);
            for (int i = 0; i < MatchModel.MissionCount; i++)
            {
                int rowLength = Mathf.Min(5, MatchModel.MissionCount-i/5*5);
                float x = (i%5-(rowLength-1)*.5f)*2.55f;
                float z = 2.8f-i/5*1.38f;
                ButtonView view = CreateButton("mission" + i, new Vector3(x, 1.9f-i/5*.48f, z), MatchModel.MissionName(i), missionButtons);
                view.Mission = i;
                InteractiveTarget target = view.Root.GetComponent<InteractiveTarget>();
                target.Kind = InteractiveKind.Mission;
                target.Index = i;
                target.Action = "";
            }
            menuRoot.gameObject.SetActive(false);
            CreateContinueMedallion();
            CreateCardViews();
            ApplyHudLayout(giantTabletop);
        }

        void CreateContinueMedallion()
        {
            medallionRoot = new GameObject("Continue Medallion");
            medallionRoot.transform.SetParent(hudRoot, false);
            medallionRoot.transform.localPosition = new Vector3(0f, 1.95f, -1.35f);
            var col = medallionRoot.AddComponent<BoxCollider>();
            col.size = new Vector3(5.6f, 1.75f, 1.15f);
            var target = medallionRoot.AddComponent<InteractiveTarget>();
            target.Kind = InteractiveKind.Button;
            target.Action = "continue";

            medallionGoldMat = Visuals.Unlit(new Color(0.96f, 0.78f, 0.30f));
            medallionWinMat = Visuals.Unlit(new Color(0.11f, 0.34f, 0.62f));
            medallionLoseMat = Visuals.Unlit(new Color(0.56f, 0.16f, 0.14f));

            var discHost = new GameObject("Medallion 3D Crest");
            discHost.transform.SetParent(medallionRoot.transform, false);
            medallionDisc = discHost.transform;

            var rim = Visuals.Primitive(PrimitiveType.Cylinder, "Medallion Rim", medallionDisc,
                new Vector3(0f, 0f, 0.14f), new Vector3(5.35f, 0.10f, 1.62f), medallionGoldMat);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            RemoveView(rim.GetComponent<Collider>());

            var core = Visuals.Primitive(PrimitiveType.Cylinder, "Medallion Core", medallionDisc,
                new Vector3(0f, 0f, 0.04f), new Vector3(4.92f, 0.10f, 1.38f), medallionWinMat);
            core.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            RemoveView(core.GetComponent<Collider>());
            medallionCoreRenderer = core.GetComponent<Renderer>();

            medallionHalo = Visuals.Line("Medallion Halo", medallionDisc, course, 1f, false);
            medallionHalo.numCapVertices = medallionHalo.numCornerVertices = 0;
            const int segs = 40;
            medallionHalo.positionCount = segs + 1;
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                medallionHalo.SetPosition(i, new Vector3(Mathf.Cos(a) * 2.86f, Mathf.Sin(a) * 0.94f, -0.06f));
            }

            medallionTitle = deck.Text("Medallion Title", medallionRoot.transform, new Vector3(0f, 0.19f, -0.18f),
                "继续征战 · 下一城", Ivory, .46f, 3.85f, layer: 9);
            medallionSub = deck.Text("Medallion Sub", medallionRoot.transform, new Vector3(0f, -0.30f, -0.18f),
                "捏合立即开战", Honey, .245f, 3.55f, layer: 9);
            medallionRoot.SetActive(false);
        }

        ButtonView CreateButton(string action, Vector3 position, string caption, List<ButtonView> collection)
        {
            Transform parent = collection == missionButtons ? menuRoot : hudRoot;
            GameObject root = new GameObject("Button " + action);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            bool tile = collection == missionButtons;
            if (action is "choiceA" or "choiceB") root.transform.localScale = Vector3.one * 1.46f;
            float width = tile ? 2.4f : 1.77f;
            root.AddComponent<BoxCollider>().size = new Vector3(width,.8f,.65f);
            InteractiveTarget target = root.AddComponent<InteractiveTarget>();
            target.Kind = InteractiveKind.Button;
            target.Action = action;
            ButtonView view = new ButtonView
            {
                Action = action,
                Root = root,
                Caption = caption
            };
            view.Label = deck.Text("Label", root.transform, Vector3.zero, caption, Ivory,
                tile ? .319f : .365f, tile ? 2.08f : 1.06f, tile ? 0 : .21f);
            view.Face = deck.Art(view.Label.transform, "button", 0, -.025f, width, tile ? .87f : .85f);
            if (!tile) view.Icon = deck.Art(view.Label.transform, ButtonIcon(action), -.53f, 0, .39f, .39f, 3);
            collection.Add(view);
            return view;
        }

        void CreateHands()
        {
            leftHand = CreateHand(XRNode.LeftHand, new Color(0.45f, 0.9f, 1f));
            rightHand = CreateHand(XRNode.RightHand, new Color(1f, 0.78f, 0.26f));
            SetSkin(PlayerPrefs.GetInt(SkinKey), false);
        }

        HandState CreateHand(XRNode node, Color color)
        {
            GameObject root = new GameObject(node == XRNode.LeftHand ? "Left Controller" : "Right Controller");
            root.transform.SetParent(transform, false);
            Material beamMat = Visuals.Unlit(color);
            Material tipMat = Visuals.Unlit(color);
            Material pinchMat = Visuals.Unlit(color);
            HandState hand = new HandState
            {
                Node = node,
                BaseColor = color,
                BeamMaterial = beamMat,
                TipMaterial = tipMat,
                PinchMaterial = pinchMat
            };
            hand.Beam = Visuals.Line("Beam", root.transform, beamMat, .002f, true);
            hand.Beam.endWidth = .004f;
            hand.Beam.positionCount = 2;
            for (int i = 0; i < hand.DragArcs.Length; i++)
            {
                var arc = Visuals.Line("Hand Drag Arc " + i, boardRoot, course, 1f, false);
                arc.numCapVertices = arc.numCornerVertices = 0;
                arc.gameObject.SetActive(false);
                hand.DragArcs[i] = arc;
            }
            hand.DragArc = hand.DragArcs[0];
            hand.Rig = new SkyrelayHandRig(root.transform, node == XRNode.LeftHand ? "Left Giant Hand" : "Right Giant Hand", color);
            hand.Tip = Visuals.Primitive(PrimitiveType.Sphere, "Beam Tip", root.transform, Vector3.zero, Vector3.one * .014f, tipMat);
            Collider tipCollider = hand.Tip.GetComponent<Collider>();
            if (tipCollider != null) RemoveView(tipCollider);
            hand.PinchOrb = Visuals.Primitive(PrimitiveType.Sphere, "Pinch Indicator", root.transform, Vector3.zero, Vector3.one * .014f, pinchMat);
            Collider orbCollider = hand.PinchOrb.GetComponent<Collider>();
            if (orbCollider != null) RemoveView(orbCollider);
            hand.Beam.gameObject.SetActive(false);
            hand.Tip.SetActive(false);
            hand.PinchOrb.SetActive(false);
            return hand;
        }

        void LoadMission(int index)
        {
            lesson = 0;
            suspendedMatch = null;
            mission = Mathf.Clamp(index, 0, MatchModel.MissionCount - 1);
            match = new MatchModel(mission, difficulty, tactical);
            MountBoard();
            if (Application.isPlaying && !autoDemoEnabled) OfferCards(CardLessonKey);
        }

        void MountBoard(bool resume = false)
        {
            ClearArchipelagoArt();
            nearControl = false;
            effects.Clear();
            effects.Layout = layout = new TableLayout(match);
            noticeUntil = stormUntil = 0;
            if (!resume)
            {
                match.Produced += OnProduced;
                match.Reinforced += OnReinforced;
                match.SiegeResolved += OnSiege;
                match.StormDamage += OnStormDamage;
                match.Impact += ImpactVisible;
                match.CardEarned += Earned;
                match.TowerImpact += OnTowerImpact;
                match.AirClash += OnAirClash;
                match.CardCast += OnCardCast;
                match.LightningStrike += OnLightningStrike;
            }
            ResetCardViewsForMission();
            fronts = new Front[match.Towers.Count];
            routes = new DispatchPreview[match.Towers.Count];
            voyage.Region(match.Map.region,mission==0,mission);
            towerRoot.gameObject.SetActive(true);
            flightRoot.gameObject.SetActive(true);
            terrain.Clear();
            ClearSelection();
            desktopHover = leftHand.Hover = rightHand.Hover = null;
            leftHand.Magnet = rightHand.Magnet = -1;
            urgentTower = hoverTower = -1;
            nextAlert = 0;
            scoreKey = -1;
            chapterText.text = mission == 0 ? "自由战" : $"第 {mission:00} 关";
            titleText.text = match.Title;
            lastEndState = resume ? match.State : MatchState.Ready;
            finishedAt = -10f;
            if (medallionRoot != null) medallionRoot.SetActive(false);
            paused = false;
            page = ChartPage.Missions;
            menuOpen = false;
            menuRoot.gameObject.SetActive(false);
            foreach (FlightView view in flightViews.Values) { view.Root.SetActive(false); RemoveView(view.Root); }
            flightViews.Clear();
            for (int i = towerRoot.childCount - 1; i >= 0; i--)
            {
                var child = towerRoot.GetChild(i).gameObject;
                child.SetActive(false);
                RemoveView(child);
            }
            foreach(var o in match.Map.obstacles)
            {
                string part=o.kind=="ridge"?"Peak":char.ToUpperInvariant(o.kind[0])+o.kind.Substring(1);
                var obj=voyage.Part(part,towerRoot,layout.Project(new Vector3(o.x,.02f,-o.z)),match.Map.scale,-o.angle);
                if(part=="Peak") obj.localScale=new Vector3(match.Map.scale*1.78f,(o.summit>0?o.summit:1.5f)/3.58f,match.Map.scale*1.78f);
                if (o.hp > 0) obj.gameObject.SetActive(match.ObstacleVisibleTo(1,terrain.Count) && match.Durability[terrain.Count]>0);
                terrain.Add(obj.gameObject);
            }
            towerViews.Clear();
            for (int i = 0; i < match.Towers.Count; i++) CreateTowerView(match.Towers[i]);
            BuildArchipelagoArt();
            RefreshInterface();
        }

        void CreateTowerView(TowerState tower)
        {
            GameObject root = new GameObject("Tower " + tower.Index);
            root.transform.SetParent(towerRoot, false);
            root.transform.localPosition=layout.Project(new Vector3(tower.Position.x,tower.Height,tower.Position.y));
            TowerView view = new TowerView { Root = root };
            view.Route = Visuals.Line("Dispatch route", towerRoot, course, 1, false);
            view.Route.numCapVertices = view.Route.numCornerVertices = 0;
            view.Route.gameObject.SetActive(false);
            float h=tower.Radius*1.54f+(tower.Port?0:.6f);
            CreateBadge(view, h + layout.Lift(tower.Position.y) + (tower.Kind == TowerKind.Factory ? .105f : 0));
            view.Keep = voyage.Settlement(root.transform, tower);
            view.BaseKeepScale = view.Keep.localScale;
            var keep = view.Keep;
            view.Motion = new SettlementMotion(voyage, keep, tower.Index);
            Vector3 mast = tower.Port ? new Vector3(-1.36f, 3.78f, .28f) :
                keep.name == "Citadel" ? new Vector3(.46f, 1.18f, -.16f) : new Vector3(.69f, .05f, -.3f);
            view.Flag = voyage.Part("Standard", keep, mast, tower.Port ? 1.52f : keep.name == "Citadel" ? 1.05f : 1.29f);
            view.BaseFlagScale = view.Flag.localScale;
            if (tower.Index == match.Goal.Site)
                view.Compass = voyage.Part("Compass", root.transform, Vector3.up*.12f, tower.Radius * 1.18f);
            view.OwnerRing = Visuals.Line("Owner Ring", root.transform, ownerMaterials[tower.Owner], 0.004f, false);
            ConfigureRing(view.OwnerRing, tower.Radius);
            view.Ring = Visuals.Line("Selection Ring", root.transform, course, 1, false);
            view.Ring.numCapVertices = view.Ring.numCornerVertices = 0;
            ConfigureRing(view.Ring, tower.Radius+.115f);
            view.Ring.gameObject.SetActive(false);

            // The space beside a narrow badge must not swallow rays aimed at the next row.
            var island = root.AddComponent<BoxCollider>();
            float bodyHeight = h + layout.Lift(tower.Position.y) - .36f;
            island.center = Vector3.up * bodyHeight * .5f;
            island.size = new Vector3(1.66f * tower.Radius, bodyHeight, 1.66f * tower.Radius);
            var badge = view.Units.gameObject.AddComponent<BoxCollider>();
            badge.center = new Vector3(0, -.045f, .025f);
            badge.size = new Vector3(1.11f, .85f, .09f);
            InteractiveTarget target = root.AddComponent<InteractiveTarget>();
            target.Kind = InteractiveKind.Tower;
            target.Index = tower.Index;
            CreateFogPin(tower,view);
            root.SetActive(Visible(tower.Index));
            towerViews.Add(view);
        }

        static void ConfigureRing(LineRenderer ring, float radius)
        {
            const int segments = 48;
            ring.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.12f, Mathf.Sin(angle) * radius));
            }
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && match != null) CancelGesture();
            battleAudio?.Focus(focus);
        }
        void OnApplicationPause(bool pause)
        {
            if (pause && match != null) CancelGesture();
            battleAudio?.Suspend(pause);
        }

        void Update()
        {
            battleAudio.Mix(Time.deltaTime, paused, voyage.Night, voyage.Rainfall);
            if (RequiresTracking && eye != null)
            {
                if (!xrOriginEventsBound) BindXrOriginEvents();
                float camOffsetY = eye.transform.parent != null ? eye.transform.parent.localPosition.y : 0f;
                // A floor/device switch may update Camera Offset after the subsystem notification.
                if (xrBoardCentered && Mathf.Abs(camOffsetY - xrLastCamOffsetY) > .05f && ReadLiveHeadTracked()) RequestAlignment();
                if (!xrBoardCentered)
                {
                    Vector3 heading = Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up);
                    float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
                    StepXrTabletopAlignment(Time.unscaledDeltaTime, heading.sqrMagnitude > .04f && ReadLiveHeadTracked(),
                        eye.transform.position, yaw, camOffsetY);
                    if (!xrBoardCentered)
                    {
                        voyage.Draw(eye, clock, match.Time);
                        return;
                    }
                }
            }
            float dt = (autoDemoEnabled && demoCaptureFrames && !demoCaptureDone)
                ? (1f / DemoCaptureFps)
                : Time.deltaTime;
            if (!autoDemoEnabled && inputTimeOverride < 0f) UpdateHands();
            StepAutoDemo(dt);
            AdvanceBattle(dt);
            RefreshVisuals(dt);
        }

        bool ReadLiveHeadTracked()
        {
            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
            if (head.isValid)
            {
                if (head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && !tracked) return false;
                if (head.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state))
                    return (state & required) == required;
            }
            // The scene's pose driver reads <XRHMD>/trackingState on Input System-only providers.
            var hmd = UnityEngine.InputSystem.InputSystem.GetDevice<XRHMD>();
            return hmd != null && hmd.isTracked.isPressed &&
                ((InputTrackingState)hmd.trackingState.ReadValue() & required) == required;
        }

        void StepXrTabletopAlignment(float dt, bool headTracked, Vector3 headWorldPos, float headYaw, float camOffsetY)
        {
            if (xrBoardCentered || !boardRoot) return;
            if (!headTracked || !IsFiniteVector(headWorldPos) || !float.IsFinite(headYaw) || !float.IsFinite(camOffsetY))
            {
                xrPoseStableFrames = 0;
                return;
            }
            // Compare against the start of the window so a slow sweep cannot accumulate as stable.
            if (xrPoseStableFrames == 0 || Vector3.Distance(headWorldPos, xrLastHeadPos) > .035f ||
                Mathf.Abs(Mathf.DeltaAngle(headYaw, xrStartYaw)) > 5f || Mathf.Abs(camOffsetY - xrLastCamOffsetY) > .01f)
            {
                xrPoseStableFrames = 1;
                xrPoseWaitElapsed = 0f;
                xrLastHeadPos = headWorldPos;
                xrStartYaw = headYaw;
                xrLastCamOffsetY = camOffsetY;
                return;
            }
            ++xrPoseStableFrames;
            xrPoseWaitElapsed += Mathf.Clamp(dt, 0, .04f);
            if (xrPoseStableFrames >= XrPoseRequiredStableFrames && xrPoseWaitElapsed >= .18f)
                PlaceGiantTabletop(headWorldPos, headYaw);
        }

        static bool IsFiniteVector(Vector3 v) =>
            float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        bool IsValidTrackedHandPose(Vector3 localPos, Vector3 worldPos)
        {
            if (!IsFiniteVector(localPos) || !IsFiniteVector(worldPos)) return false;
            if (localPos.sqrMagnitude <= 0.0004f) return false;
            if (eye != null && Vector3.Distance(worldPos, eye.transform.position) > 1.65f) return false;
            return true;
        }

        void UpdateHands()
        {
            UpdateHand(leftHand);
            UpdateHand(rightHand);
            UpdateBoardGrab();
            if (grabbing) return;
            if (!leftHand.Valid && !rightHand.Valid) UpdateDesktopFallback();
            else
            {
                desktopHover = null;
                HandleTrigger(leftHand);
                HandleTrigger(rightHand);
            }
        }

        float ReadProfilePinch(HandState hand, out bool hasProfilePose, out Vector3 profilePos, out Quaternion profileRot)
        {
            hasProfilePose = false;
            profilePos = Vector3.zero;
            profileRot = Quaternion.identity;
            var usage = hand.Node == XRNode.LeftHand ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand;
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!device.added || !device.enabled) continue;
                if (!(device is UnityEngine.XR.OpenXR.Features.Interactions.HandInteractionProfile.HandInteraction fingers)) continue;
                bool sameSide = false;
                for (int i = 0; i < device.usages.Count; i++) sameSide |= device.usages[i] == usage;
                if (!sameSide) continue;
                float strength = Mathf.Max(
                    fingers.pinchValue != null ? fingers.pinchValue.ReadValue() : 0f,
                    fingers.pointerActivateValue != null ? fingers.pointerActivateValue.ReadValue() : 0f);
                const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
                if (fingers.pinchPose != null)
                {
                    var pp = fingers.pinchPose.ReadValue();
                    if (pp.isTracked && (pp.trackingState & required) == required &&
                        IsFiniteVector(pp.position) && pp.position.sqrMagnitude > 0.0004f)
                    {
                        hasProfilePose = true;
                        profilePos = pp.position;
                        profileRot = pp.rotation;
                    }
                }
                if (!hasProfilePose && fingers.devicePose != null)
                {
                    var dp = fingers.devicePose.ReadValue();
                    if (dp.isTracked && (dp.trackingState & required) == required &&
                        IsFiniteVector(dp.position) && dp.position.sqrMagnitude > 0.0004f)
                    {
                        hasProfilePose = true;
                        profilePos = dp.position;
                        profileRot = dp.rotation;
                    }
                }
                return strength;
            }
            return 0f;
        }

        bool ReadFingers(HandState hand)
        {
            float profilePinch = ReadProfilePinch(hand, out bool hasProfilePose, out Vector3 profilePos, out Quaternion profileRot);

            // Priority 1: Real 26-joint articulated tracking via XRHandSubsystem (PICO OpenXR XR_EXT_hand_tracking).
            if (hands == null || !hands.running)
            {
                SubsystemManager.GetSubsystems(handSystems);
                hands = handSystems.Find(system => system.running);
            }
            bool handSubsystemRunning = hands != null && hands.running;
            if (handSubsystemRunning)
            {
                var tracked = hand.Node == XRNode.LeftHand ? hands.leftHand : hands.rightHand;
                var idxJoint = tracked.GetJoint(XRHandJointID.IndexTip);
                var thmJoint = tracked.GetJoint(XRHandJointID.ThumbTip);
                var palmJoint = tracked.GetJoint(XRHandJointID.Palm);
                var wristJoint = tracked.GetJoint(XRHandJointID.Wrist);
                Pose index = default, thumb = default, palmPose = default;
                bool idxOk = (idxJoint.trackingState & XRHandJointTrackingState.Pose) != 0 && idxJoint.TryGetPose(out index) && IsFiniteVector(index.position);
                bool thmOk = (thmJoint.trackingState & XRHandJointTrackingState.Pose) != 0 && thmJoint.TryGetPose(out thumb) && IsFiniteVector(thumb.position);
                bool anchorOk = ((palmJoint.trackingState & XRHandJointTrackingState.Pose) != 0 && palmJoint.TryGetPose(out palmPose) && IsFiniteVector(palmPose.position)) ||
                    ((wristJoint.trackingState & XRHandJointTrackingState.Pose) != 0 && wristJoint.TryGetPose(out palmPose) && IsFiniteVector(palmPose.position));

                if (tracked.isTracked && idxOk && thmOk && anchorOk)
                {
                    var origin = eye.transform.parent;
                    Vector3 pinchMid = (index.position + thumb.position) * 0.5f;
                    Vector3 worldPinchMid = origin ? origin.TransformPoint(pinchMid) : pinchMid;
                    float tipDist = Vector3.Distance(index.position, thumb.position);
                    float anchorSpan = Vector3.Distance(palmPose.position, index.position);
                    if (IsValidTrackedHandPose(pinchMid, worldPinchMid) && anchorSpan >= 0.03f && anchorSpan <= 0.35f)
                    {
                        float smooth = inputTimeOverride >= 0f ? 1f : 1f - Mathf.Exp(-55f * Mathf.Max(0.001f, Time.unscaledDeltaTime));
                        float jointPinch = Mathf.InverseLerp(.044f, .014f, tipDist);
                        // Gate OpenXR HandInteraction profile pinch by actual fingertip proximity to prevent false triggers.
                        float strength = tipDist < 0.026f ? Mathf.Max(jointPinch, profilePinch) : jointPinch;
                        Quaternion rot = palmPose.rotation;
                        ApplyPinch(hand, pinchMid, rot, strength, pinchMid, true);
                        if (hand.Rig.UpdateFromXRHand(tracked, origin, smooth, hand.Hover != null, hand.Trigger, hand.PinchStrength, hand.BaseColor, Mint, Honey))
                        {
                            hand.IndexTipWorld = hand.Rig.IndexTipWorld;
                            hand.PinchWorldPosition = hand.Rig.PinchCenterWorld;
                            return true;
                        }
                    }
                }

                // When XRHandSubsystem is running, it is the authoritative live-tracking truth.
                // Never fall back to stale HandInteractionProfile poses when a hand leaves camera FOV!
                HandleOpticalLoss(hand);
                return false;
            }

            // Priority 2: HandInteractionProfile fallback (only on runtimes without XRHandSubsystem).
            if (hasProfilePose)
            {
                var origin = eye.transform.parent;
                Vector3 worldProfilePos = origin ? origin.TransformPoint(profilePos) : profilePos;
                if (IsValidTrackedHandPose(profilePos, worldProfilePos))
                {
                    ApplyPinch(hand, profilePos, profileRot, profilePinch, profilePos, true);
                    hand.Rig.UpdateFromSyntheticPose(hand.Node == XRNode.RightHand, hand.PinchWorldPosition, hand.Rotation, hand.PinchStrength, hand.Hover != null, hand.Trigger, hand.BaseColor, Mint, Honey);
                    hand.IndexTipWorld = hand.Rig.IndexTipWorld;
                    return true;
                }
            }

            HandleOpticalLoss(hand);
            return false;
        }

        void HandleOpticalLoss(HandState hand)
        {
            // Immediately hide 3D hand rig, pinch orb, drag arcs & hover whenever hand leaves tracking!
            hand.Rig?.SetVisible(false);
            if (hand.PinchOrb) hand.PinchOrb.SetActive(false);
            HideDragArcs(hand);
            hand.Hover = null;
            if (!hand.Optical) return;

            // Suppress accidental TriggerUp while optical tracking drops out.
            hand.SwitchGuardUntil = InputNow + ModeSwitchGuardSeconds;
            hand.PinchStrength = 0f;
            hand.Magnet = -1;
            bool hadPending = hand.PressSource >= 0 || hand.CardDragging || hand.Trigger || (activeHand == hand && (selected != 0 || gathering || collecting));
            hand.Optical = hand.OpticalPoseSeeded = hand.Trigger = hand.PreviousTrigger = hand.Armed = hand.EmptyPinch = hand.DragMoved = hand.RalliedMulti = false;
            CancelHeldCard(hand, false);
            hand.PressSource = -1;
            hand.PressConsumed = true;
            if (hadPending)
            {
                if (activeHand == hand) ClearSelection();
                notice = "手部跟踪丢失  ·  已取消本次操作";
                noticeUntil = clock + 2.2f;
            }
        }

        readonly List<XRHandSubsystem> handSystems = new List<XRHandSubsystem>();
        XRHandSubsystem hands;

        bool ApplyPinch(HandState hand, Vector3 position, Quaternion rotation, float strength, Vector3 pinchPosition, bool localSpace)
        {
            float now = InputNow;
            if (!hand.Optical)
            {
                hand.Magnet = -1;
                bool wasController = hand.Valid && hand.HasPose;
                hand.Trigger = hand.PreviousTrigger = hand.Armed = hand.Grip = hand.Primary = hand.EmptyPinch = hand.DragMoved = false;
                hand.OpticalPoseSeeded = false;
                hand.PressSource = -1;
                hand.PressConsumed = true;
                hand.PinchCooldownUntil = 0f;
                CancelHeldCard(hand, false);
                hand.Stable = now;
                hand.SwitchGuardUntil = now + ModeSwitchGuardSeconds;
                if (wasController && activeHand == hand) ClearSelection();
                notice = "巨人裸手  ·  捏住蓝塔划过友塔合围，拖到目标松开派兵";
                noticeUntil = clock + 3.8f;
            }
            hand.Valid = hand.HasPose = hand.Optical = true;
            hand.Grip = false;
            hand.Primary = false;
            hand.PinchStrength = Mathf.Clamp01(strength);
            var origin = localSpace ? eye.transform.parent : null;
            Vector3 worldPos = origin ? origin.TransformPoint(position) : position;
            Quaternion worldRot = origin ? origin.rotation * rotation : rotation;
            Vector3 worldPinch = origin ? origin.TransformPoint(pinchPosition) : pinchPosition;
            if (!hand.OpticalPoseSeeded)
            {
                hand.Position = worldPos;
                hand.Rotation = worldRot;
                hand.PinchWorldPosition = worldPinch;
                hand.IndexTipWorld = worldPinch;
                hand.OpticalPoseSeeded = true;
            }
            else
            {
                float smooth = inputTimeOverride >= 0f ? 1f : 1f - Mathf.Exp(-55f * Mathf.Max(0.001f, Time.unscaledDeltaTime));
                hand.Position = Vector3.Lerp(hand.Position, worldPos, smooth);
                hand.Rotation = Quaternion.Slerp(hand.Rotation, worldRot, smooth);
                hand.PinchWorldPosition = Vector3.Lerp(hand.PinchWorldPosition, worldPinch, smooth);
            }
            hand.PreviousTrigger = hand.Trigger;
            if (hand.PinchStrength < PinchReleaseThreshold) hand.Armed = true;
            if (now < hand.SwitchGuardUntil)
            {
                hand.Trigger = false;
                hand.Stable = now;
                return true;
            }
            bool canPress = hand.Armed && now >= hand.PinchCooldownUntil;
            bool pressed = hand.Trigger
                ? hand.PinchStrength >= PinchReleaseThreshold
                : (canPress && hand.PinchStrength >= PinchPressThreshold);
            float requiredStable = pressed ? PinchDebounceSeconds : PinchReleaseDebounceSeconds;
            if (pressed == hand.Trigger) hand.Stable = now;
            else if (now - hand.Stable >= requiredStable)
            {
                if (hand.Trigger && !pressed)
                    hand.PinchCooldownUntil = now + PinchReleaseCooldownSeconds;
                hand.Trigger = pressed;
                hand.Stable = now;
            }
            return true;
        }

        void UpdateHand(HandState hand)
        {
            hand.Hover = null;
            hand.AddPressed = false;
            hand.Valid = false;
            hand.HasPose = false;
            if (!ReadFingers(hand))
            {
                if (!hand.Device.isValid) hand.Device = InputDevices.GetDeviceAtXRNode(hand.Node);
                if (hand.Device.isValid && (hand.Device.characteristics & InputDeviceCharacteristics.HandTracking) == 0)
                {
                    if (hand.Optical)
                    {
                        hand.Optical = hand.OpticalPoseSeeded = hand.Armed = hand.EmptyPinch = hand.DragMoved = false;
                        hand.PressSource = -1;
                        hand.PressConsumed = true;
                        CancelHeldCard(hand, false);
                        hand.Rig?.SetVisible(false);
                        hand.SwitchGuardUntil = InputNow + ModeSwitchGuardSeconds;
                        if (activeHand == hand) ClearSelection();
                        notice = "已切换手柄  ·  扳机派兵，双手握持调沙盘";
                        noticeUntil = clock + 3f;
                    }
                    ReadControllerState(hand);
                }
                else
                {
                    hand.PreviousTrigger = hand.Trigger;
                    hand.Trigger = hand.Primary = hand.Grip = hand.EmptyPinch = false;
                }
            }
            UpdateHandVisuals(hand);
        }

        void ReadControllerState(HandState hand)
        {
            hand.Valid = true;
            Vector3 position;
            Quaternion rotation;
            bool hasPosition = hand.Device.TryGetFeatureValue(CommonUsages.devicePosition, out position);
            bool hasRotation = hand.Device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
            if (hasPosition && hasRotation)
            {
                hand.HasPose = true;
                hand.Position = eye.transform.parent ? eye.transform.parent.TransformPoint(position) : position;
                hand.Rotation = eye.transform.parent ? eye.transform.parent.rotation * rotation : rotation;
            }
            bool trigger;
            if (!hand.Device.TryGetFeatureValue(CommonUsages.triggerButton, out trigger))
            {
                float triggerValue;
                trigger = hand.Device.TryGetFeatureValue(CommonUsages.trigger, out triggerValue) && triggerValue > 0.55f;
            }
            bool grip;
            if (!hand.Device.TryGetFeatureValue(CommonUsages.gripButton, out grip))
            {
                float gripValue;
                grip = hand.Device.TryGetFeatureValue(CommonUsages.grip, out gripValue) && gripValue > 0.55f;
            }
            if (InputNow < hand.SwitchGuardUntil)
            {
                hand.PreviousTrigger = trigger;
                hand.Trigger = trigger;
                hand.Grip = false;
                hand.Primary = false;
                hand.AddPressed = false;
                return;
            }
            hand.PreviousTrigger = hand.Trigger;
            hand.Trigger = trigger;
            hand.Grip = grip;
            hand.Device.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
            hand.AddPressed = primary && !hand.Primary;
            hand.Primary = primary;
        }

        void UpdateHandVisuals(HandState hand)
        {
            if (!hand.HasPose)
            {
                hand.Beam.gameObject.SetActive(false);
                hand.Tip.SetActive(false);
                if (hand.PinchOrb) hand.PinchOrb.SetActive(false);
                HideDragArcs(hand);
                hand.Rig?.SetVisible(false);
                if (!hand.Optical)
                {
                    if (activeHand == hand && (hand.PressSource >= 0 || hand.CardDragging || gathering)) CancelGesture();
                    hand.PressSource = -1;
                }
                return;
            }

            if (hand.Optical)
            {
                // Giant Mode Bare-Hand: ZERO long pointer beam, ZERO direct poke! Pinch-only for all buildings, cards, HUD buttons & medallion.
                hand.Beam.gameObject.SetActive(false);
                hand.Tip.SetActive(false);

                if (hand.CardDragging)
                {
                    HideDragArcs(hand);
                    UpdateHeldCardState(hand, hand.PinchWorldPosition);
                    hand.Hover = hand.CardTargetTower >= 0 && hand.CardTargetTower < towerViews.Count
                        ? towerViews[hand.CardTargetTower].Root.GetComponent<InteractiveTarget>()
                        : null;
                    hand.HitPoint = hand.PinchWorldPosition;
                    if (hand.PinchOrb)
                    {
                        hand.PinchOrb.SetActive(!grabbing);
                        hand.PinchOrb.transform.position = hand.PinchWorldPosition;
                        hand.PinchOrb.transform.localScale = Vector3.one * 0.0105f;
                        if (hand.PinchMaterial)
                            hand.PinchMaterial.color = (hand.CardTargetTower >= 0 || hand.CardGlobalArmed)
                                ? CardCatalog.Get(hand.HeldCardKind).Accent
                                : Honey;
                    }
                    return;
                }

                bool dragging = IsDraggingTower(hand);
                if (dragging && Vector3.Distance(hand.PinchWorldPosition, hand.DragStartWorld) > 0.055f)
                    hand.DragMoved = true;

                InteractiveTarget target;
                Vector3 snapPoint;
                PickNear(hand.PinchWorldPosition, dragging || hand.PressSource >= 0, out target, out snapPoint, hand.Magnet, dragging);
                hand.Magnet = target != null && target.Kind == InteractiveKind.Tower ? target.Index : -1;
                hand.Hover = target;
                hand.HitPoint = snapPoint;

                // A grazing pass through the magnet fringe must not recruit a garrison.
                if (!dragging || hand.SweepSite != hand.Magnet)
                {
                    hand.SweepSite = dragging ? hand.Magnet : -1;
                    hand.SweepStart = InputNow;
                }
                if (dragging && !grabbing && !menuOpen && !Finished && !collecting &&
                    target != null && target.Kind == InteractiveKind.Tower)
                {
                    int idx = target.Index;
                    var offset = AimLocal(hand.PinchWorldPosition) - towerViews[idx].Root.transform.localPosition;
                    float range = new Vector2(offset.x,offset.z).magnitude;
                    float radius = match.Towers[idx].Radius;
                    bool intentional = range < radius*.72f || range < radius*1.18f && InputNow-hand.SweepStart >= .115f;
                    if (intentional && !Selected(idx) && match.CanDispatch(idx, MatchModel.PlayerSide))
                    {
                        selected |= 1 << idx;
                        hand.RalliedMulti = true;
                        hand.DragMoved = true;
                        int count = CountBits(selected);
                        if (idx >= 0 && idx < towerViews.Count)
                        {
                            battleAudio?.PlayRallyDrum(count, towerViews[idx].Root.transform.position);
                            TriggerTowerPulse(idx, 0.30f, 0.11f);
                            var t = match.Towers[idx];
                            effects?.Burst(new Vector3(t.Position.x, t.Height, t.Position.y), MatchModel.PlayerSide, ImpactKind.Aid);
                        }
                    }
                }

                if (hand.PinchOrb)
                {
                    bool showOrb = !grabbing && (hand.Trigger || hand.Magnet >= 0);
                    hand.PinchOrb.SetActive(showOrb);
                    if (showOrb)
                    {
                        hand.PinchOrb.transform.position = Vector3.MoveTowards(hand.PinchWorldPosition, snapPoint, .009f);
                        float orbSize = hand.Trigger ? .011f : .007f;
                        hand.PinchOrb.transform.localScale = Vector3.one * orbSize;
                        if (hand.PinchMaterial)
                            hand.PinchMaterial.color = hand.RalliedMulti ? Honey : Mint;
                    }
                }

                return;
            }

            // Controller Mode: hide 3D hand rig & drag arcs; preserve full controller laser ray + tip.
            hand.Rig?.SetVisible(false);
            HideDragArcs(hand);
            if (hand.PinchOrb) hand.PinchOrb.SetActive(false);

            Ray ray = AimRay(hand);
            InteractiveTarget cTarget;
            Vector3 cPoint;
            Pick(ray, out cTarget, out cPoint);
            if (hand.CardDragging)
            {
                if (cTarget == null && boardRoot != null)
                {
                    Plane boardPlane = new Plane(boardRoot.up, boardRoot.position);
                    if (boardPlane.Raycast(ray, out float enter)) cPoint = ray.GetPoint(enter);
                }
                hand.Hover = cTarget;
                hand.HitPoint = cPoint;
                UpdateHeldCardState(hand, cPoint);
            }
            else
            {
                hand.Hover = cTarget;
                hand.HitPoint = cPoint;
            }
            Vector3 end = cTarget != null ? cPoint : ray.GetPoint(1.15f);
            bool showBeam = !grabbing;
            hand.Beam.gameObject.SetActive(showBeam);
            if (hand.BeamMaterial) hand.BeamMaterial.color = hand.BaseColor;
            if (hand.TipMaterial) hand.TipMaterial.color = hand.BaseColor;
            hand.Beam.startWidth = .002f;
            hand.Beam.endWidth = .004f;
            hand.Beam.SetPosition(0, ray.origin);
            hand.Beam.SetPosition(1, end);
            bool showTip = showBeam && cTarget != null;
            hand.Tip.SetActive(showTip);
            if (showTip)
            {
                hand.Tip.transform.position = end;
                hand.Tip.transform.localScale = Vector3.one * .014f;
            }
        }

        bool IsDraggingTower(HandState hand) =>
            hand != null && hand.Optical && hand.Trigger && hand.PressSource >= 0 && Selected(hand.PressSource);

        static void HideDragArcs(HandState hand)
        {
            if (hand == null) return;
            while (hand.ActiveArcs > 0) hand.DragArcs[--hand.ActiveArcs].gameObject.SetActive(false);
        }

        void UpdateHandDragArc(HandState hand, bool dragging)
        {
            bool showArc = dragging && !grabbing && !menuOpen && !Finished && !Aiming && selected != 0 && match != null;
            if (!showArc) { HideDragArcs(hand); return; }
            Vector3 endLocal = boardRoot.InverseTransformPoint(hand.PinchWorldPosition);
            int slot = 0;
            for (int idx = 0; idx < match.Towers.Count && slot < hand.DragArcs.Length; idx++)
            {
                if (!Selected(idx)) continue;
                var arc = hand.DragArcs[slot];
                if (arc == null) continue;
                TowerState src = match.Towers[idx];
                Vector3 startLocal = towerRoot.localPosition + towerViews[idx].Root.transform.localPosition + Vector3.up * (src.Radius * .62f);
                float dist = Vector3.Distance(startLocal, endLocal);
                if (dist < 0.25f) continue;
                if (slot >= hand.ActiveArcs) arc.gameObject.SetActive(true);
                StyleCourse(arc, Brass, Mathf.Max(1.4f, dist / 1.55f));
                const int segments = 32;
                arc.positionCount = segments + 1;
                float arch = Mathf.Clamp(dist * 0.22f, 0.35f, 1.45f);
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    Vector3 p = Vector3.Lerp(startLocal, endLocal, t);
                    p.y += Mathf.Sin(t * Mathf.PI) * arch;
                    hand.ArcPoints[i] = p;
                }
                arc.SetPositions(hand.ArcPoints);
                slot++;
            }
            while (hand.ActiveArcs > slot) hand.DragArcs[--hand.ActiveArcs].gameObject.SetActive(false);
            hand.ActiveArcs = slot;
        }

        Vector3 AimLocal(Vector3 worldPoint)
        {
            var local = towerRoot.InverseTransformPoint(worldPoint);
            if (nearControl && !menuOpen && local.z > -4.9f)
            {
                local.z = -4.3f + (local.z + 4.3f) * 1.52f;
                if (layout.Dense && Mathf.Abs(local.x) > 4)
                    local.x += Mathf.Sign(local.x) * (Mathf.Abs(local.x)-4) * .5f;
            }
            return local;
        }

        void PickNear(Vector3 worldPoint, bool dragging, out InteractiveTarget target, out Vector3 snapPoint, int magnet = -1, bool held = false)
        {
            target = null;
            snapPoint = worldPoint;
            if (match == null || boardRoot == null) return;
            Vector3 local = AimLocal(worldPoint);
            float bestScore = float.PositiveInfinity;

            // 1. Direct 3D proximity with soft magnetism on floating island buildings (covers rock base through badge).
            if (!menuOpen)
            {
                for (int i = 0; i < match.Towers.Count && i < towerViews.Count; i++)
                {
                    if (!Visible(i) && GetCardDraggingHand()?.HeldCardKind != CardKind.ScoutFlare) continue;
                    TowerState t = match.Towers[i];
                    var view = towerViews[i];
                    var site = view.Root.transform.localPosition;
                    float badgeH = view.Units.transform.localPosition.y;
                    float dx = local.x - site.x;
                    float dz = local.z - site.z;
                    float horiz = Mathf.Sqrt(dx * dx + dz * dz);
                    float hitRadius = t.Radius * 1.18f + (dragging ? .58f : .44f);
                    // Dampen jitter on the original sparse boards only while held.
                    // Neither release nor card targeting inherits this extra margin.
                    if (held && !layout.Dense && i == magnet) hitRadius += .14f;
                    if (horiz > hitRadius) continue;
                    float yMin = t.Height - 0.85f;
                    float yMax = t.Height + badgeH + 1.25f;
                    if (local.y < yMin || local.y > yMax) continue;
                    float yCenter = t.Height + badgeH * 0.45f;
                    float score = horiz + Mathf.Abs(local.y - yCenter) * 0.35f - (i == magnet ? .26f : 0);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        target = (Visible(i) ? towerViews[i].Root : towerViews[i].FogPin.gameObject).GetComponent<InteractiveTarget>();
                        snapPoint = towerRoot.TransformPoint(new Vector3(site.x, yCenter, site.z));
                    }
                }
            }

            // 2. Direct 3D proximity on player Decree/Celestial cards & HUD buttons (when not actively dragging a tower).
            if (!dragging)
            {
                InteractiveTarget cardHit = FindNearCard(worldPoint, 0.28f, 0.36f, 0.72f, out Vector3 cardPoint, out float cardDist);
                if (cardHit != null && (target == null || cardDist < bestScore))
                {
                    bestScore = cardDist;
                    target = cardHit;
                    snapPoint = cardPoint;
                }
                InteractiveTarget uiHit = FindNearButton(worldPoint, 0.35f, 0.45f, 0.85f, out Vector3 uiPoint, out float uiDist);
                if (uiHit != null && (target == null || uiDist < bestScore))
                {
                    target = uiHit;
                    snapPoint = uiPoint;
                }
            }
        }

        InteractiveTarget FindNearButton(Vector3 worldPoint, float padX, float padY, float padZ, out Vector3 hitPoint, out float bestDist)
        {
            InteractiveTarget best = null;
            Vector3 foundPoint = worldPoint;
            float foundDist = float.PositiveInfinity;
            void CheckList(List<ButtonView> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ButtonView b = list[i];
                    if (b.Root == null || !b.Root.activeInHierarchy) continue;
                    InteractiveTarget cand = b.Root.GetComponent<InteractiveTarget>();
                    if (cand == null) continue;
                    if (cand.Kind == InteractiveKind.Mission && !menuOpen) continue;
                    Vector3 rel = b.Root.transform.InverseTransformPoint(worldPoint);
                    BoxCollider box = b.Root.GetComponent<BoxCollider>();
                    Vector3 half = (box ? box.size : new Vector3(1.8f, .8f, .65f)) * 0.5f;
                    if (Mathf.Abs(rel.x) > half.x + padX || Mathf.Abs(rel.y) > half.y + padY || Mathf.Abs(rel.z) > half.z + padZ) continue;
                    float dist = rel.magnitude;
                    if (dist < foundDist)
                    {
                        foundDist = dist;
                        best = cand;
                        foundPoint = b.Root.transform.position;
                    }
                }
            }
            CheckList(buttons);
            if (menuOpen) CheckList(missionButtons);
            if (medallionRoot != null && medallionRoot.activeInHierarchy)
            {
                Vector3 rel = medallionRoot.transform.InverseTransformPoint(worldPoint);
                BoxCollider box = medallionRoot.GetComponent<BoxCollider>();
                Vector3 half = (box ? box.size : new Vector3(5.6f, 1.75f, 1.15f)) * 0.5f;
                if (Mathf.Abs(rel.x) <= half.x + padX && Mathf.Abs(rel.y) <= half.y + padY && Mathf.Abs(rel.z) <= half.z + padZ)
                {
                    float dist = rel.magnitude * 0.6f;
                    if (dist < foundDist)
                    {
                        foundDist = dist;
                        best = medallionRoot.GetComponent<InteractiveTarget>();
                        foundPoint = medallionRoot.transform.position;
                    }
                }
            }
            hitPoint = foundPoint;
            bestDist = foundDist;
            return best;
        }

        // Deterministic entry points used by automated Editor verification and Giant-Mode hand previews.
        internal void TestEnableGiantTabletop(Vector3 headPosition, float headYawDegrees = 0f)
        {
            PlaceGiantTabletop(headPosition, headYawDegrees);
        }

        internal void TestResetXrAlignmentState() => RequestAlignment();

        internal void TestStepXrAlignment(float dt, bool headTracked, Vector3 headWorldPos, float headYaw, float camOffsetY = 0f)
        {
            StepXrTabletopAlignment(dt, headTracked, headWorldPos, headYaw, camOffsetY);
        }

        internal void TestSimulateTrackingOriginUpdated() => RequestAlignment();

        internal void TestSetOpticalHandDirect(bool right, bool tracked, Vector3 pinchCenterWorld, Quaternion handRotWorld, float pinchStrength, float timeSeconds)
        {
            inputTimeOverride = timeSeconds;
            HandState hand = right ? rightHand : leftHand;
            hand.Hover = null;
            hand.AddPressed = false;
            hand.Valid = false;
            hand.HasPose = false;
            if (tracked)
            {
                ApplyPinch(hand, pinchCenterWorld, handRotWorld, pinchStrength, pinchCenterWorld, false);
                hand.Rig.UpdateFromSyntheticPose(right, hand.PinchWorldPosition, hand.Rotation, hand.PinchStrength, hand.Hover != null, hand.Trigger, hand.BaseColor, Mint, Honey);
                hand.IndexTipWorld = hand.Rig.IndexTipWorld;
            }
            else
            {
                HandleOpticalLoss(hand);
            }
            UpdateHandVisuals(hand);
            if (tracked)
                hand.Rig.UpdateFromSyntheticPose(right, hand.PinchWorldPosition, hand.Rotation, hand.PinchStrength, hand.Hover != null, hand.Trigger, hand.BaseColor, Mint, Honey);
            UpdateBoardGrab();
            if (!grabbing && hand.HasPose) HandleTrigger(hand);
        }

        internal void TestSetController(bool right, bool valid, Vector3 worldPosition, Quaternion worldRotation, bool trigger, bool grip, bool primary, float timeSeconds)
        {
            inputTimeOverride = timeSeconds;
            HandState hand = right ? rightHand : leftHand;
            hand.Hover = null;
            hand.AddPressed = false;
            hand.Valid = valid;
            hand.HasPose = valid;
            if (valid && hand.Optical)
            {
                hand.Optical = hand.OpticalPoseSeeded = hand.Armed = hand.EmptyPinch = hand.DragMoved = false;
                hand.PressSource = -1;
                hand.PressConsumed = true;
                CancelHeldCard(hand, false);
                hand.Rig?.SetVisible(false);
                hand.SwitchGuardUntil = timeSeconds + ModeSwitchGuardSeconds;
                if (activeHand == hand) ClearSelection();
                notice = "已切换手柄  ·  扳机派兵，双手握持调沙盘";
                noticeUntil = clock + 3f;
            }
            if (valid)
            {
                hand.Position = worldPosition;
                hand.Rotation = worldRotation;
                if (timeSeconds < hand.SwitchGuardUntil)
                {
                    hand.PreviousTrigger = trigger;
                    hand.Trigger = trigger;
                    hand.Grip = false;
                    hand.Primary = false;
                }
                else
                {
                    hand.PreviousTrigger = hand.Trigger;
                    hand.Trigger = trigger;
                    hand.Grip = grip;
                    hand.AddPressed = primary && !hand.Primary;
                    hand.Primary = primary;
                }
            }
            else
            {
                hand.PreviousTrigger = hand.Trigger;
                hand.Trigger = false;
                hand.Grip = false;
                hand.Primary = false;
            }
            UpdateHandVisuals(hand);
            UpdateBoardGrab();
            if (!grabbing && hand.HasPose) HandleTrigger(hand);
        }

        internal void TestClearTimeOverride() => inputTimeOverride = -1f;

        Ray AimRay(HandState hand)
        {
            // PICO maps the OpenXR aim pose to "pointer". Keep the grip pose for moving the table.
            var controller = hand.Node == XRNode.LeftHand ? XRController.leftHand : XRController.rightHand;
            if (controller != hand.Controller)
            {
                hand.Controller = controller;
                hand.Aim = controller?.TryGetChildControl<PoseControl>("pointer");
            }
            if (hand.Aim != null)
            {
                var aim = hand.Aim.ReadValue();
                const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
                if (aim.isTracked && (aim.trackingState & required) == required)
                {
                    var origin = eye.transform.parent;
                    var ray = new Ray(aim.position, aim.rotation * Vector3.forward);
                    return origin ? new Ray(origin.TransformPoint(ray.origin), origin.TransformDirection(ray.direction)) : ray;
                }
            }
            return new Ray(hand.Position, hand.Rotation * Vector3.forward);
        }

        void HandleTrigger(HandState hand)
        {
            if (!hand.HasPose) return;
            bool add = hand.AddPressed && !hand.CardDragging && !hand.PreviousTrigger &&
                hand.Hover != null && hand.Hover.Kind == InteractiveKind.Tower;
            if (!add && hand.Trigger == hand.PreviousTrigger) return;
            if ((add || hand.Trigger) && activeHand != null && hand != activeHand && HoldsOrder(activeHand)) return;
            // The second empty pinch can start moving the board on the same frame.
            // It may never activate a second button, card or tower.
            bool sameFrame = inputTimeOverride < 0 ? lastActionFrame == Time.frameCount : lastTestAction == inputTimeOverride;
            if ((add || hand.Trigger) && sameFrame)
            {
                if (hand.Optical && hand.Hover == null) hand.EmptyPinch = true;
                return;
            }
            lastActionFrame = Time.frameCount;
            lastTestAction = inputTimeOverride;
            if (add)
            {
                AddSource(hand, hand.Hover.Index);
                return;
            }
            if (hand.Trigger) TriggerDown(hand, hand.Hover);
            else TriggerUp(hand, hand.Hover);
        }

        void UpdateDesktopFallback()
        {
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            Camera camera = Camera.main;
            if (mouse == null || camera == null) return;
            Vector2 screen = mouse.position.ReadValue();
            Ray ray = camera.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            InteractiveTarget target;
            Vector3 point;
            Pick(ray, out target, out point);
            if (mouseHand.CardDragging)
            {
                if (target == null && boardRoot != null)
                {
                    Plane boardPlane = new Plane(boardRoot.up, boardRoot.position);
                    if (boardPlane.Raycast(ray, out float enter)) point = ray.GetPoint(enter);
                }
                mouseHand.Hover = target;
                mouseHand.HitPoint = point;
                UpdateHeldCardState(mouseHand, point);
            }
            desktopHover = target;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (target != null && target.Kind == InteractiveKind.Tower &&
                    UnityEngine.InputSystem.Keyboard.current?.shiftKey.isPressed == true)
                    AddSource(mouseHand, target.Index);
                else TriggerDown(mouseHand, target);
            }
            if (mouse.leftButton.wasReleasedThisFrame) TriggerUp(mouseHand, target);
        }

        void Pick(Ray ray, out InteractiveTarget target, out Vector3 point)
        {
            target = null;
            point = ray.origin + ray.direction * RayDistance;
            int count = Physics.RaycastNonAlloc(ray, pickHits, RayDistance);
            float nearest = float.PositiveInfinity;
            float frontTower = float.PositiveInfinity, bestTower = float.PositiveInfinity;
            InteractiveTarget island = null;
            Vector3 islandHit = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = pickHits[i];

                InteractiveTarget candidate = hit.collider.GetComponentInParent<InteractiveTarget>();
                if (candidate == null || !candidate.gameObject.activeInHierarchy) continue;
                if (candidate.Kind == InteractiveKind.Card && GetCardDraggingHand() != null) continue;
                if (candidate.Kind == InteractiveKind.Mission && !menuOpen) continue;
                float score = hit.distance;
                if (candidate.Kind == InteractiveKind.Tower)
                {
                    if (!Visible(candidate.Index) && GetCardDraggingHand()?.HeldCardKind != CardKind.ScoutFlare) continue;
                    // Compare badge centres first, even if a closer roof overlaps the ray.
                    var offset = hit.collider.transform.position - ray.origin;
                    if (hit.collider.GetComponent<BillboardText>())
                        score = -1f + Vector3.Cross(offset,ray.direction).sqrMagnitude / offset.sqrMagnitude;
                    frontTower = Mathf.Min(frontTower, hit.distance);
                    if (score < bestTower)
                    {
                        bestTower = score;
                        island = candidate;
                        islandHit = hit.point;
                    }
                    continue;
                }
                if (score >= nearest) continue;
                nearest = score;
                target = candidate;
                point = hit.point;
            }
            // Depth decides between HUD and map. Badge priority is local to the map.
            if (frontTower < nearest) { target = island; point = islandHit; }
        }

        void TriggerDown(HandState hand, InteractiveTarget target)
        {
            activeHand = hand;
            noticeUntil = 0;
            hand.PressSource = -1;
            hand.PressConsumed = false;
            hand.DragMoved = false;
            hand.DragStartWorld = hand.Optical ? hand.PinchWorldPosition : hand.Position;
            hand.EmptyPinch = hand.Optical && target == null;
            if (target == null)
            {
                if (!menuOpen) ClearSelection();
                return;
            }
            if (target.Kind == InteractiveKind.Button)
            {
                if (hand.Optical && InputNow < hand.ButtonCooldownUntil) return;
                hand.ButtonCooldownUntil = InputNow + ButtonCooldownSeconds;
                ClickButton(target.Action);
                battleAudio?.PlayButton();
                hand.PressConsumed = true;
                Pulse(hand, 0.18f);
                return;
            }
            if (target.Kind == InteractiveKind.Mission)
            {
                if (!menuOpen || page != ChartPage.Missions || !target.gameObject.activeInHierarchy) return;
                if (hand.Optical && InputNow < hand.ButtonCooldownUntil) return;
                hand.ButtonCooldownUntil = InputNow + ButtonCooldownSeconds;
                RememberTraining();
                difficulty = menuDifficulty;
                tactical = menuTactical;
                LoadMission(target.Index);
                battleAudio?.PlayButton();
                hand.PressConsumed = true;
                Pulse(hand, 0.2f);
                return;
            }
            if (target.Kind == InteractiveKind.Card)
            {
                if (paused && !Planning || menuOpen || grabbing || Finished) return;
                if (target.Index < 0 || target.Index >= match.PlayerHand.Count) return;
                ClearSelection();
                hand.HeldCardSlot = target.Index;
                hand.HeldCardKind = match.PlayerHand[target.Index];
                hand.CardDragging = true;
                hand.PressConsumed = false;
                battleAudio?.PlayCardPick(false);
                Pulse(hand, 0.14f);
                UpdateHeldCardState(hand, hand.Optical ? hand.PinchWorldPosition : hand.HitPoint);
                return;
            }
            if (paused && !Planning || menuOpen || grabbing || Finished || target.Kind != InteractiveKind.Tower) return;
            int index = target.Index;
            if (!Visible(index)) { Reject(hand,"先夺星灯或拖星探到雾中"); return; }
            if (gathering)
            {
                selected = match.Muster(index);
                if (selected == 0) Reject(hand,"需安全蓝塔 · 至少8人且航线可达");
                else TryOrder(hand,index);
                return;
            }
            TowerState tower = match.Towers[index];
            if (collecting && tower.Owner == MatchModel.PlayerSide)
            {
                AddSource(hand, index);
                return;
            }
            if (selected != 0 && !Selected(index))
            {
                TryOrder(hand, index);
                return;
            }
            if (Selected(index)) selected &= ~(1 << index);
            else if (match.CanDispatch(index, MatchModel.PlayerSide))
            {
                selected = 1 << index;
                hand.PressSource = index;
                hand.RalliedMulti = false;
                if (index >= 0 && index < towerViews.Count)
                {
                    battleAudio?.PlayRallyDrum(1, towerViews[index].Root.transform.position);
                    TriggerTowerPulse(index, 0.22f, 0.08f);
                }
                Pulse(hand, 0.15f);
            }
            else if (tower.Owner == MatchModel.PlayerSide)
                Reject(hand, tower.FrozenUntil > match.Time
                    ? $"冰封中  ·  {tower.FrozenUntil - match.Time:F1} 秒后解冻"
                    : tower.Dispatches == 0 ? $"整备中  ·  {tower.Recharge:F1} 秒后可派兵" : "兵力不足  ·  至少需要 2 人");
            else Reject(hand, "先选择蓝方据点");
        }

        bool Selected(int index) => index >= 0 && (selected & (1 << index)) != 0;

        void AddSource(HandState hand, int index)
        {
            if (paused && !Planning || menuOpen || grabbing || Finished) return;
            activeHand = hand;
            hand.PressSource = -1;
            if (!match.CanDispatch(index, MatchModel.PlayerSide))
            {
                Reject(hand, "只能加入有兵力和金格的蓝塔");
                return;
            }
            if (gathering) ClearSelection();
            selected ^= 1 << index;
            noticeUntil = 0;
            if (index >= 0 && index < towerViews.Count)
                battleAudio?.PlayRallyDrum(Mathf.Max(1, CountBits(selected)), towerViews[index].Root.transform.position);
            Pulse(hand, .14f);
        }

        void TriggerUp(HandState hand, InteractiveTarget target)
        {
            hand.EmptyPinch = false;
            HideDragArcs(hand);
            if (hand.CardDragging)
            {
                if ((!paused || Planning) && !menuOpen && !grabbing && !Finished && match != null)
                {
                    UpdateHeldCardState(hand, hand.Optical ? hand.PinchWorldPosition : hand.HitPoint);
                    var spec = CardCatalog.Get(hand.HeldCardKind);
                    bool castOk = false;
                    if (spec.Target == CardTargetMode.Global && hand.CardGlobalArmed)
                        castOk = CommitCard(hand, -1);
                    else if (spec.Target != CardTargetMode.Global && hand.CardTargetTower >= 0)
                        castOk = CommitCard(hand, hand.CardTargetTower);
                    if (!castOk) Reject(hand, $"未消耗 · {CardReason(hand)}");
                    CancelHeldCard(hand, !castOk);
                }
                else
                {
                    CancelHeldCard(hand, false);
                }
                hand.DragMoved = false;
                hand.RalliedMulti = false;
                return;
            }
            if (paused && !Planning || menuOpen || grabbing || Finished || collecting || hand.PressConsumed || !Selected(hand.PressSource))
            {
                hand.PressSource = -1;
                hand.DragMoved = false;
                hand.RalliedMulti = false;
                return;
            }
            bool multiSelfReinforce = hand.Optical && target != null && target.Index != hand.PressSource && target.Kind == InteractiveKind.Tower &&
                CountBits(selected) >= 2 && match.Towers[target.Index].Owner == MatchModel.PlayerSide;
            if (target != null && target.Kind == InteractiveKind.Tower && (!Selected(target.Index) || multiSelfReinforce))
                TryOrder(hand, target.Index);
            else if (hand.Optical && hand.DragMoved)
                ClearSelection();
            hand.PressSource = -1;
            hand.DragMoved = false;
            hand.RalliedMulti = false;
        }

        void ClearSelection()
        {
            selected = 0;
            gathering = collecting = false;
            hoverTower = mouseHand.PressSource = leftHand.PressSource = rightHand.PressSource = -1;
            leftHand.DragMoved = rightHand.DragMoved = false;
            leftHand.RalliedMulti = rightHand.RalliedMulti = false;
            HideDragArcs(leftHand);
            HideDragArcs(rightHand);
            foreach (var view in towerViews) view.Route.gameObject.SetActive(false);
            noticeUntil = 0;
        }

        void Reject(HandState hand, string message)
        {
            notice = message;
            noticeUntil = clock + 1.25f;
            Pulse(hand, .09f);
        }

        void TryOrder(HandState hand, int index)
        {
            hand.PressConsumed = true;
            if (!Visible(index)) { ClearSelection(); return; }
            var group = match.PreviewGroup(selected, index, MatchModel.PlayerSide);
            if (group.Routes == 0)
            {
                Reject(hand, BlockReason(index));
                return;
            }
            if (Planning)
            {
                bool accepted = match.Plan(selected,index,null);
                ClearSelection();
                if (!accepted) Reject(hand, "队列已满或起点已预排");
                else Pulse(hand,.2f);
                return;
            }
            int sentRoutes = match.SendGroup(selected, index, MatchModel.PlayerSide);
            if (sentRoutes > 0)
            {
                Vector3 pos = index >= 0 && index < towerViews.Count ? towerViews[index].Root.transform.position : boardRoot.position;
                battleAudio?.PlayDispatch(sentRoutes, pos);
                Pulse(hand, sentRoutes >= 2 ? .38f : .30f);
            }
            ClearSelection();
            if (Practice && group.Blocked == 0)
            {
                notice = $"已派{group.Sent}人 · 每塔花一格，{MatchModel.DispatchSeconds:0.#}秒恢复";
                noticeUntil = clock + 1.35f;
            }
            if (group.Blocked > 0)
            {
                notice = $"{group.Routes} 队出发  ·  {group.Blocked} 座受阻留守";
                noticeUntil = clock + 1.4f;
            }
        }

        void Pulse(HandState hand, float amplitude)
        {
            if (!hand.Device.isValid) return;
            HapticCapabilities capabilities;
            if (hand.Device.TryGetHapticCapabilities(out capabilities) && capabilities.supportsImpulse)
            {
                hand.Device.SendHapticImpulse(0u, amplitude, 0.055f);
            }
        }

        void ClickButton(string action)
        {
            if (menuOpen && HandleMenuAction(action)) return;
            if (Practice && !menuOpen && action is "next" or "reset" or "continue" or "difficulty")
            {
                TrainingAction(action);
                return;
            }
            if (action == "chapter" && menuOpen && page == ChartPage.Missions)
            {
                islandsPage = !islandsPage;
                RefreshInterface();
                return;
            }
            if (Advanced && !menuOpen && !Finished && !grabbing && action is "gather" or "near")
            {
                bool start = !gathering;
                CancelGesture();
                if (action == "near") nearControl = !nearControl;
                else gathering = start;
                RefreshInterface();
                return;
            }
            if (action == "group")
            {
                if (menuOpen || paused && !Planning || Finished || grabbing) return;
                if (gathering) ClearSelection();
                collecting = !collecting;
                noticeUntil = 0;
                leftHand.PressSource = rightHand.PressSource = mouseHand.PressSource = -1;
                return;
            }
            if (action == "rules" && menuOpen)
            {
                menuTactical = !menuTactical;
                return;
            }
            if (action == "difficulty")
            {
                if (menuOpen) menuDifficulty = (Difficulty)(((int)menuDifficulty + 1) % 3);
                else if (match.State == MatchState.Ready)
                {
                    difficulty = (Difficulty)(((int)difficulty + 1) % 3);
                    LoadMission(mission);
                }
                else ClickButton("map");
                return;
            }
            ClearSelection();
            if (action == "map")
            {
                page = ChartPage.Missions;
                CancelHeldCard(leftHand, false);
                CancelHeldCard(rightHand, false);
                CancelHeldCard(mouseHand, false);
                menuOpen = !menuOpen;
                islandsPage = mission >= IslandChapter;
                menuDifficulty = difficulty;
                menuTactical = tactical;
                menuRoot.gameObject.SetActive(menuOpen);
                towerRoot.gameObject.SetActive(!menuOpen);
                flightRoot.gameObject.SetActive(!menuOpen);
            }
            else if (action == "pause")
            {
                TogglePause();
            }
            else if (action == "reset")
            {
                LoadMission(mission);
            }
            else if (action == "next" && Planning)
            {
                if (match.Plans.Count > 0) match.Plans.RemoveAt(match.Plans.Count - 1);
            }
            else if (action is "next" or "advance")
            {
                LoadMission((mission + 1) % MatchModel.MissionCount);
            }
            else if (action == "continue")
            {
                if (match != null && match.State == MatchState.Won)
                    LoadMission((mission + 1) % MatchModel.MissionCount);
                else
                    LoadMission(mission);
            }
            RefreshInterface();
        }

        void UpdateBoardGrab()
        {
            bool controllerGrab = leftHand.HasPose && rightHand.HasPose && !leftHand.Optical && !rightHand.Optical && leftHand.Grip && rightHand.Grip;
            bool handGrab = leftHand.HasPose && rightHand.HasPose && leftHand.Optical && rightHand.Optical &&
                leftHand.Trigger && rightHand.Trigger && leftHand.EmptyPinch && rightHand.EmptyPinch;
            bool both = controllerGrab || handGrab;
            Vector3 leftAnchor = leftHand.Optical ? leftHand.PinchWorldPosition : leftHand.Position;
            Vector3 rightAnchor = rightHand.Optical ? rightHand.PinchWorldPosition : rightHand.Position;
            if (both && !grabbing)
            {
                grabbing = true;
                xrBoardCentered = true;
                grabStartMiddle = (leftAnchor + rightAnchor) * 0.5f;
                grabStartVector = rightAnchor - leftAnchor;
                boardStartPosition = boardRoot.position;
                boardStartRotation = boardRoot.rotation;
                boardStartScale = boardRoot.localScale;
                CancelGesture();
            }
            if (!grabbing) return;
            if (!both)
            {
                grabbing = false;
                return;
            }
            Vector3 middle = (leftAnchor + rightAnchor) * 0.5f;
            Vector3 vector = rightAnchor - leftAnchor;
            float startLength = Mathf.Max(0.05f, grabStartVector.magnitude);
            float scaleFactor = Mathf.Clamp(vector.magnitude / startLength, 0.55f, 1.85f);
            Vector3 startFlat = Vector3.ProjectOnPlane(grabStartVector, Vector3.up);
            Vector3 currentFlat = Vector3.ProjectOnPlane(vector, Vector3.up);
            Quaternion twist = Quaternion.identity;
            if (startFlat.sqrMagnitude > 0.0001f && currentFlat.sqrMagnitude > 0.0001f) twist = Quaternion.AngleAxis(Vector3.SignedAngle(startFlat, currentFlat, Vector3.up), Vector3.up);
            boardRoot.position = boardStartPosition + (middle - grabStartMiddle);
            boardRoot.rotation = twist * boardStartRotation;
            float clampedScale = Mathf.Clamp(boardStartScale.x * scaleFactor, MinBoardScale, MaxBoardScale);
            boardRoot.localScale = Vector3.one * clampedScale;
            hudRoot.localRotation = Quaternion.identity;
        }

        void TriggerTowerPulse(int index, float duration, float strength)
        {
            if (index < 0 || index >= towerViews.Count) return;
            var v = towerViews[index];
            v.PulseStart = clock;
            v.PulseDuration = duration;
            v.PulseStrength = strength;
        }

        void OnTowerImpact(int index, int side, ImpactKind kind)
        {
            if (index < 0 || index >= towerViews.Count) return;
            var view = towerViews[index];
            if (!Visible(index)) return;
            Vector3 worldPos = view.Root.transform.position;
            if (kind == ImpactKind.Capture)
            {
                TriggerTowerPulse(index, 0.56f, 0.22f);
                view.FlagRiseStart = clock;
                view.BadgePopStart = clock;
                battleAudio?.PlayCapture(side == MatchModel.PlayerSide, worldPos);
            }
            else if (kind == ImpactKind.Contact)
            {
                TriggerTowerPulse(index, 0.24f, 0.085f);
                view.BadgePopStart = clock;
                battleAudio?.PlayImpact(worldPos, false, clock);
            }
            else
            {
                TriggerTowerPulse(index, 0.22f, 0.065f);
                view.BadgePopStart = clock;
                battleAudio?.PlayImpact(worldPos, true, clock);
            }
        }

        void OnAirClash(Vector3 boardLocalPos)
        {
            if (!Lit(boardLocalPos)) return;
            Vector3 worldPos = flightRoot != null ? flightRoot.TransformPoint(layout.Project(boardLocalPos)) : boardRoot.position;
            battleAudio?.PlayImpact(worldPos, false, clock);
        }

        void RefreshVisuals(float dt)
        {
            if (match == null) return;
            if (match.State != lastEndState)
            {
                if (match.State == MatchState.Won)
                {
                    if (lesson is 2 or 4) RememberTraining();
                    effects.Celebrate(clock);
                    battleAudio?.PlayWin();
                    finishedAt = clock;
                }
                if (match.State == MatchState.Lost)
                {
                    battleAudio?.PlayLose();
                    finishedAt = clock;
                }
                lastEndState = match.State;
            }
            if(!paused && !grabbing && !menuOpen) clock+=dt;
            course.SetFloat("_Clock", clock);
            var viewCam = DemoCamera;
            voyage.Draw(viewCam, clock, match.Time);
            effects.Begin(viewCam, clock, voyage.Night);
            for(int i=0;i<terrain.Count;i++)
                if(match.Map.obstacles[i].hp>0) terrain[i].SetActive(match.ObstacleVisibleTo(1,i) && match.Durability[i]>0);
            UpdateHoverState();
            if (Finished && (selected != 0 || gathering || collecting || GetCardDraggingHand() != null)) CancelGesture();
            if (selected != 0) selected = match.Eligible(selected, MatchModel.PlayerSide);
            UpdateHandDragArc(leftHand, IsDraggingTower(leftHand));
            UpdateHandDragArc(rightHand, IsDraggingTower(rightHand));
            urgentTower = -1;
            for (int i = 0; i < match.Towers.Count; i++) fronts[i] = Visible(i) ? match.ReadFront(i, atSettlement: true) : default;
            if (gathering) selected = match.Muster(hoverTower);
            var held = GetCardDraggingHand();
            if (held != null && held.CardTargetTower >= 0 && !match.IsValidCardTarget(held.HeldCardKind,1,held.CardTargetTower))
                held.CardTargetTower = -1;
            GuidePractice();
            if (Aiming) preview = match.PreviewGroup(selected, hoverTower, MatchModel.PlayerSide, fronts[hoverTower].Deadline, routes, atSettlement: true);
            relay = (gathering && selected == 0 || Aiming && preview.Routes == 0) ? SuggestRelay(hoverTower) : -1;
            for (int i = 0; i < match.Towers.Count && i < towerViews.Count; i++) RefreshTower(match.Towers[i], towerViews[i]);
            TickArchipelagoArt();
            if (!menuOpen) PlaceSignals();
            RefreshFlights();
            RefreshCardViews(dt);
            effects.Draw();
            RefreshInterface();
        }

        void UpdateHoverState()
        {
            hoverTower = -1;
            var owner = GetCardDraggingHand() ?? (HoldsOrder(rightHand) ? rightHand :
                HoldsOrder(leftHand) ? leftHand : null);
            InteractiveTarget hover = owner != null ? owner.Hover :
                activeHand?.Hover ?? rightHand.Hover ?? leftHand.Hover ?? desktopHover;
            if (hover != null && hover.Kind == InteractiveKind.Tower && Visible(hover.Index)) hoverTower = hover.Index;
        }

        void RefreshTower(TowerState tower, TowerView view)
        {
            bool shown = Visible(tower.Index);
            view.Root.SetActive(shown);
            if (view.FogPin)
            {
                bool scout = GetCardDraggingHand()?.HeldCardKind == CardKind.ScoutFlare;
                view.FogPin.gameObject.SetActive(!shown && (scout || tower.Index == match.Goal.Site));
                view.FogPin.GetComponent<BoxCollider>().enabled = scout;
            }
            if (!shown)
            {
                view.Route.gameObject.SetActive(false);
                view.Signal.gameObject.SetActive(false);
                view.ReceiptUntil = 0;
                view.Warned = view.CriticalDanger = false;
                view.PulseStart = view.BadgePopStart = view.FlagRiseStart = -10;
                return;
            }
            if(view.Owner!=tower.Owner)
            {
                voyage.Dye(view.Keep, tower.Owner);
                view.Motion.Dye(voyage, tower.Owner);
                voyage.Dye(view.Flag, tower.Owner, true);
                view.Flag.gameObject.SetActive(tower.Owner != 0);
                view.Owner=tower.Owner;
                view.Plate.sharedMesh = deck["pin" + tower.Owner];
                view.Units.Offset.y = tower.Owner == MatchModel.PlayerSide ? .063f : 0;
                view.Units.color = tower.Owner == 0 ? Ink : Color.white;
                if (view.DisplayedUnits == tower.Units) deck.Typeset(view.Units);
            }
            view.Motion.Draw(clock);
            if (view.Compass) view.Compass.localRotation = Quaternion.Euler(0, -clock*12, 0);
            RefreshBadge(tower, view);
            view.OwnerRing.gameObject.SetActive(tower.Owner>0 || tower.Kind==TowerKind.Beacon);
            view.OwnerRing.sharedMaterial = tower.Owner == 0 ? gold : ownerMaterials[tower.Owner];
            bool rallied = Selected(tower.Index) && CountBits(selected) >= 2;
            bool inspired = tower.Owner == MatchModel.PlayerSide && tower.InspireUntil > match.Time;
            bool guided = Practice && !Finished && (tower.Index == guideTarget ||
                guideCard == null && selected == 0 && tower.Index == guideSource);
            bool active = tower.Index == relay || guided || Selected(tower.Index) || tower.Index == hoverTower || tower.SiegeUntil > 0f || view.Warned || inspired;
            view.Ring.gameObject.SetActive(active);
            if (active)
            {
                Color ringColor = tower.Index == relay ? Mint : view.CriticalDanger ? new Color(1f, 0.16f, 0.08f) :
                    rallied ? Color.Lerp(Mint, Honey, 0.55f) :
                    Selected(tower.Index) ? Mint :
                    view.Warned ? Coral :
                    guided || inspired ? Honey : Brass;
                StyleCourse(view.Ring, ringColor);
            }
            RefreshRoute(tower, view);

            // Elastic capture/impact pulse on island keep, flag hoist, and unit badge pop.
            float pulseT = view.PulseDuration > 0.001f ? (clock - view.PulseStart) / view.PulseDuration : 2f;
            float pulseKick = pulseT >= 0f && pulseT < 1f ? Mathf.Sin(pulseT * Mathf.PI * 2.5f) * (1f - pulseT) * view.PulseStrength : 0f;
            if (view.Keep != null && view.BaseKeepScale.sqrMagnitude > 0.0001f)
            {
                float sx = 1f - pulseKick * 0.45f;
                float sy = 1f + pulseKick * 0.95f;
                view.Keep.localScale = new Vector3(view.BaseKeepScale.x * sx, view.BaseKeepScale.y * sy, view.BaseKeepScale.z * sx);
            }
            if (view.Flag != null && view.BaseFlagScale.sqrMagnitude > 0.0001f)
            {
                float flagT = (clock - view.FlagRiseStart) / 0.38f;
                float flagScale = flagT >= 0f && flagT < 1f
                    ? Mathf.Lerp(0.18f, 1f, Mathf.SmoothStep(0f, 1f, flagT)) + Mathf.Sin(flagT * Mathf.PI) * 0.18f
                    : 1f;
                view.Flag.localScale = view.BaseFlagScale * flagScale;
            }
            if (view.Units != null)
            {
                float popT = (clock - view.BadgePopStart) / 0.28f;
                float badgeScale = popT >= 0f && popT < 1f ? 1f + Mathf.Sin(popT * Mathf.PI) * 0.30f : 1f;
                view.Units.transform.localScale = Vector3.one * badgeScale;
            }

            Vector3 anchored = view.Root.transform.localPosition;
            float hoverLift = OpticalActive && tower.Index == hoverTower && !menuOpen ? 0.14f : 0f;
            float bounceLift = Mathf.Max(0f, pulseKick) * 0.42f;
            anchored.y = tower.Height + hoverLift + bounceLift;
            view.Root.transform.localPosition = anchored;
            bool ironWall = tower.IronWallUntil > match.Time;
            bool frozen = tower.FrozenUntil > match.Time;
            effects.Island(tower, anchored, view.Keep.localScale.x, view.Warned, Selected(tower.Index),
                rallied, inspired, view.CriticalDanger, ironWall, frozen);
        }

        void RefreshFlights()
        {
            stale.Clear();
            foreach (KeyValuePair<FlightState, FlightView> pair in flightViews)
            {
                if (!match.Flights.Contains(pair.Key) || !match.FlightVisibleTo(1,pair.Key)) stale.Add(pair.Key);
            }
            foreach (FlightState flight in stale)
            {
                flightViews[flight].Root.SetActive(false);
                RemoveView(flightViews[flight].Root);
                flightViews.Remove(flight);
            }

            int arrivedIndex = 0;
            foreach (FlightState flight in match.Flights)
            {
                if (!match.FlightVisibleTo(1,flight)) continue;
                FlightView view;
                if (!flightViews.TryGetValue(flight, out view))
                {
                    view = CreateFlightView(flight);
                    flightViews[flight] = view;
                }
                Vector3 position = layout.Project(flight.Position);
                TowerState destination = match.Towers[flight.To];
                var end = towerViews[flight.To].Root.transform.localPosition;
                var delta = end - towerViews[flight.From].Root.transform.localPosition;
                Vector3 direction = new Vector3(delta.x, 0, delta.z);
                float bank = 7 * Mathf.Sin(clock * 4 + flight.From);
                if (flight.Arrived)
                {
                    float angle = match.Time * 2.4f + arrivedIndex * 2.1f;
                    float radius = destination.Radius*.93f;
                    position = new Vector3(end.x + Mathf.Cos(angle) * radius,
                        destination.Height + .82f*radius + .1f*Mathf.Sin(angle*2), end.z + Mathf.Sin(angle) * radius);
                    direction = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    bank = 24;
                    arrivedIndex++;
                }
                else
                {
                    if (flight.Clash == null)
                    {
                        bool boosted = match.IsForcedMarchActive(flight.Side);
                        bool slowed = match.AnyThunderstormActive() && !match.IsThunderstormActive(flight.Side);
                        effects.Wake(match, flight, boosted, slowed);
                    }
                    else
                    {
                        effects.ClashSparks(layout.Project(flight.Clash.Position));
                        float jiggle = Mathf.Sin(clock * 28f + flight.From * 3.1f) * 0.12f;
                        position = Vector3.Lerp(position, layout.Project(flight.Clash.Position), 0.32f) + Vector3.up * Mathf.Abs(jiggle);
                    }
                    direction.y = Mathf.Cos(flight.Progress * Mathf.PI) * direction.magnitude * .34f;
                }
                view.Root.transform.localPosition = position;
                if (direction.sqrMagnitude > 0.001f)
                    view.Root.transform.localRotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0, 0, bank);
                view.Units.gameObject.SetActive(!flight.Arrived);
                view.Units.transform.rotation = boardRoot.rotation * ReadingAngle;
                view.Units.transform.position = view.Root.transform.position + view.Units.transform.up * (.58f * boardRoot.lossyScale.x);
                int activeCount = SquadSize(flight.Units);
                for (int n = 0; n < view.Soldiers.Length; n++)
                {
                    bool shown = n < activeCount;
                    view.Soldiers[n].gameObject.SetActive(shown);
                    if (!shown) continue;
                    float phase = clock * 14f + flight.From * 1.7f + n * 1.35f;
                    float hop = Mathf.Abs(Mathf.Sin(phase)) * .085f;
                    float waddle = Mathf.Sin(phase) * 14f;
                    float lean = 10f + 6f * Mathf.Cos(phase * 2f);
                    view.Soldiers[n].localPosition = view.Offsets[n] + Vector3.up * hop;
                    view.Soldiers[n].localRotation = Quaternion.Euler(lean, 180f + Mathf.Sin(phase) * 7f, waddle);
                }
                if (view.DisplayedUnits != flight.Units)
                {
                    view.DisplayedUnits = flight.Units;
                    view.Units.text = flight.Units.ToString();
                }
            }
        }

        FlightView CreateFlightView(FlightState flight)
        {
            GameObject root = new GameObject("Flight " + flight.From + "-" + flight.To);
            root.transform.SetParent(flightRoot, false);
            string courier = flight.Side switch { 1 => "BlueCourier", 2 => "RedCourier", 3 => "AmberCourier", _ => "JadeCourier" };
            int count = SquadSize(flight.Units);
            var soldiers = new Transform[count];
            var offsets = new Vector3[count];
            float leadScale = flight.Factory ? 1.18f : 1.04f;
            float wingScale = flight.Factory ? .94f : .84f;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = SquadOffsets[i];
                offsets[i] = offset;
                var soldier = voyage.Part(courier, root.transform, offset, i == 0 ? leadScale : wingScale, 180f);
                voyage.Stride(soldier, 1f + flight.From * 1.7f + i * 1.35f);
                soldiers[i] = soldier;
            }
            var text = deck.Text("Flight Units", root.transform, Vector3.up * .56f, flight.Units.ToString(),
                Color.white, .315f, .47f, layer: 1);
            deck.Art(text.transform, "wing" + flight.Side, 0, -.012f, .6f, .425f, 0);
            return new FlightView { Root = root, Soldiers = soldiers, Offsets = offsets, Units = text, DisplayedUnits = flight.Units };
        }

        void RefreshInterface()
        {
            if (match == null) return;
            RefreshCommandHud();
            RefreshContinueMedallion();

            bool chart = menuOpen && page == ChartPage.Missions;
            bool choices = menuOpen && page is ChartPage.Lessons or ChartPage.Offer;
            foreach (ButtonView button in buttons)
            {
                string caption = button.Caption;
                switch (button.Action)
                {
                    case "chapter":
                        button.Root.SetActive(chart);
                        caption = islandsPage ? "旧战役" : "新群岛";
                        break;
                    case "advance": button.Root.SetActive(!menuOpen && Planning); break;
                    case "near":
                        button.Root.SetActive(giantTabletop && Advanced && !menuOpen && !Finished);
                        caption = nearControl ? "直控" : "近控";
                        break;
                    case "gather":
                        button.Root.SetActive(Advanced && !menuOpen && !Finished);
                        caption = gathering ? "取消" : "合兵";
                        break;
                    case "music":
                        button.Root.SetActive(chart);
                        caption = battleAudio.MusicEnabled ? "音乐开" : "音乐关";
                        break;
                    case "skin": case "align": button.Root.SetActive(chart); break;
                    case "choiceA": case "choiceB":
                        button.Root.SetActive(choices && (page == ChartPage.Offer || button.Action == "choiceA" || CanReplayCards));
                        if (page == ChartPage.Offer) caption = button.Action == "choiceA" ? "练习" : "跳过";
                        break;
                    case "map": button.Root.SetActive(!menuOpen || page != ChartPage.Offer); break;
                    case "next": button.Root.SetActive(menuOpen ? chart || page == ChartPage.Skins : paused || Practice || Finished); break;
                    case "difficulty": button.Root.SetActive(menuOpen ? chart : Practice || !giantTabletop || !Advanced); break;
                }
                if (button.Action == "map") caption = menuOpen ? "返回" : "选关";
                if (button.Action == "pause") caption = paused ? "继续" : "暂停";
                if (button.Action == "next") caption = Planning && !menuOpen ? "撤销" : menuOpen ? page == ChartPage.Skins ? "切换" : "教程" : Practice ? "跳过" : mission == MatchModel.MissionCount - 1 ? "风汐港" : "下一关";
                if (button.Action == "difficulty") caption = Practice && !menuOpen ? (lesson is 1 or 3 ? "下节" : "离开") : DifficultyName(menuOpen ? menuDifficulty : difficulty);
                if (button.Action == "rules")
                {
                    button.Root.SetActive(chart);
                    caption = menuTactical ? "战术" : "征服";
                }
                if (button.Action == "pause" || button.Action == "reset")
                    button.Root.SetActive(!menuOpen && (button.Action == "pause" || paused || Practice || Finished));
                if (button.Action == "group")
                {
                    button.Root.SetActive(!menuOpen && (!paused || Planning) && !Finished);
                    caption = collecting ? "定目标" : "多选";
                }
                if (button.Label.text != caption) button.Label.text = caption;
                bool hovered = IsHovering(button.Root);
                bool active = button.Action == "chapter" || button.Action == "gather" && gathering || button.Action == "near" && nearControl || button.Action == "music" && battleAudio.MusicEnabled || menuOpen && button.Action is "next" or "choiceA" || button.Action == "pause" && paused || button.Action == "map" && menuOpen || button.Action == "group" && collecting;
                var face = deck[hovered ? "hover" : active ? "active" : "quiet"];
                if (button.Face.sharedMesh != face) button.Face.sharedMesh = face;
                string key = button.Action switch
                {
                    "map" when menuOpen => "return",
                    "pause" when paused => "resume",
                    "next" when Planning && !menuOpen => "return",
                    "group" when collecting => "target",
                    _ => ButtonIcon(button.Action)
                };
                if (button.Icon.sharedMesh != deck[key]) button.Icon.sharedMesh = deck[key];
            }
            if (samples) samples.gameObject.SetActive(menuOpen && page == ChartPage.Skins);
            if(!menuOpen) return;
            chartInfo.gameObject.SetActive(page is ChartPage.Offer or ChartPage.Lessons);
            chartInfo.text = page == ChartPage.Offer ? "占领带牌岛得牌 · 每岛全场一次" : CanReplayCards ? "基础派兵与攻守 · 进阶手牌练习" : "基础派兵与攻守";
            chartTitle.text = page switch
            {
                ChartPage.Offer => "手牌解锁", ChartPage.Lessons => "选择教程",
                ChartPage.Skins => SkinNames[skin], _ => islandsPage ? "雾海群岛" : "战役航图"
            };
            foreach (ButtonView button in missionButtons)
            {
                button.Root.SetActive(chart && islandsPage == (button.Mission >= IslandChapter));
                if (!button.Root.activeSelf) continue;
                var goal = menuTactical ? BattleGoal.For(button.Mission) : Objective.Conquer;
                string name = goal == Objective.Conquer || button.Mission >= IslandChapter ? MatchModel.MissionName(button.Mission) : BattleGoal.Name(goal);
                string label = button.Mission == 0 ? "风汐港" : $"{button.Mission:00}  {name}";
                if (button.Label.text != label) button.Label.text = label;
                button.Label.color = goal == Objective.Conquer ? Ivory : Honey;
                bool current = button.Mission == mission;
                bool hovered = IsHovering(button.Root);
                button.Face.sharedMesh = deck[hovered ? "hover" : current ? "active" : goal != Objective.Conquer ? "special" : "mission"];
            }
        }

        void RefreshContinueMedallion()
        {
            if (medallionRoot == null) return;
            bool show = Finished && !menuOpen;
            medallionRoot.SetActive(show);
            if (!show) return;
            bool won = match.State == MatchState.Won;
            string main = won
                ? (mission == MatchModel.MissionCount - 1 ? "凯旋归港 · 风汐港" : "继续征战 · 下一城")
                : "重整旗鼓 · 再战一局";
            string sub = won
                ? $"用时 {match.Time:F1} 秒  ·  {(OpticalActive ? "捏合立即开战" : "点击继续征战")}"
                : $"调整阵线  ·  {(OpticalActive ? "捏合再战一局" : "点击再战一局")}";
            if (Practice && won) main = lesson is 2 or 4 ? "练习完成 · 返回战场" : "练习成功 · 下一课";
            if (medallionTitle.text != main) medallionTitle.text = main;
            if (medallionSub.text != sub) medallionSub.text = sub;
            if (medallionCoreRenderer != null)
                medallionCoreRenderer.sharedMaterial = won ? medallionWinMat : medallionLoseMat;

            bool hovered = IsHovering(medallionRoot);
            float popT = Mathf.Clamp01((clock - finishedAt) / 0.34f);
            float popScale = Mathf.Lerp(0.22f, 1f, Mathf.SmoothStep(0f, 1f, popT)) + Mathf.Sin(popT * Mathf.PI) * 0.08f;
            float hoverBoost = hovered ? 1.08f : 1f;
            medallionRoot.transform.localScale = Vector3.one * (popScale * hoverBoost);
            if (medallionDisc != null)
                medallionDisc.localPosition = new Vector3(0f, Mathf.Sin(clock * 2.4f) * 0.06f, 0f);
            if (medallionHalo != null)
                StyleCourse(medallionHalo, hovered ? Mint : won ? Honey : Coral);
        }

        void OnDestroy()
        {
            ClearArchipelagoArt();
            UnbindXrOriginEvents();
            DisposeDemoCapture();
            deck?.Dispose();
            battleAudio?.Dispose();
            DisposeCardViews();
            sampleLeft?.Dispose();
            sampleRight?.Dispose();
            if (boardRoot) RemoveView(boardRoot.gameObject);
            RemoveView(course);
            RemoveView(gold);
            foreach (var mat in ownerMaterials.Values) RemoveView(mat);
            RemoveView(medallionGoldMat);
            RemoveView(medallionWinMat);
            RemoveView(medallionLoseMat);
            void DisposeHand(HandState hand)
            {
                if (hand == null) return;
                hand.Rig?.Dispose();
                RemoveView(hand.BeamMaterial);
                RemoveView(hand.TipMaterial);
                RemoveView(hand.PinchMaterial);
            }
            DisposeHand(leftHand);
            DisposeHand(rightHand);
            voyage?.Dispose();
            effects?.Dispose();
        }

        bool IsHovering(GameObject root)
        {
            return leftHand.Hover != null && leftHand.Hover.gameObject == root || rightHand.Hover != null && rightHand.Hover.gameObject == root || desktopHover != null && desktopHover.gameObject == root;
        }
    }
}
