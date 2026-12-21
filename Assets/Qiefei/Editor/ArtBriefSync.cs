using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Qiefei
{
    // A normal editor session owns automatic updates. Imports only enqueue work. In particular
    // never start a second Unity, touch a scene or write docs while importing or running tests.
    [InitializeOnLoad]
    public static class ArtBriefSync
    {
        const string Folder = "docs/design/art-brief/";
        const string Script = Folder + "sync_brief.py";
        const string Cache = "Library/QiefeiArtBrief/";
        const string Menu = "Qiefei/角色动画/";
        static readonly HashSet<string> dependencies = new(StringComparer.OrdinalIgnoreCase);
        static readonly string root = Path.GetDirectoryName(Application.dataPath);
        static double due = double.PositiveInfinity, nextScan;
        static string watched;
        static Task<string> running;
        static bool openAfter;
        internal static bool Watching { get; private set; }

        static ArtBriefSync()
        {
            if (!Application.isBatchMode) StartWatching();
        }

        // Normal editors start automatically. A long-lived batch editor can opt in explicitly.
        public static void StartWatching()
        {
            if (Watching || AssetDatabase.IsAssetImportWorkerProcess()) return;
            Watching = true;
            EditorApplication.update += Tick;
            Queue();
        }

        internal static bool Relevant(string path)
        {
            return path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/Qiefei/Actors/", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("Assets/ArtCandidates/", StringComparison.OrdinalIgnoreCase) ||
                path.Equals(ActorAssetBuilder.Catalog, StringComparison.OrdinalIgnoreCase) ||
                dependencies.Contains(path);
        }

        internal static void Queue()
        {
            due = EditorApplication.timeSinceStartup + 1.25;
        }

        // docs/ and ArtSource/ are outside AssetDatabase. Poll only names, lengths and mtimes.
        static string SourceStats()
        {
            var files = new List<string>
            {
                "docs/design/art-brief.md", "docs/design/actor-template-standard.md",
                "docs/design/actor-template/glide.png", "docs/design/stage-2-evidence/actor-poses.png",
                "docs/design/actor-template/sync_standard.py", "docs/design/actor-template/inventory.py",
                "ProjectSettings/ProjectVersion.txt"
            };
            if (Directory.Exists(Folder))
                files.AddRange(Directory.EnumerateFiles(Folder).Where(p => !Path.GetFileName(p).StartsWith("test_")));
            if (Directory.Exists("ArtSource"))
                files.AddRange(Directory.EnumerateFiles("ArtSource", "*", SearchOption.AllDirectories)
                    .Where(p => p.EndsWith(".blend", StringComparison.OrdinalIgnoreCase) ||
                                p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)));
            var result = new StringBuilder();
            foreach (var path in files.OrderBy(p => p, StringComparer.Ordinal))
            {
                var info = new FileInfo(path);
                result.Append(path).Append(':');
                if (info.Exists) result.Append(info.Length).Append(':').Append(info.LastWriteTimeUtc.Ticks);
                result.AppendLine();
            }
            return result.ToString();
        }

        static void Tick()
        {
            if (running != null && running.IsCompleted)
            {
                try
                {
                    var result = running.GetAwaiter().GetResult();
                    if (result.Contains("临时文件清理")) Debug.LogWarning("美术需求单 · " + result);
                    else if (openAfter || result.Contains("UPDATED")) Debug.Log("美术需求单 · " + result);
                    if (openAfter) EditorUtility.OpenWithDefaultApp(Path.Combine(root, "docs/design/大飞企鹅-3D美术需求单.html"));
                }
                catch (Exception ex) { Failed(ex); }
                finally { running = null; openAfter = false; }
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            var now = EditorApplication.timeSinceStartup;
            if (now >= nextScan)
            {
                nextScan = now + 4;
                try
                {
                    var stats = SourceStats();
                    if (watched != null && watched != stats) Queue();
                    watched = stats;
                }
                catch (IOException) { Queue(); }
            }
            if (running != null || now < due) return;
            due = double.PositiveInfinity;
            try { running = Publish(); }
            catch (Exception ex) { openAfter = false; Failed(ex); }
        }

        static void Failed(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Cache);
                File.WriteAllText(Cache + "last-sync.txt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                    " FAILED " + ex.Message + "\n");
            }
            catch (IOException) { /* The console is still available on read-only project copies. */ }
            catch (UnauthorizedAccessException) { }
            Debug.LogWarning("美术需求单未更新，保留上次成功版本。请检查后使用“同步美术需求单”。\n" + ex.Message);
        }

        [MenuItem(Menu + "同步美术需求单")]
        static void Refresh()
        {
            openAfter = true;
            due = 0;
        }

        // Explicit entry for a clean checkout or CI. Exceptions cause -executeMethod to fail.
        public static void SyncBatch()
        {
            if (!Application.isBatchMode) { Refresh(); return; }
            try { Debug.Log("QIEFEI_ART_BRIEF_OK " + Publish().GetAwaiter().GetResult()); }
            catch (Exception ex) { Failed(ex); throw; }
        }

        internal static void CleanValidationFiles()
        {
            RunTool(Folder + "cleanup.py --apply --origin unity");
        }

        static async Task<string> Publish()
        {
            var started = DateTime.UtcNow.Ticks;
            string json;
            try
            {
                if (!File.Exists(Script)) throw new FileNotFoundException("缺少 " + Script);
                var snapshot = ArtBriefCatalog.Capture();
                dependencies.Clear();
                foreach (var template in snapshot.templates)
                    foreach (var path in template.dependencies) dependencies.Add(path);
                var errors = snapshot.templates.Where(t => !string.IsNullOrEmpty(t.error)).ToArray();
                if (errors.Length > 0)
                    Debug.LogWarning("以下候选已标记待修，不能选作输入\n" +
                        string.Join("\n", errors.Select(t => t.path + " · " + t.error)));
                json = JsonUtility.ToJson(snapshot);
            }
            catch (Exception original)
            {
                // If the Unity gate failed, Python's normal publication finalizer never ran.
                try
                {
                    await Task.Run(CleanValidationFiles).ConfigureAwait(false);
                }
                catch (Exception cleanup)
                {
                    throw new InvalidOperationException(original.Message + "\n清理未完成 " + cleanup.Message, original);
                }
                throw;
            }
            // Pass the snapshot on stdin. No temporary snapshot or orphaned JSON after a reload.
            return await Task.Run(() => RunTool(Script + " --from-unity - --started " + started, json))
                .ConfigureAwait(false);
        }

        static string RunTool(string command, string input = null)
        {
            var windows = Path.DirectorySeparatorChar == '\\';
            var launcher = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Python", "Launcher", "py.exe");
            var settings = new ProcessStartInfo
            {
                FileName = windows ? (File.Exists(launcher) ? launcher : "py.exe") : "python3",
                Arguments = (windows ? "-3 " : "") + "-B -X utf8 " + command,
                WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = input != null, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            using var process = Process.Start(settings);
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (input != null)
            {
                var bytes = Encoding.UTF8.GetBytes(input);
                using var stream = process.StandardInput.BaseStream;
                stream.Write(bytes, 0, bytes.Length);
            }
            process.WaitForExit();
            var output = (stdout.Result + "\n" + stderr.Result).Trim();
            if (process.ExitCode != 0) throw new InvalidOperationException(output);
            return output;
        }
    }

    sealed class ArtBriefImports : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous)
        {
            if (!ArtBriefSync.Watching) return;
            if (imported.Any(ArtBriefSync.Relevant) || deleted.Any(ArtBriefSync.Relevant) ||
                moved.Any(ArtBriefSync.Relevant) || previous.Any(ArtBriefSync.Relevant))
                ArtBriefSync.Queue();
        }
    }
}
