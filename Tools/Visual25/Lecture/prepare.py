"""Apply the LT candidate to a closed V25 study project. Never edit the working game's Assets."""
from pathlib import Path
import json
import shutil
import sys
from layout import STUDY, VARIANT, HERE, ROOT

A = Path('Assets/_Project')
E = A/'Scripts/Editor'


def replace(text, old, new):
    if text.count(old) != 1:
        raise ValueError(old)
    return text.replace(old,new)


def study(text):
    text = replace(text, "                    Lecture(s);",
                   "                    LectureRake.Install(ctx.Rooms[room.roomId]);\n                    Lecture(s);")
    a = text.index('            light.Face(new Vector3(0, 0, 3.828f)')
    b = text.index('        static void Lecture(',a)
    text = text[:a]+"""            // Flush shadow at the two first risers. Window sun on the seats is in the mesh shader.
            foreach (float side in new[] { -1f, 1f })
            {
                light.Quad(new Vector3(-.544f,.012f,side*.8f), new Vector3(-.544f,.012f,side*3.82f),
                    new Vector3(-.303f,.012f,side*3.82f), new Vector3(-.303f,.012f,side*.74f), cool, clear);
            }
            light.Save(room, "Lectern", true, group: "SchoolStudy");
        }

"""+text[b:]
    text = text[:text.index('            for (int j = 0; j < 3; ++j)',text.index('        static void Lecture('))]
    return text.replace(' and the three stepped desks',' on the lectern')+'        }\n    }\n}\n'


def tests(text):
    a = text.index('                    for (int row = 0; row < 3; ++row)',text.index('&& label == "SchoolStudy Air"'))
    b = text.index('                }\n                foreach (var sheet',a)
    return text[:a]+"""                    // The old three floating panes must be gone. Validate both banks, including collisions.
                    Assert.AreEqual(4, light.vertices.Count(v => Mathf.Abs(v.x+.544f)<.001f && v.y<.02f));
                    var room = sheets.Single().transform.parent;
                    var mesh = room.Find("Geometry/LT Fixed Rake").GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, mesh.subMeshCount);
                    Assert.Less(mesh.triangles.Length/3, 16000);
                    var colliders = room.GetComponentsInChildren<BoxCollider>(true);
                    for (int row=0; row<4; ++row)
                    {
                        float h = (row+1)*.30f+.75f;
                        foreach (int sign in new[] {-1,1})
                        {
                            Assert.IsTrue(mesh.vertices.Any(v => Mathf.Abs(v.y-h)<.001f && sign*v.z>3.65f
                                && Mathf.Abs(v.x+.71f+row*.825f)<.18f));
                            string id = "LT_Seats_"+(sign<0?"S":"N")+(row+1)+"Desk";
                            Assert.IsTrue(colliders.Any(c => c.name.Contains(id)),id);
                        }
                    }
                    for (int i=1;i<=8;i++)
                    {
                        var tread=colliders.Single(c => c.name.Contains("LT_Seats_Step"+i));
                        Assert.AreEqual(.15f*i,room.InverseTransformPoint(tread.transform.TransformPoint(
                            tread.center+Vector3.up*tread.size.y*.5f)).y,.002f);
                    }
"""+text[b:]


def generation_paths():
    # Both the menu and the player build a chapter scene. Audit the same input in BuildSceneGuard.
    for script in ('MenuBackdropScenes.cs','BuildSceneGuard.cs'):
        p = STUDY/E/script
        text = (ROOT/E/script).read_text()
        for field in (['v.LevelId'] if script.startswith("Menu") else ['levelId','v.LevelId']):
            path = '$"{LevelSceneGenerator.LevelsFolder}/{' + field + '}.json"'
            text = replace(text,path,'('+field+' == "Level_C4_School" ? "' + VARIANT.as_posix() + '" : '+path+')')
        p.write_text(text)


def apply(raw):
    if (STUDY/'.git').exists() or (STUDY/'Temp/UnityLockfile').exists() or not (STUDY/VARIANT).is_file():
        raise RuntimeError(STUDY)
    target = STUDY/VARIANT.parent
    if (target/'rake.bytes').exists():
        raise FileExistsError(target)
    src = {p:(STUDY/p).read_text() for p in [E/'SchoolStudy.cs', E/'LevelSceneGenerator.cs',
        A/'Tests/EditMode/ChapterDetailsTests.cs', A/'Data/Styles/ArtParts.json']}
    edits = {}
    script = E/'LevelSceneGenerator.cs'
    marker = '            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(jsonPath));'
    edits[script] = replace(src[script],marker,'''            if (jsonPath == LevelsFolder + "/Level_C4_School.json")
                jsonPath = "Assets/_Project/Data/Lecture/Level_C4_School.json";
'''+marker)
    # The original boards and lectern retain their authored wood, chalk and brass.
    parts = A/'Data/Styles/ArtParts.json'
    old = [s for s in src[parts].splitlines(True) if '"model": "C4LTRework/SM_LTF_Seating"' in s]
    assert len(old)==1
    edits[parts]=replace(src[parts],old[0],'')
    json.loads(edits[parts])
    edits[E/'SchoolStudy.cs']=study(src[E/'SchoolStudy.cs'])
    test = A/'Tests/EditMode/ChapterDetailsTests.cs'
    edits[test]=tests(src[test])
    shader = (STUDY/A/'Art/Shaders/SHD_FirstLight.shader').read_text()
    shader = shader[:shader.index('            float4 _BoulleePoolColour;')]
    shader = replace(shader,'NullSpace/Opening/Enamel','NullSpace/School/Lecture')
    edits[VARIANT.parent/'Lecture.shader']=shader+(HERE/'Lighting.hlsl').read_text()
    edits[E/'LectureRake.cs']=(HERE/'LectureRake.cs.txt').read_text()
    edits[A/'Scripts/Puzzles/LectureVisit.cs']=(HERE/'LectureVisit.cs.txt').read_text()
    for p, contents in edits.items():
        (STUDY/p).write_text(contents)
        print(p)
    generation_paths()
    import sweep
    sweep.apply()
    shutil.copyfile(raw,target/'rake.bytes')


if __name__ == '__main__':
    apply(Path(sys.argv[1]))
