using CommunityToolkit.WinUI.Controls;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Hooks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using YuumiX.App.Composition;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.Core.Features.Tools;
using YuumiX.Core.Lcu;
using YuumiX.Core.Persistence;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Tools;

/// <summary>
/// 分节渲染的公共上下文：页面持有全部状态与副作用，分节文件只读快照 + 回调写回（R14 拆分约定）。
/// 每次渲染由 ToolsPage 重建，分节不得缓存。
/// </summary>
internal sealed record ToolsUi(
    AppConfig Config,
    YuumiPalette Palette,
    IToastService Toast,
    IToolsService Tools,
    IFriendCleanerService FriendCleaner,
    LcuConnection Connection,
    ILogger Logger,
    bool IsLcuConnected,
    ISet<string> ExpandedKeys,
    Action<string, bool> SetExpanded,
    Action<string> Commit,
    YuumiX.Core.Localization.I18nService I18n);

/// <summary>跨分节共享的二次确认开关（快速重启客户端 / 卸下勋章 / 卸下头像框）。</summary>
internal sealed record ConfirmUi(bool RestartClient, bool ClearBadges, bool ClearBorder);

/// <summary>工具箱页共享视觉构件：卡片壳、行布局、开关与横幅（R14，禁止复制到第二个页面）。</summary>
internal static class ToolsVisuals
{
    // 与设置页同一字阶与节奏：分组小标题 BodyStrong(14 / SemiBold) + Level2，标题下 8px，首组顶 4px，其余组顶 28px。
    public static Element GroupHeader(string title) =>
        BodyStrong(title)
            .HeadingLevel(AutomationHeadingLevel.Level2);

    public static Element SectionGroup(string title, Element content, bool isFirst = false) =>
        VStack(8, GroupHeader(title), content)
            .Margin(top: isFirst ? 4 : 28);

    /// <summary>展开区二级子卡片：全宽对齐、自带原生分隔线，不配图标。</summary>
    public static Element SubCard(string label, Element control, string? description = null) =>
        SettingsCardKit.Card(label.TrimEnd(':', '：'), description, control);

    // 离线守卫：客户端没开时开关一律禁用。旧系统是整页 opacity 0.5 + pointer-events:none，
    // 本版改为按控件禁用——半透明叠在 Mica + 半透明卡片上会把 12~14px 中文压成灰雾（见 OfflineBanner 注释）。
    //
    // 父开关联动（isEnabled）：从属开关控制的分支在父开关关闭时根本不会执行（例如
    // AramTeamSideAgent.OnPhaseChanged 首行 `if (!cfg.EnableAutoAramTeamSide) return;`），
    // 让它保持可拨动只会写成脏配置、且拨完界面上毫无反应——看起来就像开关坏了。
    // 与离线守卫相与：任一条件不满足即禁用。
    public static Element CleanToggle(
        ToolsUi ui,
        bool value,
        Action<bool> onChange,
        string? automationName = null,
        bool isEnabled = true) =>
        ToggleSwitch(
            value,
            v => onChange(v),
            header: null,
            onContent: ui.I18n.T("tools.on", "开"),
            offContent: ui.I18n.T("tools.off", "关"))
            .MinWidth(0)
            .HAlign(HorizontalAlignment.Right)
            .IsEnabled(ui.IsLcuConnected && isEnabled)
            .AutomationName(automationName ?? string.Empty);

    // 离线守卫：客户端没开时右侧控件一律禁用（改了也不会生效，只会留下脏配置）。
    //
    // IsEnabled 的语义是「设置 Control.IsEnabled」，只对真正的控件有效；
    // 传进来的若是一组按钮的容器（StackPanel），它没有这个属性，
    // 这类组合控件必须由调用方逐个按钮再禁一次（见 ClientSection 的重启卡片 / ProfileSection 的在线状态卡片）。
    public static Element Guard(ToolsUi ui, Element control) =>
        control is StackElement ? control : control.IsEnabled(ui.IsLcuConnected);

    /// <summary>单行直接操作卡片（委托给原生 SettingsCard，右侧直接展示操作按钮或状态开关）。</summary>
    public static Element ActionCard(
        ToolsUi ui,
        string title,
        string description,
        Element control,
        IconData? headerIcon = null) =>
        SettingsCardKit.Card(title, description, Guard(ui, control), headerIcon: headerIcon);

    /// <summary>
    /// 可折叠工具卡片（委托给原生 SettingsExpander）：
    /// 展开区多行项必须拆成 SettingsCard[]，整块自定义表单走 SettingsCardKit.ContentCard，
    /// 由 <see cref="SettingsCardKit.Expander(string,string,SettingsStatus,Element?,Element[],IconData?,string?)"/> 自动归一化兜底。
    /// 离线守卫：未连接时强制收起并禁用，保留展开记忆（ExpandedKeys）待重连后恢复。
    /// </summary>
    public static Element ToolCard(
        ToolsUi ui,
        string key,
        string title,
        string description,
        string statusText,
        SettingsStatus status,
        Element[] innerItems,
        IconData? headerIcon = null,
        bool hideStatusWhenExpanded = false) =>
        Component<ToolExpander, ToolExpanderProps>(
            new ToolExpanderProps(
                Key: key,
                Title: title,
                Description: description,
                StatusText: statusText,
                HideStatusWhenExpanded: hideStatusWhenExpanded,
                Status: status,
                IsExpanded: ui.IsLcuConnected && ui.ExpandedKeys.Contains(key),
                IsLcuConnected: ui.IsLcuConnected,
                InnerItems: innerItems,
                HeaderIcon: headerIcon,
                OnExpandedChanged: ui.SetExpanded))
            .WithKey($"tool_expander_{key}");

