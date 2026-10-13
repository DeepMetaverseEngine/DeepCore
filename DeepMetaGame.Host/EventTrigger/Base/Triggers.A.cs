using DeepCore.EventTrigger;
using DeepCore.Game3D.Host.Instance;
using DeepCore.GameData.EventTrigger;
using DeepCore.Reflection;
using static DeepCore.Colors;

namespace DeepCore.GameData.Zone.ZoneEditor.EventTrigger
{
    public abstract class ZoneAbstractTrigger : DeepCore.EventTrigger.Data.AbstractTrigger
    {
        //         sealed public override void ToFunctionText(DeepCore.EventTrigger.EventStringBuilder sw)
        //         {
        //             this.ToFunctionText(new EventStringBuilder(sw));
        //         }
        //         public virtual void ToFunctionText(EventStringBuilder sw) { }
        sealed protected override void Listen(DeepCore.EventTrigger.EventExecutor api, DeepCore.EventTrigger.IEventArguments args)
        {
            this.Listen(api as IEventTriggerAdapter, (EventArguments)args);
        }
        sealed protected override void Disposing(EventExecutor api)
        {
            this.Disposing(api as IEventTriggerAdapter);
        }
        protected abstract void Listen(IEventTriggerAdapter api, EventArguments args);
        protected virtual void Disposing(IEventTriggerAdapter api) { }
    }
    public abstract class ZoneTrigger<Z> : ZoneAbstractTrigger where Z: InstanceZone
    {
        protected abstract void Listen(IEventTriggerAdapter api, EventArguments args, Z zone);
        protected virtual void Disposing(IEventTriggerAdapter api, Z zone) { }

        protected sealed override void Disposing(IEventTriggerAdapter api)
        {
            if (api.ZoneAPI is Z zone)
            {
                Disposing(api, zone);
            }
        }
        protected sealed override void Listen(IEventTriggerAdapter api, EventArguments args)
        {
            if (api.ZoneAPI is Z zone)
            {
                Listen(api, args, zone);
            }
        }
    }
    //-------------------------------------------------------------------


    //     [Desc("注释", "注释")]
    //     public class CommentTrigger : ZoneAbstractTrigger
    //     {
    //         [Desc("注释")]
    //         public string Comment = "注释";
    //         public override void ToFunctionText(EventStringBuilder sw)
    //         {
    //             sw.AppendFormat("<c color='" + sw.COLOR_COMMENT + "'><![CDATA[# {0}]]></c>", Comment);
    //         }
    //         protected override void Listen(IEventTriggerAdapter api, EventArguments args)
    //         {
    //         }
    //     }
}
