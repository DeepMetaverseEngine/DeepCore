using System;
using System.IO;
using DeepCore;
using DeepCore.Game3D.Host.ZoneRuntime;
using DeepCore.Template.NewtonJson;
using DeepMetaGame.Data;
using __Game__.Battle;
using __Game__.Generated;

if (args.Length < 1 || args.Length > 2)
{
    Console.Error.WriteLine("Usage: __Game__.BattleHost <GameEditor/data> [scene ID]");
    return 2;
}

new ReflectionTypes();
new NewtonJsonTemplateLoader(true);
TemplateDataCenter.ENABLE_LOAD_FROM_BIN = false;
ZoneDataFactory.Codec = new GameCodec();
var data = new GameDataFactory();
var host = new GameHostFactory();
var slave = new GameSlaveFactory();
using var templates = data.CreateEditorTemplates(Path.GetFullPath(args[0]));
templates.LoadAllTemplates();
int sceneId = args.Length == 2 ? int.Parse(args[1]) : 1001;
var scene = templates.LoadScene(sceneId);
if (scene == null || !scene.TryGetStartTestUnit(templates.Templates, out _, out _, out var unit))
    throw new InvalidDataException($"Scene {sceneId} needs a spawn region and a test actor.");
using var battle = new LocalBattleSinglePlay(templates, host, slave, scene, actorTemplateID: unit.ID);
battle.Start();
for (int frame = 0; frame < 120 && battle.Layer.Actor == null; frame++)
{
    battle.BeginUpdate(16);
    battle.Update();
}
if (battle.ActorPlayer == null || battle.Layer.Actor?.TemplateID != unit.ID)
    throw new InvalidOperationException("Player did not reach both Host and Slave.");
Console.WriteLine($"PASS: scene {scene.ID}, Host and Slave actor {unit.ID}.");
return 0;
