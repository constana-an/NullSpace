from pathlib import Path
p=Path('Assets/_Project/Scripts/Rendering/SnowInnWaterPresenter.cs');s=p.read_text()
if 'ApplyPondLook' in s:raise SystemExit(0)
s=s.replace('using UnityEngine;','using UnityEngine;\nusing UnityEngine.Rendering;')
s=s.replace('        static readonly int InletId = Shader.PropertyToID("_Inlet");','''        static readonly int InletId = Shader.PropertyToID("_Inlet");
        static readonly int ShallowId = Shader.PropertyToID("_ShallowColor");
        static readonly int DeepId = Shader.PropertyToID("_DeepColor");
        static readonly int AbsorbId = Shader.PropertyToID("_Absorb");
        static readonly int SkyId = Shader.PropertyToID("_FallbackSky");
        static readonly int CalmReflectId = Shader.PropertyToID("_CalmReflect");
        static readonly int ReflectMinId = Shader.PropertyToID("_ReflectMin");
        static readonly int ReflectTintId = Shader.PropertyToID("_ReflectTint");
        static readonly int FrostId = Shader.PropertyToID("_FrostColor");
        static readonly int FrostWidthId = Shader.PropertyToID("_FrostWidth");
        static readonly int RippleScaleId = Shader.PropertyToID("_RippleScale");
        const float PondSharpResolution = 0.90f;
#if UNITY_EDITOR
        static bool CaptureMode => !Application.isPlaying &&
            System.Environment.GetEnvironmentVariable("NULLSPACE_C6_E3_CAPTURE") == "1";
#endif''')
s=s.replace('            public Vector4 Inlet;','''            public Vector4 Inlet;
            public bool IsPond;
            public Transform Vapour;
#if UNITY_EDITOR
            public Transform CaptureIce;
#endif''')
s=s.replace('        WaterSystem m_System;','''        WaterSystem m_System;
        Material m_VapourMaterial;
        Texture2D m_VapourTexture;
        Mesh m_VapourMesh;
#if UNITY_EDITOR
        Material m_CaptureIceMaterial;
#endif''')
s=s.replace('                parts.Pane = parts.Root.Find(p + "_Mirror");','''                var room = parts.Root.GetComponentInParent<RoomShell>();
                parts.IsPond = room != null && room.RoomId == "Room_POND";
                parts.Pane = parts.Root.Find(p + "_Mirror");''')
s=s.replace('            bool wet = level > 0.005f;','''            bool wet = level > 0.005f;
            bool frozen = p.IsPond && m_System != null && m_System.IsFrozen(poolId);
            string act = p.IsPond ? PondAct() : null;
#if UNITY_EDITOR
            if (p.IsPond && CaptureMode)
            {
                if (wet && System.Environment.GetEnvironmentVariable("NULLSPACE_C6_E3_RIPPLES") == "1")
                {
                    rippling = true;
                    calm = false;
                }
                bool previewFrozen = wet && act == SnowInnActLook.Night && poolId == "Pool_B";
                SyncCaptureIce(p, previewFrozen, level);
                frozen |= previewFrozen;
            }
#endif
            if (frozen) calm = false;''')
s=s.replace('            if (!wet) return;\n            p.Pane.localPosition', '''            if (p.IsPond && p.Vapour != null && (!wet || frozen || act != SnowInnActLook.Dawn))
                p.Vapour.gameObject.SetActive(false);
            if (!wet) return;
            p.Pane.localPosition''')
s=s.replace('                else if (p.Disturb < 0.55f && p.Mirror.ResolutionScale < SharpResolution) p.Mirror.ResolutionScale = SharpResolution;', '''                else if (p.Disturb < 0.55f)
                {
                    float sharp = p.IsPond ? PondSharpResolution : SharpResolution;
                    if (p.Mirror.ResolutionScale < sharp) p.Mirror.ResolutionScale = sharp;
                }''')
s=s.replace('            p.Block.SetVector(InletId, p.Inlet);\n            p.Renderer.SetPropertyBlock(p.Block);', '''            p.Block.SetVector(InletId, p.Inlet);
            if (p.IsPond)
            {
                // The existing ice slab already has the correct level, silhouette and gameplay collider.
                // Do not draw liquid a millimetre above it or let the mirror render through the ice.
                p.Renderer.enabled = !frozen;
                if (p.Mirror != null) p.Mirror.enabled = !frozen;
                ApplyPondLook(p.Block, act);
                if (!frozen && act == SnowInnActLook.Dawn)
                    SyncVapour(p, level);
            }
            p.Renderer.SetPropertyBlock(p.Block);''')
