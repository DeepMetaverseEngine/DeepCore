using DeepEditor.Contracts;
using DeepEditor.McpServer;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.Text.Json;
using System.Text.Json.Nodes;

if (args.Length != 2 || args[0] != "--root" || !Path.IsPathFullyQualified(args[1]))
{
    Console.Error.WriteLine("Usage: DeepEditor.McpServer --root <absolute GameEditor directory>");
    return 2;
}
try
{
    await using var router = new EditorRouter(args[1]);
    var options = new McpServerOptions
    {
        ServerInfo = new Implementation { Name = "DeepEditor", Version = "1.0.0" },
        Handlers = new McpServerHandlers
        {
            ListToolsHandler = async (_, ct) => new ListToolsResult
            {
                Tools = (await router.ListAsync(ct)).Select(s => new Tool
                {
                    Name = s.Name,
                    Description = s.Description,
                    InputSchema = JsonSerializer.SerializeToElement(s.Schema, Wire.Json),
                    Annotations = new ToolAnnotations { ReadOnlyHint = !s.Writes, DestructiveHint = s.Writes, OpenWorldHint = false },
                }).ToList()
            },
            CallToolHandler = async (request, ct) =>
            {
                var parameters = request.Params ?? throw new ArgumentException("Missing tool name.");
                var input = JsonSerializer.SerializeToNode(parameters.Arguments, Wire.Json)?.AsObject() ?? new JsonObject();
                var response = await router.CallAsync(parameters.Name, input, ct);
                return new CallToolResult
                {
                    IsError = response["status"]?.ToString() != "succeeded",
                    Content = [new TextContentBlock { Text = response.ToJsonString(Wire.Json) }],
                    StructuredContent = JsonSerializer.SerializeToElement(response, Wire.Json)
                };
            }
        }
    };
    await using var server = McpServer.Create(new StdioServerTransport(options), options);
    await server.RunAsync();
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine(e);
    return 1;
}
