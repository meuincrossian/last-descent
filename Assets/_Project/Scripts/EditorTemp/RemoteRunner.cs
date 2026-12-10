using System.IO;
using LastDescent.EditorTools;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace LastDescent.EditorTemp
{
    /// <summary>
    /// Temporary helper so the session can drive the open Editor from outside: drop Logs/ld-request.txt with
    /// "patch", "editmode" or "playmode" and the Editor does it; results go to Logs/ld-result-*.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class RemoteRunner
    {
        private const string Request = "Logs/ld-request.txt";

        static RemoteRunner()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks());
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
            string cmd = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            switch (cmd)
            {
                case "patch":
                    GameIntegration.PatchItemPickups();
                    GameIntegration.PatchHudDesign();
                    File.WriteAllText("Logs/ld-result-patch.txt", "done");
                    break;
                case "editmode": Run(TestMode.EditMode); break;
                case "playmode": Run(TestMode.PlayMode); break;
                case "build": BuildMac(); break;
            }
        }

        // Development macOS build in a 1280x720 window, so it can run beside the Editor as the second player.
        /// <summary>Browser build (Builds/Web) that any static web server can host: gzip with decompression fallback.</summary>
        public static void BuildWebGL()
        {
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli; // gzip outgrew the CDN 25 MiB file limit
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.defaultWebScreenWidth = 1280;
                PlayerSettings.defaultWebScreenHeight = 720;
                PlayerSettings.runInBackground = true;
                var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/_Project/Scenes/Game.unity" },
                    locationPathName = "Builds/Web",
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None,
                });
                File.WriteAllText("Logs/ld-result-build.txt",
                    $"{report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / (1024 * 1024)}MB time={report.summary.totalTime}\n");
            }
            catch (System.Exception e)
            {
                File.WriteAllText("Logs/ld-result-build.txt", "Exception " + e);
            }
        }

        /// <summary>Windows 64-bit build (Mono, buildable from a Mac) in a 1280x720 window: Builds/Windows/LastDescent.exe.</summary>
        public static void BuildWindows()
        {
            var mode = PlayerSettings.fullScreenMode;
            bool resizable = PlayerSettings.resizableWindow;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            try
            {
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/_Project/Scenes/Game.unity" },
                    locationPathName = "Builds/Windows/LastDescent.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None,
                });
                File.WriteAllText("Logs/ld-result-build.txt",
                    $"{report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / (1024 * 1024)}MB time={report.summary.totalTime}\n");
            }
            catch (System.Exception e)
            {
                File.WriteAllText("Logs/ld-result-build.txt", "Exception " + e);
            }
            finally
            {
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
            }
        }

        public static void BuildMac()
        {
            var mode = PlayerSettings.fullScreenMode;
            bool resizable = PlayerSettings.resizableWindow;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            try
            {
                // Universal binary: runs on this Intel Mac and on Apple Silicon.
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.x64ARM64;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                var report = UnityEditor.BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/_Project/Scenes/Game.unity" },
                    locationPathName = "Builds/Mac/LastDescent.app",
                    target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.Development,
                });
                File.WriteAllText("Logs/ld-result-build.txt",
                    $"{report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize / (1024 * 1024)}MB time={report.summary.totalTime}\n");
            }
            catch (System.Exception e)
            {
                File.WriteAllText("Logs/ld-result-build.txt", "Exception " + e);
            }
            finally
            {
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
            }
        }

        private static void Run(TestMode mode)
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.Execute(new ExecutionSettings(new Filter { testMode = mode }));
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (!result.HasChildren && result.TestStatus == TestStatus.Failed)
                    File.AppendAllText("Logs/ld-result-failures.txt", $"{result.FullName}\n{result.Message}\n\n");
            }

            public void RunFinished(ITestResultAdaptor result) =>
                File.WriteAllText($"Logs/ld-result-{(result.Test.Name.Contains("PlayMode") ? "playmode" : "run")}.txt",
                    $"{result.Test.Name}: passed {result.PassCount}, failed {result.FailCount}, skipped {result.SkipCount}\n");
        }
    }
}
