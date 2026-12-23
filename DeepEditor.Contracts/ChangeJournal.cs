using System.Buffers;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DeepEditor.Contracts;

/// <summary>
/// The router owns one write lease from dispatch through Complete/Recover, including
/// when a desktop or background process performs the writes. Keep the first image
/// across operations in the same task. Never infer ownership from a timestamp.
/// </summary>
public static class ChangeJournal
{
    public const string Missing = "missing";
    private static readonly object Gate = new();
    private static readonly StringComparison Paths = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private sealed record Entry(string Path, string Original, string After,
        string? Pending, string? Expected, string? Archive);
    private sealed record Snapshot(string Root, Entry Entry, string Current)
    {
        public void Check()
        {
            if (Revision(RequirePath(Root, Entry.Path)) != Current) throw Conflict(Entry.Path);
        }
    }

    private static string Key(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string FileKey(string path) => Key(OperatingSystem.IsWindows()
        ? path.ToUpperInvariant() : path);
    private static string Storage => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DeepEditor", "ChangeJournal", "v1");

    private static string Root(string root)
    {
        if (!Path.IsPathFullyQualified(root))
            throw new EditorFault("INVALID_PATH", "Expected an absolute editor root.");
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (!Directory.Exists(root) || Directory.GetParent(root) == null)
            throw new EditorFault("INVALID_PATH", "Editor directory is unavailable.");
        RejectLinks(root);
        return root;
    }

    private static void RejectLinks(string path)
    {
        for (var item = path; item != null; item = Path.GetDirectoryName(item))
        {
            try
            {
                if ((File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0)
                    throw new EditorFault("INVALID_PATH", $"Linked location: {item}");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    // A linked file can alias a target outside the project without any reparse
    // points. In particular, third-party exporters sometimes overwrite in place.
    [StructLayout(LayoutKind.Explicit, Size = 52)]
    private struct FileInformation
    {
        [FieldOffset(40)] public uint NumberOfLinks; // BY_HANDLE_FILE_INFORMATION
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle handle,
        out FileInformation info);

    private static void RejectHardLink(FileStream file)
    {
        if (!OperatingSystem.IsWindows()) return;
        if (!GetFileInformationByHandle(file.SafeFileHandle, out var info) || info.NumberOfLinks != 1)
            throw new EditorFault("INVALID_PATH", $"Unverified or multiply linked file: {file.Name}");
    }

    /// <summary>Validate a file both when capturing and just before restoring it.</summary>
    public static string RequirePath(string root, string absoluteFilePath)
    {
        root = Root(root);
        if (!Path.IsPathFullyQualified(absoluteFilePath))
            throw new EditorFault("INVALID_PATH", "Expected an absolute file path.");
        // GetFullPath can trim trailing periods and spaces on Windows. Reject
        // ambiguous names before normalization, allowing explicit ./ and ../.
        if (absoluteFilePath.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar])
            .Any(s => s is not ("." or "..") && (s.EndsWith('.') || s.EndsWith(' '))))
            throw new EditorFault("INVALID_PATH", $"Ambiguous file path: {absoluteFilePath}");
        string path = Path.GetFullPath(absoluteFilePath);
        string templates = Path.Combine(Path.GetDirectoryName(root)!, "Templates");
        bool Within(string dir) => path.StartsWith(dir + Path.DirectorySeparatorChar, Paths);
        if (!(Within(root) || Within(Path.Combine(templates, "excel")) ||
              Within(Path.Combine(templates, "lang"))) || Directory.Exists(path) ||
            path[Path.GetPathRoot(path)!.Length..].Split(Path.DirectorySeparatorChar)
                .Any(s => s.Length == 0 || s.EndsWith('.') || s.EndsWith(' ') ||
                    s.Contains(':') || s.Equals(".git", Paths)))
            throw new EditorFault("INVALID_PATH", $"Unmanaged path: {path}");
        RejectLinks(path);
        return path;
    }

    private static string TaskDirectory(EditorCall call)
    {
        if (string.IsNullOrWhiteSpace(call.TaskId))
            throw new EditorFault("INVALID_ARGUMENT", "Missing taskId.");
        string root = Root(call.Root);
        string dir = Path.Combine(Storage, FileKey(root), Key(call.ProjectId + "\0" + call.TaskId));
        if (dir.StartsWith(root + Path.DirectorySeparatorChar, Paths))
            throw new EditorFault("INVALID_PATH", "Recovery data must be outside the editor root.");
        RejectLinks(dir);
        return dir;
    }

    // Sibling editor roots can share the same Templates/excel directory.
    public static async Task<IDisposable> AcquireAsync(string root, CancellationToken ct)
    {
        var scope = Path.GetDirectoryName(Root(root))!;
        var dir = Path.Combine(Storage, "locks");
        var path = Path.Combine(dir, FileKey(scope) + ".lock");
        RejectLinks(path);
        Directory.CreateDirectory(dir);
        for (int delay = 20; ; delay = Math.Min(200, delay * 2))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                // The OS releases this handle even on process termination. Deleting the
                // lock file after closing would race with another waiting process.
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException error) when ((error.HResult & 0xffff) is 11 or 32 or 33)
            {
                await Task.Delay(delay, ct).ConfigureAwait(false);
            }
        }
    }

    public static string Revision(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (FileNotFoundException) { return Missing; }
        catch (DirectoryNotFoundException) { return Missing; }
    }

    // Preview readers can briefly deny delete sharing after the editor closes
    // a window. Retry only the final file operation, never a provider's edit.
    private static void CommitFile(Action commit, Action? validate)
    {
        for (int delay = 25; ; delay *= 2)
        {
            try
            {
                validate?.Invoke(); // Recheck external edits after every wait.
                commit();
                return;
            }
            catch (IOException e) when (delay <= 1600 && (e.HResult & 0xffff) is 32 or 33)
            {
                Thread.Sleep(delay);
            }
        }
    }

    private static void Replace(string path, Action<FileStream> write, Action? validate = null)
    {
        var parent = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(parent);
        var temp = Path.Combine(parent, ".deepeditor-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(true);
            }
            CommitFile(() => File.Move(temp, path, true), validate);
        }
        finally { File.Delete(temp); }
    }

