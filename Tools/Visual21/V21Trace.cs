// Injected only into a disposable study player by Tools/Visual21/prepare.py.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.Rooms
{
    public sealed class V21Trace : MonoBehaviour
    {
        static bool study;
        static V21Trace active;
        static double Now => Time.realtimeSinceStartupAsDouble * 1000.0;
        const int Window = 8;
        readonly float[] intervals = new float[Window];
        int frame, pose, direction;
        string action, room;
        NullSpace.Spatial.RotationAxis axis;
        double check, build, checkAt, buildAt, started, cameraAt, cameraEnd, logicEnd;
        int cameraFrame;
        bool plus, minus;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            string[] args = Environment.GetCommandLineArgs();
            study = Array.IndexOf(args, "-v21Study") >= 0;
            if (study) SceneManager.sceneLoaded += LightStudy;
            if (Array.IndexOf(args, "-v21Trace") < 0) return;
            var owner = new GameObject("V21Trace");
            DontDestroyOnLoad(owner);
            active = owner.AddComponent<V21Trace>();
            RenderPipelineManager.beginCameraRendering += active.BeginCamera;
            RenderPipelineManager.endCameraRendering += active.EndCamera;
        }

        // The original red cap, socket labels and link visibility still come from the school.
        static void LightStudy(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive && scene.name != "Level_C4_School") return;
            bool school = scene.name == "Level_C4_School";
            Shader.SetGlobalFloat("_NS21Gallery", school ? 1f : 0f);
            if (!school) return;
            int count = 0;
            foreach (var plate in UnityEngine.Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (plate.gameObject.scene != scene || !plate.transform.parent) continue;
                string socket = plate.transform.parent.name;
                if (socket != "Socket_401_e" && !socket.StartsWith("Socket_G4_", StringComparison.Ordinal)) continue;
                foreach (var line in plate.GetComponentsInChildren<TextMesh>(true))
                {
                    var ink = line.color;
                    line.color = new Color(ink.r * .43f, ink.g * .50f, ink.b * .59f, ink.a);
                    count++;
                }
            }
            Debug.Log($"[V21School] gallery=4 plateLines={count}");
        }

        public static void StartAction(string label)
        {
            if (active == null) return;
            var a = active;
            if (a.action != null) Debug.LogError("[V21] overlapping actions");
            a.started = Now;
            a.frame = Time.frameCount;
            a.action = label;
            a.check = a.build = a.cameraAt = a.cameraEnd = a.logicEnd = -1;
            a.cameraFrame = -1;
            a.plus = a.minus = false;
        }

        public static void StartCheck()
        {
            if (active != null) active.checkAt = Now;
        }

        public static void EndCheck(bool allowedPlus, bool allowedMinus)
        {
            if (active == null) return;
            active.check = Now - active.checkAt;
            active.plus = allowedPlus;
            active.minus = allowedMinus;
        }

        public static void StartBuild()
        {
            if (active != null) active.buildAt = Now;
        }

        public static void EndBuild()
        {
            if (active != null) active.build = Now - active.buildAt;
        }

        public static void Done(RoomRotationController controller, RoomShell shell)
        {
            if (active == null || active.action == null || shell == null) return;
            var a = active;
            a.logicEnd = Now;
            a.pose = shell.Pose.Index;
            a.axis = controller.SelectedAxis;
            a.direction = controller.Direction;
            a.room = shell.RoomId;
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (action == null || logicEnd < 0 || cameraAt >= 0 || !camera || camera.targetTexture != null ||
                camera.cameraType != CameraType.Game || !camera.CompareTag("MainCamera")) return;
            cameraAt = Now;
            cameraFrame = Time.frameCount;
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (action == null || cameraAt < 0 || cameraEnd >= 0 || !camera || camera.targetTexture != null ||
                camera.cameraType != CameraType.Game || !camera.CompareTag("MainCamera")) return;
            cameraEnd = Now;
        }

        // Time.unscaledDeltaTime belongs to the interval ending at this update.
        // Wait until all eight intervals have elapsed before formatting a single log record.
        void LateUpdate()
        {
            if (action == null) return;
            int elapsed = Time.frameCount - frame;
            if (elapsed < 1) return;
            intervals[elapsed - 1] = 1000f * Time.unscaledDeltaTime;
            if (elapsed != Window) return;
            string times = string.Join(",", Array.ConvertAll(intervals, v => v.ToString("F5", System.Globalization.CultureInfo.InvariantCulture)));
            Debug.Log(FormattableString.Invariant($"[V21] action={action} frame={frame} room={room} pose={pose} axis={axis} direction={direction} plus={plus} minus={minus} checkMs={check:F4} buildMs={build:F4} logicMs={logicEnd-started:F4} mainFrame={cameraFrame} cameraMs={cameraEnd-cameraAt:F4} toEndMs={cameraEnd-started:F4} intervals={times}"));
            action = null;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            active = null;
        }
    }
}
