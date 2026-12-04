using System;
using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Ch6LandmarkPlay
{
    static PlayerMotor motor;
    static PlayerCamera view;
    static RoomGraphManager graph;
    static DoorTraversalController traversal;
    static PlayerInputController input;
    static string output;
    static string Room => graph.PlayerRoom?.RoomId ?? "-";
    const string BackGate = "Socket_LEDGE_01";
    const string Hatch = "Socket_POND_H";

    public static string Run(string folder)
    {
        motor = Object.FindAnyObjectByType<PlayerMotor>();
        if (!Application.isPlaying || motor == null) throw new InvalidOperationException("Enter Play Mode first.");
        view = motor.GetComponentInChildren<PlayerCamera>();
        input = motor.GetComponent<PlayerInputController>();
        input.enabled = false;
        graph = Object.FindAnyObjectByType<RoomGraphManager>();
        traversal = Object.FindAnyObjectByType<DoorTraversalController>();
        output = folder;
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "Run.log"), "");
        motor.StartCoroutine(Tour());
        return "Landmark review running";
    }

    static IEnumerator Tour()
    {
        foreach (string n in new[] { "SM_SD_LedgeVista", "SM_SD_DescentVista", "SM_SD_InnVista" }) SetArtVisibility(n, false);
        yield return Stand(new Vector3(-.92f, 0, -44.31f), new Vector3(.16f, 2.17f, -34.22f));
        yield return Shot("01_Gate");
        yield return Stand(new Vector3(0, 0, -35.5f), new Vector3(0, 1.65f, -32f));
        yield return WalkToRoom("Room_YARD", 2.5f);
        SetArtVisibility("SM_YD_GateVista", false);
        yield return Stand(new Vector3(2.6f, 0, -8.55f), new Vector3(.18f, 2, 2.66f));
        yield return Shot("02_Yard");
        yield return Stand(new Vector3(3.3f, 0, 2), new Vector3(0, 1.68f, 2));
        yield return Shot("03_StandingEast");
        yield return WalkToRoom("Room_HALL", 3f);
        yield return Shot("04_HallArrival");
        yield return Stand(new Vector3(-3.3f, 0, 2), new Vector3(0, 1.68f, 2));
        var west = GameObject.Find("Membrane_Socket_YARD_TFB").GetComponent<Renderer>();
        var blueFilm = new Material(west.sharedMaterial);
        blueFilm.SetColor("_BaseColor", new Color(.66f,.82f,.93f));
        blueFilm.SetColor("_Lattice", new Color(.15f,.23f,.33f));
        blueFilm.SetColor("_EdgeColor", new Color(.55f,.74f,.92f));
        west.sharedMaterial = blueFilm;
        yield return Shot("05_StandingWest");
        yield return WalkToRoom("Room_LANE", 3f);
        yield return Shot("06_LaneArrival");
        foreach (string suffix in new[] { "F", "B" })
        {
            string id = "Socket_YARD_TF" + suffix;
            Log($"{id} → {graph.Graph.PartnerOf(id)} player={graph.Graph.PassBlockAt(id, BodyClass.Player, 0f)} box={graph.Graph.PassBlockAt(id, BodyClass.Object, 1.2f)}");
        }

        var water = WaterSystem.Find();
        var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
        var eye = new Vector3(-2.5f, .9f, 40.5f);
        var bounce = new Vector3(-7.30f, .80f, 40.5f);
        SetArtVisibility("SM_YD_YardVista", false);
        SetArtVisibility("SM_SD_LedgeVista", true);
        SetDawnLighting();
        SetArtVisibility("SM_SD_DescentVista", false);
        yield return Stand(eye, new Vector3(-8.125f, 1.10f, 40.5f));
        yield return Shot("07_LowWindow");
        var gate = graph.FrameOf(BackGate);
        int direct = 0;
        for (int y = 1; y < 11; y++)
            for (int z = -5; z <= 5; z++)
                if (gaze.FindGazedSocket(view.transform.position,
                    (gate.Center + gate.Up * ((y - 5.5f) * .19f) + gate.Right * (z * .19f) - view.transform.position).normalized) == BackGate) direct++;
        Log($"Direct view discovery rays={direct}/110 room={Room}");
        yield return Stand(eye, bounce);
        yield return Shot("08_Flowing");
        yield return Stand(new Vector3(-2.3f,.9f,43.5f), new Vector3(-3.60f,1.32f,43.67f));
        yield return Shot("08b_InletSpout");
        yield return Stand(eye, bounce);
        Log($"Flowing open={water.Rules.IsOpen("Inlet_A")} calm={water.Rules.IsCalm("Pool_A")} result={water.FindReflected(view.transform.position, view.transform.forward) ?? "-"}");
        water.Toggle("Inlet_A");
        yield return Wait(2.2f);
        yield return Shot("09_CalmReflection");
        Log($"Calm={water.Rules.IsCalm("Pool_A")} result={water.Reflected ?? "-"} discovery={graph.SourceOf(BackGate)}");
        if (graph.SourceOf(BackGate) == null)
        {
            var eyePosition = view.transform.position;
            for (int y = 1; y < 11 && graph.SourceOf(BackGate) == null; y++)
            {
                for (int z = -5; z <= 5; z++)
                {
                    var target = gate.Center + gate.Up * ((y - 5.5f) * .19f) + gate.Right * (z * .19f);
                    var mirroredEye = new Vector3(eyePosition.x, 1.6f - eyePosition.y, eyePosition.z);
                    var point = Vector3.Lerp(mirroredEye, target, (.8f - mirroredEye.y)/(target.y-mirroredEye.y));
                    if (water.FindReflected(eyePosition, (point-eyePosition).normalized) != BackGate) continue;
                    yield return Stand(eye, point);
                    yield return Wait(1.2f);
                    yield return Shot("09_CalmReflection");
                    Log($"Adjusted aim {point} discovery={graph.SourceOf(BackGate)}");
                    break;
                }
            }
        }

        if (graph.SourceOf(BackGate) == DiscoverySource.Reflection)
        {
            graph.DiscoverFrom(Hatch, DiscoverySource.Visit);
            Log($"Connect result={graph.TryConnect(Hatch, BackGate).Succeeded} submergedTraversable={graph.IsTraversable(Hatch)}");
            water.Turn("Valve_POND");
            yield return Wait(5f);
            Log($"Drained level={water.Rules.Level("Pool_A"):F2} traversable={graph.IsTraversable(Hatch)}");
            yield return Stand(eye, new Vector3(-5.5f, 0f, 40.5f));
            yield return WalkToRoom("Room_LEDGE", 4f);
        }
        else water.Turn("Valve_POND");
        foreach (string n in new[] { "Room_POND", "SM_SD_InnVista" }) SetArtVisibility(n, false);
        yield return Stand(new Vector3(-14.91f, 1.60f, 40.2f), new Vector3(-10.4f, 3.68f, 40.50f));
        yield return Shot("10_GateRear");
        yield return ReviewRewards();
        SetArtVisibility("SM_SD_LedgeVista", false);
        yield return Stand(new Vector3(-13.50f, 1.60f, 37.8f), new Vector3(-13.50f, 3.25f, 36.1f));
        yield return Shot("11_LedgeExit");
        yield return WalkToRoom("Room_DESCENT", 3f);
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.name.StartsWith("SnowInnExit_", StringComparison.Ordinal)) r.enabled = false;
        SetArtVisibility("SM_SD_DescentVista", true);
        SetArtVisibility("SM_SD_InnVista", true);
        yield return Stand(new Vector3(-40, 0, 148.5f), new Vector3(-40, -1.3f, 136));
        yield return Shot("12_Descent");
        yield return Stand(new Vector3(-40.40f,0f,147.59f), new Vector3(-40.93f,-.77f,145.35f));
        yield return Shot("12b_TreadSnow");
        input.enabled = true;
        Log("Review finished");
    }

    static IEnumerator ReviewRewards()
    {
        var director = SideQuestDirector.Active;
        if (director == null || string.IsNullOrEmpty(GameProgress.FilePathOverride))
            throw new InvalidOperationException("The reward scene requires an isolated progress file.");
        var quests = graph.Layout.sideQuests;
        // The debug camera jumps directly to test rooms; suspend the exterior's arrival respawn during those jumps.
        var exterior = Object.FindObjectsByType<ExteriorBounds>(FindObjectsSortMode.None);
        foreach (var bounds in exterior) bounds.enabled = false;
        Log($"Initial plinth displays: {quests.Count(q => GameObject.Find("EggDisplayLook_" + q.id) != null)}/{quests.Count}");
        foreach (var quest in quests)
        {
            var display = GameObject.Find("Room_LEDGE").transform.Find("Geometry/EggDisplayLook_"+quest.id);
            bool hidden = display != null && !display.gameObject.activeSelf;
            var room = GameObject.Find(quest.egg.roomId).transform;
            yield return Stand(room.position, room.position + Vector3.forward * 3f);
            bool pickedUp = GameProgress.Current.HasEgg(quest.id);
            bool appeared = display != null && display.gameObject.activeSelf;
            var puzzle = Object.FindAnyObjectByType<PuzzleDirector>();
            Log($"Reward {quest.id}: hiddenBefore={hidden} pickedUp={pickedUp} displayAfter={appeared} room={Room} state={puzzle.State}");
        }
        GameProgress.Reload();
        Log($"Rewards after reloading progress: {quests.Count(q => GameProgress.Current.HasEgg(q.id))}/{quests.Count}");
        yield return Stand(new Vector3(-15f, 1.6f, 39.75f), new Vector3(-15.51f, 2.055f, 38.59f));
        yield return Wait(3f);

        yield return Shot("13_RewardPlinth");
        foreach (var bounds in exterior) bounds.enabled = true;
    }

    static void SetDawnLighting()
    {
        var sky = new Material(RenderSettings.skybox);
        foreach (var (name, color) in new[] { ("_Horizon", "#D9A68B"), ("_Low", "#ACB8CF"),
                     ("_Mid", "#7F9DBE"), ("_Zenith", "#495F91") })
            if (ColorUtility.TryParseHtmlString(color, out Color value)) sky.SetColor(name,value);
        RenderSettings.skybox = sky;
        RenderSettings.ambientSkyColor = new Color(.43f,.49f,.64f);
        RenderSettings.ambientEquatorColor = new Color(.30f,.34f,.43f);
        RenderSettings.ambientGroundColor = new Color(.27f,.30f,.33f);
        DynamicGI.UpdateEnvironment();
    }

    static void SetArtVisibility(string name, bool visible)
    {
        var art = GameObject.Find(name);
        if (art == null) return;
        foreach (var renderer in art.GetComponentsInChildren<Renderer>()) renderer.enabled = visible;
    }

    static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    static IEnumerator Stand(Vector3 feet, Vector3 target)
    {
        var direction = target - feet;
        direction.y = 0;
        motor.Teleport(feet, Quaternion.LookRotation(direction));
        yield return Wait(.15f);
        var d = target - view.transform.position;
        view.SetPitch(-Mathf.Atan2(d.y, new Vector2(d.x,d.z).magnitude) * Mathf.Rad2Deg);
        yield return Wait(.38f);
    }

    static IEnumerator WalkToRoom(string room, float timeout)
    {
        int before = traversal.TraversalCount;
        float end = Time.realtimeSinceStartup + timeout;
        while (Room != room && Time.realtimeSinceStartup < end)
        {
            motor.MoveInput = Vector2.up;
            yield return null;
        }
        motor.MoveInput = Vector2.zero;
        yield return Wait(.6f);
        Log($"Walk to {room}: actual={Room} crossings={traversal.TraversalCount-before} feet={motor.FeetPosition}");
    }

    static IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(output, name + ".png"), texture.EncodeToPNG());
        Object.Destroy(texture);
    }

    static void Log(string message) => File.AppendAllText(Path.Combine(output, "Run.log"), message + "\n");
}