gate='        public void SetInlet(string inletId, bool open, float level)'
s=s.replace(gate,'''        static string PondAct()
        {
            SnowInnActLook look = SnowInnActLook.Active;
#if UNITY_EDITOR
            if (!Application.isPlaying && look == null)
                look = FindAnyObjectByType<SnowInnActLook>();
#endif
            return look != null && !string.IsNullOrEmpty(look.AppliedAct) ? look.AppliedAct : ActDirector.CurrentActId;
        }

        // Palette, optical depth and mirror quality only. Neither this profile nor the mist participates in discovery.
        static void ApplyPondLook(MaterialPropertyBlock block, string act)
        {
            bool n = act == SnowInnActLook.Night, d = act == SnowInnActLook.Dawn;
            block.SetColor(ShallowId, n ? new Color(.21f, .44f, .51f) : d ? new Color(.49f, .66f, .67f) : new Color(.42f, .60f, .59f));
            block.SetColor(DeepId, n ? new Color(.043f, .126f, .166f) : d ? new Color(.14f, .28f, .32f) : new Color(.12f, .25f, .26f));
            block.SetColor(SkyId, n ? new Color(.10f, .15f, .22f) : d ? new Color(.47f, .55f, .59f) : new Color(.39f, .27f, .22f));
            block.SetColor(ReflectTintId, n ? new Color(.74f, .92f, .98f) : d ? new Color(.91f, .97f, .99f) : new Color(1f, .89f, .78f));
            block.SetColor(FrostId, d ? new Color(.89f, .94f, .96f) : new Color(.75f, .83f, .87f));
            block.SetFloat(AbsorbId, n ? 1.65f : d ? 1.26f : 1.42f);
            block.SetFloat(CalmReflectId, .87f);
            block.SetFloat(ReflectMinId, n ? .34f : .32f);
            block.SetFloat(FrostWidthId, d ? .026f : .020f);
            block.SetFloat(RippleScaleId, .071f);
        }

        void SyncVapour(PoolParts p, float level)
        {
            if (p.Vapour == null)
            {
                if (m_VapourMaterial == null && !MakeVapourAssets()) return;
                var go = new GameObject("PondDawnVapour");
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(p.Root, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = m_VapourMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = m_VapourMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                p.Vapour = go.transform;
            }
            p.Vapour.localPosition = Vector3.up * (level + .02f);
            // Thin wisps next to the short banks only; the west reflection sightline stays empty.
            p.Vapour.localScale = new Vector3(p.Pane.localScale.x, 1f, p.Pane.localScale.z);
            p.Vapour.gameObject.SetActive(true);
        }

        bool MakeVapourAssets()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return false;
            m_VapourTexture = new Texture2D(64, 16, TextureFormat.RGBA32, false, true)
                { name = "Pond mist attenuation", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[64 * 16];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f, v = y / 15f;
                    float shape = Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v);
                    float flow = .55f + .24f * Mathf.Sin(u * 31f + v * 3f) + .17f * Mathf.Sin(u * 51f - v * 5f);
                    pixels[y * 64 + x] = new Color32(217, 233, 233, (byte)Mathf.RoundToInt(32f * shape * flow));
                }
            m_VapourTexture.SetPixels32(pixels);
            m_VapourTexture.Apply(false, true);
            m_VapourMaterial = new Material(shader) { name = "Pond dawn vapour", hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent + 10 };
            m_VapourMaterial.SetTexture("_BaseMap", m_VapourTexture);
            m_VapourMaterial.SetColor("_BaseColor", Color.white);
            m_VapourMaterial.SetFloat("_Surface", 1f);
            m_VapourMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m_VapourMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m_VapourMaterial.SetFloat("_ZWrite", 0f);
            m_VapourMaterial.SetFloat("_Cull", (float)CullMode.Off);
            m_VapourMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m_VapourMaterial.SetOverrideTag("RenderType", "Transparent");
            m_VapourMesh = new Mesh { name = "Pond edge-only wisps", hideFlags = HideFlags.DontSave };
            m_VapourMesh.vertices = new[]
            {
                new Vector3(-.43f,.025f,.38f), new Vector3(.40f,.025f,.38f), new Vector3(-.43f,.18f,.425f), new Vector3(.40f,.18f,.425f),
                new Vector3(-.30f,.015f,-.40f), new Vector3(.45f,.015f,-.40f), new Vector3(-.30f,.13f,-.445f), new Vector3(.45f,.13f,-.445f),
            };
            m_VapourMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one, Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            m_VapourMesh.triangles = new[] { 0, 1, 2, 1, 3, 2, 4, 5, 6, 5, 7, 6 };
            m_VapourMesh.RecalculateBounds();
            return true;
        }

#if UNITY_EDITOR
        // ArtCapture takes fixed-camera edit-mode images and doesn't run WaterSystem. This preview has no collider.
        void SyncCaptureIce(PoolParts p, bool show, float level)
        {
            if (show && p.CaptureIce == null)
            {
                var go = new GameObject("PondIceCaptureOnly") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(p.Root, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = p.Pane.GetComponent<MeshFilter>().sharedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (m_CaptureIceMaterial == null)
                {
                    m_CaptureIceMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };
                    m_CaptureIceMaterial.SetColor("_BaseColor", new Color(.71f, .83f, .90f));
                    m_CaptureIceMaterial.SetFloat("_Smoothness", .4f);
                }
                mr.sharedMaterial = m_CaptureIceMaterial;
                p.CaptureIce = go.transform;
            }
            if (p.CaptureIce == null) return;
            if (show)
            {
                p.CaptureIce.localScale = new Vector3(p.Pane.localScale.x, .065f, p.Pane.localScale.z);
                p.CaptureIce.localPosition = Vector3.up * (level - .03f);
            }
            p.CaptureIce.gameObject.SetActive(show);
        }
#endif

        void OnDestroy()
        {
            Release(m_VapourMaterial);
            Release(m_VapourMesh);
            Release(m_VapourTexture);
#if UNITY_EDITOR
            Release(m_CaptureIceMaterial);
#endif
        }

        static void Release(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

''' + gate)
p.write_text(s)
