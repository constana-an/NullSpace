        // Study-only. Change just the hall's two cedar-rail frost strips, never the ice.
        MeshRenderer m_V24Rail;
        Material m_V24Original, m_V24Frost;
        int m_V24Slot;

        void BeginV24()
        {
            if (gameObject.scene.name != "Level_C6_SnowInn") return;
            string[] args = System.Environment.GetCommandLineArgs();
            bool interior = System.Array.IndexOf(args, "-v24Study") >= 0;
            bool ice = System.Array.IndexOf(args, "-v24Ice") >= 0;
            Shader.SetGlobalFloat("_V24Sill", interior ? 1f : 0f);
            Debug.Log($"[V24] interior={interior} ice={ice}");
            if (!ice) return;
            Shader shader = Resources.Load<Shader>("V24Frost");
            if (!shader || !shader.isSupported) { Debug.LogError("[V24] frost shader unavailable"); return; }
            foreach (var rail in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rail.gameObject.scene != gameObject.scene || rail.name != "ArtPart_MechRail_IceF_HALL_1") continue;
                var materials = rail.sharedMaterials;
                for (int i = 0; i < materials.Length; ++i)
                {
                    var original = materials[i];
                    if (!original || !original.name.EndsWith("_RailFrost", System.StringComparison.Ordinal)) continue;
                    m_V24Rail = rail;
                    m_V24Slot = i;
                    m_V24Original = original;
                    m_V24Frost = new Material(shader);
                    m_V24Frost.SetColor("_BaseColor", original.GetColor("_BaseColor"));
                    m_V24Frost.SetFloat("_Smoothness", original.GetFloat("_Smoothness"));
                    materials[i] = m_V24Frost;
                    rail.sharedMaterials = materials;
                    Debug.Log($"[V24] frost={rail.name} slot={i} shader={shader.name}");
                    return;
                }
            }
            Debug.LogError("[V24] frost renderer missing");
        }

        void EndV24()
        {
            if (Active == this) { Shader.SetGlobalFloat("_V24Sill", 0f); Shader.SetGlobalFloat("_V24Guest", 0f); }
            if (!m_V24Frost) return;
            if (m_V24Rail)
            {
                var materials = m_V24Rail.sharedMaterials;
                if (m_V24Slot < materials.Length && materials[m_V24Slot] == m_V24Frost)
                {
                    materials[m_V24Slot] = m_V24Original;
                    m_V24Rail.sharedMaterials = materials;
                }
            }
            Destroy(m_V24Frost);
        }
