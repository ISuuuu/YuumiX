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

    /// <summary>
    /// 单行直接操作卡片（委托给原生 SettingsCard，右侧直接展示操作按钮或状态开关）。
    /// 离线守卫：直接对 SettingsCard 设置 <c>IsEnabled(ui.IsLcuConnected)</c>，使标题、描述与图标
    /// 进入与 <see cref="ToolCard"/> 一致的原生 Disabled 灰态，并由 WinUI <c>Control.IsEnabled</c>
    /// 沿视觉树级联禁用右侧控件，不覆写子控件自身的附加禁用条件（如 pending 态）。
    /// </summary>
    public static Element ActionCard(
        ToolsUi ui,
        string title,
        string description,
        Element control,
        IconData? headerIcon = null) =>
        SettingsCardKit.Card(title, description, control, headerIcon: headerIcon)
            .IsEnabled(ui.IsLcuConnected);

    /// <summary>离线时统一将展开卡状态色降为 Disabled 灰态，保留原有状态文案不变。</summary>
    internal static SettingsStatus ResolveCardStatus(SettingsStatus status, bool isLcuConnected) =>
        isLcuConnected ? status : SettingsStatus.Disabled;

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
                ResolveCardStatus(Props.Status, Props.IsLcuConnected),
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
        (InfoBar(
            null,
            "LCU 客户端未连接，本页所有开关与操作已停用，配置不可修改；启动并登录英雄联盟后自动恢复。") with
        {
            Severity = Microsoft.UI.Xaml.Controls.InfoBarSeverity.Error,
            IsOpen = true,
            IsClosable = false,
        })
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
