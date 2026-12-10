using DeepTools.CodeGen;
using SevenDays.Contracts;

var inputs = new DirectoryInfo(AppContext.BaseDirectory);
var definitions = new FileInfo(typeof(QueryProgress).Assembly.Location);
var framework = new FileInfo(typeof(DeepCore.Protocol.Response).Assembly.Location);
var sample = new DirectoryInfo(Environment.CurrentDirectory);
if (!File.Exists(Path.Combine(sample.FullName, "Server", "SignInModule.cs")) ||
    !File.Exists(Path.Combine(sample.FullName, "Data", "seven-days.json")))
    throw new InvalidOperationException("Run the generator from the seven-day-sign-in sample directory.");

// Only the generated directories inside these two sample projects are regenerated.
foreach (var (project, ns) in new[] { ("Client", "SevenDays.Client.Wire"), ("Server", "SevenDays.Server.Wire") })
{
    var output = new DirectoryInfo(Path.Combine(sample.FullName, project));
    GenCode.GenSimple_MSG(inputs, output, ns, definitions, framework);
}

var server = new DirectoryInfo(Path.Combine(sample.FullName, "Server"));
GenCode.GenSimple_ORM(inputs, server, "SevenDays.Server", definitions);
