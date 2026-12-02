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
    /// (<c>101</c> desk prism casting a real ray-traced desk/room beam toward <c>Shelf_101</c>, <c>N301</c> biology
    /// microscope focus, <c>501</c> after-school wall clock). Persists across zone resets and post-game checkpoint loads.
    /// </summary>
    public sealed class SchoolCampusStarInteractable : SchoolProp
    {
        static readonly Color RestColor = new Color(0.45f, 0.42f, 0.36f, 1f);
        static readonly Color StepColor = new Color(0.95f, 0.68f, 0.25f, 1f);
        static readonly Color SolvedColor = new Color(1.65f, 1.38f, 0.72f, 1f);
        static readonly Color BeamColor = new Color(1.50f, 1.24f, 0.56f, 1f);

        string m_StarId;
        int m_TargetSteps = 2;
        int m_Step;
        bool m_Solved;
        bool m_HasBeam;
        Vector3 m_TargetLocal;
        Transform m_Rotor;
        MeshRenderer m_Indicator, m_BeamRay, m_BeamSpot;
        Material m_BaseMat, m_GlowMat, m_BeamMat;
        MaterialPropertyBlock m_Block;
        Collider m_SelfCollider;
        AudioSource m_Audio;
        Action<string> m_OnSolved;
        HUDController m_Hud;

        public string StarId => m_StarId;
        public int Step => m_Step;
        public int TargetSteps => m_TargetSteps;
        public bool IsSolved => m_Solved;
        public float LastBeamLength { get; private set; }

        public override string Verb => UiText.Get(m_Solved
            ? "school.star.verb.done"
            : $"school.star.verb.{m_StarId}");

        public void Configure(string starId, string roomId, int targetSteps, Action<string> onSolved,
            Vector3? beamTargetLocal = null)
        {
            m_StarId = starId;
            RoomId = roomId;
            m_TargetSteps = Mathf.Max(1, targetSteps);
            m_OnSolved = onSolved;
            m_HasBeam = beamTargetLocal.HasValue;
            m_TargetLocal = beamTargetLocal ?? Vector3.zero;
            m_SelfCollider = GetComponent<Collider>();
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

            if (m_HasBeam)
            {
                m_BeamMat = SchoolRuntimeMesh.CreateUnlitMaterial(BeamColor);
                m_BeamRay = SchoolRuntimeMesh.AddBox(transform, "OpticalBeamRay", Vector3.zero, Vector3.one * 0.02f, m_BeamMat);
                m_BeamSpot = SchoolRuntimeMesh.AddBox(transform, "OpticalBeamSpot", Vector3.zero,
                    new Vector3(0.14f, 0.14f, 0.025f), m_BeamMat);
            }
            ApplyStepVisual();
        }

        protected override void Start()
        {
            base.Start();
            m_Hud = FindAnyObjectByType<HUDController>();
            m_Audio = PropAudio.Source(gameObject, 0.65f, 14f);
            ApplyStepVisual();
        }

        protected override void OnDestroy()
        {
            if (m_BaseMat != null) Destroy(m_BaseMat);
            if (m_GlowMat != null) Destroy(m_GlowMat);
            if (m_BeamMat != null) Destroy(m_BeamMat);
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
            float frac = Mathf.Clamp01((float)m_Step / m_TargetSteps);
            if (m_Rotor != null)
            {
                if (m_HasBeam)
                {
                    Vector3 toTarget = (m_TargetLocal - transform.localPosition);
                    Vector3 aimLocal = Quaternion.Euler(0f, Mathf.Lerp(-54f, 0f, frac), 0f) * toTarget.normalized;
                    m_Rotor.localRotation = Quaternion.LookRotation(aimLocal, Vector3.up);
                }
                else
                {
                    m_Rotor.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-75f, 0f, frac), 0f);
                }
            }
            if (m_HasBeam) UpdateOpticalBeam(frac);
            if (m_Indicator != null)
            {
                Color c = m_Solved ? SolvedColor : m_Step > 0 ? StepColor : RestColor;
                SchoolRuntimeMesh.SetColor(m_Indicator, c, ref m_Block);
            }
        }

        void UpdateOpticalBeam(float frac)
        {
            if (m_BeamRay == null || m_BeamSpot == null) return;
            Vector3 toTargetLocal = m_TargetLocal - transform.localPosition;
            float targetDist = toTargetLocal.magnitude;
            Vector3 dirLocal = Quaternion.Euler(0f, Mathf.Lerp(-54f, 0f, frac), 0f) * toTargetLocal.normalized;
            Vector3 originLocal = new Vector3(0f, 0.08f, 0f);
            float dist = targetDist;
            Vector3 hitNormalLocal = -dirLocal;

            Transform parent = transform.parent != null ? transform.parent : transform;
            Vector3 originWorld = transform.TransformPoint(originLocal);
            Vector3 dirWorld = parent.TransformDirection(dirLocal).normalized;
            if (frac < 0.999f)
            {
                RaycastHit[] hits = Physics.RaycastAll(originWorld, dirWorld, 12f, ~0, QueryTriggerInteraction.Ignore);
                float best = 9.5f;
                foreach (RaycastHit h in hits)
                {
                    if (h.collider == null || h.collider == m_SelfCollider || h.distance < 0.15f) continue;
                    if (h.distance < best)
                    {
                        best = h.distance;
                        hitNormalLocal = parent.InverseTransformDirection(h.normal);
                    }
                }
                dist = best;
            }
            LastBeamLength = dist;
            m_BeamRay.transform.localPosition = originLocal + dirLocal * (dist * 0.5f);
            m_BeamRay.transform.localRotation = Quaternion.LookRotation(dirLocal, Vector3.up);
            m_BeamRay.transform.localScale = new Vector3(0.026f, 0.026f, dist);

            m_BeamSpot.transform.localPosition = originLocal + dirLocal * Mathf.Max(0.1f, dist - 0.02f);
            m_BeamSpot.transform.localRotation = Quaternion.LookRotation(
                hitNormalLocal.sqrMagnitude > 1e-4f ? hitNormalLocal : -dirLocal, Vector3.up);
            Color spotCol = frac >= 0.999f ? SolvedColor : StepColor;
            SchoolRuntimeMesh.SetColor(m_BeamSpot, spotCol, ref m_Block);
            SchoolRuntimeMesh.SetColor(m_BeamRay, spotCol * 0.85f, ref m_Block);
        }

        public void ForceSolveVisual()
        {
            m_Step = m_TargetSteps;
            m_Solved = true;
            ApplyStepVisual();
        }

        public override void ResetProp()
        {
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
