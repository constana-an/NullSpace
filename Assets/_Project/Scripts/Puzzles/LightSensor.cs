using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Shell-attached, centre-ray sensor. Only LightBeamSystem supplies samples.</summary>
    public class LightSensor : MonoBehaviour, IPowerSource
    {
        [SerializeField] RoomShell room;
        [SerializeField] string id;
        [SerializeField] Vector3 localCenter, localNormal;
        [SerializeField] List<string> powers = new List<string>();
        [SerializeField] Material unlit, lit;
        /// <summary>Ch7 stage machinery §3.1.4: "" = any light; "amber" / "moonblue" = only a follow spot with that gel.</summary>
        [SerializeField] string requiredColor = "";
        public string RequiredColor => requiredColor ?? "";
        public void SetRequiredColor(string colour) => requiredColor = colour ?? "";
        float m_Timer;
        Renderer m_Surface;

        public string Id => id;
        public IReadOnlyList<string> Powers => powers;
        public bool IsActive { get; private set; }
        public RoomShell Room => room;
        public Vector3 WorldNormal => room.transform.TransformDirection(localNormal);
        // Just above the structural face, so the disc wins the floor/wall hit without a collider.
        public Vector3 WorldCenter => room.transform.TransformPoint(localCenter) + WorldNormal * 0.008f;
        public event Action<IPowerSource, bool> ActiveChanged;
        /// <summary>
        /// The last change came from an immediate sample (level start, Reset, zone reset, checkpoint load, Ch5 time
        /// switch) rather than from play (Ch5 night §10 A: those never light a sensor star).
        /// </summary>
        public bool LastChangeImmediate { get; private set; }

        public void Configure(RoomShell shell, RoomSensor data, Material off, Material on)
        {
            room = shell; id = data.Id; localCenter = data.LocalCenter; localNormal = data.LocalNormal;
            powers = new List<string>(data.Powers);
            unlit = off; lit = on;
            RefreshSurface();
        }

        void Awake() => RefreshSurface();

        public void Sample(bool raw, float dt, bool immediate = false)
        {
            var next = PressurePlateMath.Debounced(IsActive, raw, m_Timer, dt);
            m_Timer = immediate ? 0f : next.timer;
            bool state = immediate ? raw : next.state;
            if (state == IsActive) return;
            IsActive = state;
            LastChangeImmediate = immediate;
            RefreshSurface();
            ActiveChanged?.Invoke(this, state);
        }

        void RefreshSurface()
        {
            if (m_Surface == null) m_Surface = GetComponent<Renderer>();
            if (m_Surface != null && (IsActive ? lit : unlit) != null)
                m_Surface.sharedMaterial = IsActive ? lit : unlit;
        }
    }
}
