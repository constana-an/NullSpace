"""Second study: reuse invariant door data only for the duration of one synchronous reachability snapshot."""
from pathlib import Path
import sys
root=Path(sys.argv[1]).resolve()
assert root.name=='StudyProject' and root.parent.name in ('Visual22','Visual25') and not (root/'.git').exists()
assert not (root/'Temp/UnityLockfile').exists()
src=root/'Assets/_Project/Scripts'
files={}
def patch(name,old,new):
    p=src/(name+'.cs')
    s=files.get(p) or p.read_text()
    assert s.count(old)==1,(name,old,s.count(old))
    files[p]=s.replace(old,new)
t='Puzzles/BuildTour'
a='internal static bool Active;'
patch(t,a,a+'''
        internal static readonly bool Sight=Environment.GetCommandLineArgs().Contains("-v22Sight");
        internal static readonly bool Audit=Environment.GetCommandLineArgs().Contains("-v22Audit");''')
patch('UI/HUDController','if (Trace22.Study && m_Prompt!=null)','if ((Trace22.Study || Trace22.Sight) && m_Prompt!=null)')
name='Rooms/SocketGazeDiscovery'
s=(src/(name+'.cs')).read_text()
# Reuse the exact same intersection comparisons and physics query order.
inner=s[s.index('                    float denom = Vector3.Dot(direction, frame.Normal);'):s.index('                    bestDistance = t;')+len('                    bestDistance = t;')]
inner=inner.replace('graph.Graph.StandingDoorOf(door.socketId) != null','door.standing')
inner=inner.replace('door.socketId','door.id').replace('SeenThroughWindow(origin, direction, t - frame.Thickness - 0.05f, glassBefore)','Through(origin, direction, t - frame.Thickness - 0.05f)')
a='        string FindOnRay(Vector3 origin, Vector3 direction, float maxDistance, bool glassBefore, bool includeDiscovered = false)'
patch(name,a,'''        // Only used by the detector, never by the live reticle. Throw away this
        // snapshot before BuildWorld returns. Every ray still hits the physics scene.
        internal sealed class SightBatch22
        {
            readonly SocketGazeDiscovery owner;
            readonly System.Collections.Generic.List<(string id,DoorFrame pose,bool standing)> doors=new();
            readonly System.Collections.Generic.Dictionary<Collider,int> kinds=new();
            public int Rays, Mismatches;
            public SightBatch22(SocketGazeDiscovery gaze)
            {
                owner=gaze;
                var graph=gaze.graph;
                foreach (RoomShell room in graph.Rooms)
                {
                    if (room==null || room==graph.PlayerRoom) continue;
                    foreach (DoorOpening door in room.Doors)
                    {
                        DoorSocketInfo info=graph.Graph.Socket(door.socketId);
                        if (info==null || info.IsDiscovered || info.IsConcealed) continue;
                        doors.Add((door.socketId,room.GetDoorFrame(door.socketId),graph.Graph.StandingDoorOf(door.socketId)!=null));
                    }
                }
            }

            bool Through(Vector3 origin, Vector3 direction, float distance)
            {
                if (!(distance>0f)) return false;
                bool glass=false;
                int count=Physics.RaycastNonAlloc(origin,direction,s_Hits,distance,~0,QueryTriggerInteraction.Ignore);
                for (int i=0;i<count;i++)
                {
                    Collider c=s_Hits[i].collider;
                    if (!kinds.TryGetValue(c,out int kind))
                    {
                        kind=c.GetComponentInParent<PlayerMotor>()!=null || ApertureGrate.Is(c) || PoolWater.Is(c)
                            ? 0 : WindowGlass.Is(c) ? 1 : 2;
                        kinds.Add(c,kind);
                    }
                    if (kind==2) return false;
                    if (kind==1) glass=true;
                }
                return glass;
            }

            public string Find(Vector3 origin, Vector3 direction)
            {
                Rays++;
                string best=null;
                float bestDistance=owner.range;
                foreach (var door in doors)
                {
                    DoorFrame frame=door.pose;
'''+inner+'''
                }
                if (Trace22.Audit)
                {
                    string expected=owner.FindGazedSocket(origin,direction);
                    if (best!=expected)
                    {
                        Mismatches++;
                        Debug.LogError("[V22] different socket from original ray");
                        return expected;
                    }
                }
                return best;
            }
        }

'''+a)
k='Puzzles/StuckDetector'
patch(k,'StuckVerdict verdict = StuckSolver.Evaluate(BuildWorld());','''Trace22.Mark("worldBegin");
            var snapshot22=BuildWorld();
            Trace22.Mark("worldEnd");
            StuckVerdict verdict = StuckSolver.Evaluate(snapshot22);
            Trace22.Mark("solveEnd",verdict.Stuck ? "stuck" : "ok");''')
patch(k,'Dictionary<string, bool> shadowDeparts = ShadowDepartures();','''Dictionary<string, bool> shadowDeparts = ShadowDepartures();
            SocketGazeDiscovery.SightBatch22 sight=null;
            bool useSight22=Trace22.Sight && m_LevelId!=null && m_LevelId.StartsWith("Level_C3_",StringComparison.Ordinal);''')
patch(k,'                    socket.DiscoveryRooms.UnionWith(WindowDiscoveryRooms(info.SocketId));','''                {
                    Trace22.Mark("windowBegin",info.SocketId);
                    socket.DiscoveryRooms.UnionWith(WindowDiscoveryRooms(info.SocketId,ref sight,useSight22));
                    Trace22.Mark("windowEnd",info.SocketId);
                }''')
patch(k,'            return world;','''            if (sight!=null && (Trace22.Active || Trace22.Audit))
            {
                Trace22.Mark("rays",sight.Rays+"-"+sight.Mismatches);
                if (Trace22.Audit) Debug.Log($"[V22] rays={sight.Rays} mismatches={sight.Mismatches}");
            }
            return world;''')
patch(k,'HashSet<string> WindowDiscoveryRooms(string socketId)','HashSet<string> WindowDiscoveryRooms(string socketId, ref SocketGazeDiscovery.SightBatch22 sight, bool useSight22)')
patch(k,'            DoorFrame target = m_Graph.FrameOf(socketId);','''            if (useSight22 && m_WindowRooms.Count>0 && sight==null)
                sight=new SocketGazeDiscovery.SightBatch22(m_Gaze);
            DoorFrame target = m_Graph.FrameOf(socketId);''')
patch(k,'m_Gaze.FindGazedSocket(eye, ray.normalized) == socketId','(sight==null ? m_Gaze.FindGazedSocket(eye, ray.normalized) : sight.Find(eye,ray.normalized)) == socketId')
for p,data in files.items():
    p.write_text(data)
    print(p.relative_to(root))
