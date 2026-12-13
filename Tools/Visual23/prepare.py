"""Inject the C5-only A/B and trace into a disposable build. Never edit source assets."""
from pathlib import Path
import sys

TOOL = Path(__file__).resolve().parent
SOURCE = TOOL.parents[1]
TRACE = 'global::NullSpace.Newton23'


def inject(scripts):
    modified = {}
    def patch(name, old, new):
        p = scripts/(name+'.cs')
        if p not in modified:
            modified[p] = p.read_bytes().decode('utf8')
        src = modified[p]
        if src.count(old) != 1:
            raise ValueError('V23 anchor changed: '+name+' '+old)
        modified[p] = src.replace(old,new)
    def begin(label):
        return 'long v23'+label+' = '+TRACE+'.Start();'
    def end(label):
        return TRACE+'.Stop('+TRACE+'.Stage.'+label+', v23'+label+');'
    def surround(name, label, old, indent=12):
        pad = '\n'+' '*indent
        patch(name,old,begin(label)+pad+old+pad+end(label))

    # The default path still uses each original lookup. The study captures the owner
    # of each baked reflection probe once. No queue, face masks or render order change.
    probes = 'Rendering/BoulleeProbeCapture'
    patch(probes,'readonly Queue<int> m_Pending', 'RoomShell[] v23Owners;\n        readonly Queue<int> m_Pending')
    patch(probes,'m_Cubes = new RenderTexture[probes.Length];','''m_Cubes = new RenderTexture[probes.Length];
            if (global::NullSpace.Newton23.Study)
            {
                v23Owners = new RoomShell[probes.Length];
                for (int i = 0; i < probes.Length; ++i)
                    if (probes[i] != null) v23Owners[i] = probes[i].GetComponentInParent<RoomShell>();
            }''')
    patch(probes,'probes[i].GetComponentInParent<RoomShell>() == room',
          '(v23Owners == null ? probes[i].GetComponentInParent<RoomShell>() : v23Owners[i]) == room')
    patch(probes,'RoomShell room = probe.GetComponentInParent<RoomShell>();',
          'RoomShell room = v23Owners == null ? probe.GetComponentInParent<RoomShell>() : v23Owners[i];')
    surround(probes, 'Probe', 'Capture(m_Pending.Dequeue());')
    hall = 'Rendering/BoulleeHallVariant'
    patch(hall,'        void Awake()\n        {', '''        // H1 only. Lift the stone behind the recessed type using existing SH,
        // restoring the exact previous property block for daytime and captures.
        Renderer[] v23Plates;
        MaterialPropertyBlock[] v23Old, v23Night;
        void V23FindPlates()
        {
            if (!global::NullSpace.Newton23.Plate || RoomId != "Room_H1") return;
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (string door in new[] {"Socket_H1_D", "Socket_H1_S"})
            {
                var parent = room.transform.Find("DoorSockets/" + door + "/Nameplate/StylePlate");
                if (parent == null) continue;
                foreach (var part in parent.GetComponentsInChildren<MeshRenderer>(true))
                    if (part.sharedMaterial != null && part.sharedMaterial.HasProperty("_Ambient")) list.Add(part);
            }
            v23Plates = list.ToArray();
            v23Old = new MaterialPropertyBlock[list.Count];
            v23Night = new MaterialPropertyBlock[list.Count];
            for (int i=0; i<list.Count; ++i)
            {
                var part = list[i];
                var original = new MaterialPropertyBlock();
                part.GetPropertyBlock(original);
                v23Old[i] = original.isEmpty ? null : original;
                var block = new MaterialPropertyBlock();
                part.GetPropertyBlock(block);
                block.SetFloat("_Ambient", Mathf.Min(4f, 2.45f * part.sharedMaterial.GetFloat("_Ambient")));
                v23Night[i] = block;
            }
            Debug.Log($"[V23] H1 plaque renderers={list.Count}");
        }
        void V23Plates(bool night)
        {
            if (v23Plates == null) return;
            for (int i=0; i<v23Plates.Length; ++i)
                if (v23Plates[i] != null) v23Plates[i].SetPropertyBlock(night ? v23Night[i] : v23Old[i]);
        }

        void Awake()
        {
            V23FindPlates();''')
    patch(hall,'m_Applied = true;', 'm_Applied = true;\n            V23Plates(night);')
    surround(hall, 'Lookup', 'if (probes != null && room != null) probes.MarkRoom(room);')
    patch(hall,'m_Night = night;',begin('Hall')+'\n            m_Night = night;')
    tail = 'night ? mirrorNightIntensity : m_MirrorDayIntensity);'
    patch(hall,tail,tail+'\n            '+end('Hall'))
    surround('Rooms/DoorTraversalController','Arrival',
             'if (targetRoom != null) Arriving?.Invoke(targetRoom.RoomId, m_Target);')
    surround('Puzzles/NightDirector','Clock','Clock.Set(next);')
    surround('Puzzles/BuildTourShots','Link','ConnectResult r = graph.TryConnect(w[1], w[2]);',20)
    surround('Rendering/BoulleeMirrorReflection','Mirror',
             'try { m_Reflection.Render(); }\n            finally { face.enabled = was; }\n            LastRenderMs = m_Watch.Elapsed.TotalMilliseconds;')
    door = 'Rendering/MembraneThroughView'
    patch(door,'bool films = SetStandingFilms(position, socket);',
          begin('Preview')+'\n            bool films = SetStandingFilms(position, socket);')
    patch(door,'m_Capture.RenderToCubemap(target, faceMask);',
          begin('PreviewSubmit')+' m_Capture.RenderToCubemap(target, faceMask); '+end('PreviewSubmit'))
    patch(door,'if (films) RestoreStandingFilms();', 'if (films) RestoreStandingFilms();\n                '+end('Preview'))
    tour = 'Puzzles/BuildTour'
    patch(tour,'if (m_Phase == null) return;',TRACE+'.Sample(m_Phase);\n            if (m_Phase == null) return;')
    patch(tour,'if (m_Mode == "frontend") UiText.ReleaseInMemoryLanguage();',
          TRACE+'.Flush(m_Out);\n            if (m_Mode == "frontend") UiText.ReleaseInMemoryLanguage();')
    modified[scripts/(hall+'.cs')] += '\n'+(TOOL/'Newton23.cs').read_text()
    return modified


if __name__ == '__main__':
    root = Path(sys.argv[1]).resolve()
    if (root == SOURCE or (root/'.git').exists() or not (root/'Assets').is_dir()
            or (root/'Temp/UnityLockfile').exists()):
        raise RuntimeError('requires offline isolated Unity directory')
    changes = inject(root/'Assets/_Project/Scripts')
    if any(not p.resolve().is_relative_to(root) or p.is_symlink() for p in changes):
        raise RuntimeError('linked script paths')
    for path, data in changes.items():
        path.write_bytes(data.encode('utf8'))
        print('V23',path.relative_to(root))
