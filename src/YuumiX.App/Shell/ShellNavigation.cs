using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Navigation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using YuumiX.App.Composition;
using YuumiX.App.Controls;
using YuumiX.App.Navigation;
using YuumiX.App.Pages;
using YuumiX.App.Pages.Career;
using YuumiX.App.Pages.GameInfo;
using YuumiX.App.Pages.Home;
using YuumiX.App.Pages.Notice;
using YuumiX.App.Pages.SavedPlayers;
using YuumiX.App.Pages.Search;
using YuumiX.App.Pages.Settings;
using YuumiX.App.Pages.Tools;
using YuumiX.App.Theming;
using YuumiX.App.Windowing;
using YuumiX.Core;
using YuumiX.Core.Automation;
using YuumiX.Core.Lcu;
using YuumiX.Core.Localization;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Shell;

/// <summary>
/// 侧边栏「修复无限加载」动作的并发防重入状态。
/// </summary>
internal sealed class ReconnectActionState
{
    private int _inFlight;

    internal bool TryBegin() => Interlocked.CompareExchange(ref _inFlight, 1, 0) == 0;

    internal void End() => Interlocked.Exchange(ref _inFlight, 0);
}

/// <summary>
/// 侧边栏开合与自适应显示模式状态机，将「当前视觉开合态」与「用户宽窗常驻偏好」解耦。
/// 纯决策方法不依赖 <see cref="NavigationView"/> 控件实例，供单元测试直接覆盖。
/// </summary>
internal sealed class NavigationPaneState(bool initialPreferredOpen)
{
    internal bool Initialized { get; set; }

    internal bool PreferredExpandedOpen { get; set; } = initialPreferredOpen;

    internal NavigationViewDisplayMode CurrentDisplayMode { get; set; } = NavigationViewDisplayMode.Expanded;

    internal int SuppressPersistDepth { get; private set; }

    internal int ReconcileSequence { get; set; }

    internal bool IsPersistSuppressed => SuppressPersistDepth > 0;

    internal void BeginSuppressPersist() => SuppressPersistDepth++;

    internal void EndSuppressPersist()
    {
        if (SuppressPersistDepth > 0)
        {
            SuppressPersistDepth--;
        }
    }

    internal (bool TargetOpen, bool RequiresDeferredOpen) EvaluateInitialLoad(
        NavigationViewDisplayMode displayMode,
        bool currentIsPaneOpen)
    {
        CurrentDisplayMode = displayMode;

        if (displayMode != NavigationViewDisplayMode.Expanded)
        {
            // 窄窗启动绝不强行弹出遮挡浮层，也不覆盖用户的宽窗常驻偏好。
            return (TargetOpen: false, RequiresDeferredOpen: false);
        }

        if (!PreferredExpandedOpen)
        {
            // 收起态同步关闭，避免模板默认展开造成首帧「先开后收」闪烁。
            return (TargetOpen: false, RequiresDeferredOpen: false);
        }

        return (TargetOpen: true, RequiresDeferredOpen: !currentIsPaneOpen);
    }

    internal (bool ShouldApplyVisual, bool TargetOpen, bool ShouldPersist) EvaluatePaneOpenChanged(
        bool open,
        NavigationViewDisplayMode liveDisplayMode,
        double actualWidth)
    {
        if (!Initialized)
        {
            return (false, open, false);
        }

        bool isUserExpandedToggle = !IsPersistSuppressed
            && CurrentDisplayMode == NavigationViewDisplayMode.Expanded
            && liveDisplayMode == NavigationViewDisplayMode.Expanded
            && (actualWidth <= 0 || actualWidth >= ShellNavigation.ExpandedModeThresholdWidth);

        if (isUserExpandedToggle)
        {
            PreferredExpandedOpen = open;
            return (true, open, true);
        }

        return (true, open, false);
    }

    internal (bool ShouldReconcilePane, bool TargetOpen) EvaluateDisplayModeChanged(
        NavigationViewDisplayMode newMode,
        bool currentIsPaneOpen)
    {
        CurrentDisplayMode = newMode;

        if (!Initialized)
        {
            return (false, currentIsPaneOpen);
        }

        if (newMode == NavigationViewDisplayMode.Expanded)
        {
            return (true, PreferredExpandedOpen);
        }

        return (false, currentIsPaneOpen);
    }
}

