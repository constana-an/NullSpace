using NullSpace.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Playtests
{
    /// <summary>
    /// Playtest fixes for the Paradox Sanctuary (2026-12-20), added at run time so the tracked scene is untouched:
    /// the service stair's iron balustrade had no collision and two landings had no rail at all; the fall-out box was drawn
    /// round the main route, so the walkable vault counted as "out of the level"; the canyon floor was a dead end.
    /// </summary>
    public sealed class SanctuaryGuards : MonoBehaviour
    {
        public const string Balustrade = "SM_PS_V2_Service_Iron_Balustrade_And_Lamps";
        const string Cliffs = "SM_PS_Layered_Canyon_Cliffs";
        const float RailHeight = .95f;

        /// <summary>The whole building, the vault (x to -94.1, y to 22.9) included.</summary>
        public static Bounds Area
        {
            get
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(-96f, -8.5f, -56f), new Vector3(11.5f, 26f, 34.5f));
                return b;
            }
        }

        PlayerMotor m_Player;
        PlayerRespawn m_Respawn;
        float m_OnCliffs;

        public static SanctuaryGuards Install(Scene scene, PlayerMotor player)
        {
            var root = new GameObject("Sanctuary guards");
            SceneManager.MoveGameObjectToScene(root, scene);
            var guards = root.AddComponent<SanctuaryGuards>();
            guards.m_Player = player;
            guards.m_Respawn = player.GetComponent<PlayerRespawn>();
            guards.m_Respawn.SetLevelArea(Area, 3f);
            guards.BuildServiceStair();
            return guards;
        }

        void BuildServiceStair()
        {
            Material bronze = null, iron = null;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name == Balustrade && r.sharedMaterials.Length > 1) { bronze = r.sharedMaterials[0]; iron = r.sharedMaterials[1]; }
            // The three modelled rails: collision only. Points are at tread height.
            Guard("First flight rail", new Vector3(-54.76f, -4.5f, 9.28f), new Vector3(-54.76f, -.62f, 3.05f));
            Guard("Second flight rail", new Vector3(-55.09f, -.52f, 3.03f), new Vector3(-55.09f, 3.35f, 9.25f));
            Guard("Last flight rail", new Vector3(-57.5f, 3.5f, 9.27f), new Vector3(-57.5f, 7.37f, 2.53f));
            // Open edges with a 4 m drop and no rail in the model.
            Rail("First landing west", new Vector3(-57.02f, -.5f, .8f), new Vector3(-57.02f, -.5f, 2.95f), bronze, iron);
            Rail("Second flight west", new Vector3(-57.02f, -.5f, 3f), new Vector3(-57.02f, 3.4f, 9.25f), bronze, iron);
            Rail("Second landing east", new Vector3(-55.04f, 3.5f, 9.35f), new Vector3(-55.04f, 3.5f, 11.2f), bronze, iron);
            Rail("Stair head north", new Vector3(-57.4f, 7.5f, 2.3f), new Vector3(-56.15f, 7.5f, 2.3f), bronze, iron);
        }

        GameObject Guard(string name, Vector3 a, Vector3 b)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation((a + b) * .5f + Vector3.up * (RailHeight * .5f), Quaternion.LookRotation(b - a, Vector3.up));
            float slope = Vector3.Angle(b - a, Vector3.ProjectOnPlane(b - a, Vector3.up));
            go.AddComponent<BoxCollider>().size = new Vector3(.08f, RailHeight * Mathf.Cos(slope * Mathf.Deg2Rad), (b - a).magnitude);
            return go;
        }

        void Rail(string name, Vector3 a, Vector3 b, Material bronze, Material iron)
        {
            Transform root = Guard(name, a, b).transform;
            Bar(root, a + Vector3.up * .92f, b + Vector3.up * .92f, .08f, bronze);
            Bar(root, a + Vector3.up * .45f, b + Vector3.up * .45f, .05f, iron);
            int posts = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 1.3f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 foot = Vector3.Lerp(a, b, Mathf.Lerp(.02f, .98f, i / (float)posts));
                Bar(root, foot + Vector3.down * .12f, foot + Vector3.up * .9f, .055f, iron);
            }
        }

        static void Bar(Transform parent, Vector3 a, Vector3 b, float width, Material m)
        {
            var go = new GameObject("Bar", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation((a + b) * .5f,
                Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > .9f ? Vector3.forward : Vector3.up));
            go.transform.localScale = new Vector3(width, width, (b - a).magnitude);
            go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (m) go.GetComponent<MeshRenderer>().sharedMaterial = m;
        }

        void Update()
        {
            if (!m_Player) return;
            bool stranded = m_Player.IsGrounded && m_Player.GroundCollider && m_Player.GroundCollider.name == Cliffs;
            m_OnCliffs = stranded ? m_OnCliffs + Time.deltaTime : 0f;
            if (m_OnCliffs < 1f) return;
            m_OnCliffs = 0f;
            Debug.Log($"[SanctGuards] back from the canyon feet={m_Player.FeetPosition:F2}");
            m_Respawn.Respawn();
        }
    }
}
