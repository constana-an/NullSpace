using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using NullSpace.Core;
namespace ATT {
public partial class ATTP4 {
    internal bool Hints5=>tips||w.completed;
    internal bool Reset5=>reset>0;
    internal void Reduced5(bool reduced){quiet=reduced;}
    internal string Hint5(){
        if(zone!=1||noticeFor>0||cafe.Moving)return Tip4();
        if(Feet.x> -198.65f&&!cafe.Raised)return "leave";
        if(cafe.AtWheel&&Feet.x<= -198.65f)return cafe.Raised?"back":"use";
        return cafe.Raised?"open":"guide";
    }
}
public partial class Meridian {
    public Font face;
    readonly Dictionary<string,string[]> lines=new Dictionary<string,string[]>();
    Label prompt,menu;
    VisualElement reticle;
    float until;
    string flash;
    bool English=>UiText.Language==UiLanguage.English;
    string Tr(string id)=>lines.TryGetValue(id,out var pair)?pair[English?2:1]:id;
    Label Strip(VisualElement parent,int size,int padding){
        var label=new Label();var s=label.style;
        s.maxWidth=Length.Percent(92);
        s.unityTextAlign=TextAnchor.MiddleCenter;
        s.unityFontDefinition=FontDefinition.FromFont(face);s.unityFont=face;
        s.fontSize=size;s.color=new Color(1,.965f,.872f);
        s.whiteSpace=WhiteSpace.Normal;
        s.backgroundColor=new Color(.021f,.098f,.129f,.91f);
        s.borderTopWidth=2;s.borderTopColor=new Color(.863f,.675f,.387f);
        s.paddingTop=s.paddingBottom=padding;s.paddingLeft=s.paddingRight=padding*2;
        s.position=Position.Absolute;parent.Add(label);return label;
    }
    partial void BeginHud(){
        foreach(var row in words.text.Split('\n')){
            var cells=row.TrimEnd('\r').Split('|');if(cells.Length==3)lines.Add(cells[0],cells);
        }
        if(chapter.Campaign12){
            chapter.Reduced5(PlayerPrefs.GetInt("ATT5.Reduced",0)==1);
        }
        else if(automatic)UiText.UseInMemoryLanguage(UiLanguage.Chinese);
        else{
            var preferred=PlayerPrefs.GetInt("ATT5.EN",0)==1?UiLanguage.English:UiLanguage.Chinese;
            if(chapter.nine)UiText.UseInMemoryLanguage(preferred);
            else UiText.Language=preferred;
            chapter.Reduced5(PlayerPrefs.GetInt("ATT5.Reduced",0)==1);
            chapter.Cost5(PlayerPrefs.GetInt("ATT5.Low",0)==1);
        }
        var root=GetComponent<UIDocument>().rootVisualElement;
        root.style.alignItems=Align.Center;root.style.justifyContent=Justify.Center;
        prompt=Strip(root,23,11);prompt.style.bottom=Length.Percent(6);
        menu=Strip(root,25,32);
        reticle=new VisualElement();reticle.style.width=reticle.style.height=5;
        reticle.style.backgroundColor=new Color(1,.94f,.84f,.86f);
        reticle.style.borderBottomWidth=1;reticle.style.borderBottomColor=new Color(.08f,.16f,.19f);
        root.Add(reticle);
        flash="start";until=Time.unscaledTime+4;DrawHud();
    }
    partial void Controls5(){
        var k=Keyboard.current;if(k==null)return;
        if(k.lKey.wasPressedThisFrame){
            UiText.Language=English?UiLanguage.Chinese:UiLanguage.English;
            if(!chapter.Campaign12)PlayerPrefs.SetInt("ATT5.EN",English?1:0);
        }
        if(k.nKey.wasPressedThisFrame){
            muted=!muted;AudioListener.volume=muted?0:previousVolume;
            PlayerPrefs.SetInt("ATT5.Mute",muted?1:0);
            flash=muted?"muted":"sound";until=Time.unscaledTime+2;
        }
        if(k.mKey.wasPressedThisFrame||k.vKey.wasPressedThisFrame){
            if(chapter.Paused5){
                if(k.mKey.wasPressedThisFrame)chapter.Reduced5(!chapter.Quiet5);
                if(k.vKey.wasPressedThisFrame)chapter.Cost5(!chapter.Simple5);
            }
            until=0;
            PlayerPrefs.SetInt("ATT5.Reduced",chapter.Quiet5?1:0);
            PlayerPrefs.SetInt("ATT5.Low",chapter.Simple5?1:0);
        }
        if(k.wKey.isPressed||k.eKey.isPressed)until=0;
    }
    IEnumerator Measure5(){
        var settings=GetComponent<UIDocument>().panelSettings;
        var target=new RenderTexture(1280,720,24);
        target.Create();settings.targetTexture=target;
        prompt.style.display=reticle.style.display=DisplayStyle.None;
        menu.style.display=DisplayStyle.Flex;
        foreach(var language in new[]{UiLanguage.Chinese,UiLanguage.English}){
            UiText.Language=language;menu.text=Menu5();
            yield return null;yield return null;yield return null;
            var root=menu.parent.contentRect;
            Debug.Log("ATT_P5_HUD "+language+" "+menu.layout+" in "+root+" labels="+lines.Count);
            if(menu.layout.width<=0||menu.layout.height<=0||menu.layout.xMin<0||menu.layout.yMin<0||
                menu.layout.xMax>root.width+1||menu.layout.yMax>root.height+1)Debug.LogError("ATT_P5_HUD overflow");
        }
        settings.targetTexture=null;target.Release();Destroy(target);
    }
    string Menu5()=>Tr("pause")+"\n\n"+Tr("walk")+"\n"+Tr("prefs")+"\n"+Tr("resume")+"\n\n"+
        Tr(chapter.Quiet5?"still":"normal")+"   /   "+Tr(chapter.Simple5?"low":"high")+"   /   "+Tr(muted?"muted":"sound")+"\n\n"+(chapter.nine&&chapter.Preview8?(English?"Read-only preview":"预览中，主线进度不变"):Tr(chapter.Reset5?"reset":"restart"));
    partial void DrawHud(){
        bool pause=chapter.Paused5;
        menu.style.display=pause?DisplayStyle.Flex:DisplayStyle.None;
        bool show=!pause&&chapter.Hints5;
        prompt.style.display=reticle.style.display=show?DisplayStyle.Flex:DisplayStyle.None;
        if(pause)menu.text=Menu5();
        if(show)prompt.text=Tr(Time.unscaledTime<until?flash:chapter.Hint5());
    }
}
}