/// <summary>
/// 侧边栏导航项构建、开合状态校正、动作项/路由项分发、游戏阶段自动跳转及页面路由工厂。
/// </summary>
internal static class ShellNavigation
{
    /// <summary>进入 Compact（图标栏）模式的最小窗口宽度（DIP，WinUI 3 原生默认值）。</summary>
    internal const double CompactModeThresholdWidth = 641d;

    /// <summary>进入 Expanded（内联常驻）模式的最小窗口宽度（DIP，WinUI 3 原生默认值）。</summary>
    internal const double ExpandedModeThresholdWidth = 1008d;

    /// <summary>解析顶级导航切页过渡动画。</summary>
    internal static NavigationTransition ResolvePageTransition(
        AppRoute currentRoute,
        bool isClientConnected,
        bool reducedMotion,
        bool highContrast)
    {
        if (reducedMotion || highContrast)
        {
            return NavigationTransition.None;
        }

        // LCU 未连接时，主页/生涯/战绩查询/对局信息共用同一张 LcuOfflineState 居中占位，
        // 抑制过渡避免占位闪烁；而设置/工具箱/路人集/公告为真实页面，照常播放原生入场动效。
        if (!isClientConnected && currentRoute is AppRoute.HomeRoute
            or AppRoute.CareerRoute
            or AppRoute.SearchRoute
            or AppRoute.GameInfoRoute)
        {
            return NavigationTransition.None;
        }

        return NavigationTransition.Entrance();
    }
    /// <summary>构造主导航区菜单项，按隐藏菜单配置过滤并应用当前语言标签。</summary>
    internal static NavigationViewItemData[] BuildPrimaryMenuItems(
        I18nService i18n,
        bool hideTft,
        bool hideSavedPlayers) =>
        RouteCatalog.Primary
            .Where(item => item.Key switch
            {
                "Tft" => !hideTft,
                "SavedPlayers" => !hideSavedPlayers,
                _ => true,
            })
            .Select(item => NavItem(GetNavLabel(i18n, item.Key, item.Label), item.Glyph, item.Key))
            .ToArray();

    /// <summary>
    /// 构造底部附加操作区的菜单项。
    ///
    /// 动作项（OP.GG / 修复无限加载 / 公告）在前、路由项（设置）在后，
    /// 拼出来的顺序即旧版 sidebar-bottom 的排列顺序。
    ///
    /// OP.GG 用旧版同款品牌图标（54px PNG，3.4× 超采样，对应显示面 16 DIP）覆盖 Segoe 字形；公告与其余菜单项
    /// 一致走 Segoe 字形（<see cref="Icons.Notice"/>，RouteCatalog.FooterActions 已配好），
    /// 不再保留旧版 Feather 铃铛的填充几何特殊渲染。
    /// </summary>
    internal static NavigationViewItemData[] BuildFooterItems(I18nService i18n)
    {
        var items = new List<NavigationViewItemData>();

        foreach (var action in RouteCatalog.FooterActions)
        {
            var label = GetNavLabel(i18n, action.Tag, action.Label);
            var item = NavItem(label, action.Glyph, action.Tag);

            if (action.Tag == SidebarTags.Opgg && !string.IsNullOrEmpty(AppAssets.OpggNavIconUri))
            {
                // 旧版用的是彩色品牌 SVG 而非 Segoe 字形；IconElement 优先于 Icon 字形渲染。
                item = item with { IconElement = ImageIcon(new Uri(AppAssets.OpggNavIconUri)) };
            }

            items.Add(item);
        }

        foreach (var route in RouteCatalog.Footer)
        {
            var label = GetNavLabel(i18n, route.Key, route.Label);
            items.Add(NavItem(label, route.Glyph, route.Key));
        }

        return items.ToArray();
    }

    internal static string GetNavLabel(I18nService i18n, string key, string fallback) => key switch
    {
        "Home" => i18n.T("nav.home", fallback),
        "Career" => i18n.T("nav.career", fallback),
        "Search" => i18n.T("nav.search", fallback),
        "GameInfo" => i18n.T("nav.gameinfo", fallback),
        "Tft" => i18n.T("nav.tft", fallback),
        "SavedPlayers" => i18n.T("nav.savedPlayers", fallback),
        "Tools" => i18n.T("nav.tools", fallback),
        "Settings" => i18n.T("nav.settings", fallback),
        SidebarTags.Opgg => i18n.T("nav.opgg", fallback),
        SidebarTags.Reconnect => i18n.T("nav.reconnect", fallback),
        SidebarTags.Notice => i18n.T("nav.notice", fallback),
        _ => fallback,
    };

