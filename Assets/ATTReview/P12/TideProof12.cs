#if ATT_P12_REVIEW
using System;
using System.IO;
using System.Collections;
using NullSpace.Core;
using NullSpace.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
namespace ATT {
public sealed class TideProof12 : MonoBehaviour {
    public static bool Running {get;private set;}
    string dir,mode;
    const string Level=TideCampaign.LevelId;
    static GameProgress Progress=>GameProgress.Current;
    static MainMenuView Menu=>FindAnyObjectByType<MainMenuView>();
    static Harbour Game=>FindAnyObjectByType<Harbour>();
    static ATTP4 C=>Game.stage.coast.west.chapter;
    static string Active=>SceneManager.GetActiveScene().name;
    static int Wins=>Progress.Record(Level)?.completions??0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot(){
        var args=Environment.GetCommandLineArgs();
        int idx=Array.IndexOf(args,"-attP12");
        Running=(Application.isBatchMode||Array.IndexOf(args,"-attP12Capture")>=0)&&idx>=0&&args.Length>idx+2;
        if(Application.isBatchMode&&!Running)return;
        var host=new GameObject("B15 | QA");DontDestroyOnLoad(host);
        var t=host.AddComponent<TideProof12>();
        if(!Running)return;
        Application.runInBackground=true;
        t.dir=Path.GetFullPath(args[idx+1]);t.mode=args[idx+2];
        Directory.CreateDirectory(t.dir);
        GameProgress.FilePathOverride=Path.Combine(t.dir,"progress-test.json");GameProgress.Reload();
        UiText.UseInMemoryLanguage(UiLanguage.Chinese);
    }
    void Update(){
        if(Running||!Menu||Menu.SettingsOpen||Keyboard.current==null||!Keyboard.current.f9Key.wasPressedThisFrame)return;
        // A rehearsal has its own checkpoint, score and Continue target for this process.
        Rehearse(Path.Combine(Application.persistentDataPath,"Rehearsal"));
    }
    static void Rehearse(string root){
        if(!Progress.RetrySave()||!CheckpointStore.Retry())return;
        Directory.CreateDirectory(root);
        GameProgress.FilePathOverride=Path.Combine(root,"progress.json");GameProgress.Reload();
        if(!Progress.IsChapterCompleted("ch8"))Progress.MarkChapterCompleted("ch8");
        TideCampaign.Enter();
    }
    static void Check(bool ok,string id){
        if(!ok)throw new InvalidOperationException(id+" scene="+Active);
        Debug.Log("ATT_P12_CHECK "+id);
    }
    IEnumerator Start(){
        if(!Running)yield break;
        Debug.Log("ATT_P12_ID "+Application.buildGUID+" "+mode+" "+SystemInfo.graphicsDeviceName);
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        var job=Run();float end=Time.realtimeSinceStartup+180;
        while(true){
            try{
                if(Time.realtimeSinceStartup>end)throw new TimeoutException();
                if(!job.MoveNext())break;
            }catch(Exception e){Debug.LogError("ATT_P12_FAIL "+e);Application.Quit(12);yield break;}
            yield return job.Current;
        }
        Debug.Log("ATT_P12_PASS "+mode);Application.Quit();
    }
    void Shot(string id){
        if(!Application.isBatchMode)ScreenCapture.CaptureScreenshot(Path.Combine(dir,id+".png"));
    }
    static string Snapshot()=>File.ReadAllText(CheckpointStore.FilePath);
    static string Score()=>File.ReadAllText(GameProgress.FilePath);
    IEnumerator Run(){
        for(int i=0;i<12;i++)yield return null;
        Check(Menu&&Active==LevelSequence.MainMenuScene,"boot");
        var menu=Menu;
        if(mode=="entry"){
            Check(!Progress.HasContinue&&!menu.IsUnlocked(Level)&&!menu.ChooseLevel(Level)&&!TideCampaign.Enter(),"fresh-lock");
            foreach(var chapter in Chapters.All)if(chapter.Id!="ch9"&&chapter.Id!="ch8")Progress.MarkChapterCompleted(chapter.Id);
            Check(!menu.IsUnlocked(Level),"before-garden");
            Progress.MarkChapterCompleted("ch8");Progress.MarkReached(NullSpace.Playtests.C8Trial.LevelId);
            Check(!Progress.GameCompleted&&menu.IsUnlocked(Level)&&menu.ContinueLevel==NullSpace.Playtests.C8Trial.LevelId,"garden-remains-current");
            menu.ShowChapters(true);
            var root=menu.GetComponent<UIDocument>().rootVisualElement;
            var row=root.Q<Button>("menu-chapter-ch9");
            Check(row!=null,"chapter-button");
            for(int i=0;i<5;i++)yield return null;
            row.Focus();root.Q<ScrollView>("menu-chapter-list")?.ScrollTo(row);
            for(int i=0;i<18;i++)yield return null;
            Shot("01-Chapters");yield return null;yield return null;
            Check(menu.ChooseChapter("ch9")&&menu.RowText(Level).Contains("退潮之后"),"localized-selector");
            for(int i=0;i<9;i++)yield return null;
            Shot("02-Select");yield return null;yield return null;
            Check(menu.ChooseLevel(Level),"choose");
        }else if(mode=="rehearsal"){
            Progress.MarkReached(LevelSequence.First);
            string file=GameProgress.FilePath,original=Score(),checkpoint=CheckpointStore.FilePath;
            Rehearse(Path.Combine(dir,"Rehearsal"));
            while(Active!=Level)yield return null;
            yield return null;yield return null;
            Check(C.Tracking12&&CheckpointStore.Exists&&Progress.CurrentLevel==Level&&
                GameProgress.FilePath!=file&&File.ReadAllText(file)==original&&!File.Exists(checkpoint),"rehearsal-isolated");
            yield break;
        }else if(mode=="preview"){
            Progress.MarkReached(LevelSequence.First);
            var original=Score();
            LevelFlow.LoadLevel(Level);
            while(Active!=Level)yield return null;
            yield return null;yield return null;
            Check(!C.Tracking12&&C.Story.point=="Home"&&!CheckpointStore.Exists&&Score()==original,"direct-scene-read-only");
            yield break;
        }else if(mode=="repeat"){
            Check(menu.ChooseChapter("ch9")&&menu.ChooseLevel(Level),"select-again");
        }else{
            Check(menu.ContinueAvailable&&menu.ContinueLevel==Level,"continue-target");
            menu.ChooseContinue();
        }
        while(Active!=Level)yield return null;
        yield return null;yield return null;
        Check(C.Tracking12&&C.Campaign12&&Progress.CurrentLevel==Level,"in-campaign");
        if(mode=="entry"){
            Check(C.Story.point=="Home"&&Wins==0&&CheckpointStore.Exists,"first-checkpoint");
            C.Tick7(.35f);Game.stage.Frame8(Game,true,1);Game.stage.Cycle8(Game);
            for(int i=0;i<10;i++)yield return null;
            Shot("03-Home");yield return null;yield return null;
            C.Pause7(true);Game.stage.Cycle8(Game);
            for(int i=0;i<8;i++)yield return null;
            Shot("04-Pause");yield return null;yield return null;
            C.Pause7(false);
            foreach(int tick in C.Route8(false)){
                if(C.Story.point=="Open")break;
                if(tick%180==0)yield return null;
            }
            Check(C.Story.point=="Open"&&C.Story.open&&!C.Failed12,"cafe-saved");
        }else if(mode=="cafe"){
            Check(C.Story.point=="Open"&&C.Story.open&&Wins==0,"cafe-restored");
            C.Tick7(.3f);Game.stage.Frame8(Game,true,2);Game.stage.Cycle8(Game);
            for(int i=0;i<7;i++)yield return null;
            Shot("05-Continue");yield return null;yield return null;
        }else if(mode=="finish"){
            Check(C.Story.point=="Open","resume-before-route");
            C.Restart12();
            Check(C.Story.point=="Home"&&C.Moves12==0,"restart-chapter");
            foreach(int tick in C.Route8(false)){
                if(C.Story.point=="Last"&&!File.Exists(Path.Combine(dir,"before-win.json")))File.WriteAllText(Path.Combine(dir,"before-win.json"),Score());
                if(tick%180==0)yield return null;
            }
            Check(C.Story.completed&&C.Rescue7==0&&Wins==1&&!C.Failed12&&Progress.GameCompleted,"finish-once");
            Check(Progress.Record(Level).bestMoves==38&&C.Moves12==38,"action-par-"+C.Moves12);
            Game.stage.Frame8(Game,true,33);Game.stage.Cycle8(Game);
            for(int i=0;i<9;i++)yield return null;
            Shot("06-Noon");yield return null;yield return null;
        }else if(mode=="recover"||mode=="complete"){
            Check(C.Story.completed&&Wins==1&&Progress.IsChapterCompleted("ch9")&&Progress.GameCompleted,"resume-end-once");
            var a=Score();var b=Snapshot();
            Check(C.Load8(true)&&C.Armed7&&C.Preview8,"read-only-ebb");
            C.Tick7(.35f);Check(C.Gate7(),"pull");for(int i=0;i<1930;i++)C.Tick7(1f/60);
            Check(C.Story.states[4].dry&&a==Score()&&b==Snapshot(),"replay-preserves-both-files");
            Check(C.Load8()&&C.Story.completed&&Wins==1,"resume-without-duplicate");
        }else if(mode=="repeat"){
            Check(!C.Story.completed&&C.Story.point=="Home"&&Wins==1&&C.Moves12==0,"replay-keeps-best");
            foreach(int tick in C.Route8(true))if(tick%180==0)yield return null;
            Check(C.Story.completed&&C.Rescue7==0&&Wins==2&&Progress.Record(Level).bestMoves==38,"side-route-slower-keeps-best");
        }else throw new InvalidOperationException(mode);
        Check(C.Return12(),"back");
        while(Active!=LevelSequence.MainMenuScene)yield return null;
        for(int i=0;i<12;i++)yield return null;
        Check(Menu&&Menu.ContinueLevel==Level&&!GamePause.IsPaused&&Time.timeScale==1,"menu-restored");
        if(mode=="finish"){
            UiText.Language=UiLanguage.English;
            Menu.ShowChapters(true);Menu.ChooseChapter("ch9");
            Check(Menu.RowText(Level).Contains("AFTER THE TIDE"),"english-complete");
            for(int i=0;i<12;i++)yield return null;
            Shot("07-Results");yield return null;yield return null;
        }
    }
}
}
#endif
