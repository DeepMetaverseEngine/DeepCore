using System.Diagnostics;
using System.Text.Json.Nodes;

namespace DeepEditor.Contracts;

public static class WorkerHost
{
    public static async Task<int> RunAsync(string[] args, string projectId,
        Func<string, IEnumerable<IEditorToolProvider>> providers)
    {
        try
        {
            if (args.Length != 6 || args[0] != "--root" || args[2] != "--pipe" || args[4] != "--parent" ||
                !Path.IsPathFullyQualified(args[1]) || !args[3].StartsWith("DeepEditor-Worker-", StringComparison.Ordinal))
                throw new ArgumentException("Launch this worker through DeepEditor.McpServer.");
            var root = LocalTransport.Normalize(args[1]);
            if (!Directory.Exists(Path.Combine(root, "data"))) throw new DirectoryNotFoundException(root);
            using var parent = Process.GetProcessById(int.Parse(args[5]));
            using var end = new CancellationTokenSource();
            parent.EnableRaisingEvents = true;
            parent.Exited += (_, _) => end.Cancel();
            if (parent.HasExited) return 1;
            Environment.CurrentDirectory = root;
            var registry = new EditorRegistry(providers(root));
            await LocalTransport.ServeAsync(args[3], root, projectId, Guid.NewGuid().ToString("N"),
                "worker", registry.Tools, registry.ExecuteAsync, end.Token);
            return 0;
        }
        catch (OperationCanceledException) { return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
