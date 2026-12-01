using System;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Props;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Interactive classroom micro-puzzle prop for <see cref="SchoolCampusStarRules.StarKind.StepInteract"/> stars
    /// (<c>101</c> desk prism, <c>N301</c> biology microscope, <c>501</c> after-school wall clock). Notice we preserve
    /// player-earned stars across zone resets (like Ch5 Night Stars) and only reset on full level Restart.
    /// </summary>
    public sealed class SchoolCampusStarInteractable : SchoolProp
    {
        static readonly Color RestColor = new Color(0.45f, 0.42f, 0.36f, 1f);
        static readonly Color StepColor = new Color(0.95f, 0.68f, 0.25f, 1f);
        static readonly Color SolvedColor = new Color(1.65f, 1.38f, 0.72f, 1f);

        string m_StarId;
        int m_TargetSteps = 2;
        int m_Step;
        bool m_Solved;
        Transform m_Rotor;
        MeshRenderer m_Indicator;
        Material m_BaseMat, m_GlowMat;
        MaterialPropertyBlock m_Block;
        AudioSource m_Audio;
        Action<string> m_OnSolved;
        HUDController m_Hud;

        public string StarId => m_StarId;
        public int Step => m_Step;
        public int TargetSteps => m_TargetSteps;
        public bool IsSolved => m_Solved;

        public override string Verb => UiText.Get(m_Solved
            ? "school.star.verb.done"
            : $"school.star.verb.{m_StarId}");

        public void Configure(string starId, string roomId, int targetSteps, Action<string> onSolved)
        {
            m_StarId = starId;
            RoomId = roomId;
            m_TargetSteps = Mathf.Max(1, targetSteps);
            m_OnSolved = onSolved;
            BuildVisuals();
        }

        void BuildVisuals()
        {
            m_BaseMat = SchoolRuntimeMesh.CreateUnlitMaterial(new Color(0.20f, 0.19f, 0.17f, 1f));
            m_GlowMat = SchoolRuntimeMesh.CreateUnlitMaterial(RestColor);
            SchoolRuntimeMesh.AddBox(transform, "Pedestal", new Vector3(0f, -0.05f, 0f),
                new Vector3(0.24f, 0.06f, 0.24f), m_BaseMat);

            var rotorGo = new GameObject("Rotor");
            rotorGo.transform.SetParent(transform, false);
            m_Rotor = rotorGo.transform;
            SchoolRuntimeMesh.AddBox(m_Rotor, "Arm", new Vector3(0f, 0.04f, 0.04f),
                new Vector3(0.09f, 0.12f, 0.20f), m_BaseMat);
            m_Indicator = SchoolRuntimeMesh.AddBox(m_Rotor, "PrismGlow", new Vector3(0f, 0.08f, 0.09f),
                new Vector3(0.08f, 0.08f, 0.08f), m_GlowMat);
            ApplyStepVisual();
        }

        protected override void Start()
        {
            base.Start();
            m_Hud = FindAnyObjectByType<HUDController>();
            m_Audio = PropAudio.Source(gameObject, 0.65f, 14f);
        }

        protected override void OnDestroy()
        {
            if (m_BaseMat != null) Destroy(m_BaseMat);
            if (m_GlowMat != null) Destroy(m_GlowMat);
            base.OnDestroy();
        }

        public override void Interact()
        {
            if (m_Solved) return;
            m_Step++;
            ApplyStepVisual();
            if (m_Step >= m_TargetSteps)
            {
                m_Solved = true;
                ApplyStepVisual();
                m_OnSolved?.Invoke(m_StarId);
            }
            else
            {
                PropAudio.OneShot(m_Audio, PropAudio.TapTurn, 0.7f, 0.92f + m_Step * 0.08f);
                int cur = m_Step, max = m_TargetSteps;
                m_Hud?.ShowInfoToast(() => UiText.Get("school.star.adjust", cur, max), 1.8f);
            }
        }

        void ApplyStepVisual()
        {
            if (m_Rotor != null)
            {
                float frac = Mathf.Clamp01((float)m_Step / m_TargetSteps);
                m_Rotor.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-75f, 0f, frac), 0f);
            }
            if (m_Indicator != null)
            {
                Color c = m_Solved ? SolvedColor : m_Step > 0 ? StepColor : RestColor;
                SchoolRuntimeMesh.SetColor(m_Indicator, c, ref m_Block);
            }
        }

        public void ForceSolveVisual()
        {
            m_Step = m_TargetSteps;
            m_Solved = true;
            ApplyStepVisual();
        }

        public override void ResetProp()
        {
            // Keep solved stars across ZoneReset (matching C5 Night Stars); full reset calls FullResetStar().
            if (!m_Solved)
            {
                m_Step = 0;
                ApplyStepVisual();
            }
        }

        public void FullResetStar()
        {
            m_Step = 0;
            m_Solved = false;
            ApplyStepVisual();
        }
    }
}
