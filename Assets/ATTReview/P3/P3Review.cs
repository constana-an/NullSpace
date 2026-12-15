using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
namespace ATT {
public sealed class P3Review : MonoBehaviour {
    public static int target=3;
    void Update(){
        var k=Keyboard.current;
        if(k==null)return;
        for(int i=1;i<=7;i++){
            if(!k[(Key)((int)Key.Digit1+i-1)].wasPressedThisFrame)continue;
            target=i;
            int index=i==1?1:i==2?2:0;
            if(index!=SceneManager.GetActiveScene().buildIndex)SceneManager.LoadScene(index);
            else if(index==0)FindFirstObjectByType<ATTP3>().Jump(i);
            return;
        }
        if(k.rKey.wasPressedThisFrame && SceneManager.GetActiveScene().buildIndex==1){
            PlayerPrefs.DeleteKey("ATT_P3_Cafe");PlayerPrefs.Save();
        }
        if(k.f5Key.wasPressedThisFrame && SceneManager.GetActiveScene().buildIndex==1)
            FindFirstObjectByType<ATTCafe>().RecallCafe();
    }
    void LateUpdate(){
        if(SceneManager.GetActiveScene().buildIndex!=1)return;
        var cafe=FindFirstObjectByType<ATTCafe>();if(cafe)cafe.MarkCafe();
    }
}
public partial class ATTCafe {
    const string cafeKey="ATT_P3_Cafe";
    public void RecallCafe(){
        Restart();
        if(PlayerPrefs.GetInt(cafeKey)==1)SetPose(1);
        Physics.SyncTransforms();Show("已回到干砖上");
    }
    public void MarkCafe(){
        if(!motor||turning||!motor.IsGrounded)return;
        if(phase==1&&PlayerPrefs.GetInt(cafeKey)==0){
            PlayerPrefs.SetInt(cafeKey,1);PlayerPrefs.Save();
        }
    }
}
}
