namespace DevTools.Tools;

/// <summary>工具页统一抽象，供 MainForm 左侧导航调度。</summary>
public interface IToolPage
{
    /// <summary>左侧导航显示的工具名称。</summary>
    string Title { get; }
}
