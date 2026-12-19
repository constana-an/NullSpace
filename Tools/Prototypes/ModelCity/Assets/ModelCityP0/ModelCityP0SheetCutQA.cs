using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityP0
{
    void P3LFilmCityThreshold(string qa)
    {
        if(!P3LSheetProofFrames.Enabled)return;
        var folio=GameObject.Find("P3L folio visible through original pencil-canyon red door");
        if(!folio||!AtStudyGate()||Body.position.x<85.60f)throw new InvalidOperationException("Q04 native shot must be on the real red frame after solving the pencil bridge.");
        using var film=new P3LSheetProofFrames(playerCamera,Path.Combine(qa,"movie-p3l-door"));
        var r=folio.GetComponent<MeshRenderer>();var eye=Body.position;
        for(int i=0;i<26;i++){
           float j=Mathf.SmoothStep(0,1,i/25f);
           Body.rotation=Quaternion.Euler(0,Mathf.Lerp(90,75,j),0);
           playerCamera.transform.localRotation=Quaternion.Euler(Mathf.Lerp(2,5,j),0,0);
           film.Frame();
        }
        int pix=film.Mask(r);
        if(pix<1850||Body.position!=eye)throw new InvalidOperationException($"The folded paper witness must be legible before original scene entry. {pix}");
        film.Still(Path.Combine(qa,"p3l-before-red-door.jpg"));
        File.WriteAllText(Path.Combine(qa,"p3l-city-native.txt"),FormattableString.Invariant($"PASS: {film.Count} actual native held frames at original completed red threshold {eye:F4}, shared folio mesh vertices {r.GetComponent<MeshFilter>().sharedMesh.vertexCount}, visible {pix} px. A normal scene handoff still follows. No gameplay camera or viewpoint changes.\n"));
    }
}
