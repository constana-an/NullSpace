using System;
using System.Collections;
using System.IO;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATT {
public partial class ATTP4 {
    [Serializable] internal sealed class TideSave {
        public string levelId,layoutHash,main,ebb;
        public int wins,moves;
        public float seconds;
    }
    const string Layout12="ATT.12.1";
    internal bool Campaign12 {get;private set;}
    internal bool Tracking12=>profile12!=null&&GameProgress.FilePath==profile12;
    internal bool Failed12=>pending12!=null||Tracking12&&(CheckpointStore.WriteFailed||GameProgress.Current.WriteFailed);
    internal int Moves12=>run12.moves;
    string profile12;
    TideSave run12,pending12;
    int Wins12=>GameProgress.Current.Record(TideCampaign.LevelId)?.completions??0;
    bool restart12;

    internal void Bind12(bool autoplay){
        Campaign12=true;
        LevelFlow.TakePendingFadeIn();
        if(TideCampaign.Consume(out restart12)||autoplay)profile12=GameProgress.FilePath;
    }
    TideSave New12()=>new TideSave{
        levelId=TideCampaign.LevelId,layoutHash=Layout12,main=JsonUtility.ToJson(Fresh9()),ebb="",
        wins=Tracking12?Wins12:0
    };
    bool Read12(out TideSave data){
        data=null;
        if(!Tracking12||!CheckpointStore.TryLoad(TideCampaign.LevelId,Layout12,out var raw,true))return false;
        try{
            var s=JsonUtility.FromJson<TideSave>(raw);
            if(s==null||s.moves<0||s.wins<0||!(s.seconds>=0)||float.IsInfinity(s.seconds))return false;
            Validate9(s.main,s.ebb);
            var state=ChapterSave.Parse(s.main);
            if(state.completed!=(state.point=="End"))return false;
            if(s.wins!=Wins12&&!(state.completed&&s.wins==Wins12-1))return false;
            data=s;
            return true;
        }catch(Exception e){Debug.LogWarning("[Tide] Invalid checkpoint "+e.GetType().Name);return false;}
    }
    // The snapshot precedes the score. A restored End can finish the interrupted
    // transaction once, without incrementing a previously recorded completion.
    bool Persist12(TideSave data){
        if(!Tracking12)return false;
        pending12=data;
        if(!CheckpointStore.Save(JsonUtility.ToJson(data)))return false;
        var p=GameProgress.Current;
        if(p.CurrentLevel!=TideCampaign.LevelId)p.MarkReached(TideCampaign.LevelId);
        if(ChapterSave.Parse(data.main).completed){
            if(Wins12==data.wins)p.MarkCompleted(TideCampaign.LevelId,data.seconds,data.moves);
            if(!p.IsChapterCompleted(TideCampaign.ChapterId))p.MarkChapterCompleted(TideCampaign.ChapterId);
        }
        if(!p.RetrySave())return false;
        pending12=null;
        return true;
    }
    internal bool Retry12(){
        if(!Failed12)return true;
        if(!Tracking12)return false;
        return pending12!=null?Persist12(pending12):CheckpointStore.Retry()&&GameProgress.Current.RetrySave();
    }
    internal bool Load12(bool before){
        if(!Retry12())return false;
        if(before){
            if(string.IsNullOrEmpty(run12?.ebb)){Tip("还没有退潮前的记录");return false;}
            replay=true;Restore4(ChapterSave.Parse(run12.ebb));return true;
        }
        bool fresh=restart12;
        restart12=false;
        bool resume=!fresh&&Read12(out run12);
        if(!resume)run12=New12();
        replay=false;prior9=run12.ebb;
        var state=ChapterSave.Parse(run12.main);
        Restore4(state);
        if(Tracking12&&(!resume||GameProgress.Current.CurrentLevel!=TideCampaign.LevelId||
            state.completed&&(Wins12==run12.wins||!GameProgress.Current.IsChapterCompleted(TideCampaign.ChapterId))))
            Persist12(run12);
        return true;
    }
    void Save12(string json,bool before){
        if(!Tracking12||replay)return;
        ChapterSave.Parse(json);
        if(before)run12.ebb=prior9=json;
        else run12.main=json;
        if(!Persist12(run12))Tip("保存失败");
    }
    internal void Restart12(){
        reset=0;
        if(replay||!Retry12())return;
        restart12=true;
        Load12(false);Pause4(false);
    }
    internal bool Return12(){
        if(!Retry12())return false;
        Pause4(false);
        Cursor.visible=true;Cursor.lockState=CursorLockMode.None;
        LevelFlow.LoadMainMenu();
        return true;
    }
}

public partial class Harbour : ITideRoute {
    bool driving12;
    public bool RoutePassed {get;private set;}
    public IEnumerator PlayRoute(){
        if(!C.Campaign12||!C.Tracking12||string.IsNullOrEmpty(GameProgress.FilePathOverride))yield break;
        driving12=true;
        int wins=GameProgress.Current.Record(TideCampaign.LevelId)?.completions??0;
        try{
            foreach(int tick in C.Route8(false))if(tick%180==0)yield return null;
            var record=GameProgress.Current.Record(TideCampaign.LevelId);
            RoutePassed=C.Story.completed&&C.Rescue7==0&&!C.Failed12&&record?.completions==wins+1&&
                        GameProgress.Current.IsChapterCompleted(TideCampaign.ChapterId);
        }finally{driving12=false;}
    }
    bool Start12(){
        if(gameObject.scene.name!=TideCampaign.LevelId)return false;
        bool auto=!string.IsNullOrEmpty(GameProgress.FilePathOverride)&&
            FindAnyObjectByType<NullSpace.Puzzles.AutoplaySession>()!=null;
        C.Bind12(auto);
        batch=auto;
#if ATT_P12_REVIEW
        batch|=TideProof12.Running;
#endif
        stage.Start8(batch,Application.persistentDataPath);
        started=true;
        return true;
    }
}
public partial class Meridian {
    internal void Hud12(){
        string back=UiText.Get(chapter.Failed12?"c9.retry":"c9.home");
        if(chapter.Paused5){
            menu.text=Menu5()+"\n"+back;
            if(!chapter.Tracking12)menu.text+="\n"+UiText.Get("c9.preview");
        }else if(chapter.Failed12||chapter.Story.completed){
            prompt.style.display=UnityEngine.UIElements.DisplayStyle.Flex;
            prompt.text=chapter.Failed12?back:chapter.Preview8?(English?"F5  Return to story":"F5  返回主线"):
                UiText.Get("c9.done")+"    /    "+back;
        }
    }
}
}
