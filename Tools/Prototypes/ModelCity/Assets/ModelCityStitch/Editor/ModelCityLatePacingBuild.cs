using System.IO;
using UnityEditor;
public static class ModelCityLatePacingBuild
{
    public static void Prepare(){
       var q=Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
       PlayerSettings.bundleVersion="0.98.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(q,"p4v-seal.txt"),
          "Audio routing only. Same existing PCM assets, scenes, saved state, anchor handling, hints, collision, camera and physical states. Explicit paper support and cargo commits are real state transitions; open route relocation emits no fictional hinge.");
       EditorApplication.Exit(0);
    }
}
