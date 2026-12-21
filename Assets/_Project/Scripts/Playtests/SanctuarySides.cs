using System;
using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace NullSpace.Playtests
{
    /// <summary>
    /// C7_Sanctuary_Sides_Plan_v0.1: the Paradox Sanctuary's optional eggs, built at run time (greybox, R1) so the tracked
    /// campaign scene is untouched. Installed by <see cref="ParadoxStreetArrival"/> in the campaign scene only; never in
    /// the first-play build; <c>-noSanctuarySides</c> turns it off. Eggs go straight into <see cref="GameProgress"/>
    /// (the sanctuary is not a room-graph level, so <c>SideQuestDirector</c> does not apply).
    /// <list type="bullet">
    /// <item>A gauge: the cistern staff (1–9) continues as a staff in the aqueduct channel (10–13).</item>
    /// <item>B curtain: a court handwheel turns the headgate wheel; four quarter turns stop the cascade and lift the gate
    /// of the niche behind it (a stage painting).</item>
    /// <item>C window 13: on the opera facade, one lamp per opera side quest done.</item>
    /// <item>D moon: fragments at different depths read as the 「月」 crescent from one spot of the north arcade.</item>
    /// <item>E valve 114: a plate on the runoff valve at the end of the inspection detour.</item>
    /// <item>F borrowed view: a round window on the overlook frames a far pavilion (chapter 8).</item>
    /// <item>G vault walk: gravity follows the sideways vault: up the curved wall, across the ceiling, down the old floor.</item>
    /// </list>
    /// </summary>
    public sealed class SanctuarySides : MonoBehaviour
    {
        public const string OffArgument = "-noSanctuarySides";
        public const string Gauge = "c7.sanct.gauge", Curtain = "c7.sanct.curtain", Moon = "c7.sanct.moon",
            Valve = "c7.sanct.valve", Borrow = "c7.sanct.borrow", OldFloor = "c7.sanct.oldfloor";
        public static readonly string[] EggIds = { Gauge, Curtain, Moon, Valve, Borrow, OldFloor };

        /// <summary>Window 13: three opera side quests that record themselves as seen (chandelier ride, vanity mask, fly
        /// lines), then up to three of the box 13 line, whose eggs are <c>c7.side.*</c> (branch c7-sides). The cube's
        /// playbills have nothing to finish; the 「13」 page is found in the same room.</summary>
        public const int WindowLamps = 6;
        const string OperaEggPrefix = "c7.side.", SandboxEggPrefix = "c7.side.sand";

        public static int OperaSidesDone()
        {
            var p = GameProgress.Current;
            int done = 0;
            if (p.HasSeen(OperaChandelierControl.RiddenKey)) done++;
            if (p.HasSeen("c7.opera.dressing.mask")) done++;
            if (p.HasSeen("c7.opera.flyline.Left.2") && p.HasSeen("c7.opera.flyline.Right.1")) done++;
            int box13 = 0;
            foreach (string id in p.Eggs)
                if (id.StartsWith(OperaEggPrefix, StringComparison.Ordinal) && !id.StartsWith(SandboxEggPrefix, StringComparison.Ordinal)) box13++;
            return done + Mathf.Min(box13, 3);
        }

        public static SanctuarySides Active { get; private set; }

        // ---- A: the same gauge staff (cistern north wall → aqueduct channel). ----
        public static readonly Vector3 CisternStaff = new Vector3(-46f, -5.45f, 6.47f);   // foot, in the water by the gallery
        public static readonly Vector3 ChannelStaff = new Vector3(-62f, 6.9f, -10.9f);    // foot, in the channel
        public const float StaffStep = .5f;
        public const float CisternStaffHeight = 3.95f;   // foot -5.45 to 8 cm inside the cistern vault

        // ---- B: handwheel, gate and niche behind the cascade. ----
        public static readonly Vector3 Handwheel = new Vector3(-11.3f, -4.5f, -8.1f);   // post foot, by the basin corner
        public static readonly Vector3 NicheGate = new Vector3(-3.2f, -4.5f, -13.35f);    // gate bottom centre
        public const int CurtainTurns = 4;

        // ---- C: window 13 on the opera facade (faces the sanctuary, -z). ----
        public static readonly Vector3 Window13 = new Vector3(3.02f, 7.95f, 29.66f);

        // ---- D: the crescent seen from one spot of the north arcade. ----
        public static readonly Vector3 MoonEye = new Vector3(-34.3f, 12.15f, -34.03f);
        public static readonly Vector3 MoonLook = new Vector3(-24f, 15.5f, -14f);
        public const float MoonDistance = 11f, MoonRadius = 1.9f;

        // ---- E: plate on the runoff valve. ----
        public static readonly Vector3 ValvePlate = new Vector3(-25.57f, -3.55f, -1.05f);

        // ---- F: round window on the overlook, pavilion in the gorge. ----
        public static readonly Vector3 BorrowSpot = new Vector3(-54.3f, 7.5f, -4.4f);
        public static readonly Vector3 BorrowEye = BorrowSpot + Vector3.up * 1.65f;
        public static readonly Vector3 RoundWindow = BorrowEye + new Vector3(.69f, 0f, .72f) * 1.05f;
        public static readonly Vector3 PavilionAt = BorrowSpot + new Vector3(31f, -4.3f, 32.4f);
        public static readonly Vector3 PavilionCentre = PavilionAt + Vector3.up * 6f;

        // ---- G: the sideways nave's old floor (plane x = -69.46, faces -x). ----
        public const float OldFloorX = -69.46f;
        /// <summary>The egg's trigger: the medallion (centre z -27.86) and the guide line beside it (z -26.7) with a body's
        /// width either side. Playtest 12-21: walking exactly on the line missed a box 6 cm short of it.</summary>
        public static readonly Vector3 MedallionCentre = new Vector3(-69.4f, 14.93f, -27.86f);
        public static readonly Bounds Medallion = new Bounds(new Vector3(-69.4f, 14.93f, -27.4f), new Vector3(1.2f, 2.2f, 3.6f));
        public static readonly Bounds NorthDoor = new Bounds(new Vector3(-69.46f, 12.05f, -34.03f), new Vector3(1f, 3.1f, 2.2f));

        PlayerMotor m_Player;
        PlayerGravity m_Gravity;
        Transform m_Eye;
        Material m_Stone, m_Brass, m_Dark, m_Lit, m_Gilt, m_Paint, m_Red;
        readonly List<Renderer> m_Lamps = new List<Renderer>();
        Transform m_HandwheelSpin, m_GateLeaf;
        Transform m_HeadgateWheel;
        Renderer m_Cascade;
        Material m_CascadeOriginal;
        ParticleSystem m_Spray;
        Light m_NicheLight;
        GameObject m_Mist;
        float m_GateLift, m_HeadgateTarget, m_HeadgateAngle;

        public int CurtainQuarterTurns { get; private set; }
        public bool CurtainOpen => CurtainQuarterTurns >= CurtainTurns;
        public bool OnOldFloor => Vault != null && Vault.Attached && Vector3.Angle(m_Gravity.Up, Vector3.left) < 20f;
        /// <summary>G: gravity that follows the sideways vault all the way round.</summary>
        public SanctuaryVaultWalk Vault { get; private set; }
        public int LitWindowLamps { get; private set; }
        public int FoundThisSession { get; private set; }
        public Interactable HandwheelTarget { get; private set; }

        public static SanctuarySides Install(Scene scene, PlayerMotor player, Transform eye, VisualElement ui)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), OffArgument) >= 0) return null;
            var root = new GameObject("Sanctuary sides (greybox)");
            SceneManager.MoveGameObjectToScene(root, scene);
            var sides = root.AddComponent<SanctuarySides>();
            sides.Build(player, eye);
            sides.BuildPrompt(ui);
            return sides;
        }

        void OnDestroy()
        {
            m_Prompt?.RemoveFromHierarchy();
            if (Active == this) Active = null;
        }

        // The sanctuary has no gameplay HUD; this is the street curtain's prompt strip (SanctuaryCurtain).
        void BuildPrompt(VisualElement ui)
        {
            m_Interaction = m_Player.GetComponentInChildren<InteractionController>();
            m_Input = m_Player.GetComponent<PlayerInputController>();
            if (ui == null) return;
            m_Prompt = new Label { pickingMode = PickingMode.Ignore };
            m_Prompt.style.position = Position.Absolute;
            m_Prompt.style.bottom = Length.Percent(16);
            m_Prompt.style.alignSelf = Align.Center;
            m_Prompt.style.unityTextAlign = TextAnchor.MiddleCenter;
            m_Prompt.style.fontSize = 24;
            m_Prompt.style.color = new Color(1, .89f, .66f);
            m_Prompt.style.backgroundColor = new Color(.065f, .024f, .028f, .84f);
            m_Prompt.style.paddingLeft = m_Prompt.style.paddingRight = 22;
            m_Prompt.style.paddingTop = m_Prompt.style.paddingBottom = 9;
            m_Prompt.style.display = DisplayStyle.None;
            ui.Insert(0, m_Prompt);   // under the pause and summit layers
        }

        void UpdatePrompt()
        {
            if (m_Prompt == null || m_Interaction == null) return;
            m_Interaction.RefreshTarget();   // the HUD does this elsewhere
            bool show = !GamePause.IsPaused && HandwheelTarget.CanInteract && ReferenceEquals(m_Interaction.CurrentTarget, HandwheelTarget);
            PromptText = show ? $"{(m_Input ? m_Input.InteractLabel : "")}    {HandwheelTarget.Verb}" : "";
            m_Prompt.text = PromptText;
            m_Prompt.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        Label m_Prompt;
        InteractionController m_Interaction;
        PlayerInputController m_Input;
        /// <summary>The handwheel prompt while it shows, else empty.</summary>
        public string PromptText { get; private set; } = "";

        void Build(PlayerMotor player, Transform eye)
        {
            Active = this;
            m_Player = player;
            m_Gravity = player.GetComponent<PlayerGravity>();
            m_Eye = eye;
            m_Stone = Mat("Sides stone", new Color(.62f, .6f, .56f));
            m_Brass = Mat("Sides brass", new Color(.72f, .55f, .26f), .55f, .8f);
            m_Dark = Mat("Sides dark", new Color(.09f, .09f, .1f));
            m_Lit = Mat("Sides lamp lit", new Color(1f, .78f, .42f));
            m_Lit.EnableKeyword("_EMISSION");
            // Read from the north arcade, 72 m away, in daylight (agent playtest 12-21 #8: 6 barely showed): 16.
            m_Lit.SetColor("_EmissionColor", new Color(1f, .7f, .35f) * 16f);
            m_Gilt = Mat("Sides gilt", new Color(.9f, .68f, .28f), .3f, .1f);
            m_Red = Mat("Sides flood red", new Color(.7f, .12f, .08f));
            m_Paint = Mat("Sides stage painting", new Color(.48f, .09f, .1f));
            ResolveArtMaterials();
            BuildGauge();
            BuildCurtain();
            BuildWindow13();
            BuildMoon();
            BuildValve();
            BuildBorrowedView();
            BuildOldFloor();
            Vault = SanctuaryVaultWalk.Install(transform, player, m_Stone, m_Gilt, m_Dark, m_ArtIron);   // the guide line is the hint: gilt reads in the dim nave, metal brass did not
            ArtPieces += Vault.ArtPieces;
            Debug.Log($"[SanctSides] art pieces={ArtPieces}/{ArtExpected}");
            Debug.Log($"[SanctSides] installed eggs={string.Join(",", EggIds)} found={CountFound(EggIds)} window={LitWindowLamps}");
        }

        // ================================================================== A
        void BuildGauge()
        {
            var root = Group("A gauge");
            // Cistern: 1–9 between gallery and water, read from the gallery (+z), running up into the vault.
            // The vault is at y -1.58 over the staff: it runs 8 cm into the stone, so 8 and 9 are inside the vault and the
            // aqueduct carries on from 10.
            Staff(root, "Cistern staff", CisternStaff, Vector3.forward, 1, 9, CisternStaffHeight, .11f);
            // Aqueduct: the same staff's top, 10–13, the 13 mark highest (a flood line on the stone).
            Staff(root, "Channel staff", ChannelStaff, Vector3.forward, 10, 13, 4.6f * StaffStep, .17f);
            // Across the stone pier only (x -.5 … .14 in SM_PS_Side_GaugeChannel): wider, it stuck out over the water.
            Box(root, "Channel flood line 13", ChannelStaff + new Vector3(-.18f, 4 * StaffStep + .02f, .03f), new Vector3(.64f, .03f, .02f), m_Red);
            Dress(root.Find("Cistern staff"), "SM_PS_Side_GaugeCistern", "Board", "Tick ");
            Dress(root.Find("Channel staff"), "SM_PS_Side_GaugeChannel", "Board", "Tick ");
        }

        void Staff(Transform root, string name, Vector3 foot, Vector3 facing, int first, int last, float height, float digits)
        {
            var staff = Group(name, root);
            staff.position = foot;
            staff.rotation = Quaternion.LookRotation(facing);   // +z towards the reader
            Box(staff, "Board", new Vector3(0f, height * .5f, 0f), new Vector3(.16f, height, .03f), m_Stone, local: true);
            for (int n = first; n <= last; n++)
            {
                float y = (n - first + 1) * StaffStep;
                if (y > height) break;
                Box(staff, "Tick " + n, new Vector3(-.03f, y, .02f), new Vector3(.1f, .025f, .012f), m_Dark, local: true);
                Label(staff, n.ToString(), new Vector3(-.1f - digits, y, .02f), digits, n == 13 ? new Color(.9f, .25f, .18f) : new Color(.92f, .88f, .76f));
            }
        }

        // ================================================================== B
        void BuildCurtain()
        {
            var root = Group("B curtain");
            // Handwheel on a post at the west terrace, facing the cascade.
            var post = Group("Handwheel", root);
            post.position = Handwheel;
            post.rotation = Quaternion.LookRotation(new Vector3(1f, 0f, -.15f));
            Box(post, "Post", new Vector3(0f, .5f, 0f), new Vector3(.18f, 1f, .18f), m_Stone, local: true, collider: true);
            m_HandwheelSpin = Group("Spin", post);
            m_HandwheelSpin.localPosition = new Vector3(0f, 1.05f, -.14f);   // on the player's side
            Ring(m_HandwheelSpin, "Rim", .3f, .035f, 16, m_Brass);
            Box(m_HandwheelSpin, "Spoke a", Vector3.zero, new Vector3(.58f, .04f, .03f), m_Brass, local: true);
            Box(m_HandwheelSpin, "Spoke b", Vector3.zero, new Vector3(.04f, .58f, .03f), m_Brass, local: true);
            var hit = Box(m_HandwheelSpin, "Grip", Vector3.zero, new Vector3(.7f, .7f, .18f), null, local: true, collider: true);
            hit.GetComponent<Renderer>().enabled = false;
            HandwheelTarget = hit.AddComponent<Interactable>();
            HandwheelTarget.Owner = this;

            // Headgate wheel already in the scene (ParadoxHeadgateWheel); it turns with the handwheel.
            foreach (var go in gameObject.scene.GetRootGameObjects())
                if (go.name == "Overflow headgate wheel") m_HeadgateWheel = go.transform;
            // The cascade is submesh 1 of the court water.
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name == "SM_PS_Court_Water_Slab_And_Spill" && r.sharedMaterials.Length > 1)
                { m_Cascade = r; m_CascadeOriginal = r.sharedMaterials[1]; }
            foreach (var p in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (p.name == "Waterfall impact spray") m_Spray = p;

            // Niche behind the cascade: a gate leaf in a frame; behind it a shallow room with the stage painting.
            var niche = Group("Niche", root);
            niche.position = NicheGate;
            Box(niche, "Jamb W", new Vector3(-1.35f, 1.4f, 0f), new Vector3(.3f, 2.8f, .4f), m_Stone, local: true, collider: true);
            Box(niche, "Jamb E", new Vector3(1.35f, 1.4f, 0f), new Vector3(.3f, 2.8f, .4f), m_Stone, local: true, collider: true);
            Box(niche, "Lintel", new Vector3(0f, 2.95f, 0f), new Vector3(3f, .3f, .4f), m_Stone, local: true, collider: true);
            Box(niche, "Room W", new Vector3(-1.35f, 1.55f, -1.4f), new Vector3(.3f, 3.1f, 2.4f), m_Stone, local: true, collider: true);
            Box(niche, "Room E", new Vector3(1.35f, 1.55f, -1.4f), new Vector3(.3f, 3.1f, 2.4f), m_Stone, local: true, collider: true);
            Box(niche, "Room roof", new Vector3(0f, 3.15f, -1.4f), new Vector3(3f, .1f, 2.4f), m_Stone, local: true, collider: true);
            Box(niche, "Room floor", new Vector3(0f, -.035f, -1.4f), new Vector3(2.4f, .1f, 2.38f), m_Stone, local: true, collider: true);
            Box(niche, "Room back", new Vector3(0f, 1.55f, -2.65f), new Vector3(3f, 3.1f, .1f), m_Stone, local: true, collider: true);
            // Stage painting: proscenium, red curtain, and the painted door in its centre (the opera's door 113).
            Box(niche, "Painting frame", new Vector3(0f, 1.45f, -2.6f), new Vector3(1.9f, 1.4f, .06f), m_Gilt, local: true);
            Box(niche, "Painting curtain", new Vector3(0f, 1.45f, -2.56f), new Vector3(1.7f, 1.2f, .03f), m_Paint, local: true);
            Box(niche, "Painting stage floor", new Vector3(0f, .95f, -2.53f), new Vector3(1.7f, .2f, .02f), Mat("Sides boards", new Color(.36f, .24f, .13f)), local: true);
            Box(niche, "Painting door", new Vector3(0f, 1.38f, -2.53f), new Vector3(.36f, .64f, .02f), m_Dark, local: true);
            Label(niche, "113", new Vector3(0f, 1.78f, -2.52f), .06f, new Color(.95f, .82f, .45f));
            m_GateLeaf = Box(niche, "Gate leaf", new Vector3(0f, 1.4f, .05f), new Vector3(2.42f, 2.8f, .12f), Mat("Sides gate", new Color(.25f, .23f, .2f), .3f, .6f), local: true, collider: true).transform;
            // Playtest 12-21: pressed against the shut leaf the eye was 27 cm from dark iron and the screen went black. The
            // collider reaches .4 m out on the player's side (leaf z .05, scale .12: local z -.01 … .40), so the leaf stays in view.
            var leafCollider = m_GateLeaf.GetComponent<BoxCollider>();
            leafCollider.center = new Vector3(0f, 0f, 1.21f);
            leafCollider.size = new Vector3(1f, 1f, 3.42f);
            // The leaf sits in the cascade's shadow with no light reaching it: a faint spill off the falling water.
            var spill = Group("Gate spill light", niche).gameObject.AddComponent<Light>();
            spill.transform.localPosition = new Vector3(0f, 2.2f, 1.6f);
            spill.type = LightType.Point;
            spill.color = new Color(.75f, .88f, 1f);
            spill.range = 4f;
            spill.intensity = 2.2f;
            spill.shadows = LightShadows.None;
            m_NicheLight = Group("Niche light", niche).gameObject.AddComponent<Light>();
            m_NicheLight.transform.localPosition = new Vector3(0f, 2.5f, -1.2f);
            m_NicheLight.type = LightType.Point;
            m_NicheLight.color = new Color(1f, .8f, .55f);
            m_NicheLight.range = 5f;
            m_NicheLight.intensity = 6f;
            m_NicheLight.enabled = false;

            Dress(post, "SM_PS_Side_HandwheelPost", "Post");
            Dress(m_HandwheelSpin, "SM_PS_Side_Handwheel", "Rim ", "Spoke ");
            var leafArt = Dress(m_GateLeaf, "SM_PS_Side_GateLeaf", "Gate leaf");
            // Behind the cascade the cast iron read as a black screen (playtest 12-21): the leaf is weathered, lighter iron.
            if (leafArt)
            {
                var weathered = Mat("Sides gate iron", new Color(.24f, .22f, .19f), .3f, .45f);
                foreach (var r in leafArt.GetComponentsInChildren<MeshRenderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] == m_ArtIron) mats[i] = weathered;
                    r.sharedMaterials = mats;
                }
            }
            Dress(niche, "SM_PS_Side_Niche", "Jamb ", "Lintel", "Room ");
            Dress(niche, "SM_PS_Side_StagePainting", "Painting ");
        }

        internal void TurnHandwheel()
        {
            if (CurtainOpen) return;
            CurtainQuarterTurns++;
            m_HeadgateTarget += 90f;
            SoundPlayer.PlayAt(SoundId.MonumentLatch, Handwheel + Vector3.up, .8f, .85f + .08f * CurtainQuarterTurns);
            Debug.Log($"[SanctSides] handwheel turn={CurtainQuarterTurns}/{CurtainTurns}");
            if (!CurtainOpen) return;
            SoundPlayer.PlayAt(SoundId.MonumentCreak, NicheGate + Vector3.up, 1f, .7f);
            if (m_Cascade)
            {
                m_Cascade.sharedMaterials = new[] { m_Cascade.sharedMaterials[0] };   // the cascade submesh stops drawing
            }
            if (m_NicheLight) m_NicheLight.enabled = true;
            // V12AmbientFx makes its mist sheet after this component, so look it up now.
            var mist = GameObject.Find("V12 waterfall mist");
            if (mist) { m_Mist = mist; mist.SetActive(false); }
            if (m_Spray) m_Spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>Back to the closed curtain (Reset / tests).</summary>
        public void CloseCurtain()
        {
            CurtainQuarterTurns = 0;
            m_GateLift = 0f;
            if (m_GateLeaf) m_GateLeaf.localPosition = new Vector3(0f, 1.4f, .05f);
            if (m_Cascade && m_CascadeOriginal)
                m_Cascade.sharedMaterials = new[] { m_Cascade.sharedMaterials[0], m_CascadeOriginal };
            if (m_NicheLight) m_NicheLight.enabled = false;
            if (m_Mist) m_Mist.SetActive(true);
            if (m_Spray) m_Spray.Play();
        }

        public static Bounds NicheEgg => new Bounds(NicheGate + new Vector3(0f, .6f, -1.4f), new Vector3(2.3f, 1.4f, 2.2f));

        // ================================================================== C
        void BuildWindow13()
        {
            var root = Group("C window 13");
            root.position = Window13;
            root.rotation = Quaternion.LookRotation(Vector3.back);
            // An attic storey on the opera roof: it is read from the north arcade, some 65 m away.
            Box(root, "Attic", new Vector3(0f, -.1f, -1.5f), new Vector3(8.4f, 2.7f, 3f), m_Stone, local: true);
            Box(root, "Attic gable", new Vector3(0f, 2f, -1.5f), new Vector3(2.6f, 1.5f, 2.9f), m_Stone, local: true);
            Label(root, "13", new Vector3(0f, 2f, .03f), 1.1f, new Color(.95f, .82f, .45f));
            for (int i = 0; i < WindowLamps; i++)
            {
                // local +x is world -x here: count from the reader's left
                float x = 3.25f - 1.3f * i;
                Box(root, "Window frame " + (i + 1), new Vector3(x, 0f, .02f), new Vector3(.86f, 1.7f, .06f), m_Brass, local: true);
                m_Lamps.Add(Box(root, "Window " + (i + 1), new Vector3(x, 0f, .06f), new Vector3(.68f, 1.5f, .04f), m_Dark, local: true).GetComponent<Renderer>());
            }
            Dress(root, "SM_PS_Side_Attic", "Attic", "Window frame ");
            RefreshWindow();
        }

        public void RefreshWindow()
        {
            LitWindowLamps = OperaSidesDone();
            for (int i = 0; i < m_Lamps.Count; i++) m_Lamps[i].sharedMaterial = i < LitWindowLamps ? m_Lit : m_Dark;
        }

        // ================================================================== D
        /// <summary>Crescent outline (unit radius, in the view plane): outer circle minus an offset inner circle.</summary>
        public static bool InCrescent(Vector2 p) => p.sqrMagnitude <= 1f && (p - new Vector2(.42f, .18f)).sqrMagnitude > .74f * .74f;

        /// <summary>Fragment depth factors: 1 = on the view plane. Deterministic so tests and art share them.</summary>
        public static readonly float[] MoonDepths = { .62f, 1.55f, .8f, 1.9f, 1.1f, .7f, 1.35f, 2.05f, .9f, 1.7f, .75f, 1.25f };

        void BuildMoon()
        {
            var root = Group("D moon");
            Vector3 forward = (MoonLook - MoonEye).normalized;
            var basis = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 right = basis * Vector3.right, up = basis * Vector3.up;
            Vector3 centre = MoonEye + forward * MoonDistance;
            // Where to stand: a gilt ring in the paving. Playtest 12-21: the thin brass one read as a joint in the stone.
            var mark = Group("Standing mark", root);
            mark.position = new Vector3(MoonEye.x, 10.512f, MoonEye.z);
            mark.rotation = Quaternion.LookRotation(Vector3.up, forward);
            Ring(mark, "Ring", .32f, .055f, 24, m_Gilt);
            Ring(mark, "Ring inner", .13f, .035f, 16, m_Gilt);
            // The crescent is cut into angular pieces; each piece slides along its own sight lines.
            int pieces = MoonDepths.Length;
            for (int i = 0; i < pieces; i++)
            {
                float a0 = Mathf.Lerp(78f, 328f, i / (float)pieces) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(78f, 328f, (i + 1) / (float)pieces) * Mathf.Deg2Rad;
                var outline = new List<Vector3>();
                for (int s = 0; s <= 3; s++) outline.Add(Rim(Mathf.Lerp(a0, a1, s / 3f), 1f));
                for (int s = 3; s >= 0; s--) outline.Add(Inner(Mathf.Lerp(a0, a1, s / 3f)));
                for (int k = 0; k < outline.Count; k++)
                    outline[k] = centre + (right * outline[k].x + up * outline[k].y) * MoonRadius;
                var piece = new GameObject("Fragment " + (i + 1), typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(root, false);
                piece.GetComponent<MeshFilter>().sharedMesh = Slab(outline, MoonEye, MoonDepths[i], .2f, 13 + i);
                piece.GetComponent<MeshRenderer>().sharedMaterials = new[] { m_Gilt, m_ArtStone ? m_ArtStone : m_Stone };
            }
            Dress(root, "SM_PS_Side_MoonRig");
        }

        static Vector3 Rim(float a, float r) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);

        /// <summary>Point of the inner circle on the same ray from the crescent's centre as angle <paramref name="a"/>.</summary>
        static Vector3 Inner(float a)
        {
            var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var c = new Vector2(.42f, .18f);
            float b = Vector2.Dot(d, c), disc = b * b - (c.sqrMagnitude - .74f * .74f);
            float t = disc > 0f ? b + Mathf.Sqrt(disc) : 0f;
            t = Mathf.Clamp(t, 0f, .98f);
            return new Vector3(d.x * t, d.y * t, 0f);
        }

        /// <summary>A gilt-faced stone shard whose front face projects from <paramref name="eye"/> exactly onto
        /// <paramref name="outline"/>; the back edge is chipped (deterministic per <paramref name="seed"/>), so seen from
        /// anywhere but the standing mark it reads as a broken piece. Submesh 0 = gilt face, 1 = stone body.</summary>
        static Mesh Slab(List<Vector3> outline, Vector3 eye, float depth, float thickness, int seed)
        {
            int n = outline.Count;
            var front = new Vector3[n];
            var back = new Vector3[n];
            Vector3 mid = Vector3.zero;
            foreach (var o in outline) mid += o / n;
            var rng = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                Vector3 ray = outline[i] - eye;
                front[i] = eye + ray * depth;
                Vector3 chip = Vector3.ProjectOnPlane(outline[i] - mid, ray).normalized * ((float)rng.NextDouble() * .16f - .11f) * depth;
                back[i] = front[i] + ray.normalized * thickness * depth * (.7f + .6f * (float)rng.NextDouble()) + chip;
            }
            Vector3 frontMid = eye + (mid - eye) * depth, toEye = (eye - frontMid).normalized;
            var v = new List<Vector3>();
            var nm = new List<Vector3>();
            var gilt = new List<int>();
            var stone = new List<int>();
            void Tri(List<int> into, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(normal, outward) < 0f) (b, c) = (c, b);
                int k = v.Count;
                v.Add(a); v.Add(b); v.Add(c);
                Vector3 flat = Vector3.Cross(b - a, c - a).normalized;
                nm.Add(flat); nm.Add(flat); nm.Add(flat);
                into.Add(k); into.Add(k + 1); into.Add(k + 2);
            }
            for (int i = 1; i < n - 1; i++)
            {
                Tri(gilt, front[0], front[i], front[i + 1], toEye);
                Tri(stone, back[0], back[i], back[i + 1], -toEye);
            }
            Vector3 body = frontMid - toEye * thickness * depth * .5f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 outward = (front[i] + front[j] + back[i] + back[j]) * .25f - body;
                Tri(stone, front[i], back[i], front[j], outward);
                Tri(stone, front[j], back[i], back[j], outward);
            }
            var m = new Mesh { name = "Moon fragment" };
            m.SetVertices(v);
            m.SetNormals(nm);
            m.subMeshCount = 2;
            m.SetTriangles(gilt, 0);
            m.SetTriangles(stone, 1);
            // The gilt face takes the same light on every piece, so the crescent closes into one shape.
            var normals = m.normals;
            for (int i = 0; i < gilt.Count; i++) normals[gilt[i]] = toEye;
            m.normals = normals;
            m.RecalculateBounds();
            return m;
        }

        // ================================================================== E
        void BuildValve()
        {
            var root = Group("E valve 114");
            root.position = ValvePlate;
            root.rotation = Quaternion.LookRotation(Vector3.forward);   // read from the detour (+z)
            Box(root, "Plate", Vector3.zero, new Vector3(.42f, .2f, .02f), m_Brass, local: true);
            Label(root, "114", new Vector3(0f, 0f, .015f), .08f, new Color(.12f, .1f, .08f));
            Dress(root, "SM_PS_Side_ValvePlate", "Plate");
        }

        // ================================================================== F
        void BuildBorrowedView()
        {
            var root = Group("F borrowed view");
            var window = Group("Round window", root);
            window.position = RoundWindow;
            window.rotation = Quaternion.LookRotation(PavilionCentre - RoundWindow);
            Ring(window, "Ring", .46f, .06f, 28, m_Stone);
            Box(root, "Window post", new Vector3(RoundWindow.x, 8.09f, RoundWindow.z), new Vector3(.1f, 1.18f, .1f), m_Stone, collider: true);
            // A greybox pavilion: podium, four posts, a hipped roof, a finial.
            var pav = Group("Pavilion", root);
            pav.position = PavilionAt;
            pav.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(RoundWindow - PavilionAt, Vector3.up));
            pav.localScale = Vector3.one * 3f;
            Box(pav, "Crag", new Vector3(0f, -5f, 0f), new Vector3(4.2f, 10f, 4.2f), m_Dark, local: true);
            var timber = Mat("Sides timber", new Color(.42f, .12f, .08f));
            var roof = Mat("Sides roof", new Color(.16f, .2f, .2f));
            Box(pav, "Podium", new Vector3(0f, .25f, 0f), new Vector3(3.4f, .5f, 3.4f), m_Stone, local: true);
            for (int i = 0; i < 4; i++)
                Box(pav, "Post " + i, new Vector3((i % 2 == 0 ? -1 : 1) * 1.3f, 1.6f, (i < 2 ? -1 : 1) * 1.3f), new Vector3(.18f, 2.2f, .18f), timber, local: true);
            Box(pav, "Eave", new Vector3(0f, 2.8f, 0f), new Vector3(3.9f, .18f, 3.9f), roof, local: true);
            Box(pav, "Roof 1", new Vector3(0f, 3.15f, 0f), new Vector3(2.9f, .5f, 2.9f), roof, local: true);
            Box(pav, "Roof 2", new Vector3(0f, 3.55f, 0f), new Vector3(1.7f, .4f, 1.7f), roof, local: true);
            Box(pav, "Finial", new Vector3(0f, 3.95f, 0f), new Vector3(.25f, .4f, .25f), m_Gilt, local: true);
            Dress(window, "SM_PS_Side_RoundWindow", "Ring ");
            Dress(root, "SM_PS_Side_RoundWindowPost", "Window post");
            Dress(pav, "SM_PS_Side_Pavilion", "Crag", "Podium", "Post ", "Eave", "Roof ", "Finial");
        }

        // ================================================================== G
        void BuildOldFloor()
        {
            var root = Group("G old floor");
            // The sunken floor is .38 m below the nave paving, more than a step: one tread leads back up.
            Material tread = m_ArtStone ? m_ArtStone : m_Stone;
            Box(root, "Tread", new Vector3(-73.1f, 7.21f, -24.2f), new Vector3(.7f, .2f, 1.6f), tread, collider: true);
            // Between the paving (7.50, east edge x -77.37) and the floor sits a slotted drain at 6.97 along z -25.9 … -28.15:
            // .53 m, more than a step. Playtest 12-21: walking back from the old floor along the guide line stopped there.
            Box(root, "Drain tread", new Vector3(-77.13f, 7.07f, -27.02f), new Vector3(.5f, .34f, 2.24f), tread, collider: true);
            // Guard frame around the north doorway (a portal reveal upright; a rail round a floor hole on the old floor).
            float zN = NorthDoor.min.z - .2f, zS = NorthDoor.max.z + .2f, yT = NorthDoor.max.y + .2f;
            Box(root, "Door rail N", new Vector3(OldFloorX - .45f, (10.5f + yT) * .5f, zN - .1f), new Vector3(.9f, yT - 10.5f, .2f), m_Stone, collider: true);
            Box(root, "Door rail S", new Vector3(OldFloorX - .45f, (10.5f + yT) * .5f, zS + .1f), new Vector3(.9f, yT - 10.5f, .2f), m_Stone, collider: true);
            Box(root, "Door rail top", new Vector3(OldFloorX - .45f, yT + .1f, -34.03f), new Vector3(.9f, .2f, zS - zN + .4f), m_Stone, collider: true);
            // The egg inlay: a brass ring around the existing medallion.
            var ring = Group("Medallion ring", root);
            ring.position = new Vector3(OldFloorX - .01f, MedallionCentre.y, MedallionCentre.z);
            ring.rotation = Quaternion.LookRotation(Vector3.right);
            Ring(ring, "Ring", 2.6f, .06f, 32, m_Brass);
            Dress(ring, "SM_PS_Side_MedallionRing", "Ring ");
        }

        // ================================================================== eggs
        void Update()
        {
            UpdatePrompt();
            if (GamePause.IsPaused || m_Player == null) return;
            AnimateCurtain();
            if (Time.frameCount % 5 != 0) return;
            Vector3 feet = m_Player.FeetPosition;
            Vector3 eye = m_Eye ? m_Eye.position : feet + Vector3.up * 1.6f;
            Vector3 look = m_Eye ? m_Eye.forward : m_Player.transform.forward;
            Check(Gauge, Looking(eye, look, ChannelStaff + Vector3.up * (4 * StaffStep), 5.5f, 16f));
            Check(Curtain, CurtainOpen && NicheEgg.Contains(feet));
            Check(Moon, (eye - MoonEye).magnitude < .55f && Vector3.Angle(look, MoonLook - MoonEye) < 7f);
            Check(Valve, Looking(eye, look, ValvePlate, 4.5f, 18f));
            Check(Borrow, (feet - BorrowSpot).magnitude < .6f
                && Vector3.Angle(look, PavilionCentre - eye) < 9f);
            Check(OldFloor, OnOldFloor && Medallion.Contains(feet));
        }

        static bool Looking(Vector3 eye, Vector3 look, Vector3 target, float range, float maxAngle)
        {
            Vector3 to = target - eye;
            return to.magnitude <= range && Vector3.Angle(look, to) <= maxAngle;
        }

        void Check(string id, bool now)
        {
            if (!now || GameProgress.Current.HasEgg(id)) return;
            GameProgress.Current.AddEgg(id);
            FoundThisSession++;
            SoundPlayer.Play2D(SoundId.MonumentHarpA4, .5f);
            Debug.Log($"[SanctSides] egg id={id} feet={m_Player.FeetPosition:F2}");
        }

        void AnimateCurtain()
        {
            if (m_HeadgateWheel)
            {
                m_HeadgateAngle = Mathf.MoveTowards(m_HeadgateAngle, m_HeadgateTarget, 120f * Time.deltaTime);
                m_HeadgateWheel.rotation = Quaternion.Euler(0f, 80f, 0f) * Quaternion.Euler(m_HeadgateAngle, 0f, 0f);
            }
            if (m_HandwheelSpin) m_HandwheelSpin.localRotation = Quaternion.Euler(0f, 0f, -m_HeadgateAngle);
            if (CurtainOpen && m_GateLeaf && m_GateLift < 1f)
            {
                m_GateLift = Mathf.MoveTowards(m_GateLift, 1f, Time.deltaTime / 2.5f);
                m_GateLeaf.localPosition = new Vector3(0f, 1.4f + 2.75f * Mathf.SmoothStep(0f, 1f, m_GateLift), .05f);
            }
        }

        public static int CountFound(string[] ids)
        {
            int n = 0;
            foreach (var id in ids) if (GameProgress.Current.HasEgg(id)) n++;
            return n;
        }

        // ================================================================== helpers
        public sealed class Interactable : MonoBehaviour, IInteractable
        {
            internal SanctuarySides Owner;
            public string Verb => UiText.Get("verb.turnValve");
            public bool CanInteract => Owner != null && !Owner.CurtainOpen;
            public void Interact() => Owner.TurnHandwheel();
        }

        Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent ? parent : transform, false);
            return t;
        }

        // ================================================================== R2 art
        /// <summary>Path under Resources of the R2 models (Tools/Blender/ch7/SanctuarySides/build_sanct_sides.py).</summary>
        public const string ArtFolder = "Sanctuary/Sides/";
        public const int ArtExpected = 16;   // batch 1: 13; batch 2 (G): medallion ring, guide link, grille bar
        public int ArtPieces { get; private set; }
        Material m_ArtStone, m_ArtBronze, m_ArtIron, m_ArtCanvas, m_ArtTimber, m_ArtRock;

        void ResolveArtMaterials()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (!m) continue;
                if (!m_ArtStone && m.name == SanctuaryCourtWall.StoneMaterial && m.shader.name == SanctuaryLook.MasonryShader) m_ArtStone = m;
                if (!m_ArtBronze && m.name == SanctuaryCourtWall.BronzeMaterial) m_ArtBronze = m;
            }
            m_ArtIron = Mat("Sides cast iron", new Color(.085f, .085f, .09f), .38f, .65f);
            m_ArtTimber = Mat("Sides lacquer", new Color(.46f, .1f, .07f), .35f);
            m_ArtCanvas = Mat("Sides canvas", Color.white, .12f);
            m_ArtRock = Mat("Sides crag rock", new Color(.4f, .37f, .33f), .12f);
            var paint = Resources.Load<Texture2D>(ArtFolder + "T_PS_Side_StagePainting");
            if (paint) m_ArtCanvas.SetTexture("_BaseMap", paint);
        }

        /// <summary>Puts R2 model <paramref name="model"/> under <paramref name="parent"/> (identity, undoing a greybox cube's
        /// scale) and hides the parent's greybox renderers whose names start with one of <paramref name="hide"/>; colliders,
        /// labels and the lamp panes stay. Without the model the greybox stays as it was.</summary>
        GameObject Dress(Transform parent, string model, params string[] hide)
        {
            if (!parent) { Debug.LogError("[SanctSides] no parent for " + model); return null; }
            var prefab = Resources.Load<GameObject>(ArtFolder + model);
            if (!prefab) { Debug.LogError("[SanctSides] missing art " + ArtFolder + model); return null; }
            var go = Instantiate(prefab, parent, false);
            go.name = model;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            Vector3 s = parent.localScale;
            go.transform.localScale = parent.GetComponent<MeshFilter>() ? new Vector3(1f / s.x, 1f / s.y, 1f / s.z) : Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string slot = slots[i] ? slots[i].name : "";
                    slots[i] = slot.StartsWith("M_PS_Side_Bronze") ? (m_ArtBronze ? m_ArtBronze : m_Brass)
                        : slot.StartsWith("M_PS_Side_Iron") ? m_ArtIron
                        : slot.StartsWith("M_PS_Side_Canvas") ? m_ArtCanvas
                        : slot.StartsWith("M_PS_Side_Timber") ? m_ArtTimber
                        : slot.StartsWith("M_PS_Side_Rock") ? m_ArtRock
                        : (m_ArtStone ? m_ArtStone : m_Stone);
                }
                r.sharedMaterials = slots;
            }
            foreach (var r in parent.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.transform.IsChildOf(go.transform)) continue;
                foreach (var h in hide)
                    if (r.name.StartsWith(h, StringComparison.Ordinal)) { r.enabled = false; break; }
            }
            ArtPieces++;
            return go;
        }

        static Mesh s_Cube;
        GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material m, bool local = false, bool collider = false)
        {
            s_Cube ??= Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            if (local) go.transform.localPosition = centre; else go.transform.position = centre;
            go.transform.localScale = size;
            go.GetComponent<MeshFilter>().sharedMesh = s_Cube;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m ? m : m_Stone;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        void Ring(Transform parent, string name, float radius, float thickness, int segments, Material m)
        {
            float chord = 2f * Mathf.PI * radius / segments * 1.08f;
            for (int i = 0; i < segments; i++)
            {
                float a = 2f * Mathf.PI * i / segments;
                var seg = Box(parent, $"{name} {i}", new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius,
                    new Vector3(thickness, chord, thickness), m, local: true);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            }
        }

        static Font s_Font;
        static Material s_LabelMat;
        /// <summary>Lettering that depth-tests (<see cref="WorldTextFont"/>): the font's own material uses the GUI text
        /// shader, which draws through walls (playtest 2026-12-21: 10–13 seen through the cistern vault, 13 through the
        /// opera's walls).</summary>
        static Material LabelMaterial()
        {
            if (s_LabelMat) return s_LabelMat;
            var shader = Shader.Find(WorldTextFont.ShaderName);
            if (!shader) return s_Font.material;
            return s_LabelMat = new Material(shader) { name = "M_SanctSides_Lettering", mainTexture = s_Font.material.mainTexture };
        }

        static void Label(Transform parent, string text, Vector3 local, float height, Color colour)
        {
            s_Font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // readable from the parent's +z side
            var tm = go.AddComponent<TextMesh>();
            tm.font = s_Font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = height / 6.4f * 1.4f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = colour;
            go.GetComponent<MeshRenderer>().sharedMaterial = LabelMaterial();
        }

        static Material Mat(string name, Color c, float smooth = .25f, float metal = 0f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }
    }
}
