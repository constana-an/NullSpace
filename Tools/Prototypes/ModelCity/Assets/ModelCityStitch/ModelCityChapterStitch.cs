using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Isolated development runner only. Never loads or writes either candidate's save file.
public static class ModelCityChapterStitch
{
    public const string Identifier = "com.nullspace.modelcity.p3samedesk";
    public const string CityScene = "ModelCity_P0";
    public const string PairScene = "Q05_Q06_LinkedStudy";
    const int Schema = 1;
    [Serializable] sealed class Checkpoint
    {
        public int schema = Schema;
        public string activeRoom = CityScene;
        public string city = "";
        public string pair = "";
    }

    public static bool Active => Application.identifier == Identifier;
    public static bool Test => !string.IsNullOrEmpty(Phase);
    public static string Phase { get; private set; }
    public static string CityJson => state.city;
    public static string PairJson => state.pair;
    public static bool NextIsPair => state.activeRoom == PairScene;
    public static string Report => Path.Combine(qaFolder, Phase + ".txt");
    static Checkpoint state = new Checkpoint();
    static string qaFolder;
    static bool switching;
    static string FilePath => Test ? Path.Combine(qaFolder,"chapter.json") :
        Path.Combine(Application.persistentDataPath,"chapter-stitch-v1.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (!Active) return;
        state = new Checkpoint();
        switching = false;
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args,"-city-seam-check");
        if (i >= 0 && i + 2 < args.Length) {
            Phase = args[i+1];
            qaFolder = args[i+2];
            Directory.CreateDirectory(qaFolder);
        }
        try
        {
            if (!File.Exists(FilePath)) return;
            var candidate = JsonUtility.FromJson<Checkpoint>(File.ReadAllText(FilePath));
            if (Valid(candidate)) state = candidate;
        }
        catch (ArgumentException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static bool Valid(Checkpoint value)
    {
        if (value == null || value.schema != Schema
            || (value.activeRoom != CityScene && value.activeRoom != PairScene)) return false;
        if (!string.IsNullOrEmpty(value.city)) {
            var progress = JsonUtility.FromJson<ModelCityP0.Progress>(value.city);
            if (progress == null || progress.stage < 0 || progress.stage > 11) return false;
            if (value.activeRoom == PairScene && (progress.stage != 11 || progress.at != "end"))
                return false;
        } else if (value.activeRoom == PairScene) return false;
        return true;
    }

    static bool Commit(Checkpoint next)
    {
        try
        {
            if (!Valid(next)) return false;
            string target = FilePath, pending = target + ".new";
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllText(pending, JsonUtility.ToJson(next,true));
            if (File.Exists(target)) File.Replace(pending,target,null);
            else File.Move(pending,target);
            state = next;
            return true;
        }
        catch (IOException ex) { Debug.LogWarning("Seam save: " + ex.Message); }
        catch (UnauthorizedAccessException ex) { Debug.LogWarning("Seam save: " + ex.Message); }
        catch (ArgumentException ex) { Debug.LogWarning("Seam save: " + ex.Message); }
        return false;
    }

    static Checkpoint With(string room, string city, string pair) =>
        new Checkpoint { activeRoom = room, city = city, pair = pair };

    static void Open(string name)
    {
        switching = true;
        SceneManager.LoadScene(name,LoadSceneMode.Single);
    }

    public static void Arrived() => switching = false;
    public static void ReadSavedRoom() { if (!switching && NextIsPair) Open(PairScene); }
    public static bool SaveCity(string json) => switching || state.city == json ||
        Commit(With(CityScene,json,state.pair));
    public static bool SavePair(string json) => switching || state.pair == json ||
        Commit(With(PairScene,state.city,json));
    public static bool RestartCity(string freshState) =>
        !switching && Commit(With(CityScene,freshState,""));

    public static bool Forward(ModelCityP0 city)
    {
        if (!Active || switching || !city.AtStudyGate() ||
            !Commit(With(PairScene,city.StudyDoorCheckpoint(),state.pair))) return false;
        ModelCitySound.Cue("workshop_return",city.Body.position+city.Body.forward*.62f+Vector3.up*.85f,city.playerCamera,.73f,.99f,"red_gate_to_glass");
        Open(PairScene);
        return true;
    }

    public static bool Back(ModelCityQ056 pair)
    {
        if (!Active || switching || !pair.AtCityGate ||
            !Commit(With(CityScene,state.city,pair.Encode()))) return false;
        Open(CityScene);
        return true;
    }

    public static void ProfileFixture(string name)
    {
        if(Test && Phase=="beyond" && (Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3u-film")>=0||Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p3v-film")>=0))
            File.Copy(FilePath,Path.Combine(qaFolder,"profile-"+name+".json"),true);
    }

    public static void Finish(int code,string proof)
    {
        File.WriteAllText(Report,proof + "\n");
        Application.Quit(code);
    }
}
