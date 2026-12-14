"""Build-only check: a new process must load the saved chapter through the menu."""
from pathlib import Path
import sys
root=Path(sys.argv[1]).resolve()
assert root==Path(__file__).resolve().parents[2]/'Builds/Visual25/StudyProject'
assert not (root/'.git').exists() and not (root/'Temp/UnityLockfile').exists()
p=root/'Assets/_Project/Scripts/Puzzles/BuildTour.cs'
assert not p.is_symlink()
s=p.read_text()
def patch(old,new):
    global s
    assert s.count(old)==1,old
    s=s.replace(old,new)
patch('            progress.Clear();','            if (tour.m_Mode!="resume25") progress.Clear();')
patch('                "menu" => Menu(),','''                "resume25" => Resume25(),
                "menu" => Menu(),''')
patch('        IEnumerator Frontend()', '''        IEnumerator Resume25()
        {
            yield return Wait(3f);
            var menu=FindAnyObjectByType<MainMenuView>();
            var chapter=Chapters.All.Where(c=>c.IsPlayable).ElementAtOrDefault(m_Chapter-1);
            if (chapter==null || !menu || !menu.ContinueAvailable || menu.ContinueLevel!=chapter.Levels[0])
            { yield return Fail("wrong continue destination"); yield break; }
            Debug.Log("[Resume25] saved="+menu.ContinueLevel);
            yield return Shot("continue");
            yield return Wait(.5f);
            menu.ChooseContinue();
            yield return WaitForLevel();
            string scene=SceneManager.GetActiveScene().name;
            if (scene!=chapter.Levels[0] || !FindAnyObjectByType<PlayerMotor>() || GamePause.IsPaused)
            { yield return Fail("did not resume chapter"); yield break; }
            Debug.Log("[Resume25] loaded="+scene);
            yield return Shot("loaded");
            yield return Wait(1f);
        }

        IEnumerator Frontend()''')
p.write_text(s)
