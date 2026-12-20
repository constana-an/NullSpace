using System;
using System.Collections.Generic;
using System.Globalization;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 phase 2 §3 (<c>Ch6_Phase2_Systems_Contract.md</c>): side quests and their eggs. Added at runtime by
    /// <see cref="PuzzleDirector"/> in levels with <c>sideQuests</c> (no scene data).
    /// <list type="bullet">
    /// <item>An egg is a pure-math box (like a checkpoint): the player's feet inside it while playing = found. Found eggs go
    /// into <see cref="GameProgress"/> (global, never in completion stats) and are never shown again.</item>
    /// <item>Discovered = the player has stood in a room of the quest's zone (<see cref="RoomVisitLog"/>, so it survives
    /// a checkpoint load).</item>
    /// <item>Looks: a scene object <c>EggLook_&lt;id&gt;</c> / <c>EggDisplayLook_&lt;id&gt;</c> (art) if there is one, else a small
    /// glowing greybox cube made here. The display at the ending shows only once the egg is found.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(67)]
    public sealed class SideQuestDirector : MonoBehaviour
    {
        const float FeetLift = 0.05f;
        const float GreyboxEggSize = 0.35f;

        public static SideQuestDirector Active { get; private set; }
        /// <summary>An egg was found: (egg id, name key).</summary>
        public static event Action<string, string> Found;

        sealed class Quest
        {
            public SideQuestLayout Layout;
            public Bounds Box;
            public GameObject Egg;
            public GameObject Display;
        }

        readonly List<Quest> m_Quests = new List<Quest>();
        LevelLayout m_Layout;
        PuzzleDirector m_Puzzle;
        RoomGraphManager m_Graph;
        PlayerMotor m_Player;
        RoomVisitLog m_Visits;

        /// <summary>Eggs found in this session (tests).</summary>
        public int FoundCount { get; private set; }

        public void Init(PuzzleDirector puzzle, RoomGraphManager graph, PlayerMotor player, LevelLayout layout)
        {
            m_Puzzle = puzzle;
            m_Graph = graph;
            m_Player = player;
            m_Layout = layout;
            Active = this;
            m_Visits = FindAnyObjectByType<RoomVisitLog>();
            foreach (SideQuestLayout q in layout.sideQuests)
            {
                var quest = new Quest { Layout = q };
                if (q.HasEggBox)
                {
                    RoomLayout room = layout.Room(q.egg.roomId);
                    Vector3 bottom = room.position + q.egg.center;
                    quest.Box = new Bounds(bottom + Vector3.up * (q.egg.size.y * 0.5f), q.egg.size);
                    quest.Egg = Look("EggLook_" + q.id, "Egg_" + q.id, bottom + Vector3.up * 0.6f, room);
                }
                // Ch7 (C7_SideQuests_Plan Q0): an eggSlot / eggItem quest is found through its item; no egg cube
                if (q.display != null && q.display.IsPresent)
                {
                    RoomLayout at = layout.Room(q.display.roomId);
                    quest.Display = Look("EggDisplayLook_" + q.id, "EggDisplay_" + q.id, at.position + q.display.center + Vector3.up * (GreyboxEggSize * 0.5f), at);
                }
                m_Quests.Add(quest);
            }
            Refresh();
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        /// <summary>The egg's look: the art object named <paramref name="artName"/>, else a greybox cube.</summary>
        GameObject Look(string artName, string name, Vector3 position, RoomLayout room)
        {
            GameObject art = GameObject.Find(artName);
            if (art != null) return art;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Destroy(cube.GetComponent<Collider>()); // a look only: the egg box is math
            cube.transform.position = position;
            cube.transform.rotation = Quaternion.Euler(0f, 45f, 45f);
            cube.transform.localScale = Vector3.one * GreyboxEggSize;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var material = new Material(unlit);
                material.SetColor("_BaseColor", NullSpacePalette.Peach);
                cube.GetComponent<Renderer>().sharedMaterial = material;
            }
            return cube;
        }

        /// <summary>Egg objects hidden once found, displays shown once found.</summary>
        void Refresh()
        {
            foreach (Quest q in m_Quests)
            {
                bool has = GameProgress.Current.HasEgg(q.Layout.id);
                if (q.Egg != null && q.Egg.activeSelf == has) q.Egg.SetActive(!has);
                if (q.Display != null && q.Display.activeSelf != has) q.Display.SetActive(has);
            }
        }

        /// <summary>§3.2: the player has stood in a room of the quest's zone.</summary>
        public bool IsDiscovered(string questId)
        {
            SideQuestLayout q = m_Layout?.SideQuest(questId);
            if (q == null || string.IsNullOrEmpty(q.zone)) return false; // Ch7: a zone-less quest is never "discovered"
            if (m_Visits == null) m_Visits = FindAnyObjectByType<RoomVisitLog>();
            if (m_Visits != null)
                foreach (string roomId in m_Visits.Visited)
                    if (m_Graph.ZoneOfRoom(roomId) == q.zone) return true;
            return m_Graph.PlayerRoom != null && m_Graph.ZoneOfRoom(m_Graph.PlayerRoom.RoomId) == q.zone;
        }

        /// <summary>§3.3: act <paramref name="actId"/> has a discovered side quest whose egg is not found.</summary>
        public bool HasUnfinishedDiscovered(string actId)
        {
            foreach (Quest q in m_Quests)
                if ((q.Layout.act ?? "") == (actId ?? "") && !GameProgress.Current.HasEgg(q.Layout.id) && IsDiscovered(q.Layout.id))
                    return true;
            return false;
        }

        void Update()
        {
            if (m_Player == null || m_Puzzle == null || m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending
                || m_Player.InStasis) return;
            Vector3 feet = m_Player.FeetPosition + m_Player.Up * FeetLift;
            CarrySystem carry = null;
            foreach (Quest q in m_Quests)
            {
                if (GameProgress.Current.HasEgg(q.Layout.id) || !Reached(q, feet, ref carry)) continue;
                GameProgress.Current.AddEgg(q.Layout.id);
                FoundCount++;
                PlaytestLog.Emit($"{PlaytestLog.Prefix} egg level={m_Layout.levelId} id={q.Layout.id} " +
                                 $"act={ActDirector.CurrentActId} time={m_Puzzle.ElapsedSeconds.ToString("F2", CultureInfo.InvariantCulture)}");
                Refresh();
                Found?.Invoke(q.Layout.id, q.Layout.nameKey);
            }
        }

        /// <summary>The quest's egg condition now: feet in the box, an item in its eggSlot, or its eggItem in hand.</summary>
        static bool Reached(Quest q, Vector3 feet, ref CarrySystem carry)
        {
            SideQuestLayout l = q.Layout;
            if (l.HasEggBox) return q.Box.Contains(feet);
            carry ??= CarrySystem.Find();
            if (carry == null) return false;
            if (!string.IsNullOrEmpty(l.eggItem)) return carry.Held == l.eggItem;
            return !string.IsNullOrEmpty(l.eggSlot) && carry.ItemIn(l.eggSlot) != null;
        }
    }
}
