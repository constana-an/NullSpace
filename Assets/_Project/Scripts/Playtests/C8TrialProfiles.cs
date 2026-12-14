using System;
using System.IO;
using System.Linq;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.Playtests
{
    // This scene uses the campaign layout, but has no chapter entry, campaign save or autoplay.
    public sealed partial class C8Trial
    {
        public const string ArtTrialId = "C8_P51";
        bool profiles;
        string profileFolder;
        string[] profileIds = Array.Empty<string>();
        int profileIndex;
        Button cycle;
        Label localNote;

        void OpenProfiles()
        {
            profileFolder = Path.Combine(Application.persistentDataPath,"Playtests");
#if UNITY_EDITOR
            if (TestPath != null) profileFolder = TestPath;
#endif
            record = true;
            Apply(LakeStart());
            ready = true;
            GamePause.Changed += PauseChanged;
            GamePause.BackHandler = Back;
            GamePause.SubScreenOpen = InWelcome;
            GamePause.Pause();
            ShowProfiles();
        }

        void ShowProfiles()
        {
            welcome = true;
            RunId = journal = SavePath = null;
            pending = null;
            profileIds = Array.Empty<string>();
            profileIndex = 0;
            try
            {
                Directory.CreateDirectory(profileFolder);
                // Also recover a first save interrupted just before the atomic rename.
                profileIds = Directory.EnumerateFiles(profileFolder,"*.json*")
                    .Select(Path.GetFileName)
                    .Where(name => name.Length >= 32 && (name.Substring(32) == ".json" ||
                                   name.Substring(32) == ".json"+SafeFile.TempSuffix))
                    .Select(name => name.Substring(0,32))
                    .Where(id => Guid.TryParseExact(id,"N",out _))
                    .Distinct()
                    .OrderByDescending(id => File.GetLastWriteTimeUtc(Path.Combine(profileFolder,id+".json")))
                    .ThenBy(id => id,StringComparer.Ordinal).ToArray();
                SaveFailed = false;
                if (profileIds.Length > 0) SelectProfile(0);
            }
            catch (Exception e)
            {
                SaveFailed = true;
                Debug.LogWarning("[C8 trial] Cannot list profiles: " + e.Message);
            }
            // New participants should never resume someone else's run by pressing Enter.
            fresh.Focus();
        }

        void SelectProfile(int index)
        {
            profileIndex = index;
            string id = profileIds[index];
            pending = null;
            SavePath = Path.Combine(profileFolder,id+".json");
            try
            {
                var path = SafeFile.ReadablePath(SavePath);
                if (path == null) throw new FileNotFoundException();
                var state = JsonUtility.FromJson<Snapshot>(File.ReadAllText(path));
                if (state.run != id || !state.Valid(layout,true,true,true))
                    throw new InvalidDataException("Wrong profile or layout");
                pending = state;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[C8 trial] Could not read " + id + ": " + e.Message);
            }
        }

        void SwitchPlayer()
        {
            ClearHelp();
            Flush(true);
            if (SaveFailed) return;
            LogEvent("switch");
            framing = null;
            aimed = null;
            ShowProfiles();
        }

        void SetupProfiles(Func<Action,Button> item)
        {
            cycle = item(() => {
                if (welcome && profileIds.Length > 1)
                    SelectProfile((profileIndex+1)%profileIds.Length);
            });
            cycle.name = "OtherSave";
            localNote = new Label();
            localNote.style.fontSize = 19;
            localNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            localNote.style.color = NullSpacePalette.Ivory;
            localNote.style.marginTop = 9;
        }

        static string ShortId(string id) => id.Substring(0,8).ToUpperInvariant();

        void DrawProfiles()
        {
            localNote.text = UiText.Get("c8.local");
            cycle.style.display = welcome && profileIds.Length > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            cycle.text = UiText.Get("c8.otherSave") + $"    {profileIndex+1} / {profileIds.Length}";
            if (!welcome)
            {
                fresh.text = UiText.Get("c8.switch");
                if (!SaveFailed) caption.text = UiText.Get("c8.trialId",ShortId(RunId));
            }
            else if (profileIds.Length > 0)
            {
                string id = ShortId(profileIds[profileIndex]);
                resume.text = UiText.Get("c8.resumeId",id);
                if (!pending.HasValue) caption.text = UiText.Get("c8.unreadable",id);
            }
        }
    }
}