    private sealed class Manifest
    {
        public bool Reverting { get; set; }
        public bool Reverted { get; set; }
        public Dictionary<string, Entry> Files { get; set; } = new();
    }

    private static Manifest Read(string dir)
    {
        var file = Path.Combine(dir, "journal.json");
        RejectLinks(file);
        if (!File.Exists(file)) return new();
        using var input = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        try
        {
            var data = JsonSerializer.Deserialize<Manifest>(input, Wire.Json);
            if (data?.Files == null || data.Files.Any(p => p.Value?.Path == null ||
                p.Key != FileKey(p.Value.Path) || p.Value.Original == null || p.Value.After == null))
                throw new EditorFault("JOURNAL_CORRUPT", $"Invalid record {file}");
            return data;
        }
        catch (JsonException) { throw new EditorFault("JOURNAL_CORRUPT", $"Invalid record {file}"); }
    }

    private static void Save(string dir, Manifest data) =>
        Replace(Path.Combine(dir, "journal.json"), stream => JsonSerializer.Serialize(stream, data, Wire.Json));

    private static EditorFault Conflict(string path) =>
        new("REVISION_CONFLICT", $"Cannot overwrite a newer or unconfirmed edit: {path}");

    public static void Capture(EditorCall call, string absoluteFilePath) =>
        Prepare(call, [absoluteFilePath]);

    /// <summary>Flush a single archive + metadata file before starting a bulk operation.</summary>
    public static void CaptureMany(EditorCall call, IEnumerable<string> paths) => Prepare(call, paths);

    /// <summary>Only for paths the provider has verified were absent before the operation.</summary>
    public static void RecordCreated(EditorCall call, IEnumerable<string> paths) => Prepare(call, paths, created: true);

    /// <summary>Register a known target hash before writing. This permits automatic
    /// recovery even if the process dies between the replacement and Complete.</summary>
    public static void Expect(EditorCall call, string absoluteFilePath, string expectedRevision) =>
        Prepare(call, [absoluteFilePath], expectedRevision);

