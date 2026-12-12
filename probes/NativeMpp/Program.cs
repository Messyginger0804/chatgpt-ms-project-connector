using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("Windows with installed Microsoft Project desktop is required.");
            return 2;
        }
        if (args.Length != 1 || args[0] != "--interactive")
        {
            Console.Error.WriteLine("Usage: NativeMpp --interactive (run from the logged-in desktop).");
            return 2;
        }
        try { return Run(); }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL: {ex.GetType().Name}: {ex.Message}");
            Console.Error.WriteLine("No automatic cleanup. Inspect Project and the printed output directory.");
            return 1;
        }
    }

    [SupportedOSPlatform("windows")]
    private static int Run()
    {
        using var gate = new Mutex(false, @"Local\DfwscNativeMppProbe");
        if (!gate.WaitOne(0))
            throw new InvalidOperationException("Another probe is running in this session.");
        try
        {
            Require(Environment.UserInteractive && Process.GetCurrentProcess().SessionId != 0,
                "Use the logged-in desktop, not a service or SSH session.");
            Require(ProjectPids().Length == 0, "Project is already running. Save and close it yourself first.");
            Console.WriteLine("Supervised test: do not launch/use Project during this run.");
            Console.Write("Confirm licensed Project is ready and type RUN: ");
            Require(Console.ReadLine() == "RUN", "Operator cancelled.");
            Require(ProjectPids().Length == 0, "Project started meanwhile; refusing automation.");
            var started = DateTimeOffset.UtcNow;
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DfwscNativeMppProbe", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "probe.mpp");
            Console.WriteLine($"Output (retain on failure): {directory}");
            using var timeout = new Timer(_ =>
            {
                Console.Error.WriteLine("TIMEOUT after 120 seconds. Inspect dialogs; Project is NOT killed.");
                Environment.Exit(3);
            }, null, TimeSpan.FromSeconds(120), Timeout.InfiniteTimeSpan);
            var type = Type.GetTypeFromProgID("MSProject.Application", throwOnError: true)!;
            dynamic app = Activator.CreateInstance(type)!;
            // Never Quit or kill Project, including on error: recovery is operator-owned.
            app.Visible = true;
            var pids = ProjectPids();
            Require(pids.Length == 1, "Cannot identify a single newly started Project instance.");
            using var process = Process.GetProcessById(pids[0]);
            Require(process.SessionId == Process.GetCurrentProcess().SessionId &&
                process.StartTime.ToUniversalTime() >= started.UtcDateTime.AddSeconds(-2),
                "Project instance is not demonstrably new in this session.");
            Require((int)app.Projects.Count == 0, "Project has existing documents; refusing to modify them.");
            Console.Write($"Confirm the new blank Project window belongs to this test (PID {pids[0]}). Type OWNED: ");
            Require(Console.ReadLine() == "OWNED", "Instance ownership not confirmed.");
            var version = (string)app.Version;
            var build = Convert.ToString(app.Build);
            var edition = Convert.ToString(app.Edition);
            Require((int)app.Projects.Count == 0, "A document was opened meanwhile.");
            Require((bool)app.FileNew(SummaryInfo: false, FileNewDialog: false, FileNewWorkpane: false),
                "FileNew failed.");
            dynamic project = app.ActiveProject;
            dynamic first = project.Tasks.Add("Probe preparation");
            dynamic second = project.Tasks.Add("Probe completion");
            first.Manual = false;
            second.Manual = false;
            first.Duration = 60; // Project duration numeric values are minutes.
            second.Duration = 60;
            second.TaskDependencies.Add(first, 1, 0); // pjFinishToStart = 1; zero lag.
            Require((bool)app.CalculateProject(), "Calculation failed.");
            Require((int)app.Projects.Count == 1 && (int)app.ActiveProject.Tasks.Count == 2,
                "Unexpected documents/tasks; refusing save.");
            Require(!File.Exists(path), "Output already exists; refusing overwrite.");
            Require((bool)app.FileSaveAs(Name: path, FormatID: "MSProject.mpp"), "Native save failed.");
            RequireOwnedFile(app, path);
            Require((bool)app.FileCloseEx(Save: 0, NoAuto: true), "Close failed."); // pjDoNotSave = 0.
            Require((int)app.Projects.Count == 0, "Unexpected document after close.");
            Require((bool)app.FileOpenEx(Name: path, ReadOnly: true, NoAuto: true,
                IgnoreReadOnlyRecommended: true, DoNotLoadFromEnterprise: true), "Reopen failed.");
            RequireOwnedFile(app, path);
            project = app.ActiveProject;
            Require((int)project.Tasks.Count == 2, "Read-back task count mismatch.");
            first = project.Tasks[1];
            second = project.Tasks[2];
            dynamic link = second.TaskDependencies[1];
            Require((string)first.Name == "Probe preparation" && (string)second.Name == "Probe completion",
                "Read-back task names mismatch.");
            Require((int)second.TaskDependencies.Count == 1 && (int)link.Type == 1 &&
                (int)link.From.UniqueID == (int)first.UniqueID && (int)link.To.UniqueID == (int)second.UniqueID &&
                Convert.ToDouble(link.Lag) == 0, "Read-back dependency mismatch.");
            var firstFinish = Convert.ToDateTime(first.Finish);
            var secondStart = Convert.ToDateTime(second.Start);
            Require(!(bool)first.Manual && !(bool)second.Manual &&
                Convert.ToDouble(first.Duration) == 60 && Convert.ToDouble(second.Duration) == 60 &&
                secondStart >= firstFinish, "Read-back scheduling mismatch.");
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Require(stream.Length > 0, "Saved file is empty.");
            var evidence = new { status = "passed", started, completed = DateTimeOffset.UtcNow,
                windows = RuntimeInformation.OSDescription, runtime = RuntimeInformation.FrameworkDescription,
                projectVersion = version, projectBuild = build, projectEdition = edition, projectPid = pids[0],
                filename = "probe.mpp", bytes = stream.Length, sha256 = Convert.ToHexString(SHA256.HashData(stream)),
                firstTask = (string)first.Name, secondTask = (string)second.Name, firstFinish, secondStart,
                dependency = "finish-to-start", durationMinutes = 60, lagMinutes = 0 };
            timeout.Change(Timeout.Infinite, Timeout.Infinite);
            File.WriteAllText(Path.Combine(directory, "evidence.json"),
                JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("PASS: native MPP saved/reopened; two tasks and FS dependency verified.");
            Console.WriteLine("Project remains open read-only for operator inspection. Close it yourself.");
            return 0;
        }
        finally { gate.ReleaseMutex(); }
    }

    private static int[] ProjectPids()
    {
        var processes = Process.GetProcessesByName("WINPROJ");
        try { return processes.Select(p => p.Id).ToArray(); }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    private static void RequireOwnedFile(dynamic app, string path) =>
        Require((int)app.Projects.Count == 1 &&
            string.Equals((string)app.ActiveProject.FullName, path, StringComparison.OrdinalIgnoreCase),
            "Active document is not the probe output; refusing further file operations.");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
