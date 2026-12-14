#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    public sealed class C8P51Setup : IPrebuildSetup
    {
        public void Setup()
        {
            var scenes = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            builder.GetMethod("GenerateArtTrial").Invoke(null,null);
            CollectionAssert.AreEqual(scenes,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P51Setup))]
    public sealed class C8P51PlayTests
    {
        string root, previousProgress;
        UiLanguage previousLanguage;
        C8Courtyard yard;
        C8Trial Trial => yard.trial;
        Button Find(string id) => yard.hud.rootVisualElement.Q<Button>(id);

        [SetUp]
        public void Setup()
        {
            root = Path.Combine(Application.temporaryCachePath,"garden-"+System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            previousProgress = GameProgress.FilePathOverride;
            previousLanguage = UiText.Language;
            GameProgress.FilePathOverride = Path.Combine(root,"progress.json");
            File.WriteAllText(GameProgress.FilePath,"untouched progress");
            File.WriteAllText(CheckpointStore.FilePath,"untouched checkpoint");
            C8Trial.TestPath = Path.Combine(root,"Playtests");
        }

        [TearDown]
        public void TearDown()
        {
            GamePause.Resume();
            if (UiText.LanguageInMemory) UiText.Language = previousLanguage;
            C8Trial.TestPath = null;
            GameProgress.FilePathOverride = previousProgress;
            Directory.Delete(root,true);
        }

        IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P51.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return GameClock.WaitUnscaled(.25f);
            yard = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.IsFalse(yard.window.input.Level.InSequence);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.IsNull(Trial.RunId);
            Assert.IsTrue(Trial.layout.StartsWith("C8.1-"));
            Assert.IsTrue(yard.GetComponentsInChildren<Renderer>(true)
                .Any(r=>r.sharedMaterial && r.sharedMaterial.name=="NightPlaster"));
            GamePause.Back();
            Assert.IsTrue(GamePause.IsPaused);
        }

        IEnumerator Click(string id)
        {
            var button = Find(id);
            Assert.AreEqual(DisplayStyle.Flex,button.resolvedStyle.display,id);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return GameClock.WaitUnscaled(.12f);
        }

        IEnumerator Change()
        {
            GamePause.Pause();
            yield return GameClock.WaitUnscaled(.12f);
            yield return Click("NewTrial"); // During play this button saves and switches players.
            Assert.IsTrue(GamePause.IsPaused);
            Assert.IsNull(Trial.RunId);
        }

        [UnityTest]
        public IEnumerator ThreePlayersResumeSeparateSelectionsAfterReload()
        {
            yield return Open();
            var ids = new string[3];
            var pieces = new[] { Piece.Bridge, Piece.Stairs, Piece.None };
            for (int i=0;i<3;i++)
            {
                yield return Click("NewTrial");
                Assert.IsFalse(GamePause.IsPaused);
                Assert.AreEqual(C8Trial.Zone.Outside,Trial.SafeZone);
                Assert.AreEqual(Piece.None,yard.window.Current);
                Assert.IsFalse(Trial.SaveFailed);
                ids[i] = Trial.RunId;
                if (i<2) Assert.IsTrue(yard.window.TryCommit(pieces[i]));
                UiText.Language = i==1 ? UiLanguage.English : UiLanguage.Chinese;
                yield return Change();
            }
            Assert.AreEqual(3,ids.Distinct().Count());
            Assert.AreEqual(3,Directory.GetFiles(C8Trial.TestPath,"*.json").Length);
            yield return Open();
            foreach (int i in new[]{1,0,2})
            {
                for (int n=0;n<3 && !Find("Continue").text.Contains(ids[i][..8].ToUpperInvariant());n++)
                    yield return Click("OtherSave");
                yield return Click("Continue");
                Assert.AreEqual(ids[i],Trial.RunId);
                Assert.AreEqual(pieces[i],yard.window.Current);
                Assert.AreEqual(i==1 ? UiLanguage.English : UiLanguage.Chinese,UiText.Language);
                yield return Change();
                var logs = Directory.GetFiles(C8Trial.TestPath,"trial-*-"+ids[i]+".tsv");
                Assert.AreEqual(2,logs.Length);
                var rows = logs.SelectMany(File.ReadAllLines).Select(line=>line.Split('\t')).ToArray();
                Assert.IsTrue(rows.All(row=>row.Length==19));
                Assert.AreEqual(1,rows.Count(row=>row[1]=="start"));
                Assert.AreEqual(1,rows.Count(row=>row[1]=="resume"));
            }
            Assert.AreEqual("untouched progress",File.ReadAllText(GameProgress.FilePath));
            Assert.AreEqual("untouched checkpoint",File.ReadAllText(CheckpointStore.FilePath));
        }

        [UnityTest]
        public IEnumerator InterruptedFirstWriteRecoversAndMismatchedIdCannotReplaceAnotherSave()
        {
            yield return Open();
            yield return Click("NewTrial");
            string path=Trial.SavePath, id=Trial.RunId;
            yield return Change();
            File.Move(path,path+SafeFile.TempSuffix);
            yield return Open();
            yield return Click("Continue");
            Assert.AreEqual(id,Trial.RunId);
            yield return Change();
            Assert.IsTrue(File.Exists(path));
            string bad=Path.Combine(C8Trial.TestPath,System.Guid.NewGuid().ToString("N")+".json");
            File.Copy(path,bad);
            string original=File.ReadAllText(bad);
            File.SetLastWriteTimeUtc(bad,System.DateTime.UtcNow.AddMinutes(1));
            yield return Open();
            Assert.AreEqual(DisplayStyle.None,Find("Continue").resolvedStyle.display);
            yield return Click("OtherSave");
            yield return Click("Continue");
            Assert.AreEqual(id,Trial.RunId);
            Assert.AreEqual(original,File.ReadAllText(bad));
        }
    }
}
#endif
