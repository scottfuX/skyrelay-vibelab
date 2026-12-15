using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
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

    public sealed class SkyrelayGame : MonoBehaviour
    {
        sealed class TowerView
        {
            public GameObject Root;
            public Transform Art, Rotor;
            public int Owner = -1;
            public Renderer Plate;
            public readonly GameObject[] Charges = new GameObject[2];
            public TextMesh Units;
            public LineRenderer Ring;
            public LineRenderer OwnerRing;
        }

        sealed class FlightView
        {
            public GameObject Root;
            public TextMesh Units;
        }

        sealed class ButtonView
        {
            public string Action;
            public int Mission = -1;
            public GameObject Root;
            public Renderer Face;
            public TextMesh Label;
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
            public bool Grip;
            public Vector2 Stick;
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
        Transform effectsRoot;
        Transform menuRoot;
        readonly List<TowerView> towerViews = new List<TowerView>();
        readonly Dictionary<FlightState, FlightView> flightViews = new Dictionary<FlightState, FlightView>();
        readonly List<LineRenderer> previewLines = new List<LineRenderer>();
        readonly List<ButtonView> buttons = new List<ButtonView>();
        readonly List<ButtonView> missionButtons = new List<ButtonView>();
        InteractiveTarget desktopHover;
        readonly Dictionary<int, Material> ownerMaterials = new Dictionary<int, Material>();
        Voyage voyage;
        readonly List<GameObject> terrain = new List<GameObject>();
        Camera eye;
        float clock;
        Material buttonMaterial;
        Material buttonHoverMaterial;
        Material buttonActiveMaterial;
        Material menuMaterial;
        Material gold;
        TextMesh titleText;
        TextMesh detailText;
        TextMesh menuTitle;
        HandState leftHand;
        HandState rightHand;
        int mission;
        int selectedTower = -1;
        int hoverTower = -1;
        bool paused;
        bool menuOpen;
        bool grabbing;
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

        static void DestroyObject(UnityEngine.Object item)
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
            ownerMaterials[0] = Visuals.Unlit(new Color(0.64f, 0.68f, 0.72f));
            ownerMaterials[1] = Visuals.Unlit(new Color(0.02f, 0.52f, 1f));
            ownerMaterials[2] = Visuals.Unlit(new Color(1f, 0.06f, 0.02f));
            ownerMaterials[3] = Visuals.Unlit(new Color(1f, 0.58f, 0.02f));
            ownerMaterials[4] = Visuals.Unlit(new Color(.05f,.85f,.57f));
            buttonMaterial = Visuals.Unlit(new Color(0.08f, 0.22f, 0.34f));
            buttonHoverMaterial = Visuals.Unlit(new Color(0.12f, 0.33f, 0.48f));
            buttonActiveMaterial = Visuals.Unlit(new Color(0.06f, 0.38f, 0.34f));
            menuMaterial = Visuals.Unlit(new Color(0.08f, 0.22f, 0.36f));
            gold = Visuals.Unlit(new Color(1,.85f,.48f));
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
            GameObject effects = new GameObject("Effects");
            effects.transform.SetParent(boardRoot, false);
            effectsRoot = effects.transform;

            voyage=new Voyage(transform);
            if(XRSettings.isDeviceActive)
                boardRoot.position=eye.transform.position+new Vector3(0,-.6f,1.15f);
        }

        void CreateInterface()
        {
            titleText = Visuals.Text("Title", boardRoot, new Vector3(-7.4f, 4.25f, 6.25f), "云海哨塔", new Color(1f, 0.83f, 0.42f), .077f);
            Plate(titleText.transform,5.9f,.86f,buttonMaterial);
            detailText = Visuals.Text("Detail", boardRoot, new Vector3(0,-.66f,-5.68f), "", Color.white, .045f);
            Plate(detailText.transform,6.3f,.57f,buttonMaterial);
            CreateButton("map", new Vector3(3.9f, 4.25f, 6.25f), "选关", buttons);
            CreateButton("pause", new Vector3(5.7f, 4.25f, 6.25f), "暂停", buttons);
            CreateButton("reset", new Vector3(7.5f, 4.25f, 6.25f), "重开", buttons);
            CreateButton("next", new Vector3(9.3f, 4.25f, 6.25f), "下一关", buttons);

            GameObject menu = new GameObject("Mission Menu");
            menu.transform.SetParent(boardRoot, false);
            menuRoot = menu.transform;
            menuTitle = Visuals.Text("Menu Title", menuRoot, new Vector3(0f, 3.3f, 4f), "选择战场", new Color(1f, 0.83f, 0.42f), 0.1f);
            Plate(menuTitle.transform,4,.94f,buttonMaterial);
            for (int i = 0; i < MatchModel.MissionCount; i++)
            {
                float x = (i%5-2)*2.46f;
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

        Renderer Plate(Transform anchor,float width,float height,Material material)
        {
            var plate=Visuals.Primitive(PrimitiveType.Capsule,"Plaque",anchor,Vector3.forward*.085f,new Vector3(height,width*.5f,.085f),material);
            plate.transform.localRotation=Quaternion.Euler(0,0,90);
            plate.GetComponent<Collider>().enabled=false;
            return plate.GetComponent<Renderer>();
        }

        ButtonView CreateButton(string action, Vector3 position, string caption, List<ButtonView> collection)
        {
            Transform parent = collection == missionButtons ? menuRoot : boardRoot;
            GameObject root = new GameObject("Button " + action);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            float width=collection==missionButtons?2.3f:1.65f;
            root.AddComponent<BoxCollider>().size=new Vector3(width,.76f,.65f);
            InteractiveTarget target = root.AddComponent<InteractiveTarget>();
            target.Kind = InteractiveKind.Button;
            target.Action = action;
            ButtonView view = new ButtonView
            {
                Action = action,
                Root = root,
                Caption = caption
            };
            view.Label = Visuals.Text("Label", root.transform, Vector3.zero, caption, new Color(1f,.9f,.65f), collection==missionButtons?.043f:.059f);
            view.Face=Plate(view.Label.transform,width,.76f,buttonMaterial);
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
            hand.Beam = Visuals.Line("Beam", root.transform, color, 0.008f, true);
            hand.Beam.positionCount = 2;
            hand.Tip = Visuals.Primitive(PrimitiveType.Sphere, "Beam Tip", root.transform, Vector3.zero, Vector3.one * 0.025f, Visuals.Unlit(color));
            Collider tipCollider = hand.Tip.GetComponent<Collider>();
            if (tipCollider != null) DestroyObject(tipCollider);
            hand.Beam.gameObject.SetActive(false);
            hand.Tip.SetActive(false);
            return hand;
        }

        void LoadMission(int index)
        {
            mission = Mathf.Clamp(index, 0, MatchModel.MissionCount - 1);
            match = new MatchModel(mission);
            voyage.Region(match.Map.region,mission==0);
            towerRoot.gameObject.SetActive(true);
            flightRoot.gameObject.SetActive(true);
            terrain.Clear();
            selectedTower = -1;
            hoverTower = -1;
            lastEndState = MatchState.Ready;
            paused = false;
            menuOpen = false;
            menuRoot.gameObject.SetActive(false);
            foreach (FlightView view in flightViews.Values) DestroyObject(view.Root);
            flightViews.Clear();
            for (int i = towerRoot.childCount - 1; i >= 0; i--) DestroyObject(towerRoot.GetChild(i).gameObject);
            for (int i = effectsRoot.childCount - 1; i >= 0; i--) DestroyObject(effectsRoot.GetChild(i).gameObject);
            foreach(var o in match.Map.obstacles)
            {
                string part=o.kind=="ridge"?"Peak":char.ToUpperInvariant(o.kind[0])+o.kind.Substring(1);
                var obj=voyage.Part(part,towerRoot,new Vector3(o.x,.02f,-o.z),match.Map.scale,-o.angle);
                if(part=="Peak") obj.localScale=new Vector3(match.Map.scale*1.78f,(o.summit>0?o.summit:1.5f)/3.58f,match.Map.scale*1.78f);
                terrain.Add(obj.gameObject);
            }
            towerViews.Clear();
            previewLines.Clear();
            for (int i = 0; i < match.Towers.Count; i++) CreateTowerView(match.Towers[i]);
            for (int i = 0; i < match.Towers.Count; i++)
            {
                LineRenderer line = Visuals.Line("Preview " + i, effectsRoot, new Color(0.65f, 0.92f, 1f), 0.003f, false);
                line.gameObject.SetActive(false);
                previewLines.Add(line);
            }
            RefreshInterface();
        }

        void CreateTowerView(TowerState tower)
        {
            GameObject root = new GameObject("Tower " + tower.Index);
            root.transform.SetParent(towerRoot, false);
            root.transform.localPosition=new Vector3(tower.Position.x,tower.Height,tower.Position.y);
            TowerView view = new TowerView { Root = root };
            float h=tower.Radius*1.54f+(tower.Port?0:.6f);
            view.Units=Visuals.Text("Units",root.transform,Vector3.up*h,"",Color.white,.078f);
            view.Plate=Plate(view.Units.transform,1.04f,.71f,buttonMaterial);
            var rim=Plate(view.Units.transform,1.11f,.78f,buttonMaterial);
            rim.transform.localPosition=Vector3.forward*.14f;
            rim.sharedMaterial=gold;
            for(int i=0;i<2;i++)
            {
                var pip=Visuals.Primitive(PrimitiveType.Cube,"Order",view.Units.transform,
                    new Vector3(i==0?-.16f:.16f,-.25f,0),new Vector3(.27f,.058f,.02f),gold);
                pip.GetComponent<Collider>().enabled=false;
                view.Charges[i]=pip;
            }
            view.OwnerRing = Visuals.Line("Owner Ring", root.transform, ownerMaterials[tower.Owner].color, 0.004f, false);
            ConfigureRing(view.OwnerRing, tower.Radius);
            view.Ring = Visuals.Line("Selection Ring", root.transform, new Color(0.35f, 0.95f, 1f), 0.0035f, false);
            ConfigureRing(view.Ring, tower.Radius+.08f);
            view.Ring.gameObject.SetActive(false);

            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1f, 0f);
            collider.size = new Vector3(1.66f*tower.Radius,2*h-1.36f,1.66f*tower.Radius);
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
            UpdateBoardGrab();
            if (!paused && !menuOpen && !grabbing && match != null) match.Tick(dt);
            RefreshVisuals(dt);
        }

        void UpdateHands()
        {
            UpdateHand(leftHand);
            UpdateHand(rightHand);
            if (!leftHand.Valid && !rightHand.Valid) UpdateDesktopFallback();
        }

        void UpdateHand(HandState hand)
        {
            hand.Hover = null;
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
                Vector2 stick;
                hand.Device.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick);
                hand.PreviousTrigger = hand.Trigger;
                hand.Trigger = trigger;
                hand.Grip = grip;
                hand.Stick = stick;
            }
            else
            {
                hand.PreviousTrigger = hand.Trigger;
                hand.Trigger = false;
                hand.Grip = false;
                hand.Stick = Vector2.zero;
            }

            if (!hand.HasPose)
            {
                hand.Beam.gameObject.SetActive(false);
                hand.Tip.SetActive(false);
                return;
            }

            Ray ray = new Ray(hand.Position, hand.Rotation * Vector3.forward);
            InteractiveTarget target;
            Vector3 point;
            Pick(ray, out target, out point);
            hand.Hover = target;
            hand.HitPoint = point;
            float length = target != null ? Vector3.Distance(hand.Position, point) : Mathf.Min(1.15f, RayDistance);
            Vector3 end = hand.Position + ray.direction * length;
            hand.Beam.gameObject.SetActive(!grabbing);
            hand.Beam.SetPosition(0, hand.Position);
            hand.Beam.SetPosition(1, end);
            hand.Tip.SetActive(target != null && !grabbing);
            if (target != null) hand.Tip.transform.position = point;

            bool down = hand.Trigger && !hand.PreviousTrigger;
            bool up = !hand.Trigger && hand.PreviousTrigger;
            if (!grabbing && down) TriggerDown(hand, target);
            if (!grabbing && up) TriggerUp(hand, target);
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
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            if (pressed)
            {
                HandState fake = leftHand;
                fake.PressSource = -1;
                fake.PressConsumed = false;
                TriggerDown(fake, target);
            }
        }

        void Pick(Ray ray, out InteractiveTarget target, out Vector3 point)
        {
            target = null;
            point = ray.origin + ray.direction * RayDistance;
            RaycastHit[] hits = Physics.RaycastAll(ray, RayDistance);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                InteractiveTarget candidate = hit.collider.GetComponentInParent<InteractiveTarget>();
                if (candidate == null) continue;
                if (candidate.Kind == InteractiveKind.Mission && !menuOpen) continue;
                if (candidate.Kind == InteractiveKind.Button && menuOpen && candidate.Action != "map" && buttons.Any(b => b.Root == candidate.gameObject)) continue;
                target = candidate;
                point = hit.point;
                return;
            }
        }

        void TriggerDown(HandState hand, InteractiveTarget target)
        {
            hand.PressSource = -1;
            hand.PressConsumed = false;
            if (target == null)
            {
                if (!menuOpen) selectedTower = -1;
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
                LoadMission(target.Index);
                hand.PressConsumed = true;
                Pulse(hand, 0.2f);
                return;
            }
            if (paused || menuOpen || grabbing || target.Kind != InteractiveKind.Tower) return;
            int index = target.Index;
            TowerState tower = match.Towers[index];
            if (selectedTower >= 0 && index != selectedTower)
            {
                if (match.Send(selectedTower, index, MatchModel.PlayerSide))
                {
                    selectedTower = -1;
                    hand.PressConsumed = true;
                    Play(sendClip);
                    Pulse(hand, 0.32f);
                    return;
                }
            }
            if (tower.Owner == MatchModel.PlayerSide)
            {
                selectedTower = selectedTower == index ? -1 : index;
                hand.PressSource = index;
                Play(selectClip);
                Pulse(hand, 0.15f);
            }
            else
            {
                selectedTower = -1;
            }
        }

        void TriggerUp(HandState hand, InteractiveTarget target)
        {
            if (paused || menuOpen || grabbing || hand.PressConsumed || hand.PressSource < 0) return;
            if (target != null && target.Kind == InteractiveKind.Tower && target.Index != hand.PressSource)
            {
                if (match.Send(hand.PressSource, target.Index, MatchModel.PlayerSide))
                {
                    selectedTower = -1;
                    Play(sendClip);
                    Pulse(hand, 0.34f);
                }
            }
            hand.PressSource = -1;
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
            if (action == "map")
            {
                menuOpen = !menuOpen;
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
                selectedTower = -1;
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
            voyage.Draw(eye,clock);
            for(int i=0;i<terrain.Count;i++)
                if(match.Map.obstacles[i].hp>0) terrain[i].SetActive(match.Durability[i]>0);
            UpdateHoverState();
            for (int i = 0; i < match.Towers.Count && i < towerViews.Count; i++) RefreshTower(match.Towers[i], towerViews[i]);
            RefreshFlights();
            RefreshPreviewLines();
            RefreshInterface();
        }

        void UpdateHoverState()
        {
            hoverTower = -1;
            InteractiveTarget hover = rightHand.Hover != null ? rightHand.Hover : leftHand.Hover;
            if (hover == null) hover = desktopHover;
            if (hover != null && hover.Kind == InteractiveKind.Tower) hoverTower = hover.Index;
        }

        void RefreshTower(TowerState tower, TowerView view)
        {
            if(view.Owner!=tower.Owner)
            {
                if(view.Art) DestroyObject(view.Art.gameObject);
                view.Art=new GameObject("Settlement").transform;
                view.Art.SetParent(view.Root.transform,false);
                var keep=voyage.Settlement(view.Art,tower);
                view.Rotor=keep.childCount>0 && !tower.Port?keep.GetChild(0):null;
                view.Owner=tower.Owner;
                view.Plate.sharedMaterial=tower.Owner==0?buttonMaterial:ownerMaterials[tower.Owner];
            }
            if(view.Rotor) view.Rotor.localRotation=Quaternion.Euler(0,0,clock*48+tower.Index*55);
            for(int j=0;j<view.Charges.Length;j++)
                view.Charges[j].SetActive(tower.Owner==1 && tower.Dispatches>j);
            view.OwnerRing.gameObject.SetActive(!tower.Port && (tower.Owner>0 || tower.Kind==TowerKind.Beacon));
            view.Units.text = tower.Units.ToString();
            view.Units.color=Color.white;
            Color ownerColor=tower.Owner==0?new Color(1,.78f,.17f):ownerMaterials[tower.Owner].color;
            view.OwnerRing.startColor = ownerColor;
            view.OwnerRing.endColor = ownerColor;
            bool active = tower.Index == selectedTower || tower.Index == hoverTower || tower.SiegeUntil > 0f;
            view.Ring.gameObject.SetActive(active);
            if (active)
            {
                Color color = tower.Index == selectedTower ? new Color(0.2f, 1f, 0.86f) : tower.SiegeUntil > 0f ? new Color(1f, 0.72f, 0.15f) : new Color(1f, 0.92f, 0.35f);
                view.Ring.startColor = color;
                view.Ring.endColor = color;
            }
            float pulse = tower.SiegeUntil > 0f ? 1f + Mathf.Sin(Time.time * 9f) * 0.025f : 1f;
            view.Root.transform.localScale = Vector3.one * pulse;
            Vector3 anchored = view.Root.transform.localPosition;
            anchored.y = tower.Height + Mathf.Sin(clock * 0.85f + tower.Index * 0.9f) * 0.035f;
            view.Root.transform.localPosition = anchored;
        }

        void RefreshFlights()
        {
            List<FlightState> stale = new List<FlightState>();
            foreach (KeyValuePair<FlightState, FlightView> pair in flightViews)
            {
                if (!match.Flights.Contains(pair.Key)) stale.Add(pair.Key);
            }
            foreach (FlightState flight in stale)
            {
                DestroyObject(flightViews[flight].Root);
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
                if (flight.Arrived)
                {
                    TowerState target = match.Towers[flight.To];
                    float angle = match.Time * 2.4f + arrivedIndex * 2.1f;
                    position = new Vector3(target.Position.x + Mathf.Cos(angle) * 0.76f, 1.05f+target.Height, target.Position.y + Mathf.Sin(angle) * 0.76f);
                    arrivedIndex++;
                }
                view.Root.transform.localPosition = position;
                TowerState destination = match.Towers[flight.To];
                Vector3 direction = new Vector3(destination.Position.x, 0f, destination.Position.y) - new Vector3(match.Towers[flight.From].Position.x, 0f, match.Towers[flight.From].Position.y);
                if (direction.sqrMagnitude > 0.001f) view.Root.transform.localRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                view.Units.text = flight.Units.ToString();
            }
        }

        FlightView CreateFlightView(FlightState flight)
        {
            GameObject root = new GameObject("Flight " + flight.From + "-" + flight.To);
            root.transform.SetParent(flightRoot, false);
            string color=flight.Side==1?"Blue":flight.Side==2?"Red":flight.Side==3?"Amber":"Jade";
            voyage.Part(color+(flight.Factory?"Courier":"Glider"),root.transform,Vector3.zero,.53f);
            TextMesh text = Visuals.Text("Flight Units", root.transform, new Vector3(0f, 0.34f, 0f), flight.Units.ToString(), Color.white, 0.045f);
            return new FlightView { Root = root, Units = text };
        }

        void RefreshPreviewLines()
        {
            for (int i = 0; i < previewLines.Count; i++)
            {
                LineRenderer line = previewLines[i];
                if (selectedTower < 0 || selectedTower >= match.Towers.Count || i == selectedTower || menuOpen || match.Path(selectedTower,i).blocked)
                {
                    line.gameObject.SetActive(false);
                    continue;
                }
                TowerState a = match.Towers[selectedTower];
                TowerState b = match.Towers[i];
                Vector3 start = new Vector3(a.Position.x, a.Height+1.18f, a.Position.y);
                Vector3 end = new Vector3(b.Position.x, b.Height+1.18f, b.Position.y);
                float lift = 0.45f + Vector2.Distance(a.Position, b.Position) * 0.12f;
                Visuals.SetLineArc(line, start, end, lift, 18);
                Color color = b.Owner == MatchModel.PlayerSide ? new Color(0.25f, 1f, 0.78f) : b.Owner == 0 ? new Color(0.72f, 0.92f, 1f) : new Color(1f, 0.48f, 0.25f);
                line.startColor = color;
                line.endColor = color;
                line.gameObject.SetActive(true);
            }
        }

        void RefreshInterface()
        {
            if (match == null) return;
            titleText.text = "云海哨塔 · " + match.Title;
            string state;
            if (menuOpen) state = "选择一片云海战场";
            else if (match.State == MatchState.Won) state = "胜利！可进入下一关，或重开冲击更快纪录";
            else if (match.State == MatchState.Lost) state = "哨塔失守。点重开再试一次";
            else if (paused) state = "已暂停";
            else if (selectedTower >= 0) state = "选择目标塔派遣一半兵力，空战会在航线交汇处爆发";
            else state = "先选蓝塔，再点目标派出一半兵力";
            detailText.text = state;

            foreach (ButtonView button in buttons)
            {
                string caption = button.Caption;
                if (button.Action == "map") caption = menuOpen ? "返回" : "选关";
                if (button.Action == "pause") caption = paused ? "继续" : "暂停";
                if (button.Action == "next") caption = mission == MatchModel.MissionCount - 1 ? "风汐港" : "下一关";
                button.Label.text = caption;
                bool hovered = IsHovering(button.Root);
                bool active = button.Action == "pause" && paused || button.Action == "map" && menuOpen;
                button.Face.sharedMaterial = active ? buttonActiveMaterial : hovered ? buttonHoverMaterial : buttonMaterial;
            }
            if(!menuOpen) return;
            foreach (ButtonView button in missionButtons)
            {
                string label = button.Mission == 0 ? "∞ " + MatchModel.MissionName(0) : button.Mission + " " + MatchModel.MissionName(button.Mission);
                button.Label.text = label;
                bool current = button.Mission == mission;
                bool hovered = IsHovering(button.Root);
                button.Face.sharedMaterial = current ? buttonActiveMaterial : hovered ? buttonHoverMaterial : menuMaterial;
            }
        }

        void OnDestroy()
        {
            if(Application.isPlaying) voyage?.Dispose();
        }

        bool IsHovering(GameObject root)
        {
            return leftHand.Hover != null && leftHand.Hover.gameObject == root || rightHand.Hover != null && rightHand.Hover.gameObject == root || desktopHover != null && desktopHover.gameObject == root;
        }
    }
}
