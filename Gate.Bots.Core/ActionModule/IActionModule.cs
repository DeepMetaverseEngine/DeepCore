namespace Common.Bots.ActionModule
{
    /// <summary>
    /// 标记接口。实现此接口的类会被 ActionManager 自动扫描注册。
    /// 新动作模块只需实现此接口并为方法加 [ActionName][ActionGroup] 特性，无需手动注册。
    /// </summary>
    public interface IActionModule { }
}