    private static string CopyAndHash(Stream source, Stream? output = null)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            int count;
            while ((count = source.Read(buffer)) > 0)
            {
                hash.AppendData(buffer, 0, count);
                output?.Write(buffer, 0, count);
            }
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }

    private static void Prepare(EditorCall call, IEnumerable<string> files, string? expected = null, bool created = false)
    {
        var dir = TaskDirectory(call);
        lock (Gate)
        {
            var task = Read(dir);
            if (task.Reverting) throw new EditorFault("RECOVERY_PENDING", "Finish the interrupted restore first.");
            var originals = new Dictionary<string, string>();
            bool dirty = false;
            long sourceBytes = 0;
            foreach (string file in files)
            {
                string path = RequirePath(call.Root, file);
                var key = FileKey(path);
                if (task.Files.TryGetValue(key, out var previous))
                {
                    if (previous.Pending == call.OperationId)
                    {
                        string? next = created ? Revision(path) : expected;
                        if (next != null)
                        {
                            // A second write to this path can itself be interrupted
                            // before replacement. Remember both confirmed outcomes.
                            string current = created ? Missing : Revision(path);
                            if (current != previous.After && current != previous.Expected)
                                throw Conflict(path);
                            if (previous.Expected != next || previous.After != current)
                            {
                                task.Files[key] = previous with { After = current, Expected = next };
                                dirty = true;
                            }
                        }
                        continue;
                    }
                    if (previous.Pending != null || previous.After != (created ? Missing : Revision(path)))
                        throw Conflict(path);
                    task.Files[key] = previous with
                    {
                        Pending = call.OperationId,
                        Expected = created ? Revision(path) : expected
                    };
                }
                else if (created || !File.Exists(path))
                {
                    task.Files.Add(key, new(path, Missing, Missing, call.OperationId,
                        created ? Revision(path) : expected, null));
                }
                else if (originals.TryAdd(key, path)) sourceBytes += new FileInfo(path).Length;
                dirty = true;
            }
            if (!dirty) return;
            task.Reverted = false;
            if (originals.Count != 0)
            {
                var drive = new DriveInfo(Path.GetPathRoot(dir)!);
                if (drive.AvailableFreeSpace < sourceBytes + 1048576)
                    throw new EditorFault("NO_BACKUP_SPACE", "Insufficient space for a recovery copy.");
                var archive = Guid.NewGuid().ToString("N");
                Replace(Path.Combine(dir, archive + ".zip"), stream =>
                {
                    using var zip = new ZipArchive(stream, ZipArchiveMode.Create, true);
                    foreach (var (key, path) in originals)
                    {
                        using var source = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                        RejectHardLink(source);
                        using var output = zip.CreateEntry(key, CompressionLevel.Fastest).Open();
                        string before = CopyAndHash(source, output);
                        task.Files.Add(key, new(path, before, before, call.OperationId, expected, archive));
                    }
                });
            }
            Save(dir, task);
        }
    }

    /// <summary>Use for known byte payloads. Pass the version the edit was based on.</summary>
    public static void WriteAllBytes(EditorCall call, string absoluteFilePath, byte[] bytes, string? baseRevision = null)
    {
        string path = RequirePath(call.Root, absoluteFilePath);
        string before = Revision(path);
        if (baseRevision != null && baseRevision != before) throw Conflict(path);
        string expected = Convert.ToHexString(SHA256.HashData(bytes));
        if (expected == before) return;
        Expect(call, path, expected);
        Replace(path, stream => stream.Write(bytes), () =>
        {
            if (Revision(RequirePath(call.Root, path)) != before) throw Conflict(path);
        });
    }

    public static void Complete(EditorCall call)
    {
        string dir = TaskDirectory(call);
        lock (Gate)
        {
            var task = Read(dir);
            if (task.Reverting) throw new EditorFault("RECOVERY_PENDING", "Finish the interrupted restore first.");
            string? conflict = null;
            bool dirty = false;
            var unused = new HashSet<string>();
            foreach (var (key, entry) in task.Files.ToArray())
            {
                if (entry.Pending != call.OperationId) continue;
                string after = Revision(RequirePath(call.Root, entry.Path));
                if (entry.Expected != null && entry.Expected != after)
                {
                    conflict = entry.Path;
                    continue;
                }
                if (entry.Original == after)
                {
                    task.Files.Remove(key);
                    if (entry.Archive != null) unused.Add(entry.Archive);
                }
                else task.Files[key] = entry with { After = after, Pending = null, Expected = null };
                dirty = true;
            }
            if (dirty)
            {
                Save(dir, task);
                // A scan can include thousands of unchanged files. Drop only wholly
                // unused archives after the atomic metadata replacement succeeds.
                foreach (var entry in task.Files.Values)
                    if (entry.Archive != null) unused.Remove(entry.Archive);
                RemoveUnused(dir, unused);
            }
            if (conflict != null) throw Conflict(conflict);
        }
    }

    public static JsonObject Status(EditorCall call) => Inspect(call, false);
    public static JsonObject Revert(EditorCall call) => Inspect(call, true);
    public static JsonObject Recover(EditorCall call) => Inspect(call, true, interruptedOnly: true);

    private static void RemoveUnused(string dir, IEnumerable<string?> archives)
    {
        foreach (var archive in archives)
        {
            if (!Guid.TryParseExact(archive, "N", out _)) continue;
            try { File.Delete(Path.Combine(dir, archive + ".zip")); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The metadata was committed. An orphan is safer than a failed commit.
            }
        }
    }

    private static void ProcessImages(string dir, Snapshot[] changed, bool validateOnly)
    {
        foreach (var group in changed.Where(s => s.Entry.Original != Missing).GroupBy(s => s.Entry.Archive))
        {
            if (!Guid.TryParseExact(group.Key, "N", out _))
                throw new EditorFault("JOURNAL_CORRUPT", "Invalid recovery image reference.");
            var archive = Path.Combine(dir, group.Key + ".zip");
            RejectLinks(archive);
            using var zip = ZipFile.OpenRead(archive);
            foreach (var s in group)
            {
                var source = zip.GetEntry(FileKey(s.Entry.Path)) ??
                    throw new EditorFault("JOURNAL_CORRUPT", $"Missing backup: {s.Entry.Path}");
                using var input = source.Open();
                void Restore(Stream? target)
                {
                    if (CopyAndHash(input, target) != s.Entry.Original)
                        throw new EditorFault("JOURNAL_CORRUPT", $"Backup mismatch: {s.Entry.Path}");
                }
                if (validateOnly) Restore(null);
                else Replace(s.Entry.Path, stream => Restore(stream), s.Check);
            }
        }
    }

    private static JsonObject Inspect(EditorCall call, bool restore, bool interruptedOnly = false)
    {
        string dir = TaskDirectory(call);
        lock (Gate)
        {
            var task = Read(dir);
            var pending = task.Files.Values.Where(e => e.Pending != null).Select(e => e.Path).ToArray();
            var snapshots = task.Files.Values
                .Select(e => new Snapshot(call.Root, e, Revision(RequirePath(call.Root, e.Path)))).ToArray();
            var changed = snapshots.Where(s => s.Current != s.Entry.Original).ToArray();
            var conflicts = changed.Where(s => s.Current != s.Entry.After && s.Current != s.Entry.Expected)
                .Select(s => s.Entry.Path).ToArray();
            if (interruptedOnly && pending.Length == 0 && !task.Reverting) restore = false;
            string status = conflicts.Length > 0 ? "conflict" :
                pending.Length > 0 || task.Reverting ? "interrupted" : task.Reverted ? "reverted" :
                File.Exists(Path.Combine(dir, "journal.json")) ? "completed" : "empty";
            bool applied = false;
            if (restore && task.Files.Count > 0 && conflicts.Length == 0)
            {
                // Do not touch any file until every affected path and recovery image
                // passes preflight. Re-entry skips paths already matching the original.
                try
                {
                    ProcessImages(dir, changed, validateOnly: true);
                    task.Reverting = true;
                    Save(dir, task);
                    ProcessImages(dir, changed, validateOnly: false);
                    foreach (var s in changed)
                    {
                        if (s.Entry.Original == Missing)
                            CommitFile(() => File.Delete(s.Entry.Path), s.Check);
                        if (Revision(s.Entry.Path) != s.Entry.Original)
                            throw new EditorFault("RECOVERY_FAILED", $"Readback mismatch: {s.Entry.Path}");
                    }
                }
                catch (Exception e) when (e is InvalidDataException or FileNotFoundException)
                {
                    throw new EditorFault("JOURNAL_CORRUPT", $"Unreadable recovery set: {e.Message}");
                }
                catch (Exception e) when (task.Reverting && e is IOException or UnauthorizedAccessException)
                {
                    throw new EditorFault("RECOVERY_PENDING", $"Resume after resolving the file access error: {e.Message}", true);
                }
                task.Reverting = false;
                task.Reverted = true;
                var archives = task.Files.Values.Select(e => e.Archive).ToHashSet();
                task.Files.Clear();
                Save(dir, task);
                RemoveUnused(dir, archives);
                status = "reverted";
                pending = [];
                applied = true;
            }
            var paths = changed.Select(s => s.Entry.Path).ToArray();
            var result = Wire.Node(new
            {
                call.TaskId, status, changedPaths = paths, conflicts, pending,
                restored = applied ? paths : Array.Empty<string>(), captured = task.Files.Count
            })!.AsObject();
            if (call.Tool == "task.evidence" && call.Args["includeFiles"]?.GetValue<bool>() == true)
            {
                int offset = call.Args["offset"]?.GetValue<int>() ?? 0;
                int limit = call.Args["limit"]?.GetValue<int>() ?? 100;
                if (offset < 0 || limit is < 1 or > 500)
                    throw new EditorFault("INVALID_ARGUMENT", "Use offset >= 0 and limit from 1 through 500.");
                result["filesTotal"] = snapshots.Length;
                result["filesOffset"] = offset;
                result["files"] = Wire.Node(snapshots.OrderBy(s => s.Entry.Path, StringComparer.Ordinal)
                    .Skip(offset).Take(limit).Select(s => new { s.Entry.Path, s.Entry.Original,
                        s.Current, s.Entry.After, s.Entry.Expected, s.Entry.Pending }));
            }
            return result;
        }
    }
}
