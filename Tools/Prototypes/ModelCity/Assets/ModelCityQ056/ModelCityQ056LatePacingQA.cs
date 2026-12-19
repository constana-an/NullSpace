using System;
using System.IO;
public sealed partial class ModelCityQ056
{
    static bool P4VFilm=>Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p4v-film")>=0&&ModelCitySound.Trace;
    static int P4VCount(string what)=>ModelCitySound.ProofCount("p4v:"+what);
    static int P4VWrongLatch()=>ModelCitySound.ProofCount("latch_held");
    static void P4VProof(bool ok,string line){
        if(!P4VFilm)return;
        if(!ok)throw new InvalidOperationException("P4V "+line);
        string folder=Path.GetDirectoryName(ModelCityChapterStitch.Report);
        File.AppendAllText(Path.Combine(folder,"p4v-actual-action-proof.txt"),"PASS: "+line+Environment.NewLine);
    }
}
