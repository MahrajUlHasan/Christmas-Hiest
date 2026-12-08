using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Heist.Net
{
    /// Makes the build run like a normal app: if no server answers on serverUrl, start `node server.js` from the
    /// `server/` folder shipped next to the executable (or the repo's server/ when running in the editor).
    public static class ServerLauncher
    {
        static Process _proc;
        public static string Status = "";

        public static string ServerDir
        {
            get
            {
                // build: <exe dir>/server ; editor: <repo>/server (Assets/../../server)
                var next = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "server");
                if (Directory.Exists(next)) return next;
                var repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "server"));
                return Directory.Exists(repo) ? repo : null;
            }
        }

        public static IEnumerator EnsureRunning(string serverUrl)
        {
            if (!serverUrl.Contains("localhost") && !serverUrl.Contains("127.0.0.1")) yield break; // remote server: nothing to start
            bool up = false;
            yield return Ping(serverUrl, r => up = r);
            if (up) { Status = "server already running"; yield break; }

            var dir = ServerDir;
            if (dir == null) { Status = "no server/ folder found next to the app"; UnityEngine.Debug.LogWarning("ServerLauncher: " + Status); yield break; }
            try
            {
                var psi = new ProcessStartInfo("node", "server.js")
                {
                    WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                };
                psi.Environment["HEIST_PARENT_PID"] = Process.GetCurrentProcess().Id.ToString();
                _proc = Process.Start(psi);
                _proc.OutputDataReceived += (s, e) => { if (e.Data != null) UnityEngine.Debug.Log("[server] " + e.Data); };
                _proc.ErrorDataReceived += (s, e) => { if (e.Data != null) UnityEngine.Debug.LogWarning("[server] " + e.Data); };
                _proc.BeginOutputReadLine(); _proc.BeginErrorReadLine();
                Application.quitting += Stop;
                Status = "starting server...";
            }
            catch (System.Exception e)
            {
                Status = "could not start node (is Node.js installed?): " + e.Message;
                UnityEngine.Debug.LogWarning("ServerLauncher: " + Status);
                yield break;
            }
            for (int i = 0; i < 40 && !up; i++)
            {
                yield return new WaitForSeconds(0.25f);
                yield return Ping(serverUrl, r => up = r);
            }
            Status = up ? "server started" : "server did not answer";
        }

        static IEnumerator Ping(string serverUrl, System.Action<bool> done)
        {
            using var req = UnityWebRequest.Get(serverUrl + "/lan");
            req.timeout = 2;
            yield return req.SendWebRequest();
            done(req.result == UnityWebRequest.Result.Success);
        }

        public static void Stop()
        {
            try { if (_proc != null && !_proc.HasExited) _proc.Kill(); } catch { }
            _proc = null;
        }
    }
}
