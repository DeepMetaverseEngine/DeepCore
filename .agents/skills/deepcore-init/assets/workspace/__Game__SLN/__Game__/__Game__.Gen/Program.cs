using System;
using System.IO;
using System.Linq;
using DeepTools.CodeGen;

var assemblies = new[] { "DeepCore", "DeepCore.Event", "DeepCore.GUI", "DeepMetaGame.Data",
                         "DeepMetaGame.Host", "__Game__.Battle", "__Game__.Protocol.Data" };
var binaries = new DirectoryInfo(AppContext.BaseDirectory);
var files = assemblies.Select(name => new FileInfo(Path.Combine(binaries.FullName, name + ".dll"))).ToArray();
foreach (var file in files)
    if (!file.Exists) throw new FileNotFoundException("Missing codec input", file.FullName);

// GenSimpleMSG recreates its output directory. Keep it inside this build's intermediate output.
if (args.Length != 1 || (args[0] != "Debug" && args[0] != "Release"))
    throw new ArgumentException("Expected Debug or Release.");
var output = new DirectoryInfo(Path.Combine(binaries.FullName, "../../../../__Game__.Gen.Shared/obj",
    args[0], "netstandard2.1", "codec"));
GenCode.GenSimpleMSG(binaries, output, "__Game__.Generated", files);
GenCode.GenSimpleREF(binaries, output.CreateSubdirectory("reflection"), "__Game__.Generated", files);
