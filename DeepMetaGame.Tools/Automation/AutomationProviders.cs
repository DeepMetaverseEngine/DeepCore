using System.Collections.Generic;
using DeepEditor.Contracts;

namespace DeepMetaGame.Tools.Automation;

public static class AutomationProviders
{
    public static IEnumerable<IEditorToolProvider> Create() =>
        [new TemplateTools(), new BattleTools(), new GraphTools(), new CardTools(), new DataTools()];
}
