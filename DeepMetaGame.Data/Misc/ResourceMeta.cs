using DeepCore;
using DeepCore.IO;
using DeepCore.Reflection;
using DeepCore.Geometry;
using DeepMetaGame.Data.Template;
using System;
using System.Collections.Generic;
using System.Text;

namespace DeepMetaGame.Data.Misc
{
    public class ResourceMeta
    {
        public float TotalEffectTimeMS;
        public bool TotalEffectLoop;
        public AnimationMeta[] Animates;
    }

    public class AnimationMeta
    {
        public string StateName;
        public float DurationMS;
    }



    [MessageType(BattleConstants.ResourcePropertiesMap)]
    [Expandable]
    public class ResourcePropertiesMap : ISerializable
    {
        /// <summary>
        /// md5 -> tuple
        /// </summary>
        public HashMap<string, IResourceProperties> PropertiesMap = new();
    }

    [MessageType(BattleConstants.ResourcePropertiesTuple)]
    [Expandable]
    public class ResourcePropertiesTuple
    {
        public string ResID;
        public IResourceProperties Properties;
    }

    [Desc("资源变形"), Expandable, MessageType(BattleConstants.ResourceTransform)]
    public class ResourceTransform : ISerializable
    {
        [Desc("特效资源偏移", "0.资源")] public Vector3 localPosition;
        [Desc("特效资源旋转", "0.资源")] public Vector3 localEuler;
        [Desc("特效资源缩放", "0.资源")] public Vector3 localScale = Vector3.One;
        public override string ToString()
        {
            return $"[{localPosition}] Rotate[{localEuler}] Scale[{localEuler}]";
        }
    }

    [Desc("资源变形"), Expandable, MessageType(BattleConstants.ResourceData)]
    public class ResourceData : ISNData, ISerializable
    {
        [Desc("资源ID", "0.资源"), ResourceID(ResourceType.Any)] public string ResID;
        [Desc("资源类型", "0.资源")] public ResourceType ResType = ResourceType.Any;
        [Desc("资源变形", "0.资源")] public ResourceTransform Transform;
        [Desc("资源扩展", "0.资源")] public IResourceProperties Properties;
        [Desc("皮肤名称", "3.AVATAR")] public string SkinName;
        [Desc("皮肤附件（AVATAR）", "3.AVATAR")] public string[] SkinAvatar;
        public ResourceData()
        {
            this.Properties = ZoneDataFactory.Factory.CreateResourceProperties();
        }
        public override string ToString()
        {
            return $"{ResID}";
        }
    }
}
