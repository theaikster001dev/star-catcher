#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Fuseblock
{
    /// <summary>
    /// Plays the game by itself with a pretend keyboard and mouse, and writes down what worked.
    /// It only presses the normal controls. It is never part of the scenes; start it from
    /// Tools > Fuseblock > Run automatic playtest. It is left out of finished builds.
    /// </summary>
    public class PlaytestBot : MonoBehaviour
    {
        public bool fusionOnly;
        public Vector3[] trail;

        public const string ReportPath = "Logs/FuseblockPlaytest.txt";
        public const string ShotFolder = "Temp/FuseblockPlaytest/";

        Keyboard keyboard;
        Mouse mouse;
        readonly HashSet<Key> down = new HashSet<Key>();
        Vector2 pointer, delta;
        bool leftDown;

        PlayerHands hands;
        PlayerMotor motor;
        Satchel bag;
        GameInput input;
        BikeStand stand;
        int passed, failed, refusals;
        string lastRefusal;
        float startTime, realStart;
        int frames;

        void Log(string s)
        {
            string line = "[" + (Time.time - startTime).ToString("0.0") + "s] " + s;
            File.AppendAllText(ReportPath, line + "\n");
        }

        void Check(string what, bool ok)
        {
            if (ok) passed++; else failed++;
            Log((ok ? "PASS  " : "FAIL  ") + what);
        }

        IEnumerator Start()
        {
            File.WriteAllText(ReportPath, "Fuseblock automatic playtest: " + (fusionOnly ? "fusion test scene" : "workshop, spawn to first ride") + "\n");
            Directory.CreateDirectory(ShotFolder);
            startTime = Time.time;
            realStart = Time.unscaledTime;
            Application.logMessageReceived += OnConsole;
            keyboard = InputSystem.AddDevice<Keyboard>("Bot keyboard");
            mouse = InputSystem.AddDevice<Mouse>("Bot mouse");
            hands = PlayerHands.Instance;
            motor = hands.GetComponent<PlayerMotor>();
            bag = hands.satchel;
            input = hands.input;
            stand = FindAnyObjectByType<BikeStand>();
            hands.Refused += r => { refusals++; lastRefusal = r; };
            pointer = new Vector2(Screen.width / 2f, Screen.height / 2f);
            yield return Wait(1f);
            yield return Shot("00_spawn");
            if (fusionOnly) yield return FusionRoute(); else yield return WholeRoute();
            down.Clear(); leftDown = false;
            yield return null; yield return null;
            Log("speed: " + (frames / Mathf.Max(0.1f, Time.unscaledTime - realStart)).ToString("0") + " frames per second on average");
            Log("DONE  " + passed + " passed, " + failed + " failed");
            yield return new WaitForSecondsRealtime(0.5f);
            UnityEditor.EditorApplication.ExitPlaymode();
        }

        void OnConsole(string text, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            failed++;
            Log("CONSOLE " + type + ": " + text + "\n" + stack);
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnConsole;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
        }

        // ---------- pretend hands ----------

        void Update()
        {
            frames++;
            var keys = new Key[down.Count];
            down.CopyTo(keys);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, delta = delta }.WithButton(MouseButton.Left, leftDown));
            delta = Vector2.zero;
        }

        IEnumerator Wait(float s) { float end = Time.time + s; while (Time.time < end) yield return null; }

        IEnumerator Tap(Key k)
        {
            down.Add(k); yield return null; yield return null; yield return null;
            down.Remove(k); yield return null; yield return null; yield return null;
        }

        IEnumerator Click()
        {
            leftDown = true; yield return null; yield return null; yield return null;
            leftDown = false; yield return null; yield return null; yield return null;
        }

        IEnumerator Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(ShotFolder + (fusionOnly ? "fusion_" : "route_") + name + ".png");
            yield return null; yield return null;
        }

        /// <summary>Turns the view with mouse movement. Returns how far off it still is, in degrees.</summary>
        float Steer(Vector3 target, bool levelOnly = false)
        {
            Vector3 d = target - motor.eye.transform.position;
            float yawErr = Mathf.DeltaAngle(motor.transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            float wantPitch = levelOnly ? 5f : -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float pitchErr = wantPitch - motor.Pitch;
            delta = new Vector2(Mathf.Clamp(yawErr * 0.25f, -9f, 9f), -Mathf.Clamp(pitchErr * 0.25f, -9f, 9f)) / input.mouseSensitivity;
            return Mathf.Abs(yawErr) + Mathf.Abs(pitchErr);
        }

        IEnumerator LookAt(Vector3 target)
        {
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                if (Steer(target) < 0.5f) { delta = Vector2.zero; break; }
                yield return null;
            }
            yield return null; yield return null;
        }

        IEnumerator WalkTo(float x, float z, float near = 0.25f)
        {
            float lastMove = Time.time; Vector3 lastPos = motor.transform.position;
            for (float t = 0; t < 14f; t += Time.deltaTime)
            {
                Vector3 p = motor.transform.position, goal = new Vector3(x, p.y + 1.5f, z);
                float dist = new Vector2(x - p.x, z - p.z).magnitude;
                if (dist < near) break;
                Steer(goal, true);
                float off = Vector3.Angle(motor.transform.forward, new Vector3(x - p.x, 0, z - p.z));
                if (off < 25f) down.Add(Key.W); else down.Remove(Key.W);
                if ((p - lastPos).magnitude > 0.3f) { lastPos = p; lastMove = Time.time; }
                if (Time.time - lastMove > 2.5f) { Log("note: stuck walking to " + x + "," + z + " at " + p); break; }
                yield return null;
            }
            down.Remove(Key.W);
            yield return Wait(0.2f);
        }

        // ---------- the fusion test scene ----------

        IEnumerator PickUp(FusePart part, Vector3 standAt)
        {
            yield return WalkTo(standAt.x, standAt.z);
            var b = part.GetComponentInChildren<Renderer>().bounds;
            foreach (var r in part.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            // Rings are hollow to look at, but their shape for aiming is solid.
            yield return LookAt(b.center);
            yield return Click();
            Check("picked up " + part.DisplayName, hands.Held == part);
            if (hands.Held != part)
            {
                Physics.Raycast(hands.Eye.position, hands.Eye.forward, out RaycastHit hit, hands.reach, hands.aimMask);
                Log("note: standing at " + motor.transform.position + ", part at " + part.transform.position + ", looking at " + (hit.collider ? hit.collider.name + " " + hit.point : "nothing"));
            }
        }

        AttachPoint Point(string name)
        {
            foreach (var p in AttachPoint.All) if (p.pointName == name && p.Host != null && p.Host.IsOnStand) return p;
            return null;
        }

        IEnumerator FuseTo(AttachPoint point, string shot = null)
        {
            var part = hands.Held;
            yield return LookAt(point.TargetPosition);
            yield return Wait(0.25f);
            Check("ghost shows " + part.DisplayName + " at " + point.pointName, hands.Target == point && hands.ghost.IsShowing);
            if (shot != null) yield return Shot(shot + "_ghost");
            yield return Click();
            yield return Wait(0.2f);
            if (shot != null) yield return Shot(shot + "_burst");
            yield return Wait(0.5f);
            bool exact = part.AttachedTo == point
                         && (part.transform.localPosition - point.partLocalPosition).magnitude < 0.0001f
                         && Quaternion.Angle(part.transform.localRotation, Quaternion.Euler(point.partLocalEuler)) < 0.05f
                         && (part.transform.lossyScale - Vector3.one).magnitude < 0.001f;
            Check(part.DisplayName + " is fused exactly at " + point.pointName + ", hands empty", exact && hands.Held == null && !part.IsSnapping);
            if (shot != null) yield return Shot(shot + "_done");
        }

        IEnumerator TryWrong(AttachPoint point, string what)
        {
            var part = hands.Held; int before = refusals; var occupant = point.Occupant;
            yield return LookAt(point.TargetPosition);
            yield return Wait(0.2f);
            yield return Shot("refused_" + what.Replace(' ', '_'));
            yield return Click();
            Check(what + " is refused and stays in the hand (\"" + lastRefusal + "\")",
                refusals > before && hands.Held == part && part.State == PartState.Held && point.Occupant == occupant);
        }

        Vector3 Beside(float along, float away)
        {
            // Viewer's side of the stand: the bicycle points along +x, the player stands at lower z.
            Vector3 s = stand.transform.position;
            return new Vector3(s.x + along, 0, s.z - away);
        }

        IEnumerator FusionRoute()
        {
            FusePart Find(PartType t, float x)
            {
                foreach (var p in FindObjectsByType<FusePart>()) if (p.type == t && p.State == PartState.Loose && Mathf.Abs(p.transform.position.x - x) < 0.5f) return p;
                return null;
            }
            FusePart rimA = Find(PartType.Rim, -1.6f), tyreA = Find(PartType.Tyre, -2.6f), rimB = Find(PartType.Rim, 1.6f), tyreB = Find(PartType.Tyre, 2.6f);
            AttachPoint front = Point("Front axle"), rear = Point("Rear axle");
            Check("frame starts on the stand", stand.Frame != null && front != null && rear != null);

            yield return PickUp(rimA, new Vector3(-1.6f, 0, -1.6f));
            yield return WalkTo(Beside(0.6f, 1.6f).x, Beside(0, 1.6f).z);
            yield return TryWrong(front, "bare rim on axle");
            yield return WalkTo(-1.6f, -1.8f);
            yield return LookAt(new Vector3(-1.6f, 0, -0.4f));
            yield return Tap(Key.Q);
            Check("Q puts the rim down", hands.Held == null && rimA.State == PartState.Loose);
            yield return Wait(1f);

            yield return PickUp(tyreA, new Vector3(-2.6f, 0, -1.6f));
            yield return WalkTo(-1.9f, -1.9f);
            yield return FuseTo(rimA.points[0], "1_tyre_to_rim");
            Check("rim and tyre now count as a wheel", rimA.CurrentType == PartType.Wheel);

            yield return PickUp(rimA, new Vector3(-1.6f, 0, -1.8f));
            yield return WalkTo(Beside(0.5f, 1.6f).x, Beside(0, 1.6f).z);
            yield return FuseTo(front, "2_wheel_to_front");
            yield return LookAt(front.TargetPosition + Vector3.down * 0.34f);
            yield return Tap(Key.F);
            Check("F detaches the wheel into the hands", hands.Held == rimA && front.IsEmpty);
            yield return FuseTo(rear, "3_wheel_to_rear");

            yield return PickUp(rimB, new Vector3(1.6f, 0, -1.6f));
            yield return WalkTo(2.5f, -1.7f);
            yield return LookAt(tyreB.transform.position);
            yield return Click();
            yield return Wait(0.5f);
            Check("holding a rim and clicking a loose tyre also makes a wheel", rimB.CurrentType == PartType.Wheel && hands.Held == rimB);
            yield return WalkTo(Beside(-0.4f, 1.6f).x, Beside(0, 1.6f).z);
            yield return TryWrong(rear, "second wheel on a filled axle");
            yield return FuseTo(front);
            yield return Shot("4_two_wheels");

            foreach (var type in new[] { PartType.Reflector, PartType.Saddle, PartType.Handlebars })
            {
                FusePart p = null;
                foreach (var q in FindObjectsByType<FusePart>()) if (q.type == type) p = q;
                Vector3 at = p.transform.position;
                yield return PickUp(p, at + new Vector3(at.x > 0 ? -0.2f : 0.2f, 0, -1.2f));
                yield return WalkTo(Beside(at.x > 0 ? 0.8f : -0.8f, 1.7f).x, Beside(0, 1.7f).z);
                yield return FuseTo(Point(type == PartType.Reflector ? "Rear mount" : type == PartType.Saddle ? "Seat tube" : "Handlebar clamp"));
            }
            Check("bicycle is complete", stand.IsComplete);
            yield return WalkTo(0.2f, -0.2f);
            yield return LookAt(stand.transform.position + Vector3.up * 0.9f);
            yield return Shot("5_complete");
        }

        // ---------- the real game, from spawn ----------

        IEnumerator Gather(string item, int amount, float standOff)
        {
            int start = 0;
            ItemDefinition def = null;
            foreach (var n in FindObjectsByType<GatherNode>()) if (n.gives.displayName == item) def = n.gives;
            start = bag.Count(def);
            while (bag.Count(def) < start + amount)
            {
                GatherNode best = null;
                float bd = 999f;
                foreach (var n in FindObjectsByType<GatherNode>())
                    if (n.gives == def && n.IsAvailable)
                    {
                        float d = (n.transform.position - motor.transform.position).magnitude;
                        if (d < bd) { bd = d; best = n; }
                    }
                if (best == null) { yield return null; continue; }
                Vector3 c = best.hitCollider.bounds.center;
                Vector3 away = motor.transform.position - c; away.y = 0;
                if (away.magnitude > 2.3f) { Vector3 s = c + away.normalized * standOff; yield return WalkTo(s.x, s.z, 0.35f); }
                yield return LookAt(c);
                int had = bag.Count(def);
                leftDown = true;
                for (float t = 0; t < 2.5f && bag.Count(def) == had; t += Time.deltaTime) yield return null;
                leftDown = false;
                yield return null; yield return null;
                if (bag.Count(def) == had) { Log("note: could not gather from " + best.transform.position); break; }
            }
            Check("gathered " + amount + " " + item.ToLower(), bag.Count(def) >= start + amount);
        }

        IEnumerator OpenStation(Station s, Vector3 from, Vector3 lookAt)
        {
            yield return WalkTo(from.x, from.z);
            yield return LookAt(lookAt);
            yield return Tap(Key.E);
            Check("E opens the " + s.stationName.ToLower(), StationPanel.Instance.IsOpen && StationPanel.Instance.Station == s);
            yield return Wait(0.3f);
        }

        IEnumerator ClickButton(UnityEngine.UI.Button b)
        {
            pointer = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)b.transform).TransformPoint(((RectTransform)b.transform).rect.center));
            yield return null; yield return null; yield return null;
            yield return Click();
            yield return Wait(0.1f);
        }

        /// <summary>Clicks without waiting on the game clock, which stands still while paused.</summary>
        IEnumerator ClickNow(UnityEngine.UI.Button b)
        {
            var box = (RectTransform)b.transform;
            pointer = RectTransformUtility.WorldToScreenPoint(null, box.TransformPoint(box.rect.center));
            for (int i = 0; i < 4; i++) yield return null;
            yield return Click();
        }

        RecipeView Card(string output)
        {
            foreach (var c in StationPanel.Instance.Cards) if (c.Recipe.output.item.displayName == output) return c;
            return null;
        }

        FusePart OnBench(PartType t)
        {
            foreach (var p in FindObjectsByType<FusePart>()) if (p.type == t && p.State == PartState.Displayed) return p;
            return null;
        }

        IEnumerator CarryToStand(FusePart part, Vector3 from, string pointName, Vector3 standFrom, string shot = null)
        {
            yield return PickUp(part, from);
            yield return WalkTo(0.4f, -1.4f, 0.5f);
            yield return WalkTo(standFrom.x, standFrom.z);
            yield return FuseTo(pointName == null ? stand.framePoint : Point(pointName), shot);
        }

        IEnumerator WholeRoute()
        {
            Station furnace = null, bench = null;
            foreach (var s in FindObjectsByType<Station>()) if (s.kind == StationKind.Furnace) furnace = s; else bench = s;
            Vector3 F = furnace.transform.position, B = bench.transform.position, S = stand.transform.position;
            ItemDefinition ore = furnace.recipes[0].inputs[0].item, ingot = furnace.recipes[0].output.item;
            ItemDefinition sand = furnace.recipes[1].inputs[0].item, glass = furnace.recipes[1].output.item;
            ItemDefinition rubber = null;
            foreach (var r in bench.recipes) if (r.output.item.displayName == "Tyre") rubber = r.inputs[0].item;

            Check("stand starts empty", stand.Frame == null);
            Check("satchel starts empty", bag.Count(ore) + bag.Count(sand) + bag.Count(rubber) + bag.Count(ingot) + bag.Count(glass) == 0);

            // ----- gather
            yield return WalkTo(6.4f, -6.9f, 0.5f);
            yield return Gather("Rubber scrap", 4, 1.5f);
            yield return WalkTo(7.4f, -2.4f, 0.5f);
            yield return WalkTo(7.6f, 0.8f, 0.5f);
            yield return Gather("Iron ore", 8, 1.5f);
            yield return Shot("01_iron");
            yield return WalkTo(0f, -3.5f, 0.6f);
            yield return WalkTo(-6.8f, -5.2f, 0.5f);
            yield return Gather("Sand", 2, 1.5f);
            yield return Shot("02_sand");

            // ----- furnace
            yield return OpenStation(furnace, F + new Vector3(0, 0, -2.4f), F + new Vector3(0.65f, 1.2f, -0.7f));
            yield return Shot("03_furnace_window");
            int oreBefore = bag.Count(ore);
            for (int i = 0; i < 7; i++) yield return ClickButton(Card("Iron ingot").makeButton);
            Check("each click took exactly one ore", bag.Count(ore) == oreBefore - 7);
            yield return ClickButton(Card("Glass").makeButton);
            Check("glass took two sand", bag.Count(sand) == 0);
            yield return ClickButton(Card("Glass").makeButton);
            Check("clicking again without sand changes nothing", bag.Count(sand) == 0);
            yield return Tap(Key.E);
            Check("E closes the window and does not open it again", !StationPanel.Instance.IsOpen && GameState.Instance.Mode == PlayMode.Walking);
            yield return WalkTo(F.x + 0.6f, F.z - 3.6f);
            yield return LookAt(F + new Vector3(0.3f, 1.4f, 0));
            yield return Shot("04_furnace_working");
            while (furnace.IsWorking && furnace.Waiting > 0) yield return null;
            yield return OpenStation(furnace, F + new Vector3(0, 0, -2.4f), F + new Vector3(0.65f, 1.2f, -0.7f));
            while (bag.Count(ore) > 0 && Card("Iron ingot").makeButton.interactable)
            {
                int n = bag.Count(ore);
                yield return ClickButton(Card("Iron ingot").makeButton);
                if (bag.Count(ore) == n) break;
            }
            yield return Tap(Key.E);
            while (furnace.IsWorking) yield return null;
            yield return WalkTo(F.x + 1.7f, F.z - 2.2f);
            yield return LookAt(furnace.tray.transform.position + Vector3.up * 0.85f);
            yield return Shot("05_tray");
            yield return Click();
            Check("collected 8 ingots and 1 glass from the tray", bag.Count(ingot) == 8 && bag.Count(glass) == 1 && furnace.tray.Total == 0);

            // ----- workbench
            Vector3 benchFront = B + new Vector3(-0.8f, 0, -1.9f), benchLook = B + new Vector3(-0.9f, 0.9f, -0.62f);
            yield return OpenStation(bench, benchFront, benchLook);
            yield return Shot("06_workbench_window");
            foreach (var n in new[] { "Bicycle frame", "Handlebars", "Wheel rim", "Wheel rim", "Tyre", "Tyre", "Reflector" })
                yield return ClickButton(Card(n).makeButton);
            Check("all the jobs accepted, everything used exactly", bag.Count(ingot) == 0 && bag.Count(rubber) == 0 && bag.Count(glass) == 0);
            yield return Tap(Key.E);
            yield return WalkTo(B.x, B.z - 3.4f);
            yield return LookAt(B + new Vector3(0, 1.4f, 0));
            yield return Wait(1f);
            yield return Shot("07_workbench_working");
            while (bench.IsWorking) yield return null;
            yield return Wait(0.3f);
            int made = 0;
            foreach (var p in FindObjectsByType<FusePart>()) if (p.State == PartState.Displayed) made++;
            Check("the workbench made exactly seven parts", made == 7);
            yield return Shot("08_parts_ready");

            // ----- wheels, then the frame, then the rest in a mixed-up order
            FusePart rim1 = OnBench(PartType.Rim);
            yield return PickUp(OnBench(PartType.Tyre), new Vector3(B.x - 0.4f, 0, B.z - 1.2f));
            yield return WalkTo(rim1.transform.position.x, B.z - 1.3f);
            yield return FuseTo(rim1.points[0], "09_tyre_to_rim");
            FusePart rim2 = null;
            foreach (var p in FindObjectsByType<FusePart>()) if (p.CurrentType == PartType.Rim) rim2 = p;
            yield return PickUp(OnBench(PartType.Tyre), new Vector3(B.x - 0.4f, 0, B.z - 1.2f));
            yield return WalkTo(rim2.transform.position.x, B.z - 1.3f);
            yield return FuseTo(rim2.points[0]);
            Check("two complete wheels", rim1.CurrentType == PartType.Wheel && rim2.CurrentType == PartType.Wheel);

            yield return CarryToStand(OnBench(PartType.Frame), new Vector3(B.x + 1.2f, 0, B.z - 1.5f), null, S + new Vector3(-0.2f, 0, -2f), "10_frame_to_stand");
            yield return CarryToStand(OnBench(PartType.Reflector), new Vector3(B.x - 0.7f, 0, B.z - 1.4f), "Rear mount", S + new Vector3(-0.8f, 0, -1.7f), "11_reflector");
            yield return CarryToStand(rim1, new Vector3(rim1.transform.position.x, 0, B.z - 1.4f), "Rear axle", S + new Vector3(-0.5f, 0, -1.7f), "12_rear_wheel");
            yield return LookAt(Point("Rear axle").TargetPosition + Vector3.down * 0.34f);
            yield return Tap(Key.F);
            Check("rear wheel detached again", hands.Held == rim1);
            yield return FuseTo(Point("Front axle"));
            yield return CarryToStand(OnBench(PartType.Handlebars), new Vector3(B.x + 1.3f, 0, B.z - 1.5f), "Handlebar clamp", S + new Vector3(0.3f, 0, -1.8f));
            FusePart saddle = null;
            foreach (var p in FindObjectsByType<FusePart>()) if (p.type == PartType.Saddle) saddle = p;
            yield return WalkTo(S.x + 0.5f, S.z - 2.2f, 0.4f);
            yield return PickUp(saddle, new Vector3(saddle.transform.position.x, 0, saddle.transform.position.z - 1.4f));
            yield return WalkTo(S.x + 0.2f, S.z - 1.9f);
            yield return FuseTo(Point("Seat tube"));
            Check("bicycle is not complete with a wheel missing", !stand.IsComplete);
            yield return LookAt(Point("Rear axle").TargetPosition);
            yield return Shot("13_missing_part_label");
            yield return CarryToStand(rim2, new Vector3(rim2.transform.position.x, 0, B.z - 1.4f), "Rear axle", S + new Vector3(-0.4f, 0, -1.8f));
            Check("bicycle is complete using only gathered materials", stand.IsComplete);
            yield return WalkTo(S.x, S.z - 2.6f);
            yield return LookAt(S + Vector3.up * 0.85f);
            yield return Shot("14_complete");

            // ----- release and ride
            var frame = stand.Frame;
            int partsBefore = frame.GetComponentsInChildren<MeshRenderer>().Length;
            yield return LookAt(S + new Vector3(0, 0.95f, 0));
            yield return Tap(Key.E);
            yield return Wait(1.4f);
            var bike = stand.LastReleased;
            Check("E releases the bicycle and the stand is free", bike != null && bike.IsReady && stand.Frame == null);
            if (bike == null) yield break;
            Check("every part is still on it", bike.GetComponentsInChildren<MeshRenderer>().Length == partsBefore && frame.AllPointsFilled);
            Vector3 b = bike.transform.position;
            yield return WalkTo(b.x - 1.9f, b.z - 1.6f);
            yield return LookAt(b + Vector3.up * 0.6f);
            yield return Shot("15_released");
            yield return Tap(Key.E);
            Check("E mounts the bicycle", bike.HasRider && GameState.Instance.Mode == PlayMode.Riding);
            yield return Wait(0.5f);
            yield return Shot("16_mounted");

            var bars = frame.GetComponent<BikeFrame>().steerPivot.GetComponentInChildren<AttachPoint>();
            float maxSteer = 0f, topSpeed = 0f, highest = -9f, worstOff = 0f;
            bool shotRise = false, shotCrest = false, shotFar = false, together = true;
            var finish = FindAnyObjectByType<TrailFinish>();
            AttachPoint frontAxle = frame.GetComponent<BikeFrame>().frontAxle, clamp = null;
            foreach (var p in frame.points) if (p.expects == PartType.Handlebars) clamp = p;
            Quaternion axleRel = Quaternion.Inverse(clamp.transform.rotation) * frontAxle.transform.rotation;
            float wheelStart = bike.WheelAngle, rideStart = Time.time;
            while (!finish.Reached && Time.time - rideStart < 60f)
            {
                Vector3 p = bike.transform.position;
                Vector3 aim = trail[trail.Length - 1];
                float off = 99f;
                foreach (var t in trail)
                {
                    off = Mathf.Min(off, new Vector2(t.x - p.x, t.z - p.z).magnitude);
                    if (t.z > p.z + 4.5f) { aim = t; break; }
                }
                if (p.z > 12f) worstOff = Mathf.Max(worstOff, off);
                float err = Vector3.SignedAngle(bike.transform.forward, new Vector3(aim.x - p.x, 0, aim.z - p.z), Vector3.up);
                down.Add(Key.W);
                if (err > 3f) down.Add(Key.D); else down.Remove(Key.D);
                if (err < -3f) down.Add(Key.A); else down.Remove(Key.A);
                maxSteer = Mathf.Max(maxSteer, Mathf.Abs(bike.SteerAngle));
                topSpeed = Mathf.Max(topSpeed, bike.Speed);
                highest = Mathf.Max(highest, p.y);
                if (Quaternion.Angle(Quaternion.Inverse(clamp.transform.rotation) * frontAxle.transform.rotation, axleRel) > 0.1f) together = false;
                if (!shotRise && p.z > 18f) { shotRise = true; yield return Shot("17_climbing"); }
                if (!shotCrest && p.z > 35f) { shotCrest = true; yield return Shot("18_crest"); }
                if (!shotFar && p.z > 58f) { shotFar = true; yield return Shot("19_far_side"); }
                yield return null;
            }
            Log("ride: " + (Time.time - rideStart).ToString("0.0") + "s, top speed " + topSpeed.ToString("0.0") + " m/s, most steering " + maxSteer.ToString("0") + " degrees, furthest from trail middle " + worstOff.ToString("0.0") + " m");
            Check("rode over the rise (highest point " + highest.ToString("0.0") + " m)", highest > 2.4f);
            Check("reached the trail end", finish.Reached);
            Check("wheels turned and the handlebars steered with the front wheel", bike.WheelAngle - wheelStart > 3000f && maxSteer > 3f && together);
            yield return Wait(0.4f);
            yield return Shot("20_finish");
            down.Clear();

            yield return Tap(Key.E);
            Check("getting off at speed is refused", bike.HasRider);
            down.Add(Key.Space);
            float brakeStart = Time.time;
            while (bike.Speed > 0.05f && Time.time - brakeStart < 5f) yield return null;
            down.Remove(Key.Space);
            Check("Space brakes to a stop in " + (Time.time - brakeStart).ToString("0.0") + "s", bike.Speed <= 0.05f);
            yield return Tap(Key.E);
            yield return Wait(0.6f);
            Check("E gets off, standing on the ground", !bike.HasRider && GameState.Instance.Mode == PlayMode.Walking && motor.IsGrounded);
            yield return LookAt(bike.transform.position + Vector3.up * 0.5f);
            yield return Shot("21_dismounted");
            yield return Tap(Key.E);
            Check("can get back on", bike.HasRider);
            yield return Wait(0.3f);

            // ----- be rough with it: charge at the hillside, then back out
            down.Add(Key.W); down.Add(Key.D);
            yield return Wait(1.2f);
            down.Remove(Key.D);
            yield return Wait(6f);
            yield return Shot("22_off_trail");
            Vector3 stuckAt = bike.transform.position;
            Check("riding off the trail into the hills keeps the bicycle upright and on the map (" + stuckAt + ")",
                stuckAt.y > -2f && stuckAt.y < 14f && Mathf.Abs(stuckAt.x) < 25f && Vector3.Angle(bike.transform.up, Vector3.up) < 1f);
            down.Clear();
            down.Add(Key.S);
            yield return Wait(4f);
            Check("S backs out of a dead end", (bike.transform.position - stuckAt).magnitude > 0.5f);
            down.Clear(); down.Add(Key.Space);
            yield return Wait(1.2f);
            down.Clear();
            yield return Tap(Key.E);
            yield return Wait(0.5f);
            Check("can get off there too", !bike.HasRider && GameState.Instance.Mode == PlayMode.Walking);

            // ----- pause menu
            yield return Tap(Key.Escape);
            yield return Shot("23_paused");
            Check("Esc pauses the game", GameState.Instance.Mode == PlayMode.Paused && Time.timeScale == 0f);
            yield return ClickNow(FindAnyObjectByType<PauseMenu>().resumeButton);
            Check("Resume carries on", GameState.Instance.Mode == PlayMode.Walking && Time.timeScale == 1f);

            // ----- a full bench must not swallow materials (checked directly in code, not with the mouse)
            RecipeDefinition rimRecipe = null;
            foreach (var r in bench.recipes) if (r.output.item.displayName == "Wheel rim") rimRecipe = r;
            bag.Add(ingot, 3);
            bool a1 = bench.TryStart(rimRecipe, bag, out _), a2 = bench.TryStart(rimRecipe, bag, out _), a3 = bench.TryStart(rimRecipe, bag, out string why);
            Check("code check: a third rim is refused when both spaces are taken, and the ingot is kept (\"" + why + "\")", a1 && a2 && !a3 && bag.Count(ingot) == 1);

            // ----- start again
            DontDestroyOnLoad(gameObject);
            yield return Tap(Key.Escape);
            yield return ClickNow(FindAnyObjectByType<PauseMenu>().restartButton);
            for (int i = 0; i < 30; i++) yield return null;
            hands = PlayerHands.Instance;
            stand = FindAnyObjectByType<BikeStand>();
            Check("Start again gives a fresh workshop", stand.Frame == null && hands.satchel.Count(ingot) == 0 && FindAnyObjectByType<Bicycle>() == null && GameState.Instance.Mode == PlayMode.Walking);
        }
    }
}
#endif
