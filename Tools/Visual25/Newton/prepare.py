"""Apply after Visual23.prepare in a stopped, disposable V25 project."""
from pathlib import Path
import sys

TRACE = 'global::NullSpace.Newton23'
STAGES = ('Gameplay Mirrors Wells Anamorph Sync Beams Power Notify Dust BeamTime Silhouette Crown '
          'Ambient NightLight HallEvent Solid CellsHit Colliders Upload Graph BeamPower BeamNotify').split()

# A surface owns one previous daylight result. No skipped notifications, physics
# updates, collider changes, mask uploads or clock transitions. Never reuse a
# cranking preview. The audit flag recalculates fresh cells outside timing.
CACHE = '''        ShadowSurfaceModel v25Model;
        bool[] v25Cells;
        List<RectInt> v25Rects;
        List<(Vector3 center, Vector3 size)> v25Casters;
        Vector3 v25Light;
        float v25Yaw;

        bool V25Match(List<(Vector3 center, Vector3 size)> boxes)
        {
            if (v25Model != Model || v25Cells == null || v25Rects == null || v25Yaw != Yaw ||
                !v25Light.Equals(Model.LightAtYaw(Yaw)) || v25Casters.Count != boxes.Count) return false;
            for (int i = 0; i < boxes.Count; ++i)
                if (!boxes[i].center.Equals(v25Casters[i].center) || !boxes[i].size.Equals(v25Casters[i].size))
                    return false;
            return true;
        }

        void V25Audit(List<(Vector3 center, Vector3 size)> boxes)
        {
            bool[] fresh = Model.SolidNow(Yaw, boxes);
            var rects = Spatial.ShadowBridgeMath.MergeRects(fresh, Model.Grid.Nx, Model.Grid.Nz);
            bool ok = CellsMatch(v25Cells, fresh) && v25Rects.Count == rects.Count;
            for (int i=0; ok && i<rects.Count; ++i) ok = rects[i].Equals(v25Rects[i]);
            if (!ok) throw new System.InvalidOperationException("V25 day mismatch " + Model.Id);
            Debug.Log($"[V25Newton] audit {Model.Id} cells={fresh.Length} rects={rects.Count}");
        }

        void Recompute()'''