    /// <summary>
    /// 创建 NavigationView.Loaded 回调（需经 UseRef 缓存为稳定委托）：
    /// 按当前显示模式与持久化偏好校正初值，窄窗启动保持收起且不污染偏好，
    /// 宽窗展开态若模板未默认打开则延后到调度器 Low 优先级以保证标签正常渲染。
    /// </summary>
    internal static RoutedEventHandler CreatePaneLoadedHandler(
        NavigationPaneState paneState,
        Action<bool> setPaneOpen,
        Action<NavigationViewDisplayMode> setDisplayMode) =>
        (sender, _) =>
        {
            if (sender is not NavigationView view)
            {
                return;
            }

            var mode = view.DisplayMode;
            var (targetOpen, requiresDeferredOpen) = paneState.EvaluateInitialLoad(mode, view.IsPaneOpen);
            setDisplayMode(mode);

            if (!requiresDeferredOpen)
            {
                paneState.BeginSuppressPersist();
                try
                {
                    if (view.IsPaneOpen != targetOpen)
                    {
                        view.IsPaneOpen = targetOpen;
                    }
                }
                finally
                {
                    paneState.EndSuppressPersist();
                }

                setPaneOpen(view.IsPaneOpen);
                paneState.Initialized = true;
                return;
            }

            // 宽窗偏好展开但模板当前仍处于收起态：推到调度器队列 Low 优先级等首轮布局完成再展开，
            // 避免 LeftCompact/Auto 切换阶段文字标签状态未刷新。
            view.DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low,
                () =>
                {
                    paneState.BeginSuppressPersist();
                    try
                    {
                        var liveMode = view.DisplayMode;
                        setDisplayMode(liveMode);

                        if (liveMode == NavigationViewDisplayMode.Expanded && !view.IsPaneOpen)
                        {
                            view.IsPaneOpen = true;
                        }
                        else if (liveMode != NavigationViewDisplayMode.Expanded && view.IsPaneOpen)
                        {
                            view.IsPaneOpen = false;
                        }
                    }
                    finally
                    {
                        paneState.EndSuppressPersist();
                    }

                    setPaneOpen(view.IsPaneOpen);
                    paneState.Initialized = true;
                });
        };

    /// <summary>
    /// 窗口跨断点缩放导致的显示模式变化：
    /// 切回 Expanded 时按用户偏好恢复并排队一次 High 优先级续延兜底（防 WinUI 晚于本事件自动 OpenPane）；
    /// 切入 Compact / Minimal 时仅同步视觉态，不覆盖持久化偏好。
    /// </summary>
    internal static void HandleDisplayModeChanged(
        NavigationViewDisplayMode newMode,
        NavigationView? view,
        NavigationPaneState paneState,
        Action<bool> setPaneOpen,
        Action<NavigationViewDisplayMode> setDisplayMode)
    {
        setDisplayMode(newMode);
        var (shouldReconcilePane, targetOpen) = paneState.EvaluateDisplayModeChanged(newMode, view?.IsPaneOpen ?? false);

        if (!shouldReconcilePane)
        {
            if (paneState.Initialized && view is not null)
            {
                setPaneOpen(view.IsPaneOpen);
            }

            return;
        }

        if (view is null)
        {
            return;
        }

        paneState.BeginSuppressPersist();
        int seq = ++paneState.ReconcileSequence;

        if (view.IsPaneOpen != targetOpen)
        {
            view.IsPaneOpen = targetOpen;
        }

        setPaneOpen(targetOpen);

        var dispatcherQueue = view.DispatcherQueue;
        if (dispatcherQueue is null)
        {
            paneState.EndSuppressPersist();
            return;
        }

        bool enqueued = dispatcherQueue.TryEnqueue(
            DispatcherQueuePriority.High,
            () =>
            {
                try
                {
                    if (paneState.ReconcileSequence == seq
                        && view.DisplayMode == NavigationViewDisplayMode.Expanded
                        && view.IsPaneOpen != paneState.PreferredExpandedOpen)
                    {
                        view.IsPaneOpen = paneState.PreferredExpandedOpen;
                    }

                    if (paneState.ReconcileSequence == seq)
                    {
                        setPaneOpen(view.IsPaneOpen);
                    }
                }
                finally
                {
                    paneState.EndSuppressPersist();
                }
            });

        if (!enqueued)
        {
            paneState.EndSuppressPersist();
        }
    }

    /// <summary>
    /// 导航栏开合变化 → 始终同步本地视觉状态；仅在宽窗 Expanded 且非初始化/缩放校正期时写回 config.json。
    /// </summary>
    internal static void HandlePaneOpenChanged(
        bool open,
        NavigationView? view,
        NavigationPaneState paneState,
        Action<bool> setPaneOpen,
        AppServices services,
        ILogger logger)
    {
        var liveMode = view?.DisplayMode ?? paneState.CurrentDisplayMode;
        var actualWidth = view?.ActualWidth ?? 0;
        var (shouldApplyVisual, targetOpen, shouldPersist) = paneState.EvaluatePaneOpenChanged(open, liveMode, actualWidth);

        if (shouldApplyVisual)
        {
            setPaneOpen(targetOpen);
        }

        if (!shouldPersist || services.Config.Personalization.NavigationPaneOpen == open)
        {
            return;
        }

        services.Config.Personalization.NavigationPaneOpen = open;
        try
        {
            services.ConfigStore.SaveWithBackup(services.Config);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "导航栏开合状态写入 config.json 失败，本次变更不会跨启动保留");
        }
    }

    /// <summary>响应顶部 TitleBar 的侧栏切换按钮点击。</summary>
    internal static void HandlePaneToggleRequested(NavigationView? view)
    {
        if (view is null)
        {
            return;
        }

        // 不包裹 SuppressPersist：这是用户显式切换，是否持久化交由 PaneOpenChanged 按显示模式判定。
        view.IsPaneOpen = !view.IsPaneOpen;
    }

    /// <summary>
    /// 处理侧边栏底部动作项（OP.GG / 修复无限加载 / 公告）：
    /// 动作项统一走 ItemInvoked，确保重复点击已选中项时仍能触发。
    /// </summary>
    internal static void HandleActionTag(
        string? tag,
        bool isClientConnected,
        ILcuTransport? transport,
        I18nService i18n,
        ToastQueue toastQueue,
        Action<bool> setShowNotice,
        ReconnectActionState? reconnectState = null,
        ILogger? logger = null)
    {
        if (tag == SidebarTags.Opgg)
        {
            if (!isClientConnected)
            {
                toastQueue.Error("请先连接客户端");
            }
            else
            {
                OpggWindowHost.ShowOrActivate();
            }

            return;
        }

        if (tag == SidebarTags.Reconnect)
        {
            if (!isClientConnected || transport is null)
            {
                toastQueue.Error("请先连接客户端");
                return;
            }

            _ = FixInfiniteLoadingAsync(transport, i18n, toastQueue, reconnectState, logger);
            return;
        }

        if (tag == SidebarTags.Notice)
        {
            // 旧版行为（App.vue navigate('notice')）：不切换页面，只弹出右下角公告弹窗。
            // threadSafe：自动关闭计时器在后台线程触发 OnClose（ADR-07）。
            setShowNotice(true);
        }
    }

    /// <summary>
    /// 修复无限加载：参考 Seraphine（<c>connector.playAgain()</c>）调用
    /// <c>POST /lol-lobby/v2/play-again</c> 尝试将客户端拉回大厅。
    /// </summary>
    internal static async Task FixInfiniteLoadingAsync(
        ILcuTransport? transport,
        I18nService i18n,
        ToastQueue toastQueue,
        ReconnectActionState? reconnectState = null,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        if (transport is null)
        {
            toastQueue.Error("请先连接客户端");
            return;
        }

        if (reconnectState is not null && !reconnectState.TryBegin())
        {
            return;
        }

        try
        {
            var response = await transport
                .SendAsync(LcuRequest.Post("/lol-lobby/v2/play-again", "{}"), cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccess)
            {
                logger?.LogInformation("修复无限加载: 已发送返回大厅指令 (HTTP {Status})", response.StatusCode);
                toastQueue.Success(i18n.T("nav.reconnectSuccess", "已发送返回大厅指令"));
            }
            else
            {
                logger?.LogWarning(
                    "修复无限加载失败: HTTP {Status} {Body}",
                    response.StatusCode,
                    response.Body);
                toastQueue.Error(
                    i18n.T("nav.reconnectFailed", "修复无限加载失败 (HTTP {status})")
                        .Replace("{status}", response.StatusCode.ToString()));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 调用方主动取消，静默结束
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "修复无限加载请求异常");
            toastQueue.Error(
                i18n.T("nav.reconnectError", "修复无限加载失败: {error}")
                    .Replace("{error}", ex.Message));
        }
        finally
        {
            reconnectState?.End();
        }
    }

    /// <summary>处理路由项切换：跳过动作项，仅在切换到不同模块时压栈导航。</summary>
    internal static void HandleSelectedTagChanged(
        string? tag,
        AppRoute currentRoute,
        Action<AppRoute> navigate)
    {
        // 动作项已由 OnItemInvoked 处理：首次点击时两个回调都会触发，这里跳过避免重复执行。
        if (tag is SidebarTags.Opgg or SidebarTags.Reconnect or SidebarTags.Notice)
        {
            return;
        }

        // 仅在切换到不同模块时导航；已在目标模块（如带参 CareerRoute/SearchRoute）不覆盖现有路由。
        if (tag is not null && RouteCatalog.KeyFor(currentRoute) != tag && RouteCatalog.Resolve(tag) is { } route)
        {
            navigate(route);
        }
    }

    /// <summary>
    /// 订阅游戏阶段与 LCU 连接状态：进入选人或对局时自动切到对局页（并在配置开启时拉起 OP.GG）。
    /// </summary>
    internal static Action AttachGamePhaseAndLcu(
        AutomationHost automationHost,
        LcuConnection lcu,
        AppServices services,
        Action<GamePhase> setGamePhase,
        Action<bool> setIsClientConnected,
        Action navigateToGameInfo)
    {
        var dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        var lastPhase = GamePhase.None;

        void EnqueueNavigation()
        {
            if (dispatcherQueue is not null)
            {
                dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Normal, () => navigateToGameInfo());
            }
            else
            {
                navigateToGameInfo();
            }
        }

        void HandlePhase(GamePhase phase)
        {
            setGamePhase(phase);
            bool shouldNavigate = (phase == GamePhase.ChampSelect && lastPhase != GamePhase.ChampSelect)
                || (phase is GamePhase.InProgress or GamePhase.GameStart
                    && lastPhase is not (GamePhase.InProgress or GamePhase.GameStart or GamePhase.ChampSelect));

            if (shouldNavigate)
            {
                if (phase == GamePhase.ChampSelect && services.Config.Functions.AutoShowOpgg)
                {
                    OpggWindowHost.ShowOrActivate();
                }

                EnqueueNavigation();
            }

            lastPhase = phase;
        }

        if (automationHost.CurrentPhase is GamePhase.InProgress or GamePhase.GameStart or GamePhase.ChampSelect)
        {
            HandlePhase(automationHost.CurrentPhase);
        }

        var phaseSubscription = automationHost.Phases.Subscribe(HandlePhase);
        var stateSubscription = lcu.States.Subscribe(state =>
            setIsClientConnected(state.Status == LcuConnectionStatus.Connected));
        return () =>
        {
            phaseSubscription.Dispose();
            stateSubscription.Dispose();
        };
    }

    /// <summary>
    /// 路由 → 页面组件。已迁移的模块在这里替换占位组件；其余仍走 <see cref="PlaceholderPage"/>，
    /// 待迁移清单以 <see cref="PageCatalog"/> 为准。
    /// </summary>
    internal static Element BuildPage(AppRoute route) => route switch
    {
        AppRoute.HomeRoute => Component<HomePage>(),
        // CareerRoute / SearchRoute 的参数经 props 下发（R8：参数跟着路由走）。
        AppRoute.CareerRoute career => Component<CareerPage, CareerPageProps>(
            new CareerPageProps(career.Puuid, career.Preload)),
        AppRoute.GameInfoRoute => Component<GameInfoPage>(),
        AppRoute.SavedPlayersRoute => Component<SavedPlayersPage>(),
        AppRoute.SearchRoute search => Component<SearchPage, SearchPageProps>(
            new SearchPageProps(search.Query, search.Puuid, search.GameId)),
        AppRoute.SettingsRoute => Component<SettingsPage>(),
        AppRoute.ToolsRoute => Component<ToolsPage>(),
        AppRoute.NoticeRoute => Component<NoticePage>(),
        _ => BuildPlaceholder(route),
    };

    internal static Element BuildPlaceholder(AppRoute route)
    {
        var (title, sourceView, pending) = PageCatalog.For(RouteCatalog.KeyFor(route));

        // 主页展示品牌 Logo（对应原 Home.vue 顶部 96px 的 Logo）；其余占位页不显示图片。
        var brandLogoUri = route is AppRoute.HomeRoute ? AppAssets.LogoUri : null;

        return Component<PlaceholderPage, PlaceholderProps>(
            new PlaceholderProps(title, sourceView, pending, brandLogoUri));
    }
}
