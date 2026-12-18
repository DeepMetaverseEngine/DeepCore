using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Common.Bots.ActionModule
{
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class ActionGroupAttribute : Attribute
    {
        public string GroupName { get; }

        public ActionGroupAttribute(string groupName)
        {
            GroupName = groupName;
        }
    }
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class ActionNameAttribute : Attribute
    {
        public string Name { get; }

        public ActionNameAttribute(string name)
        {
            Name = name;
        }
    }
    [AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
    public sealed class ActionShowAttribute : Attribute
    {
        public bool IsShow { get; }
        public ActionShowAttribute(bool isShow)
        {
            IsShow = isShow;
        }
    }
}
