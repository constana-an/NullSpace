using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace NullSpace.Core
{
    /// <summary>
    /// Play-test builds distributed through itch.io (butler channels): on the main menu, ask itch for the version last
    /// pushed to this build's channel and, when it is newer than <see cref="Application.version"/>, let the menu offer a
    /// link to the download page. Notify only: the itch app (or a manual re-download) does the update; saves live in
    /// <see cref="Application.persistentDataPath"/> and the registry, outside the game folder, so they survive it.
    /// Config: <c>Resources/ReleaseChannel.json</c>. An empty <c>itchTarget</c> turns the check off. Never runs in the
    /// Editor, batch mode, <c>-autoplay</c> / <c>-tour</c>, or with <c>-noupdatecheck</c>. Any failure is silent.
    /// The only data sent is the channel name in the request URL (no player or device information).
    /// </summary>
    public static class UpdateCheck
    {
        public const string ConfigResource = "ReleaseChannel";

        [Serializable]
        public class Config
        {
            /// <summary>itch "user/game", e.g. <c>someone/null-space</c>. Empty = no update check.</summary>
            public string itchTarget = "";
            /// <summary>butler channel of the Windows build.</summary>
            public string windowsChannel = "windows";
            /// <summary>butler channel of the macOS build (empty = no check on macOS).</summary>
            public string macChannel = "";
            /// <summary>Page opened by the menu's update link.</summary>
            public string pageUrl = "";
        }

        [Serializable]
        class LatestResponse
        {
            public string latest;
        }

        public static Config LoadConfig()
        {
            var asset = Resources.Load<TextAsset>(ConfigResource);
            if (asset == null) return new Config();
            try { return JsonUtility.FromJson<Config>(asset.text) ?? new Config(); }
            catch (Exception) { return new Config(); }
        }

        /// <summary>The channel this player reads, or null when this platform has none.</summary>
        public static string ChannelFor(Config config, RuntimePlatform platform)
        {
            string channel = platform switch
            {
                RuntimePlatform.WindowsPlayer => config.windowsChannel,
                RuntimePlatform.OSXPlayer => config.macChannel,
                _ => null,
            };
            return string.IsNullOrWhiteSpace(channel) ? null : channel.Trim();
        }

        public static string LatestUrl(string itchTarget, string channel) =>
            "https://itch.io/api/1/x/wharf/latest?target=" + Uri.EscapeDataString(itchTarget.Trim())
            + "&channel_name=" + Uri.EscapeDataString(channel);

        /// <summary>The <c>latest</c> user version from itch's wharf/latest reply; null when absent or malformed.</summary>
        public static string ParseLatest(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                string latest = JsonUtility.FromJson<LatestResponse>(json)?.latest;
                return string.IsNullOrWhiteSpace(latest) ? null : latest.Trim();
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Versions are <c>yyyy.MM.dd.HHmm-&lt;commit&gt;[-dirty]</c> (<c>BuildScript.StampVersion</c>): the fixed-width
        /// date part orders them, the rest is ignored. A version not in that form (e.g. the project's <c>0.1.0</c>)
        /// is never newer and never older, so a hand-pushed build cannot nag forever.
        /// </summary>
        public static bool IsNewer(string latest, string current)
        {
            string a = StampOf(latest), b = StampOf(current);
            return a != null && b != null && string.CompareOrdinal(a, b) > 0;
        }

        public const int StampLength = 15; // yyyy.MM.dd.HHmm

        static string StampOf(string version)
        {
            if (string.IsNullOrEmpty(version) || version.Length < StampLength) return null;
            string stamp = version.Substring(0, StampLength);
            for (int i = 0; i < stamp.Length; i++)
            {
                bool dot = i == 4 || i == 7 || i == 10;
                if (dot ? stamp[i] != '.' : !char.IsDigit(stamp[i])) return null;
            }
            return version.Length == StampLength || version[StampLength] == '-' ? stamp : null;
        }

        /// <summary>Whether this run should ask at all (player build, interactive, not a probe run, configured).</summary>
        public static bool ShouldRun(Config config)
        {
            if (Application.isEditor || Application.isBatchMode) return false;
            if (string.IsNullOrWhiteSpace(config.itchTarget)) return false;
            foreach (string arg in Environment.GetCommandLineArgs())
                if (arg == "-noupdatecheck" || arg == "-autoplay" || arg == "-tour" || arg == "-record") return false;
            return ChannelFor(config, Application.platform) != null;
        }

        /// <summary>Asks itch once; calls <paramref name="onNewer"/> with the newer version and page URL, or not at all.</summary>
        public static IEnumerator Run(Action<string, string> onNewer)
        {
            Config config = LoadConfig();
            if (!ShouldRun(config)) yield break;
            string url = LatestUrl(config.itchTarget, ChannelFor(config, Application.platform));
            using UnityWebRequest request = UnityWebRequest.Get(url);
            request.timeout = 8;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.Log($"[Update] check skipped: {request.error}");
                yield break;
            }
            string latest = ParseLatest(request.downloadHandler.text);
            bool newer = IsNewer(latest, Application.version);
            Debug.Log($"[Update] current={Application.version} latest={latest ?? "?"} newer={newer}");
            if (newer) onNewer?.Invoke(latest, string.IsNullOrWhiteSpace(config.pageUrl) ? null : config.pageUrl.Trim());
        }
    }
}
