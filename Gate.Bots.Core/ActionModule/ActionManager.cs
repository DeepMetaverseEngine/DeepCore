using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Common.Bots.BotLogic;

namespace Common.Bots.ActionModule
{
    public class ActionManager
    {
        public static ActionManager Instance { get; private set; }

        private readonly Dictionary<string, MethodInfo> actionNameMap = new();
        private readonly Dictionary<string, List<string>> groupToActionNames = new();
        private readonly Dictionary<string, Delegate> actionDelegateMap = new();

        public ActionManager()
        {
            Instance = this;

            // 自动发现程序集中所有 IActionModule 实现
            var moduleTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .Where(t => typeof(IActionModule).IsAssignableFrom(t)
                         && !t.IsInterface
                         && !t.IsAbstract);

            foreach (var type in moduleTypes)
            {
                var instance = Activator.CreateInstance(type);
                if (instance != null) ScanInstance(instance);
            }
        }

        private void ScanInstance(object target)
        {
            var methods = target.GetType()
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            foreach (var method in methods)
            {
                var groupAttr = method.GetCustomAttribute<ActionGroupAttribute>();
                var nameAttr = method.GetCustomAttribute<ActionNameAttribute>();
                if (nameAttr == null) continue;

                if (actionNameMap.ContainsKey(nameAttr.Name))
                    throw new InvalidOperationException($"行为名重复: {nameAttr.Name}");

                var parameters = method.GetParameters();
                if (parameters.Length < 1 || parameters[0].ParameterType != typeof(Bot)) continue;

                var returnType = method.ReturnType;
                if (returnType != typeof(bool) && returnType != typeof(Task<bool>)) continue;

                actionNameMap[nameAttr.Name] = method;

                var del = method.CreateDelegate(Expression.GetDelegateType(
                    (from p in method.GetParameters() select p.ParameterType)
                    .Concat(new[] { method.ReturnType }).ToArray()), target);
                actionDelegateMap[nameAttr.Name] = del;

                string group = groupAttr?.GroupName ?? "默认分组";
                if (!groupToActionNames.ContainsKey(group))
                    groupToActionNames[group] = new List<string>();
                groupToActionNames[group].Add(nameAttr.Name);
            }
        }

        public async Task<bool?> InvokeByActionNameAsync(string actionName, params object[]? parameters)
        {
            if (actionDelegateMap.TryGetValue(actionName, out var del))
            {
                var result = del.DynamicInvoke(parameters);
                if (result is Task<bool> taskBool)
                    return await taskBool.ConfigureAwait(false);
                if (result is bool b)
                    return b;
                return null;
            }
            throw new ArgumentException($"未找到行为名: {actionName}");
        }

        public Dictionary<string, List<string>> GetAllGroupsWithActionNames()
            => groupToActionNames.ToDictionary(kv => kv.Key, kv => kv.Value.ToList());

        public List<string> GetAllGroups()
            => groupToActionNames.Keys.ToList();

        public bool ContaineAction(string actionName)
            => actionNameMap.ContainsKey(actionName);

        public List<string> GetActionNamesByGroup(string groupName)
        {
            if (groupToActionNames.TryGetValue(groupName, out var actions))
                return actions.ToList();
            return new List<string>();
        }

        public Dictionary<string, List<string>> GetAllActions()
            => groupToActionNames;
    }
}
