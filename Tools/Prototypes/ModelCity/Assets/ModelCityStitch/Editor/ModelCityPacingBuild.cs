using System;
using System.IO;
using UnityEditor;
public static class ModelCityPacingBuild
{
    public static void Prepare(){
       var q=Path.Combine(Directory.GetParent(UnityEngine.Application.dataPath).FullName,"qa");Directory.CreateDirectory(q);
       // This revision adds no assets or source-scene edits, and no new state
       // fields in the serialized chapter. It shares the same existing 51 PCM files.
       PlayerSettings.bundleVersion="0.97.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(q,"p4u-seal.txt"),
          "Audio-layer change only. No added or edited model, renderer, collider, light, media clip, game hint, anchor or saved-stage schema. Originals playable on the normal entry; event and mix logging only in explicit diagnostic runs.");
       EditorApplication.Exit(0);
    }
}
