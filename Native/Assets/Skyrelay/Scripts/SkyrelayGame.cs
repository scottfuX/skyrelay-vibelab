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
            public Transform Keep, Rotor, Flag, Compass;
            public int Owner = -1;
            public int DisplayedUnits = -1;
            public MeshFilter Plate, SignalPlate;
            public readonly MeshFilter[] Charges = new MeshFilter[MatchModel.DispatchLimit];
            public Transform Countdown;
            public BillboardText Units, Signal;
            public Rect PinBounds, SignalBounds;
            public float ScreenScale;
            public bool Warned;
            public LineRenderer Ring;
            public LineRenderer OwnerRing;
            public LineRenderer Route;
            public int RouteTo = -1;
        }

        sealed class FlightView
        {
            public GameObject Root;
            public GameObject Escorts;
            public BillboardText Units;
            public int DisplayedUnits;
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
            public bool Valid;
            public bool HasPose;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public bool Trigger;
            public bool PreviousTrigger;
            public bool Primary, AddPressed;
            public bool Grip;
            public XRController Controller;
            public PoseControl Aim;
            public LineRenderer Beam;
            public GameObject Tip;
            public InteractiveTarget Hover;
            public Vector3 HitPoint;
            public int PressSource = -1;
            public bool PressConsumed;
        }

        const float InitialBoardScale = 0.095f;
        const float RayDistance = 4f;

        MatchModel match;
        Transform boardRoot;
        Transform towerRoot;
        Transform flightRoot;
        Transform menuRoot;
        readonly List<TowerView> towerViews = new List<TowerView>();
        readonly Dictionary<FlightState, FlightView> flightViews = new Dictionary<FlightState, FlightView>();
        readonly List<FlightState> stale = new List<FlightState>();
        readonly RaycastHit[] pickHits = new RaycastHit[32];
        readonly List<ButtonView> buttons = new List<ButtonView>();
        readonly List<ButtonView> missionButtons = new List<ButtonView>();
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
        AudioSource audioSource;
        AudioClip selectClip;
        AudioClip sendClip;
        AudioClip buttonClip;
        AudioClip winClip;
        AudioClip loseClip;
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
            LoadMission(0);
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
            if(!XRSettings.isDeviceActive)
            {
                var driver=eye.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
                if(driver) driver.enabled=false;
                eye.transform.position=new Vector3(0,1.99f,.10f);
                eye.transform.LookAt(new Vector3(0,1.005f,1.35f));
                eye.fieldOfView=44;
            }
        }

        void CreateAudio()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.34f;
            selectClip = CreateTone(760f, 0.065f, 0.35f);
            sendClip = CreateTone(420f, 0.12f, 0.42f);
            buttonClip = CreateTone(560f, 0.07f, 0.3f);
            winClip = CreateTone(880f, 0.34f, 0.38f);
            loseClip = CreateTone(150f, 0.38f, 0.42f);
            alertClip = CreateTone(310f, .21f, .38f);
        }

        static AudioClip CreateTone(float frequency, float seconds, float volume)
        {
            const int sampleRate = 44100;
            int count = Mathf.CeilToInt(seconds * sampleRate);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                float envelope = Mathf.Min(1f, t * 36f) * Mathf.Pow(1f - t / seconds, 1.7f);
                float wave = Mathf.Sin(t * frequency * Mathf.PI * 2f) + Mathf.Sin(t * frequency * 1.5f * Mathf.PI * 2f) * 0.28f;
                samples[i] = wave * envelope * volume;
            }
            AudioClip clip = AudioClip.Create("tone" + frequency, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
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

            voyage=new Voyage(transform);
            if(XRSettings.isDeviceActive)
                boardRoot.position=eye.transform.position+new Vector3(0,-.6f,1.15f);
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

            GameObject menu = new GameObject("Mission Menu");
            menu.transform.SetParent(hudRoot, false);
            menuRoot = menu.transform;
            var menuTitle = deck.Text("Menu Title", menuRoot, new Vector3(0, 3.27f, 4), "战役航图", Ink, .46f, 3, .12f);
            deck.Art(menuTitle.transform, "order", 0, -.025f, 4.75f, .94f);
            deck.Art(menuTitle.transform, "compass", -1.69f, 0, .76f, .76f, 3);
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
        }

        ButtonView CreateButton(string action, Vector3 position, string caption, List<ButtonView> collection)
        {
            Transform parent = collection == missionButtons ? menuRoot : hudRoot;
            GameObject root = new GameObject("Button " + action);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            bool tile = collection == missionButtons;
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
            if (!tile) view.Icon = deck.Art(view.Label.transform, action, -.53f, 0, .39f, .39f, 3);
            collection.Add(view);
            return view;
        }

        void CreateHands()
        {
            leftHand = CreateHand(XRNode.LeftHand, new Color(0.45f, 0.9f, 1f));
            rightHand = CreateHand(XRNode.RightHand, new Color(1f, 0.78f, 0.26f));
        }

        HandState CreateHand(XRNode node, Color color)
        {
            GameObject root = new GameObject(node == XRNode.LeftHand ? "Left Controller" : "Right Controller");
            root.transform.SetParent(transform, false);
            HandState hand = new HandState { Node = node };
            hand.Beam = Visuals.Line("Beam", root.transform, Visuals.Unlit(color), .002f, true);
            hand.Beam.endWidth = .004f;
            hand.Beam.positionCount = 2;
            hand.Tip = Visuals.Primitive(PrimitiveType.Sphere, "Beam Tip", root.transform, Vector3.zero, Vector3.one * .014f, Visuals.Unlit(color));
            Collider tipCollider = hand.Tip.GetComponent<Collider>();
            if (tipCollider != null) RemoveView(tipCollider);
            hand.Beam.gameObject.SetActive(false);
            hand.Tip.SetActive(false);
            return hand;
        }

        void LoadMission(int index)
        {
            mission = Mathf.Clamp(index, 0, MatchModel.MissionCount - 1);
            match = new MatchModel(mission, difficulty, tactical);
            effects.Clear();
            match.Impact += effects.Burst;
            fronts = new Front[match.Towers.Count];
            routes = new DispatchPreview[match.Towers.Count];
            voyage.Region(match.Map.region,mission==0);
            towerRoot.gameObject.SetActive(true);
            flightRoot.gameObject.SetActive(true);
            terrain.Clear();
            ClearSelection();
            desktopHover = leftHand.Hover = rightHand.Hover = null;
            nextAlert = 0;
            scoreKey = -1;
            chapterText.text = mission == 0 ? "自由战" : $"第 {mission:00} 关";
            titleText.text = match.Title;
            lastEndState = MatchState.Ready;
            paused = false;
            menuOpen = false;
            menuRoot.gameObject.SetActive(false);
            foreach (FlightView view in flightViews.Values) RemoveView(view.Root);
            flightViews.Clear();
            for (int i = towerRoot.childCount - 1; i >= 0; i--) RemoveView(towerRoot.GetChild(i).gameObject);
            foreach(var o in match.Map.obstacles)
            {
                string part=o.kind=="ridge"?"Peak":char.ToUpperInvariant(o.kind[0])+o.kind.Substring(1);
                var obj=voyage.Part(part,towerRoot,new Vector3(o.x,.02f,-o.z),match.Map.scale,-o.angle);
                if(part=="Peak") obj.localScale=new Vector3(match.Map.scale*1.78f,(o.summit>0?o.summit:1.5f)/3.58f,match.Map.scale*1.78f);
                terrain.Add(obj.gameObject);
            }
            towerViews.Clear();
            for (int i = 0; i < match.Towers.Count; i++) CreateTowerView(match.Towers[i]);
            RefreshInterface();
        }

        void CreateTowerView(TowerState tower)
        {
            GameObject root = new GameObject("Tower " + tower.Index);
            root.transform.SetParent(towerRoot, false);
            root.transform.localPosition=new Vector3(tower.Position.x,tower.Height,tower.Position.y);
            TowerView view = new TowerView { Root = root };
            view.Route = Visuals.Line("Dispatch route", towerRoot, course, 1, false);
            view.Route.numCapVertices = view.Route.numCornerVertices = 0;
            view.Route.gameObject.SetActive(false);
            float h=tower.Radius*1.54f+(tower.Port?0:.6f);
            CreateBadge(view, h + (tower.Kind == TowerKind.Factory ? .105f : 0));
            view.Keep = voyage.Settlement(root.transform, tower);
            var keep = view.Keep;
            if (keep.childCount > 0) view.Rotor = keep.GetChild(0);
            Vector3 mast = tower.Port ? new Vector3(-1.36f, 3.78f, .28f) :
                keep.name == "Citadel" ? new Vector3(.46f, 1.18f, -.16f) : new Vector3(.69f, .05f, -.3f);
            view.Flag = voyage.Part("Standard", keep, mast, tower.Port ? 1.52f : keep.name == "Citadel" ? 1.05f : 1.29f);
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
            float bodyHeight = h - .36f;
            island.center = Vector3.up * bodyHeight * .5f;
            island.size = new Vector3(1.66f * tower.Radius, bodyHeight, 1.66f * tower.Radius);
            var badge = view.Units.gameObject.AddComponent<BoxCollider>();
            badge.center = new Vector3(0, -.045f, .025f);
            badge.size = new Vector3(1.11f, .85f, .09f);
            InteractiveTarget target = root.AddComponent<InteractiveTarget>();
            target.Kind = InteractiveKind.Tower;
            target.Index = tower.Index;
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

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateHands();
            if (!paused && !menuOpen && !grabbing && match != null) match.Tick(dt);
            RefreshVisuals(dt);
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

        void UpdateHand(HandState hand)
        {
            hand.Hover = null;
            hand.AddPressed = false;
            hand.Valid = false;
            hand.HasPose = false;
            if (!hand.Device.isValid) hand.Device = InputDevices.GetDeviceAtXRNode(hand.Node);
            if (hand.Device.isValid)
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
                    hand.Rotation = eye.transform.parent ? eye.transform.parent.rotation*rotation : rotation;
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
                hand.PreviousTrigger = hand.Trigger;
                hand.Trigger = trigger;
                hand.Grip = grip;
                hand.Device.TryGetFeatureValue(CommonUsages.primaryButton, out bool primary);
                hand.AddPressed = primary && !hand.Primary;
                hand.Primary = primary;
            }
            else
            {
                hand.PreviousTrigger = hand.Trigger;
                hand.Trigger = false;
                hand.Primary = false;
                hand.Grip = false;
            }

            if (!hand.HasPose)
            {
                hand.Beam.gameObject.SetActive(false);
                hand.Tip.SetActive(false);
                hand.PressSource = -1;
                return;
            }

            Ray ray = AimRay(hand);
            InteractiveTarget target;
            Vector3 point;
            Pick(ray, out target, out point);
            hand.Hover = target;
            hand.HitPoint = point;
            Vector3 end = target != null ? point : ray.GetPoint(1.15f);
            hand.Beam.gameObject.SetActive(!grabbing);
            hand.Beam.SetPosition(0, ray.origin);
            hand.Beam.SetPosition(1, end);
            hand.Tip.SetActive(target != null && !grabbing);
            if (target != null) hand.Tip.transform.position = point;

        }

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
            if (hand.AddPressed && hand.Hover != null && hand.Hover.Kind == InteractiveKind.Tower)
            {
                AddSource(hand, hand.Hover.Index);
                return;
            }
            if (hand.Trigger == hand.PreviousTrigger) return;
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
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = pickHits[i];
                if (hit.distance >= nearest) continue;
                InteractiveTarget candidate = hit.collider.GetComponentInParent<InteractiveTarget>();
                if (candidate == null) continue;
                if (candidate.Kind == InteractiveKind.Mission && !menuOpen) continue;
                if (candidate.Kind == InteractiveKind.Button && menuOpen && candidate.Action is not ("map" or "difficulty" or "rules")) continue;
                nearest = hit.distance;
                target = candidate;
                point = hit.point;
            }
        }

        void TriggerDown(HandState hand, InteractiveTarget target)
        {
            activeHand = hand;
            noticeUntil = 0;
            hand.PressSource = -1;
            hand.PressConsumed = false;
            if (target == null)
            {
                if (!menuOpen) ClearSelection();
                return;
            }
            if (target.Kind == InteractiveKind.Button)
            {
                ClickButton(target.Action);
                Play(buttonClip);
                hand.PressConsumed = true;
                Pulse(hand, 0.18f);
                return;
            }
            if (target.Kind == InteractiveKind.Mission)
            {
                if (!menuOpen) return;
                difficulty = menuDifficulty;
                tactical = menuTactical;
                LoadMission(target.Index);
                hand.PressConsumed = true;
                Pulse(hand, 0.2f);
                return;
            }
            if (paused || menuOpen || grabbing || Finished || target.Kind != InteractiveKind.Tower) return;
            int index = target.Index;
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
                Play(selectClip);
                Pulse(hand, 0.15f);
            }
            else if (tower.Owner == MatchModel.PlayerSide)
                Reject(hand, tower.Dispatches == 0 ? $"整备中  ·  {tower.Recharge:F1} 秒后可派兵" : "兵力不足  ·  至少需要 2 人");
            else Reject(hand, "先选择蓝方据点");
        }

        bool Selected(int index) => index >= 0 && (selected & (1 << index)) != 0;

        void AddSource(HandState hand, int index)
        {
            if (paused || menuOpen || grabbing || Finished) return;
            activeHand = hand;
            hand.PressSource = -1;
            if (!match.CanDispatch(index, MatchModel.PlayerSide))
            {
                Reject(hand, "只能加入有兵力和金格的蓝塔");
                return;
            }
            selected ^= 1 << index;
            noticeUntil = 0;
            Play(selectClip);
            Pulse(hand, .14f);
        }

        void TriggerUp(HandState hand, InteractiveTarget target)
        {
            if (paused || menuOpen || grabbing || Finished || collecting || hand.PressConsumed || !Selected(hand.PressSource)) return;
            if (target != null && target.Kind == InteractiveKind.Tower && !Selected(target.Index))
                TryOrder(hand, target.Index);
            hand.PressSource = -1;
        }

        void ClearSelection()
        {
            selected = 0;
            collecting = false;
            hoverTower = mouseHand.PressSource = leftHand.PressSource = rightHand.PressSource = -1;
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
            var group = match.PreviewGroup(selected, index, MatchModel.PlayerSide);
            if (group.Routes == 0)
            {
                Reject(hand, "直线受阻  ·  换一个目标中转");
                return;
            }
            if (match.SendGroup(selected, index, MatchModel.PlayerSide) > 0)
            {
                Play(sendClip);
                Pulse(hand, .32f);
            }
            ClearSelection();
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
            if (action == "group")
            {
                if (menuOpen || paused || Finished || grabbing) return;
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
                menuOpen = !menuOpen;
                menuDifficulty = difficulty;
                menuTactical = tactical;
                menuRoot.gameObject.SetActive(menuOpen);
                towerRoot.gameObject.SetActive(!menuOpen);
                flightRoot.gameObject.SetActive(!menuOpen);
            }
            else if (action == "pause")
            {
                paused = !paused;
            }
            else if (action == "reset")
            {
                LoadMission(mission);
            }
            else if (action == "next")
            {
                LoadMission((mission + 1) % MatchModel.MissionCount);
            }
            RefreshInterface();
        }

        void UpdateBoardGrab()
        {
            bool both = leftHand.HasPose && rightHand.HasPose && leftHand.Grip && rightHand.Grip;
            if (both && !grabbing)
            {
                grabbing = true;
                grabStartMiddle = (leftHand.Position + rightHand.Position) * 0.5f;
                grabStartVector = rightHand.Position - leftHand.Position;
                boardStartPosition = boardRoot.position;
                boardStartRotation = boardRoot.rotation;
                boardStartScale = boardRoot.localScale;
                ClearSelection();
            }
            if (!grabbing) return;
            if (!both)
            {
                grabbing = false;
                return;
            }
            Vector3 middle = (leftHand.Position + rightHand.Position) * 0.5f;
            Vector3 vector = rightHand.Position - leftHand.Position;
            float startLength = Mathf.Max(0.05f, grabStartVector.magnitude);
            float scaleFactor = Mathf.Clamp(vector.magnitude / startLength, 0.72f, 1.38f);
            Vector3 startFlat = Vector3.ProjectOnPlane(grabStartVector, Vector3.up);
            Vector3 currentFlat = Vector3.ProjectOnPlane(vector, Vector3.up);
            Quaternion twist = Quaternion.identity;
            if (startFlat.sqrMagnitude > 0.0001f && currentFlat.sqrMagnitude > 0.0001f) twist = Quaternion.FromToRotation(startFlat.normalized, currentFlat.normalized);
            boardRoot.position = boardStartPosition + (middle - grabStartMiddle);
            boardRoot.rotation = twist * boardStartRotation;
            boardRoot.localScale = boardStartScale * scaleFactor;
            hudRoot.rotation = Quaternion.identity;
        }

        void RefreshVisuals(float dt)
        {
            if (match == null) return;
            if (match.State != lastEndState)
            {
                if (match.State == MatchState.Won) Play(winClip);
                if (match.State == MatchState.Lost) Play(loseClip);
                lastEndState = match.State;
            }
            if(!paused && !grabbing && !menuOpen) clock+=dt;
            course.SetFloat("_Clock", clock);
            voyage.Draw(eye,clock);
            effects.Begin(eye, clock);
            for(int i=0;i<terrain.Count;i++)
                if(match.Map.obstacles[i].hp>0) terrain[i].SetActive(match.Durability[i]>0);
            UpdateHoverState();
            if (Finished && (selected != 0 || collecting)) ClearSelection();
            if (selected != 0) selected = match.Eligible(selected, MatchModel.PlayerSide);
            urgentTower = -1;
            for (int i = 0; i < match.Towers.Count; i++) fronts[i] = match.ReadFront(i);
            if (Aiming) preview = match.PreviewGroup(selected, hoverTower, MatchModel.PlayerSide, fronts[hoverTower].Deadline, routes);
            for (int i = 0; i < match.Towers.Count && i < towerViews.Count; i++) RefreshTower(match.Towers[i], towerViews[i]);
            if (!menuOpen) PlaceSignals();
            RefreshFlights();
            effects.Draw();
            RefreshInterface();
        }

        void UpdateHoverState()
        {
            hoverTower = -1;
            InteractiveTarget hover = activeHand?.Hover;
            if (hover == null) hover = rightHand.Hover != null ? rightHand.Hover : leftHand.Hover;
            if (hover == null) hover = desktopHover;
            if (hover != null && hover.Kind == InteractiveKind.Tower) hoverTower = hover.Index;
        }

        void RefreshTower(TowerState tower, TowerView view)
        {
            if(view.Owner!=tower.Owner)
            {
                voyage.Dye(view.Keep, tower.Owner);
                voyage.Dye(view.Flag, tower.Owner, true);
                view.Flag.gameObject.SetActive(tower.Owner != 0);
                view.Owner=tower.Owner;
                view.Plate.sharedMesh = deck["pin" + tower.Owner];
                view.Units.Offset.y = tower.Owner == MatchModel.PlayerSide ? .063f : 0;
                view.Units.color = tower.Owner == 0 ? Ink : Color.white;
                if (view.DisplayedUnits == tower.Units) deck.Typeset(view.Units);
            }
            if (view.Rotor)
            {
                if (tower.Kind == TowerKind.Beacon)
                {
                    view.Rotor.localRotation = Quaternion.Euler(0, clock*58, 0);
                    view.Rotor.localPosition = Vector3.up * (1.17f + .055f*Mathf.Sin(2.1f*clock));
                }
                else view.Rotor.localRotation=Quaternion.Euler(0,0,clock*48+tower.Index*55);
            }
            if (view.Compass) view.Compass.localRotation = Quaternion.Euler(0, -clock*12, 0);
            RefreshBadge(tower, view);
            view.OwnerRing.gameObject.SetActive(tower.Owner>0 || tower.Kind==TowerKind.Beacon);
            view.OwnerRing.sharedMaterial = tower.Owner == 0 ? gold : ownerMaterials[tower.Owner];
            bool active = Selected(tower.Index) || tower.Index == hoverTower || tower.SiegeUntil > 0f || view.Warned;
            view.Ring.gameObject.SetActive(active);
            if (active)
            {
                StyleCourse(view.Ring, Selected(tower.Index) ? Mint : view.Warned ? Coral : Brass);
            }
            RefreshRoute(tower, view);
            Vector3 anchored = view.Root.transform.localPosition;
            anchored.y = tower.Height + Mathf.Sin(clock * 0.85f + tower.Index * 0.9f) * 0.035f;
            view.Root.transform.localPosition = anchored;
            effects.Island(tower, anchored, view.Keep.localScale.x, view.Warned, Selected(tower.Index));
        }

        void RefreshFlights()
        {
            stale.Clear();
            foreach (KeyValuePair<FlightState, FlightView> pair in flightViews)
            {
                if (!match.Flights.Contains(pair.Key)) stale.Add(pair.Key);
            }
            foreach (FlightState flight in stale)
            {
                RemoveView(flightViews[flight].Root);
                flightViews.Remove(flight);
            }

            int arrivedIndex = 0;
            foreach (FlightState flight in match.Flights)
            {
                FlightView view;
                if (!flightViews.TryGetValue(flight, out view))
                {
                    view = CreateFlightView(flight);
                    flightViews[flight] = view;
                }
                Vector3 position = flight.Position;
                TowerState destination = match.Towers[flight.To];
                Vector2 heading = destination.Position - match.Towers[flight.From].Position;
                Vector3 direction = new Vector3(heading.x, 0, heading.y);
                float bank = 7 * Mathf.Sin(clock * 4 + flight.From);
                if (flight.Arrived)
                {
                    float angle = match.Time * 2.4f + arrivedIndex * 2.1f;
                    float radius = destination.Radius*.93f;
                    position = new Vector3(destination.Position.x + Mathf.Cos(angle) * radius,
                        destination.Height + .82f*radius + .1f*Mathf.Sin(angle*2), destination.Position.y + Mathf.Sin(angle) * radius);
                    direction = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    bank = 24;
                    arrivedIndex++;
                }
                else
                {
                    if (flight.Clash == null) effects.Wake(match, flight);
                    direction.y = Mathf.Cos(flight.Progress * Mathf.PI) * direction.magnitude * .34f;
                }
                view.Root.transform.localPosition = position;
                if (direction.sqrMagnitude > 0.001f)
                    view.Root.transform.localRotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0, 0, bank);
                view.Units.gameObject.SetActive(!flight.Arrived);
                view.Units.transform.position = view.Root.transform.position + eye.transform.up * (.48f * boardRoot.lossyScale.x);
                if (view.Escorts) view.Escorts.SetActive(flight.Units >= 10 && !flight.Arrived);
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
            voyage.Dye(voyage.Part("Skylark", root.transform, Vector3.zero, flight.Factory ? .56f : .48f), flight.Side);
            GameObject escorts = null;
            if (flight.Units >= 10)
            {
                escorts = new GameObject("Escorts");
                escorts.transform.SetParent(root.transform, false);
                for (int i = -1; i <= 1; i += 2)
                    voyage.Dye(voyage.Part("Skylark", escorts.transform, new Vector3(i*.31f, -.06f, -.27f), .18f), flight.Side);
            }
            var text = deck.Text("Flight Units", root.transform, Vector3.up*.4f, flight.Units.ToString(),
                Color.white, .315f, .47f, layer: 1);
            deck.Art(text.transform, "wing" + flight.Side, 0, -.012f, .6f, .425f, 0);
            return new FlightView { Root = root, Escorts = escorts, Units = text, DisplayedUnits = flight.Units };
        }

        void RefreshInterface()
        {
            if (match == null) return;
            RefreshCommandHud();

            foreach (ButtonView button in buttons)
            {
                string caption = button.Caption;
                if (button.Action == "map") caption = menuOpen ? "返回" : "选关";
                if (button.Action == "pause") caption = paused ? "继续" : "暂停";
                if (button.Action == "next") caption = mission == MatchModel.MissionCount - 1 ? "风汐港" : "下一关";
                if (button.Action == "difficulty") caption = DifficultyName(menuOpen ? menuDifficulty : difficulty);
                if (button.Action == "rules")
                {
                    button.Root.SetActive(menuOpen);
                    caption = menuTactical ? "战术" : "征服";
                }
                if (button.Action == "pause" || button.Action == "reset" || button.Action == "next")
                    button.Root.SetActive(!menuOpen);
                if (button.Action == "group")
                {
                    button.Root.SetActive(!menuOpen && !paused && !Finished);
                    caption = collecting ? "定目标" : "多选";
                }
                if (button.Label.text != caption) button.Label.text = caption;
                bool hovered = IsHovering(button.Root);
                bool active = button.Action == "pause" && paused || button.Action == "map" && menuOpen || button.Action == "group" && collecting;
                var face = deck[hovered ? "hover" : active ? "active" : "button"];
                if (button.Face.sharedMesh != face) button.Face.sharedMesh = face;
                string key = button.Action switch
                {
                    "map" when menuOpen => "return",
                    "pause" when paused => "resume",
                    "group" when collecting => "target",
                    _ => button.Action
                };
                if (button.Icon.sharedMesh != deck[key]) button.Icon.sharedMesh = deck[key];
            }
            if(!menuOpen) return;
            foreach (ButtonView button in missionButtons)
            {
                var goal = menuTactical ? BattleGoal.For(button.Mission) : Objective.Conquer;
                string name = goal == Objective.Conquer ? MatchModel.MissionName(button.Mission) : BattleGoal.Name(goal);
                string label = button.Mission == 0 ? "风汐港" : $"{button.Mission:00}  {name}";
                if (button.Label.text != label) button.Label.text = label;
                button.Label.color = goal == Objective.Conquer ? Ivory : Honey;
                bool current = button.Mission == mission;
                bool hovered = IsHovering(button.Root);
                button.Face.sharedMesh = deck[hovered ? "hover" : current ? "active" : goal != Objective.Conquer ? "special" : "mission"];
            }
        }

        void OnDestroy()
        {
            deck?.Dispose();
            RemoveView(course);
            if (Application.isPlaying)
            {
                voyage?.Dispose();
                effects?.Dispose();
            }
        }

        bool IsHovering(GameObject root)
        {
            return leftHand.Hover != null && leftHand.Hover.gameObject == root || rightHand.Hover != null && rightHand.Hover.gameObject == root || desktopHover != null && desktopHover.gameObject == root;
        }
    }
}