def inject(scripts, previous=None):
    changed = {}
    def patch(name, old, new):
        p = scripts/(name+'.cs')
        if p not in changed:
            changed[p] = previous[p] if previous and p in previous else p.read_bytes().decode()
        if changed[p].count(old) != 1:
            raise ValueError('V25 Newton anchor changed: '+name+' '+old)
        changed[p] = changed[p].replace(old, new)

    def span(stage, code):
        assert stage in STAGES
        return ('long v25'+stage+' = '+TRACE+'.Start();\n            '+code+
                '\n            '+TRACE+'.Stop('+TRACE+'.Stage.'+stage+', v25'+stage+');')

    def wrap(name, stage, signature, arg='time'):
        # Include early returns in the original body, without touching delegate order.
        prefix = 'static ' if signature.startswith('static ') else ''
        patch(name, signature, signature+'\n        {\n            '+
              span(stage, 'V25'+stage+'('+arg+');')+'\n        }\n\n        '+prefix+
              'void V25'+stage+'('+signature.split('(', 1)[1])

    hall = 'Rendering/BoulleeHallVariant'
    patch(hall, 'Link, Lookup }', 'Link, Lookup, '+', '.join(STAGES)+' }')
    patch(hall, 'const int Stages = 9,', 'const int Stages = '+str(9+len(STAGES))+',')
    patch(hall, 'static bool Enabled;', '''static bool Enabled;
        internal static bool Newton25 { get; private set; }
        internal static bool Audit25 { get; private set; }''')
    patch(hall, 'Plate = Study = false;', 'Newton25 = Audit25 = Plate = Study = false;')
    patch(hall, 'Study = System.Array.IndexOf(args, "-v23Study") >= 0;', '''Newton25 = System.Array.IndexOf(args, "-v25Newton") >= 0;
            Audit25 = Newton25 && System.Array.IndexOf(args, "-v25NewtonAudit") >= 0;
            Study = System.Array.IndexOf(args, "-v23Study") >= 0;''')
    patch(hall, 'internal static void Flush(string folder)\n        {',
          '''internal static void Flush(string folder)
        {
            if (Newton25 || Enabled)
                UnityEngine.Debug.Log($"[V25Newton] reuse={Newton25} audit={Audit25} trace={Enabled}");''')

    n = 'Puzzles/NightDirector'
    wrap(n,'Gameplay','void ApplyGameplay(TimeOfDay time)')
    for stage,code in [
            ('Mirrors','if (m_Mirrors != null)\n                foreach (MirrorController mirror in m_Mirrors.Mirrors)\n                    if (mirror != null) mirror.SetTime(time);'),
            ('Wells','if (m_Mirrors != null) m_Mirrors.RefreshWells();'),
            ('Anamorph','if (m_Anamorph != null) m_Anamorph.SetTime(time, Stars);'),
            ('Sync','Physics.SyncTransforms();'),
            ('Beams','if (m_Beams != null) m_Beams.Recompute(immediate: true);'),
            ('Power','m_Graph.RecomputePowered();')]:
        patch(n, code, span(stage,code))
    wrap('Core/LevelTime','Notify','static void RaiseLevelChanged(TimeOfDay time)')
    for name,stage in [('SunDust','Dust'),('BeamTime','BeamTime'),('FarSilhouette','Silhouette')]:
        wrap('Rendering/Boullee'+name,stage,'void OnLevelChanged(TimeOfDay _)','_')
    wrap('Rendering/BoulleeNightStarCrown','Crown','void OnTimeChanged(TimeOfDay _)','_')
    wrap('Audio/AmbientDirector','Ambient','void OnTimeChanged(TimeOfDay time)')
    wrap('Rendering/BoulleeNightLight','NightLight','void OnLevelTimeChanged(TimeOfDay time)')
    wrap(hall,'HallEvent','void OnLevelTimeChanged(TimeOfDay time)')
    anchor='figure.SetNightState(f.PresentAt(time), met, missing);\n            }\n            '
    patch('Puzzles/AnamorphSystem',anchor+'SyncGraph();\n            Physics.SyncTransforms();',
          anchor+span('Graph','SyncGraph();')+'\n            Physics.SyncTransforms();')
    for stage,code in [('BeamPower','graph.RecomputePowered();'),('BeamNotify','Recomputed?.Invoke();')]:
        patch('Puzzles/LightBeamSystem',code,span(stage,code))

    s = 'Puzzles/ShadowSurface'
    patch(s,'        void Recompute()',CACHE)
    patch(s,'''m_Solid = Model.SolidNow(Yaw, boxes);
            if (m_Shown != null) m_Shown = Model.SolidNow(ShownYaw, boxes);
            RebuildColliders();''', span('Solid','''bool cache = global::NullSpace.Newton23.Newton25 && Model.CurrentTime == TimeOfDay.Day
                && Model.PresentNow && m_Shown == null;
            bool hit = cache && V25Match(boxes);
            if (hit)
            {
                '''+span('CellsHit','m_Solid = v25Cells;')+'''
                if (global::NullSpace.Newton23.Audit25) V25Audit(boxes);
            }
            else m_Solid = Model.SolidNow(Yaw, boxes);
            if (m_Shown != null) m_Shown = Model.SolidNow(ShownYaw, boxes);''')+
          '\n            '+span('Colliders','RebuildColliders(cache, hit, boxes);'))
    patch(s,'void RebuildColliders()', 'void RebuildColliders(bool cache, bool hit, List<(Vector3 center, Vector3 size)> boxes)')
    old='Spatial.ShadowBridgeMath.MergeRects(m_Solid, grid.Nx, grid.Nz);'
    patch(s, old, 'hit ? v25Rects : '+old+'''
            if (cache && !hit)
            {
                v25Model = Model;
                v25Yaw = Yaw;
                v25Light = Model.LightAtYaw(Yaw);
                v25Cells = m_Solid;
                v25Rects = rects;
                v25Casters = boxes;
            }''')
    patch(s,'UploadMask();\n            RecomputeCount++;',
          span('Upload','UploadMask();')+'\n            RecomputeCount++;')
    return changed


if __name__ == '__main__':
    root = Path(sys.argv[1]).resolve()
    if (root != Path(__file__).resolve().parents[3]/'Builds/Visual25/StudyProject'
            or (root/'.git').exists() or (root/'Temp/UnityLockfile').exists()):
        raise RuntimeError('requires offline Visual25 StudyProject')
    changes = inject(root/'Assets/_Project/Scripts')
    if any(not p.resolve().is_relative_to(root) or p.is_symlink() or p.stat().st_nlink!=1 for p in changes):
        raise RuntimeError('linked script paths')
    for path, data in changes.items():
        path.write_bytes(data.encode())
        print('Newton25',path.relative_to(root))
