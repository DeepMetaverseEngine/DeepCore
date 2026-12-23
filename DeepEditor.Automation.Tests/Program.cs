using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DeepEditor.Contracts;

// Run with dotnet run --project DeepEditor.Automation.Tests -f net9.0 (also net10.0).
// The child processes deliberately exercise OS lock release and a missing response.
internal static class Program
{
    private static string root = null!;
    private static string scene = null!;
    private static string excel = null!;
    private static int passed;

    private static EditorCall Call(string task, string operation = "01") =>
        new("test.write", new(), root, "TestGame", task, operation);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static void Fault(string code, Action operation)
    {
        try { operation(); }
        catch (EditorFault e) when (e.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}");
    }
    private static void Status(JsonObject result, string expected) =>
        Check(result["status"]?.ToString() == expected, $"Expected {expected}, got {result}");

    private static async Task Main(string[] args)
    {
        if (args.Length == 2 && (args[0] is "hold" or "interrupt"))
        {
            root = args[1];
            using var held = await ChangeJournal.AcquireAsync(root, CancellationToken.None);
            if (args[0] == "hold")
            {
                Console.WriteLine("ready");
                Console.ReadLine();
                return;
            }
            ChangeJournal.WriteAllBytes(Call("crash"), Path.Combine(root, "data", "scene.xml"), "new"u8.ToArray());
            Environment.Exit(71);
        }

        TerrainPaths.Run();
        if (args.Contains("--terrain")) return;

        string sandbox = Path.Combine(Path.GetTempPath(), "DeepEditor.Tests-" + Guid.NewGuid().ToString("N"));
        string data = Path.Combine(sandbox, "Data");
        root = Path.Combine(data, "GameEditor");
        scene = Path.Combine(root, "data", "scene.xml");
        excel = Path.Combine(data, "Templates", "excel", "test.xlsx");
        Directory.CreateDirectory(Path.GetDirectoryName(scene)!);
        Directory.CreateDirectory(Path.GetDirectoryName(excel)!);
        try
        {
            Test("atomic generated files and Windows readers", () => GeneratedFileTests.Run(sandbox));
            await Lease(data);
            await InterruptedWrite();
            using var held = await ChangeJournal.AcquireAsync(root, CancellationToken.None);
            Test("capture, repeated writes, create, remove and restore", Lifecycle);
            Test("stale and external revisions", Conflicts);
            Test("repeated write interruption and external edits", MidWrite);
            Test("partial multi-file save and recovery", PartialSave);
            if (OperatingSystem.IsWindows()) Test("restart after a sharing violation during restore", ResumeRestore);
            if (OperatingSystem.IsWindows()) Test("preview read lock during created-file rollback", PreviewLock);
            Test("unknown interrupted result", Unconfirmed);
            Test("managed path boundary", Paths);
            Test("damaged recovery set", DamagedBackup);
            Test("bulk save and restore", () => Bulk(args.Contains("--stress") ? 10_000 : 128));
            Console.WriteLine($"PASS {passed} journal checks on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
        }
        finally
        {
            // Only paths derived from this invocation's random fixture.
            if (Directory.Exists(JournalRoot)) Directory.Delete(JournalRoot, true);
            File.Delete(Path.Combine(Store, "locks", Key(data) + ".lock"));
            Directory.Delete(sandbox, true);
        }
    }

    private static void Test(string name, Action test)
    {
        var timer = Stopwatch.StartNew();
        test();
        Console.WriteLine($"PASS {name} ({timer.ElapsedMilliseconds} ms)");
        ++passed;
    }

    private static Process Child(string mode)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true,
            ArgumentList = { typeof(Program).Assembly.Location, mode, root }
        };
        return Process.Start(start)!;
    }

    private static async Task Lease(string data)
    {
        var sibling = Directory.CreateDirectory(Path.Combine(data, "AnotherEditor")).FullName;
        using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        using var child = Child("hold");
        try
        {
            Check(await child.StandardOutput.ReadLineAsync(timer.Token) == "ready", "Child failed to acquire lease.");
            using var stop = new CancellationTokenSource(250);
            try
            {
                using var invalid = await ChangeJournal.AcquireAsync(sibling, stop.Token);
                throw new InvalidOperationException("Shared Excel directory has multiple writers.");
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            var queued = ChangeJournal.AcquireAsync(root, timer.Token);
            Check(!queued.IsCompleted, "Expected subsequent write to queue.");
            child.StandardInput.Close();
            await child.WaitForExitAsync(timer.Token);
            using var next = await queued;
            Check(child.ExitCode == 0, "Lease holder failed.");
            Console.WriteLine("PASS cross-process writer coordination and cancellation");
            ++passed;
        }
        finally { child.StandardInput.Close(); }
    }

    private static async Task InterruptedWrite()
    {
        File.WriteAllText(scene, "original");
        var call = Call("crash");
        using var timer = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        using var child = Child("interrupt");
        await child.WaitForExitAsync(timer.Token);
        Check(child.ExitCode == 71 && File.ReadAllText(scene) == "new", "Failed to simulate interrupted write.");
        using var next = await ChangeJournal.AcquireAsync(root, timer.Token);
        Status(ChangeJournal.Status(call), "interrupted");
        Status(ChangeJournal.Recover(call), "reverted");
        Status(ChangeJournal.Recover(call), "reverted");
        Check(File.ReadAllText(scene) == "original", "Wrong content after restart.");
        Console.WriteLine("PASS terminated writer, lock release and recovery after restart");
        ++passed;
    }

    private static void Lifecycle()
    {
        var call = Call("multi");
        var created = Path.Combine(root, "data", "new.xml");
        var generated = Path.Combine(root, "data", "unexpected.bin");
        File.WriteAllText(scene, "A");
        File.WriteAllText(excel, "x");
        ChangeJournal.CaptureMany(call, [excel, scene, created, scene]);
        File.WriteAllText(scene, "B");
        ChangeJournal.Capture(call, scene);
        File.Delete(excel);
        File.WriteAllBytes(created, [0, 1, 2]);
        File.WriteAllBytes(generated, []);
        ChangeJournal.RecordCreated(call, [generated, created]);
        ChangeJournal.Complete(call);
        Status(ChangeJournal.Recover(call), "completed");
        var next = call with { OperationId = "02" };
        ChangeJournal.WriteAllBytes(next, scene, [67], ChangeJournal.Revision(scene));
        ChangeJournal.Complete(next);
        ChangeJournal.Complete(next);
        Check(ChangeJournal.Status(call)["changedPaths"]!.AsArray().Count == 4, "Missing file in manifest.");
        Check(ChangeJournal.Status(call)["files"] == null, "Unrequested revision details.");
        var evidence = next with { Tool = "task.evidence", Args = new JsonObject
            { ["includeFiles"] = true, ["offset"] = 1, ["limit"] = 2 } };
        var page = ChangeJournal.Status(evidence);
        Check(page["files"]!.AsArray().Count == 2 && page["filesTotal"]!.GetValue<int>() == 4,
            "Expected a page of recorded revisions.");
        evidence.Args["limit"] = 501;
        Fault("INVALID_ARGUMENT", () => ChangeJournal.Status(evidence));
        Status(ChangeJournal.Revert(next), "reverted");
        Check(File.ReadAllText(scene) == "A" && File.ReadAllText(excel) == "x", "Initial state lost.");
        Check(!File.Exists(created) && !File.Exists(generated), "New files not removed.");
        File.WriteAllText(scene, "user");
        Status(ChangeJournal.Revert(call), "reverted");
        Check(File.ReadAllText(scene) == "user", "Repeated rollback overwrote a later edit.");
    }

    private static void Conflicts()
    {
        var call = Call("conflicts");
        var original = ChangeJournal.Revision(scene);
        ChangeJournal.WriteAllBytes(call, scene, "now"u8.ToArray(), original);
        ChangeJournal.WriteAllBytes(call, excel, "also"u8.ToArray());
        ChangeJournal.Complete(call);
        File.WriteAllText(scene, "outsider");
        var second = call with { OperationId = "another" };
        Fault("REVISION_CONFLICT", () => ChangeJournal.Capture(second, scene));
        Fault("REVISION_CONFLICT", () => ChangeJournal.WriteAllBytes(second, scene, [2], original));
        Status(ChangeJournal.Revert(second), "conflict");
        Check(File.ReadAllText(scene) == "outsider" && File.ReadAllText(excel) == "also", "Partial rollback on conflict.");
    }

    private static void MidWrite()
    {
        var call = Call("mid-write");
        var before = ChangeJournal.Revision(scene);
        ChangeJournal.WriteAllBytes(call, scene, [42]);
        ChangeJournal.Expect(call, scene, ChangeJournal.Missing); // interrupted before delete
        Status(ChangeJournal.Recover(call), "reverted");
        Check(ChangeJournal.Revision(scene) == before, "Failed to undo the first write.");

        call = Call("external");
        ChangeJournal.WriteAllBytes(call, scene, [43]);
        File.WriteAllText(scene, "external");
        Fault("REVISION_CONFLICT", () => ChangeJournal.WriteAllBytes(call, scene, [44]));
        Fault("REVISION_CONFLICT", () => ChangeJournal.Complete(call));
        Status(ChangeJournal.Recover(call), "conflict");
        Check(File.ReadAllText(scene) == "external", "In-flight edit was overwritten.");
    }

    private static void PartialSave()
    {
        string[] files = [scene, scene + ".bin", Path.Combine(root, "data", "dir.list"),
            excel, Path.Combine(root, "data", "aggregate.data")];
        var before = files.Select(ChangeJournal.Revision).ToArray();
        for (int stop = 1; stop <= files.Length; ++stop)
        {
            var call = Call("step-" + stop);
            for (int i = 0; i < stop; ++i)
                ChangeJournal.WriteAllBytes(call, files[i], [6, (byte)i], before[i]);
            Status(ChangeJournal.Recover(call), "reverted");
            Check(files.Select(ChangeJournal.Revision).SequenceEqual(before), $"Partial save at step {stop}.");
        }
    }

    private static void ResumeRestore()
    {
        var call = Call("resume");
        var original = ChangeJournal.Revision(scene);
        var workbook = ChangeJournal.Revision(excel);
        ChangeJournal.WriteAllBytes(call, scene, [55]);
        ChangeJournal.WriteAllBytes(call, excel, [56]);
        ChangeJournal.Complete(call);
        using (File.OpenRead(excel))
        {
            Fault("RECOVERY_PENDING", () => ChangeJournal.Revert(call));
        }
        Status(ChangeJournal.Status(call), "interrupted");
        Check(ChangeJournal.Revision(scene) == original, "First file was not restored.");
        Status(ChangeJournal.Recover(call), "reverted");
        Check(ChangeJournal.Revision(excel) == workbook, "Failed to resume second restore.");
    }

    private static void PreviewLock()
    {
        var call = Call("preview-lock");
        string file = scene + ".preview.xml.bin";
        ChangeJournal.WriteAllBytes(call, file, [65]);
        ChangeJournal.Complete(call);
        using var reader = File.OpenRead(file);
        var release = Task.Run(async () => { await Task.Delay(250); reader.Dispose(); });
        Status(ChangeJournal.Revert(call), "reverted");
        release.GetAwaiter().GetResult();
        Check(!File.Exists(file), "Preview artifact was not removed after the reader released it.");
    }

    private static void Unconfirmed()
    {
        var call = Call("uncertain");
        ChangeJournal.Capture(call, scene);
        File.WriteAllText(scene, "unknown writer");
        Status(ChangeJournal.Recover(call), "conflict");
        Check(File.ReadAllText(scene) == "unknown writer", "Recovery assumed a change belonged to the task.");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLink(string link, string target, IntPtr reserved);

    private static void Paths()
    {
        var call = Call("paths");
        foreach (var bad in new[] { "../other", root + "Backup/file", Path.Combine(root, "..", "Templates", "other", "file"),
            Path.Combine(root, ".git", "config"), scene + ":stream", scene + ".", Path.GetDirectoryName(scene)! })
            Fault("INVALID_PATH", () => ChangeJournal.Capture(call, bad));
        string lang = Path.Combine(root, "..", "Templates", "lang", "test.csv");
        ChangeJournal.Capture(call, lang);
        ChangeJournal.Complete(call);
        string link = Path.Combine(root, "outside");
        if (OperatingSystem.IsWindows())
        {
            Check(CreateHardLink(link, excel, IntPtr.Zero), "Could not create NTFS hard link.");
            try { Fault("INVALID_PATH", () => ChangeJournal.Capture(call, link)); }
            finally { File.Delete(link); }
        }
        try { Directory.CreateSymbolicLink(link, Directory.GetParent(root)!.FullName); }
        catch (UnauthorizedAccessException)
        {
            Console.WriteLine("SKIP directory symlink creation requires privileges");
            return;
        }
        try { Fault("INVALID_PATH", () => ChangeJournal.Capture(call, Path.Combine(link, "data.txt"))); }
        finally { Directory.Delete(link); }
    }

    // The corruption test needs to modify only its own fixture's backup, never game files.
    private static string Key(string path) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path)));
    private static string Store => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DeepEditor", "ChangeJournal", "v1");
    private static string JournalRoot => Path.Combine(Store, Key(root));

    private static void DamagedBackup()
    {
        var call = Call("corrupt");
        var before = Directory.GetFiles(JournalRoot, "*.zip", SearchOption.AllDirectories);
        ChangeJournal.CaptureMany(call, [scene, excel]);
        File.WriteAllText(scene, "newest");
        File.WriteAllText(excel, "latest");
        ChangeJournal.Complete(call);
        var backup = Directory.GetFiles(JournalRoot, "*.zip", SearchOption.AllDirectories).Except(before).Single();
        File.WriteAllText(backup, "damaged");
        Fault("JOURNAL_CORRUPT", () => ChangeJournal.Revert(call));
        Check(File.ReadAllText(scene) == "newest" && File.ReadAllText(excel) == "latest", "Partial rollback before validation.");
    }

    private static void Bulk(int count)
    {
        var call = Call("bulk");
        string[] files = Enumerable.Range(0, count).Select(i => Path.Combine(root, "data", i + ".xml")).ToArray();
        foreach (var file in files) File.WriteAllText(file, "baseline");
        ChangeJournal.CaptureMany(call, files);
        File.WriteAllText(files[0], "changed");
        File.Delete(files[^1]);
        ChangeJournal.Complete(call);
        Check(ChangeJournal.Status(call)["changedPaths"]!.AsArray().Count == 2, "Tracked unchanged files.");
        Status(ChangeJournal.Revert(call), "reverted");
        Check(files.All(file => File.ReadAllText(file) == "baseline"), "Bulk restore failed.");
    }
}
