using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Common.Bots.ActionModule
{
    public class BotActionGroup
    {
        public string GroupName { get; set; }
        public List<BotActionList> ActionLists { get; set; } = new();
    }
    public class BotActionList
    {
        public string ActionName { get; set; }
        //基础的actionName 这里数据是最小执行单元
        public List<string> SubActions { get; set; } = new();
        public string ActionGroup { get; set; }


    }


    public class BotActionManager
    {
        public BotActionManager()
        {
            var currentDir = new DirectoryInfo(Directory.GetCurrentDirectory());
            var targetDir = currentDir.Parent?.Parent?.Parent;
            string? projectName = Assembly.GetExecutingAssembly().GetName().Name;
            if (targetDir != null && targetDir.Name == projectName)
            {
                filePath = Path.Combine(targetDir.FullName, filePath);
            }
            else
            {
                filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, filePath);
            }
            BindingList = new CompontBindActionList();
            //初始化
            foreach (var group in ActionManager.Instance.GetAllActions())
            {
                BindingList.ParseData(group.Key, group.Value, false);
            }
            this.LoadFromXml(); // 可根据需要修改文件路径
            // 绑定数据
            foreach (var group in groupNameToGroup.Values)
            {
                var groupName = group.GroupName;
                var actionList = group.ActionLists.Select(l => l.ActionName).ToList();
                BindingList.ParseData(groupName, actionList, true);
            }
        }
        private static readonly Lazy<BotActionManager> _instance = new(() =>
        {
            var manager = new BotActionManager();

            return manager;
        });
        private string filePath = "BotActions.xml";
        public static BotActionManager Instance => _instance.Value;
        public CompontBindActionList BindingList { get; }

        //private List<BotActionGroup> actionGroups = new List<BotActionGroup>();
        //actionName=>BotActionList
        private Dictionary<string, BotActionList> actionNameToList = new Dictionary<string, BotActionList>();
        //groupName=>BotActionGroup
        private Dictionary<string, BotActionGroup> groupNameToGroup = new Dictionary<string, BotActionGroup>();
        //public IReadOnlyList<BotActionGroup> ActionGroups => actionGroups;
        public IReadOnlyDictionary<string, BotActionList> ActionNameToList => actionNameToList;
        public IReadOnlyDictionary<string, BotActionGroup> GroupNameToGroup => groupNameToGroup;
        public static void SaveActionGroupsToXml(Dictionary<string, BotActionGroup> groupDict, string filePath)
        {
            var xdoc = new System.Xml.Linq.XDocument(
                new System.Xml.Linq.XElement("ActionGroups",
                    groupDict.Values.Select(g =>
                        new System.Xml.Linq.XElement("ActionGroup",
                            new System.Xml.Linq.XAttribute("GroupName", g.GroupName),
                            g.ActionLists.Select(list =>
                                new System.Xml.Linq.XElement("ActionList",
                                    new System.Xml.Linq.XAttribute("ActionName", list.ActionName),
                                    new System.Xml.Linq.XAttribute("ActionGroup", list.ActionGroup),
                                    list.SubActions.Select(a => new System.Xml.Linq.XElement("SubAction", a))
                                )
                            )
                        )
                    )
                )
            );
            xdoc.Save(filePath);
        }
        public static Dictionary<string, BotActionGroup> LoadActionGroupsFromXml(string filePath)
        {
            var xdoc = System.Xml.Linq.XDocument.Load(filePath);
            return xdoc.Root.Elements("ActionGroup")
                .Select(g => new BotActionGroup
                {
                    GroupName = (string)g.Attribute("GroupName"),
                    ActionLists = g.Elements("ActionList")
                        .Select(list => new BotActionList
                        {
                            ActionName = (string)list.Attribute("ActionName"),
                            ActionGroup = (string)list.Attribute("ActionGroup"),
                            SubActions = list.Elements("SubAction").Select(a => a.Value).ToList()
                        }).ToList()
                })
                .ToDictionary(g => g.GroupName, g => g);
        }
        public void LoadFromXml()
        {
            if (File.Exists(filePath))
                groupNameToGroup = LoadActionGroupsFromXml(filePath);
            else
                groupNameToGroup = new Dictionary<string, BotActionGroup>();
            BuildActionMaps();
        }

        public void SaveToXml()
        {
            SaveActionGroupsToXml(groupNameToGroup, filePath);
        }

        public bool ContainActionName(string actionName)
        {
            if (actionNameToList.ContainsKey(actionName))
            {
                return true;
            }
            return ActionManager.Instance.ContaineAction(actionName);
        }


        private void BuildActionMaps()
        {
            actionNameToList.Clear();

            foreach (var group in groupNameToGroup)
            {
                foreach (var list in group.Value.ActionLists)
                {
                    if (!string.IsNullOrEmpty(list.ActionName))
                    {
                        actionNameToList[list.ActionName] = list;
                    }
                }
            }
        }

        public void AddAutoDefineActionList(string groupName, string actionName, List<string> subActionList)
        {
            groupNameToGroup.TryGetValue(groupName, out var group);
            if (group == null)
            {
                group = new BotActionGroup()
                {
                    GroupName = groupName
                };
                groupNameToGroup.TryAdd(groupName, group);
            }
            if (actionNameToList.ContainsKey(actionName))
            {
                actionNameToList[actionName].SubActions = subActionList;
            }
            else
            {
                var actionList = new BotActionList
                {
                    ActionName = actionName,
                    ActionGroup = groupName,
                    SubActions = subActionList
                };
                actionNameToList[actionName] = actionList;
                group.ActionLists.Add(actionList);
            }

            this.BindingList.ParseData(groupName, [actionName], true);
            SaveToXml();
        }
        public List<string> GetSubActions(string actionName)
        {
            var subActions = new List<string>();
            var actionList = actionNameToList.GetValueOrDefault(actionName);
            if (actionList != null)
            {
                subActions.AddRange(actionList.SubActions);
            }
            return subActions;
        }
        public void DelAutoDefineActionList(string groupName, string actionName)
        {
            actionNameToList.Remove(actionName);
            groupNameToGroup.TryGetValue(groupName, out var group);
            group?.ActionLists.RemoveAll(list => list.ActionName == actionName);
            if(group != null&& group.ActionLists.Count == 0)
            {
                groupNameToGroup.Remove(groupName);
            }
            this.BindingList.DeleteActionName(groupName, actionName);
            SaveToXml();
        }
    }
}
