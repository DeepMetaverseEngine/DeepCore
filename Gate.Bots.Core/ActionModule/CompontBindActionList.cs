using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Bots.ActionModule
{
    public class CompontBindActionList
    {
        //自定义的group列表
        private BindingList<string> autoDefineGroupList = new BindingList<string>();
        private Dictionary<string, BindingList<string>> autoDefineActionList = new Dictionary<string, BindingList<string>>();
        //所有的group列表
        private BindingList<string> allGroupList = new BindingList<string>();
        private Dictionary<string, BindingList<string>> allActionList = new Dictionary<string, BindingList<string>>();
        public BindingList<string> AutoDefineGroupList => autoDefineGroupList;
        //public BindingList<string> AutoDefineActionList => autoDefineActionList;
        public BindingList<string> AllGroupList => allGroupList;
        //public BindingList<string> AllActionList => allActionList;
        //key=>groupName
        public IReadOnlyDictionary<string, BindingList<string>> AllActionList => allActionList;
        public void ParseData(string groupName, List<string> actionNames,bool isAutoDefine)
        {
            if (!string.IsNullOrWhiteSpace(groupName) && actionNames != null)
            {

                foreach (var actionName in actionNames)
                {
                    if (isAutoDefine)
                    {
                       AddAutoDefineActionName(groupName, actionName);
                    }
                    AddAllActionName(groupName, actionName);
                }
            }
        }
        private void AddAutoDefineActionName(string groupName, string actionName)
        {
            if (!string.IsNullOrWhiteSpace(groupName) && !string.IsNullOrWhiteSpace(actionName))
            {
                if (!autoDefineGroupList.Contains(groupName))
                {
                    autoDefineGroupList.Add(groupName);
                }

                //Auto也加上
                if (!autoDefineActionList.ContainsKey(groupName))
                {
                    autoDefineActionList[groupName] = new BindingList<string>();
                }
                if (!autoDefineActionList[groupName].Contains(actionName))
                {
                    autoDefineActionList[groupName].Add(actionName);
                }
            }
        }

        private void AddAllActionName(string groupName, string actionName)
        {
            if (!string.IsNullOrWhiteSpace(groupName) && !string.IsNullOrWhiteSpace(actionName))
            {
                if (!allGroupList.Contains(groupName))
                {
                    allGroupList.Add(groupName);
                }
                if (!allActionList.ContainsKey(groupName))
                {
                    allActionList[groupName] = new BindingList<string>();
                }
                if (!allActionList[groupName].Contains(actionName))
                {
                    allActionList[groupName].Add(actionName);
                }

            }
        }
        public void DeleteActionName(string groupName, string actionName)
        {
            if (!string.IsNullOrWhiteSpace(groupName) && !string.IsNullOrWhiteSpace(actionName))
            {
                if (allActionList.ContainsKey(groupName))
                {
                    allActionList[groupName].Remove(actionName);
                    if (allActionList[groupName].Count == 0)
                    {
                        allActionList.Remove(groupName);
                        allGroupList.Remove(groupName);
                    }
                }
                if (autoDefineActionList.ContainsKey(groupName))
                {
                    autoDefineActionList[groupName].Remove(actionName);
                    if (autoDefineActionList[groupName].Count == 0)
                    {
                        autoDefineActionList.Remove(groupName);
                        autoDefineGroupList.Remove(groupName);
                    }
                }
            }
        }
        public BindingList<string> GetAutoDefineActions(string groupName)
        {
            if (autoDefineActionList.ContainsKey(groupName))
            {
                return autoDefineActionList[groupName];
            }
            return new BindingList<string>();
        }
        public BindingList<string> GetAllActions(string groupName)
        {
            if (allActionList.ContainsKey(groupName))
            {
                return allActionList[groupName];
            }
            return new BindingList<string>();
        }

        //public void DeleteGroupName(string groupName)
        //{
        //    allGroupList.Remove(groupName);
        //    autoDefineGroupList.Remove(groupName);
        //    if (autoDefineActionList.ContainsKey(groupName))
        //    {
        //        autoDefineActionList.Remove(groupName);
        //    }
        //    allActionList.Remove(groupName);
        //}


    }
}
