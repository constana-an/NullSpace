using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    // Optional batch review of the street, nave and tower approaches.
    // Both camera tracks use the same sampled player eyes and the same frame of shader time.
    internal sealed class ParadoxRouteFilm
    {
        const int Rate = 20, Width = 960, Height = 540;
        const int HoldFrames = Rate * 3;
        readonly List<(string leg, Vector3 eye, Vector3 forward)> poses = new();
        readonly Camera camera;
        readonly string directory;
        readonly Matrix4x4 basis;
        enum Section { Arrival, WholeRoute, Watercourt, CisternInterior, Cistern, Overlook, Nave, NorthTower }
        readonly Section section;
        bool recording, finished;
        int ticks, index, lastFrame = -1, overlookPause = -1;
        Quaternion level, glance;
        RenderTexture target;
        Texture2D image;
        PlanarMirror[] mirrors;

        ParadoxRouteFilm(string directory, Camera camera, Matrix4x4 basis, Section section)
        {
            this.directory = directory;
            this.camera = camera;
            this.basis = basis;
            this.section = section;
        }

        internal static ParadoxRouteFilm FromArguments(string[] args, Camera camera, Matrix4x4 basis)
        {
            int option = Array.IndexOf(args, "-paradoxRouteFilm");
            if (option < 0) return null;
            if (option + 1 >= args.Length || args[option + 1].StartsWith("-"))
                throw new ArgumentException("-paradoxRouteFilm needs an output directory.");
            var section = args.Contains("-paradoxArrivalFilm") ? Section.Arrival :
                args.Contains("-paradoxWholeRoute") ? Section.WholeRoute :
                args.Contains("-paradoxCisternInterior") ? Section.CisternInterior :
                args.Contains("-paradoxNave") ? Section.Nave :
                args.Contains("-paradoxOverlook") ? Section.Overlook :
                args.Contains("-paradoxWatercourt") ? Section.Watercourt :
                args.Contains("-paradoxNorthTower") ? Section.NorthTower : Section.Cistern;
            bool detours = args.Contains("-paradoxDetours");
            if (section == Section.Overlook && !detours)
                throw new ArgumentException("The overlook film requires -paradoxDetours.");
            if (args.Contains("-paradoxWaterMotion") || (detours && section is Section.Cistern or Section.NorthTower))
                throw new ArgumentException("This combination of route film and verification options is unsupported.");
            return new ParadoxRouteFilm(args[option + 1], camera, basis, section);
        }

        internal void Sample(string leg, Vector3 eye, Vector3 forward)
        {
            if (finished) return;
            string firstLeg = section switch {
                Section.Arrival or Section.WholeRoute => "Night street",
                Section.Watercourt => "Street steps",
                Section.CisternInterior => "Cistern entrance",
                Section.NorthTower => "North arcade",
                Section.Overlook => "Service stair head",
                Section.Nave => "Nave corner",
                _ => "Cistern exit"
            };
            if (leg == firstLeg || (section == Section.CisternInterior && leg == "Cistern entrance from inspection"))
                recording = true;
            if (!recording) return;
            if (section == Section.Arrival && leg == "Night street")
            {
                for (int frame = 0; frame < Rate*9/2; ++frame)
                    poses.Add((leg,eye,forward));
                return;
            }
            if ((section == Section.Arrival && leg == "Threshold") ||
                (section == Section.Cistern && leg == "North arcade") ||
                (section == Section.CisternInterior && leg == "First turn") ||
                (section == Section.Nave && leg == "North east" && basis.inverse.MultiplyPoint3x4(eye).x < 64f) ||
                (section == Section.Overlook && leg == "Nave corner" && basis.inverse.MultiplyPoint3x4(eye).y > 13.2f) ||
                (section == Section.Watercourt && leg == "Cistern exit" && basis.inverse.MultiplyPoint3x4(eye).x >= 34f))
            {
                finished = true;
                return;
            }
            if (section == Section.Overlook && leg == "Overlook return west" && overlookPause == -1)
            {
                overlookPause = poses.Count;
                var perch = poses[^1];
                for (int frame = 0; frame < HoldFrames; frame++)
                    poses.Add(("Overlook vista", perch.eye, perch.forward));
            }
            if (ticks++ % (60 / Rate) == 0) poses.Add((leg, eye, forward));
        }

        internal void Render()
        {
            if (poses.Count == 0 || (section is Section.WholeRoute or Section.NorthTower ? poses[^1].leg != "Exit threshold" : !finished))
                throw new InvalidDataException("The requested filming route was incomplete.");
            var tracks = section switch {
                Section.Arrival => new[] { "arrival" },
                Section.WholeRoute => new[] { "level" },
                _ => new[] { "level", "glance" }
            };
            foreach (string track in tracks)
            {
                var path = Path.Combine(directory, track);
                Directory.CreateDirectory(path);
                if (Directory.EnumerateFiles(path, "*.jpg").Any())
                    throw new IOException("Capture directory already contains frames: " + path);
            }
            File.WriteAllLines(Path.Combine(directory, "route.csv"), new[] { "frame,leg,eyeX,eyeY,eyeZ" }
                .Concat(poses.Select((p, i) => string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F4},{3:F4},{4:F4}",
                    i, p.leg, p.eye.x, p.eye.y, p.eye.z))));
            level = glance = Quaternion.LookRotation(poses[0].forward);
            target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            mirrors = Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None);
            camera.enabled = false;
            camera.aspect = Width / (float)Height;
            Time.captureFramerate = Rate;
            EditorApplication.update += NextFrame;
        }

        void NextFrame()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            try
            {
                int i = Mathf.Min(index, poses.Count - 1);
                var pose = poses[i];
                var ahead = poses[Mathf.Min(i + 6, poses.Count - 1)].eye;
                var behind = poses[Mathf.Max(0, i - 2)].eye;
                var heading = Vector3.ProjectOnPlane(ahead - behind, Vector3.up);
                if (heading.sqrMagnitude < .001f) heading = pose.forward;
                level = Quaternion.RotateTowards(level, Quaternion.LookRotation(heading), 130f / Rate);
                camera.transform.position = pose.eye;
                if (section == Section.Arrival)
                {
                    // Two deliberate turns at real player eye positions: first in the street,
                    // then at the stair foot where the entire frontage fits in the frame.
                    float t = index/(float)Rate;
                    float turn = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.4f,1.85f,t)) *
                                 (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.7f,4.15f,t)));
                    if (index >= poses.Count)
                        turn = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,1.65f,(index-poses.Count)/(float)Rate));
                    WriteTrack("arrival",Quaternion.AngleAxis(180f*turn,Vector3.up)*level);
                }
                else
                    WriteTrack("level", level);
                if (section is not (Section.WholeRoute or Section.Arrival))
                {
                    glance = GlanceRotation(pose);
                    WriteTrack("glance", glance);
                }
                if (++index < poses.Count + HoldFrames) return;
                Debug.Log($"PARADOX_ROUTE_FILM frames={index} rate={Rate} moving={poses.Count} fov={camera.fieldOfView:F1}");
                Close(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Close(1);
            }
        }

        Quaternion GlanceRotation((string leg, Vector3 eye, Vector3 forward) pose)
        {
            var look = level;
            Vector3 Point(float x, float y, float z) => basis.MultiplyPoint3x4(new Vector3(x, y, z));
            var local = basis.inverse.MultiplyPoint3x4(pose.eye);
            if (section == Section.Watercourt)
            {
                if (pose.leg == "Court turn" || pose.leg == "Court stairs" ||
                    (pose.leg == "Watercourt floor" && local.x < 5.5f))
                    look = Quaternion.LookRotation(Point(3.93f,8.30f,1.35f) - pose.eye);
                else if (pose.leg == "Inspection 6")
                    look = Quaternion.LookRotation(Point(22.62f,1.38f,-3.75f) - pose.eye);
                else if (pose.leg == "Inspection 7" || (pose.leg == "Inspection 8" && local.y > -1.65f))
                {
                    var target = Vector3.Lerp(Point(22.62f,1.38f,-3.75f), Point(24.38f,1.38f,-4.43f),
                        Mathf.InverseLerp(22.5f,24.4f,local.x));
                    look = Quaternion.LookRotation(target - pose.eye);
                }
                else if (index >= poses.Count)
                    look = Quaternion.LookRotation(Point(37.7f,-4.3f,-3.75f) - pose.eye);
            }
            else if (section == Section.CisternInterior)
            {
                if (pose.leg == "Cistern exit")
                {
                    if (local.x >= 31.4f && local.x < 36.5f)
                        look = Quaternion.LookRotation(Point(33.4f,-4.14f,-4.88f) - pose.eye);
                    else if (local.x >= 38f && local.x < 46.4f)
                        look = Quaternion.LookRotation(Point(45f,-1.55f,-4.56f) - pose.eye);
                }
            }
            else if (section == Section.Overlook)
            {
                if (pose.leg is "Overlook 2" or "Overlook 3")
                    look = Quaternion.LookRotation(Point(23.55f,1.38f,-3.45f) - pose.eye);
                else if (pose.leg == "Overlook vista")
                {
                    float pan = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,2.45f,(index-overlookPause)/(float)Rate));
                    look = Quaternion.LookRotation(Vector3.Lerp(Point(23.55f,1.38f,-3.45f),
                        Point(3.93f,8.30f,5.15f),pan) - pose.eye);
                }
                else if (pose.leg == "Nave corner")
                    look = Quaternion.LookRotation(Point(72.82f,20.23f,15.2f) - pose.eye);
            }
            else if (section == Section.Nave)
            {
                if (pose.leg == "Nave corner" && local.y < 18f)
                    look = Quaternion.LookRotation(Point(72.82f,20.23f,15.2f) - pose.eye);
            }
            else if (section == Section.NorthTower)
            {
                if (pose.leg == "North east" && local.x < 56f && local.x > 43f)
                    look = Quaternion.LookRotation(Point(local.x - 7f, 10.8f, 7.35f) - pose.eye);
                else if (pose.leg == "Middle west" && local.x < 6f && local.x > 0)
                    look = Quaternion.LookRotation(Point(-7.5f, 38.1f, 15.3f) - pose.eye);
                else if (pose.leg == "Roof east" && local.x > 2f)
                    look = Quaternion.LookRotation(Point(9.6f, 47.7f, 18.3f) - pose.eye);
                else if (pose.leg == "Exit threshold" || index >= poses.Count)
                    look = Quaternion.LookRotation(Point(6f, 82.18f, 11.7f) - pose.eye);
            }
            else if (pose.leg == "Aqueduct turn" && local.y > 2f)
                look = Quaternion.LookRotation(Point(56.5f, 12.6f, 7.32f) - pose.eye);
            else if (pose.leg == "Aqueduct east" && local.x < 64f)
                look = Quaternion.LookRotation(Point(local.x + 5f, 12.5f, 7.32f) - pose.eye);
            else if ((pose.leg == "Aqueduct east" && local.x > 73.5f) ||
                     (pose.leg == "Nave corner" && local.y < 17.4f))
                look = Quaternion.LookRotation(Point(72.82f, 20.23f, 16.13f) - pose.eye);
            else if (index >= poses.Count)
                look = Quaternion.LookRotation(Point(74f, 19.5f, 14.3f) - pose.eye);
            return Quaternion.RotateTowards(glance, look, 100f / Rate);
        }

        void WriteTrack(string track, Quaternion rotation)
        {
            camera.transform.rotation = rotation;
            foreach (var mirror in mirrors)
                if (mirror.ShouldRender(camera))
                    mirror.RenderFor(camera, Mathf.RoundToInt(Width * mirror.ResolutionScale),
                        Mathf.RoundToInt(Height * mirror.ResolutionScale));
            var previous = RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                File.WriteAllBytes(Path.Combine(directory, track, index.ToString("D5") + ".jpg"), image.EncodeToJPG(92));
            }
            finally { RenderTexture.active = previous; }
        }

        void Close(int code)
        {
            EditorApplication.update -= NextFrame;
            Time.captureFramerate = 0;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
            EditorApplication.Exit(code);
        }
    }
}
