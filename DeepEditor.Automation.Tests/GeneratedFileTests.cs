using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Threading;
using DeepCore.IO;

public static class GeneratedFileTests
{
    public static void Run(string sandbox)
    {
        var dir = Path.Combine(sandbox, "publish-" + Guid.NewGuid().ToString("N"));
        var target = Path.Combine(dir, "sheet.json.bin");
        byte[] original = [0, 1, 2, 255, 4, 5, 6];
        byte[] replacement = [33, 0, 255];
        int writes = 0;

        void Assert(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }
        void Verify(byte[] expected)
        {
            Assert(File.ReadAllBytes(target).SequenceEqual(expected), "Unexpected target content.");
            var extra = Directory.EnumerateFileSystemEntries(dir).Where(path => path != target).ToArray();
            Assert(extra.Length == 0, "Leaked generated files: " + string.Join(", ", extra));
            Assert(writes == 1, "Publication should retry only the rename, never the producer.");
            writes = 0;
        }
        void Stage(string path, byte[] bytes)
        {
            ++writes;
            Assert(path != target && Path.GetDirectoryName(path) == dir, "Expected a sibling staging file.");
            File.WriteAllBytes(path, bytes);
        }
        try
        {
            CFiles.PublishGeneratedFile(target, temp => Stage(temp, original));
            Verify(original);
            try
            {
                CFiles.PublishGeneratedFile(target, temp =>
                {
                    Stage(temp, replacement);
                    throw new InvalidDataException("Interrupted producer.");
                });
                throw new InvalidOperationException("The producer failure was lost.");
            }
            catch (InvalidDataException e) when (e.Message == "Interrupted producer.") { }
            Verify(original);

            // A mapped reader must keep its previous bytes, while a new reader
            // sees the replacement. Opening the target for truncation fails here.
            using (var source = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var mapping = MemoryMappedFile.CreateFromFile(source, null, 0, MemoryMappedFileAccess.Read,
                       HandleInheritability.None, true))
            using (var view = mapping.CreateViewAccessor(0, original.Length, MemoryMappedFileAccess.Read))
            {
                CFiles.PublishGeneratedFile(target, temp => Stage(temp, replacement));
                var readback = new byte[original.Length];
                view.ReadArray(0, readback, 0, readback.Length);
                Assert(readback.SequenceEqual(original), "Publication changed a mapped reader's view.");
                Verify(replacement);
            }
            if (!OperatingSystem.IsWindows()) return;

            using (var reader = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var staged = new ManualResetEventSlim())
            {
                var releaser = new Thread(() =>
                {
                    staged.Wait();
                    Thread.Sleep(125);
                    reader.Dispose();
                });
                releaser.Start();
                try
                {
                    CFiles.PublishGeneratedFile(target, temp =>
                    {
                        Stage(temp, original);
                        staged.Set();
                    });
                }
                finally
                {
                    staged.Set();
                    releaser.Join();
                }
            }
            Verify(original);

            using (var held = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                try
                {
                    CFiles.PublishGeneratedFile(target, temp => Stage(temp, replacement));
                    throw new InvalidOperationException("A persistent sharing violation was not reported.");
                }
                catch (IOException e) when ((e.HResult & 0xffff) is 32 or 33 or 1224) { }
                Verify(original);
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
