using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using DeepCore.Reflection;
using DeepCore.Template.NewtonJson;
using DeepEditor.Main;
using DeepEditor.Plugin3D;
using DeepMetaGame.Data;
using DeepMetaGame.Data.ZoneEditor;
using __Game__.Battle;
using __Game__.Generated;

namespace __Game__.Win32Editor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        new ReflectionTypes();
        new NewtonJsonTemplateLoader(true);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var codec = new GameCodec();
        ZoneDataFactory.Codec = codec;
        var data = new GameDataFactory();
        var plugin = new GamePlugin(codec, data, new GameHostFactory(), new GameSlaveFactory(), new GamePlugin3D());
        ReflectionUtil.RegistAssembly(typeof(GameDataFactory).Assembly);
        if (Array.IndexOf(args, "--check-package") >= 0)
        {
            EditorPlugin.Init(plugin, Array.Empty<string>());
            var expectedData = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../data"));
            var packets = new PacketCodec();
            var scene = new SceneData { Desc = "__Game__ smoke test" };
            if (!ReferenceEquals(plugin.HostFactory.DataFactory, data) || !ReferenceEquals(plugin.SlaveFactory.DataFactory, data)
                || !string.Equals(GameEditor.DataDir, expectedData, StringComparison.OrdinalIgnoreCase)
                || packets.Read(packets.Write(scene)) is not SceneData restored || restored.Desc != scene.Desc)
                throw new InvalidOperationException("GameEditor package smoke test failed.");
            return 0;
        }
        bool checkWindow = Array.IndexOf(args, "--check-window") >= 0;
        bool loaded = false;
        if (checkWindow)
        {
            GameEditorLauncher.OnMainEndInit += (main, _) =>
            {
                main.OnLoadingOver += window =>
                {
                    loaded = true;
                    window.BeginInvoke(new Action(window.Dispose));
                };
            };
        }
        GameEditorLauncher.Main(args, plugin);
        return checkWindow && !loaded ? 1 : 0;
    }
}