    /// <summary>单块自定义表单的简写重载。</summary>
    public static Element ToolCard(
        ToolsUi ui,
        string key,
        string title,
        string description,
        string statusText,
        SettingsStatus status,
        Element innerContent,
        IconData? headerIcon = null,
        bool hideStatusWhenExpanded = false) =>
        ToolCard(ui, key, title, description, statusText, status, [innerContent], headerIcon, hideStatusWhenExpanded);

    private sealed record ToolExpanderProps(
        string Key,
        string Title,
        string Description,
        string StatusText,
        bool HideStatusWhenExpanded,
        SettingsStatus Status,
        bool IsExpanded,
        bool IsLcuConnected,
        Element[] InnerItems,
        IconData? HeaderIcon,
        Action<string, bool> OnExpandedChanged);

    private sealed class ToolExpander : Component<ToolExpanderProps>
    {
        public override Element Render()
        {
            var propsRef = UseRef(Props);
            propsRef.Current = Props;

            // 事件委托跨渲染固定同一实例，确保 OnUnmountAdd 能够准确解绑（AGENTS.md §5.7）。
            var expandedHandlerRef = UseRef<EventHandler?>(null);
            expandedHandlerRef.Current ??= (_, _) =>
            {
                var p = propsRef.Current;
                if (p.IsLcuConnected)
                {
                    p.OnExpandedChanged(p.Key, true);
                }
            };

            var collapsedHandlerRef = UseRef<EventHandler?>(null);
            collapsedHandlerRef.Current ??= (_, _) =>
            {
                var p = propsRef.Current;
                if (p.IsLcuConnected)
                {
                    p.OnExpandedChanged(p.Key, false);
                }
            };

            var displayStatusText = Props.IsExpanded && Props.HideStatusWhenExpanded
                ? string.Empty
                : Props.StatusText;

            var expander = (SettingsExpanderElement)SettingsCardKit.Expander(
                Props.Title,
                Props.Description,
                Props.Status,
                headerControl: null,
                innerItems: Props.InnerItems,
                headerIcon: Props.HeaderIcon,
                statusText: displayStatusText);

            return (expander with { IsExpanded = Props.IsExpanded })
                .IsEnabled(Props.IsLcuConnected)
                .OnMountAdd(fe =>
                {
                    if (fe is SettingsExpander se)
                    {
                        se.Expanded += expandedHandlerRef.Current;
                        se.Collapsed += collapsedHandlerRef.Current;
                    }
                })
                .OnUnmountAdd(fe =>
                {
                    if (fe is SettingsExpander se)
                    {
                        se.Expanded -= expandedHandlerRef.Current;
                        se.Collapsed -= collapsedHandlerRef.Current;
                    }
                });
        }
    }

    /// <summary>
    /// 离线提示横幅。离线时不整页降透明度：0.6 叠在 Mica + 半透明卡片上会把正文压成一片灰雾，
    /// 12~14px 中文几乎不可读；禁用提示由本横幅承担，卡片保持正常对比度。
    /// </summary>
    public static Element OfflineBanner() =>
        Border(
            HStack(8,
                Body(Icons.Warning)
                    .FontFamily(Icons.FontFamily)
                    .Foreground(Theme.Ref("SystemFillColorCriticalBrush"))
                    .VAlign(VerticalAlignment.Center),
                Caption("LCU 客户端未连接，本页所有开关与操作已停用，配置不可修改；启动并登录英雄联盟后自动恢复。")
                    .Foreground(Theme.Ref("SystemFillColorCriticalBrush"))
                    .VAlign(VerticalAlignment.Center)
            )
        )
        .Background(Theme.Ref("CardBackgroundFillColorDefaultBrush"))
        .BorderBrush(Theme.Ref("SystemFillColorCriticalBrush"))
        .BorderThickness(1)
        .CornerRadius(YuumiTheme.OverlayRadius)
        .Padding(12, 8)
        .Margin(new Thickness(0, 4, 0, 16));
}

/// <summary>AsyncValue 到列表的适配与加载态判定（Tools 页目录/挑战资源共用）。</summary>
internal static class AsyncValueListExtensions
{
    public static IReadOnlyList<T> AsList<T>(this AsyncValue<IReadOnlyList<T>> value) => value switch
    {
        AsyncValue<IReadOnlyList<T>>.Data d => d.Value,
        AsyncValue<IReadOnlyList<T>>.Reloading r => r.Previous,
        _ => Array.Empty<T>(),
    };

    public static bool IsLoading<T>(this AsyncValue<IReadOnlyList<T>> value) =>
        value is AsyncValue<IReadOnlyList<T>>.Loading;
}
