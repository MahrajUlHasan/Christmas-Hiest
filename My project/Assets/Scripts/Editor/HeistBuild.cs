using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Heist.EditorTools
{
    /// One-click Windows build: Builds/ChristmasHeist/ChristmasHeist.exe plus the server, phone page and shared data
    /// next to it, so the app can start its own server (needs Node.js on the laptop).
    public static class HeistBuild
    {
        const string OutDir = "Builds/ChristmasHeist";

        [MenuItem("Heist/6. Build Windows App")]
        public static void BuildWindows()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || !scenes[0].EndsWith("Lobby.unity")) Debug.LogWarning("Heist: Lobby.unity should be the first scene in Build Settings (run 5. Build Lobby Scene).");
            PlayerSettings.productName = "Christmas Heist";
            PlayerSettings.companyName = "Christmas Heist";
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;

            Directory.CreateDirectory(OutDir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = $"{OutDir}/ChristmasHeist.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded) { Debug.LogError("Heist: build failed: " + report.summary.result); return; }

            var repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            CopyDir(Path.Combine(repo, "server"), Path.Combine(OutDir, "server"));
            CopyDir(Path.Combine(repo, "phone"), Path.Combine(OutDir, "phone"));
            CopyDir(Path.Combine(repo, "shared"), Path.Combine(OutDir, "shared"));
            File.WriteAllText(Path.Combine(OutDir, "README.txt"),
                "Christmas Heist\r\n\r\n1. Install Node.js (https://nodejs.org) once.\r\n2. Double-click ChristmasHeist.exe. It starts the game server itself and shows a room code + QR.\r\n" +
                "3. Phones on the same Wi-Fi scan the QR. The host opens http://<this-pc-ip>:3000/host, enters the code, picks a map, presses Start.\r\n" +
                "The QR is also saved next to this file as qr-<CODE>.png in case you want to print it.\r\n");
            Debug.Log($"Heist: build done -> {Path.GetFullPath(OutDir)} ({report.summary.totalSize / (1024 * 1024)} MB)");
            EditorUtility.RevealInFinder(Path.GetFullPath($"{OutDir}/ChristmasHeist.exe"));
        }

        static void CopyDir(string src, string dst)
        {
            if (!Directory.Exists(src)) { Debug.LogWarning("Heist: missing " + src); return; }
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }
}
