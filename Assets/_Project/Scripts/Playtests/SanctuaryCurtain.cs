using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Playtests
{
    // Same vestibule as export_walk_details.opera_arrival. Reuse the actual doors,
    // arched reveal, threshold and piers. The existing camera looks down the street (-Z).
    sealed class SanctuaryCurtain
    {
        const float HalfWidth = 2.12f;
        const float Front = -.42f;
        // Same sewn edges (in metres) seen from 113, in OperaStreet.hlsl.
        internal const float StreetSeamLeft = .141f, StreetSeamRight = .269f;
        internal static readonly Vector3 Arch = new(3.30f, .026f, 29.55f);
        internal static readonly Vector3 Entrance = Arch + new Vector3(0, .035f, .78f);
        readonly Transform stage, left, right;
        readonly Mesh frame, cloth;
        readonly Material fabric;
        readonly BoxCollider barrier;
        readonly PlayerMotor player;
        readonly PlayerInputController input;
        readonly Label prompt;
        string lastScheme;
        float pull;
        bool moving;
        public bool IsOpen => pull >= 1;

        public SanctuaryCurtain(PlayerMotor motor, VisualElement root, bool open)
        {
            player = motor;
            input = motor.GetComponent<PlayerInputController>();
            fabric = new Material(Resources.Load<Shader>("SHD_SanctuaryCurtain"));
            stage = new GameObject("Opera | stage return").transform;
            stage.position = Arch;
            var geo = new Geometry();
            frame = geo.Frame();
            Draw("Walnut and brass", frame);
            cloth = geo.Leaf();
            left = Draw("House left", cloth);
            right = Draw("House right", cloth);
            foreach (int sign in new[] { -1, 1 })
                Box(new Vector3(sign * 1.905f, 1.35f, -.19f), new Vector3(.62f, 2.7f, .74f));
            barrier = Box(new Vector3(0, 1.4f, Front), new Vector3(3.4f, 2.8f, .23f));
            prompt = new Label { pickingMode = PickingMode.Ignore };
            prompt.style.position = Position.Absolute;
            prompt.style.bottom = Length.Percent(16);
            prompt.style.alignSelf = Align.Center;
            prompt.style.unityTextAlign = TextAnchor.MiddleCenter;
            prompt.style.fontSize = 24;
            prompt.style.color = new Color(1, .89f, .66f);
            prompt.style.backgroundColor = new Color(.065f, .024f, .028f, .84f);
            prompt.style.paddingLeft = prompt.style.paddingRight = 22;
            prompt.style.paddingTop = prompt.style.paddingBottom = 9;
            prompt.style.display = DisplayStyle.None;
            root.Add(prompt);
            Set(open ? 1 : 0);
        }

        Transform Draw(string label, Mesh mesh)
        {
            var part = new GameObject(label);
            part.transform.SetParent(stage, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = fabric;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part.transform;
        }

        BoxCollider Box(Vector3 center, Vector3 size)
        {
            var box = stage.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        // While the leaves meet, only the strip of wet paving on the player side
        // can reflect. Keep it live when looking down, including oblique arrivals.
        internal void LimitReflection(NullSpace.Rendering.PlanarMirror pavement)
        {
            Bounds strip = pavement.Pane.bounds;
            Vector3 min = strip.min;
            min.z = Mathf.Clamp(Arch.z + Front - .11f, min.z, strip.max.z); // Allow for the pleats.
            strip.SetMinMax(min, strip.max);
            var planes = new Plane[6];
            pavement.Gate = viewer =>
            {
                if (moving || IsOpen) return true;
                GeometryUtility.CalculateFrustumPlanes(viewer, planes);
                return GeometryUtility.TestPlanesAABB(planes, strip);
            };
        }

        bool InReach()
        {
            Vector3 feet = player.FeetPosition - stage.position;
            return !IsOpen && !moving && !GamePause.IsPaused && feet.z < 1.5f && feet.z > Front
                && player.transform.forward.z < -.45f;
        }

        public bool TryPull()
        {
            if (!InReach()) return false;
            moving = true;
            prompt.style.display = DisplayStyle.None;
            NullSpace.Audio.SoundPlayer.Play2D(NullSpace.Audio.SoundId.UiConfirm, .55f, .78f);
            return true;
        }

        public void Refresh() => lastScheme = null;

        public void Tick()
        {
            if (IsOpen) return;
            if (!moving)
            {
                bool show = InReach();
                prompt.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show && lastScheme != input.ActiveScheme)
                {
                    lastScheme = input.ActiveScheme;
                    prompt.text = $"{input.InteractLabel}    {UiText.Get("sanctuary.curtain")}";
                }
                if (show && input.InteractUnclaimed) TryPull();
            }
            if (moving && !GamePause.IsPaused)
                Set(ComfortSettings.Rotation == RotationComfort.ReducedMotion ? 1 : Mathf.Min(1, pull + Time.deltaTime / 1.1f));
        }

        void Set(float t)
        {
            pull = t;
            float gathered = Mathf.SmoothStep(0, .76f, t);
            float opened = gathered / .76f;
            float finalX = HalfWidth * .76f - .012f;
            float rightX = Mathf.Lerp(StreetSeamRight, finalX, opened);
            float leftX = Mathf.Lerp(StreetSeamLeft, -finalX, opened);
            right.localPosition = new Vector3(rightX, 0, Front);
            left.localPosition = new Vector3(leftX, 0, Front - .018f);
            right.localScale = new Vector3((HalfWidth - .012f - rightX) / HalfWidth, 1, 1);
            left.localScale = new Vector3(-(HalfWidth - .012f + leftX) / HalfWidth, 1, 1);
            barrier.enabled = !IsOpen;
        }

        public void Dispose()
        {
            prompt.RemoveFromHierarchy();
            // Scene unload can destroy sibling roots before the menu's OnDestroy.
            if (stage) Object.Destroy(stage.gameObject);
            Object.Destroy(frame);
            Object.Destroy(cloth);
            Object.Destroy(fabric);
        }

        sealed class Geometry
        {
            readonly List<Vector3> points = new();
            readonly List<Color32> paint = new();
            readonly List<int> indices = new();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
            {
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                for (int j = 0; j < 4; j++) paint.Add(color);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            Mesh Finish()
            {
                var mesh = new Mesh();
                mesh.SetVertices(points);
                mesh.SetColors(paint);
                mesh.SetTriangles(indices, 0);
                points.Clear(); paint.Clear(); indices.Clear();
                return mesh;
            }

            public Mesh Leaf()
            {
                Vector3 Pleat(float x, bool top)
                {
                    float hem = .071f + .028f * Mathf.Pow(Mathf.Clamp01(1-x/HalfWidth), 2)
                        + .013f * Mathf.Cos(x*19.99f);
                    return new Vector3(x, top ? 3.52f : hem, .085f * Mathf.Cos(x*19.99f));
                }
                for (int j = 0; j < 140; j++)
                {
                    float x0 = j*HalfWidth/140, x1 = (j+1)*HalfWidth/140;
                    Quad(Pleat(x0, false), Pleat(x1, false), Pleat(x1, true), Pleat(x0, true), default);
                }
                return Finish();
            }

            public Mesh Frame()
            {
                Color32 oak = new(74, 36, 29, 255), shade = new(40, 19, 21, 255), gold = new(195, 139, 61, 255);
                // Narrow curved cornice follows the existing stone fanlight.
                Vector3 Arc(int i, float inset, float z)
                {
                    float a = Mathf.PI * i / 64;
                    return new Vector3((HalfWidth-inset)*Mathf.Cos(a), 2.48f+(1.02f-inset)*Mathf.Sin(a), z);
                }
                for (int i = 0; i < 64; i++)
                {
                    Quad(Arc(i,0,.03f), Arc(i+1,0,.03f), Arc(i+1,0,-.57f), Arc(i,0,-.57f), oak);
                    foreach (int k in new[] { -1, 1 })
                    {
                        float z = k == 1 ? -.29f : -.57f;
                        Quad(Arc(i,0,z), Arc(i+1,0,z), Arc(i+1,.024f,z), Arc(i,.024f,z), gold);
                        Quad(Arc(i,.024f,z), Arc(i+1,.024f,z), Arc(i+1,.112f,z), Arc(i,.112f,z), shade);
                        Quad(Arc(i,.112f,z), Arc(i+1,.112f,z), Arc(i+1,.135f,z), Arc(i,.135f,z), gold);
                    }
                }
                foreach (int sign in new[] { -1, 1 })
                {
                    Vector3 a = new(sign*HalfWidth, 0, -.57f), b = a + Vector3.forward*.62f;
                    var rise = Vector3.up*2.48f;
                    Quad(a, b, b+rise, a+rise, oak);
                    Vector3 step = Vector3.left * sign * .045f;
                    for (int j=0; j<3; j++)
                    {
                        Quad(a, a+step, a+step+rise, a+rise, j == 1 ? shade : gold);
                        a += step;
                    }
                }
                return Finish();
            }
        }
    }
}
