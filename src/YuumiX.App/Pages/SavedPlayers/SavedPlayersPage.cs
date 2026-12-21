using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Hooks;
using Microsoft.UI.Reactor.Navigation;
using Microsoft.UI.Xaml;
using YuumiX.App.Composition;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.Core.Features.SavedPlayers;
using YuumiX.Core.Features.SavedPlayers.Models;
using YuumiX.Core.Features.Summoner;
using YuumiX.Core.Lcu;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.SavedPlayers;

/// <summary>展开查看相遇对局的目标：Nonce 允许重复点击同一人重新拉取第一页。</summary>
internal sealed record ExpandedTarget(string Puuid, string? SelfPuuid, int Nonce);

/// <summary>
/// 路人集页面：对齐 docs/pic/路人集.png 与原 SavedPlayers.vue。
/// 本页只做状态编排（R14）：页头/工具栏/列表在 <see cref="SavedPlayersVisuals"/>，
/// 玩家卡片在 <see cref="SavedPlayerCard"/>，账号解析与导入导出在 <see cref="SavedPlayersLoaders"/>。
///
/// R7：玩家列表与相遇对局都是 offset 分页，走 <c>UseInfiniteResource</c>
///（cursor 为页号，null 表示首页/末页）；标记保存/删除/导入/导出走 <c>UseMutation</c>；
/// 账号解析走 <c>UseResource</c>（连接状态或登录身份变化重拉）。搜索防抖用 effect 定时器取代类字段 Timer（R6）。
///
/// <b>规模</b>：本文件 309 行（R14 过渡期，超 300 理由：双 infinite resource + 四个 mutation 的
/// hooks 编排必须整块留在 Render 内保证调用顺序；视觉已全部外移）。
/// </summary>
public sealed class SavedPlayersPage : Component
{
    private const int PageSize = 50;
    private const int GamesPageSize = 20;

    // 滚动到底自动加载的提前量：距列表底部不足此距离即预取下一页（约 5~6 张卡片高度）
    private const double NearBottomThresholdPx = 400;

    // 复用同一 StackLayout 实例：避免每次 Render() 新建 Layout 触发 ItemsRepeater 重建项容器。
    private readonly Microsoft.UI.Xaml.Controls.StackLayout _rowLayout = new()
    {
        Orientation = Microsoft.UI.Xaml.Controls.Orientation.Vertical,
        Spacing = 8,
    };

    private static readonly IReadOnlyList<SavedPlayerRecord> EmptyPlayers = [];
    private static readonly IReadOnlyList<EncounteredGameRecord> EmptyGames = [];

    public override Element Render()
    {
        var services = UseContext(AppHost.Context);
        var theme = UseContext(AppHost.ThemeContext);
        var store = services.Services.GetRequiredService<SavedPlayersStore>();
        var summonerService = services.Services.GetService<ISummonerService>();
        var lcu = services.Services.GetService<LcuConnection>();

        var (palette, setPalette) = UseState(theme.Current, threadSafe: true);
        var reducedMotion = UseReducedMotion();
        var highContrast = UseHighContrast();
        UseEffect(
            () =>
            {
                var subscription = theme.Subscribe(setPalette);
                return () => subscription.Dispose();
            },
            0);

        var (lang, setLang) = UseState(services.I18n.CurrentLanguage, threadSafe: true);
        UseEffect(
            () =>
            {
                var subscription = services.I18n.CurrentLanguageChanged.Subscribe(setLang);
                return () => subscription.Dispose();
            },
            0);

        // 全局 Toast 服务（R5）：队列由 AppShell 提供并在其 ToastHost 呈现
        var toast = UseContext(AppHost.ToastContext)!;

        var (filter, setFilter) = UseState("all", threadSafe: true); // "all", "tagged", "multiple"

        // 搜索框状态：草稿（及时响应键入）与生效词（防抖触发）
        var (searchDraft, setSearchDraft) = UseState(string.Empty, threadSafe: true);
        var (committedSearch, setCommittedSearch) = UseState(string.Empty, threadSafe: true);

        // 内联编辑与安全删除状态
        var (editingPuuid, setEditingPuuid) = UseState<string?>(null, threadSafe: true);
        var (editingTag, setEditingTag) = UseState(string.Empty, threadSafe: true);
        var (pendingDelete, setPendingDelete) = UseState<SavedPlayerRecord?>(null, threadSafe: true);
        var pendingDeleteRef = UseRef<SavedPlayerRecord?>(null);
        void SetPendingDelete(SavedPlayerRecord? player)
        {
            pendingDeleteRef.Current = player;
            setPendingDelete(player);
        }

        // 展开与收起相遇对局
        var (expanded, setExpanded) = UseState<ExpandedTarget?>(null, threadSafe: true);
        var expandNonceRef = UseRef(0);

        // 刷新 Nonce：切入页面、手动点击刷新或对局结算自动写入时递增，负责驱动底层数据查询
        var (refreshNonce, setRefreshNonce) = UseState(0, threadSafe: true);
        var refreshNonceRef = UseRef(0);
        void BumpRefresh()
        {
            refreshNonceRef.Current += 1;
            setRefreshNonce(refreshNonceRef.Current);
        }
        var bumpRefreshRef = UseRef<Action?>(null);
        bumpRefreshRef.Current = BumpRefresh;

        // 动画身份代际（P2 修复）：与底层静默取数计数分离。
        // 仅在用户手动点击页头刷新按钮时演进，返回页面与后台存储变更触发的静默刷新不递增，
        // 避免已有列表在静默刷新时整块重新淡入。
        var (motionNonce, setMotionNonce) = UseState(0, threadSafe: true);
        var motionNonceRef = UseRef(0);
        void HandleManualRefresh()
        {
            motionNonceRef.Current += 1;
            setMotionNonce(motionNonceRef.Current);
            BumpRefresh();
        }

        // 页面缓存开启后组件实例常驻：
        // 1. 切走时清理编辑或删除弹窗等一次性 UI 状态
        // 2. 切回时（非首次挂载）触发静默刷新，拉取最新对局数据
        var cleanupRef = UseRef<Action?>(null);
        cleanupRef.Current = () =>
        {
            setEditingPuuid(null);
            SetPendingDelete(null);
        };
        var isFirstNavigatedToRef = UseRef(true);
        var navigatedToRef = UseRef<Action<NavigatedToContext>?>(null);
        navigatedToRef.Current ??= _ =>
        {
            if (isFirstNavigatedToRef.Current)
            {
                isFirstNavigatedToRef.Current = false;
                return;
            }

            bumpRefreshRef.Current?.Invoke();
        };
        var navigatedFromRef = UseRef<Action<NavigatedFromContext>?>(null);
        navigatedFromRef.Current ??= _ => cleanupRef.Current?.Invoke();
        UseNavigationLifecycle(
            onNavigatedTo: navigatedToRef.Current,
            onNavigatedFrom: navigatedFromRef.Current);

        // 订阅底层存储变更（对局结束批量写入、标记更新、导入等），自动刷新列表
        UseEffect(
            () =>
            {
                var subscription = store.Changed.Subscribe(_ =>
                {
                    bumpRefreshRef.Current?.Invoke();
                });
                return () => subscription.Dispose();
            },
            0);

        // 连接态订阅 → 账号解析（UseResource）：连接状态变化即重拉当前登录账号
        var (connStatus, setConnStatus) = UseState(
            lcu?.CurrentState.Status ?? LcuConnectionStatus.Disconnected,
            threadSafe: true);
        UseEffect(
            () =>
            {
                if (lcu is null) return static () => { };
                var subscription = lcu.States.Subscribe(state => setConnStatus(state.Status));
                return () => subscription.Dispose();
            },
            0);

        // 登录身份变化是独立于连接状态的重取信号：客户端内切换账号不断开 LCU，
        // deps 只挂 connStatus 时列表会一直停在上一账号（同主页登录竞态，见 HomePage）。
        // AppShell 登录探测成功后 SummonerService 发布 CurrentChanged（null 发布来自缓存失效，忽略）。
        var (summonerTick, setSummonerTick) = UseState(0, threadSafe: true);
        UseEffect(
            () =>
            {
                if (summonerService is null) return static () => { };
                var subscription = summonerService.CurrentChanged.Subscribe(profile =>
                {
                    if (profile is not null)
                    {
                        setSummonerTick(Environment.TickCount);
                    }
                });
                return () => subscription.Dispose();
            },
            0);

        var selfPuuidResource = UseResource(
            ct => SavedPlayersLoaders.ResolveSelfPuuidAsync(lcu, summonerService, store, ct),
            deps: new object[] { connStatus, summonerTick },
            options: new ResourceOptions(CacheKey: "savedplayers/self-puuid"));
        string? selfPuuid = selfPuuidResource switch
        {
            AsyncValue<string?>.Data d => d.Value,
            _ => null,
        };
        bool accountLoading = selfPuuidResource is AsyncValue<string?>.Loading;

        // 搜索防抖（R6：effect 定时器取代类字段 Timer）：输入停顿 300ms 后把草稿提交为生效词
        UseEffect(
            () =>
            {
                if (searchDraft.Trim() == committedSearch)
                {
                    return static () => { };
                }

                var cancellation = new CancellationTokenSource();
                _ = SavedPlayersLoaders.CommitSearchDebouncedAsync(searchDraft, setCommittedSearch, cancellation.Token);
                return () =>
                {
                    cancellation.Cancel();
                    cancellation.Dispose();
                };
            },
            searchDraft);

        // 玩家列表（offset 分页 → UseInfiniteResource）：账号/筛选/生效词/刷新触发重置第一页；
        // 账号未解析或库无记录时返回空页，与旧行为一致（不查询直接置空）。
        var playersResource = UseInfiniteResource<SavedPlayerRecord, int?>(
            async (cursor, ct) =>
            {
                if (string.IsNullOrWhiteSpace(selfPuuid))
                {
                    return new Page<SavedPlayerRecord, int?>(EmptyPlayers, null, 0);
                }

                int page = cursor ?? 1;
                var result = await store.QueryPlayersAsync(selfPuuid, page, PageSize, filter, committedSearch, ct);
                bool hasMore = (long)page * PageSize < result.TotalCount;
                return new Page<SavedPlayerRecord, int?>(
                    result.Items,
                    hasMore ? page + 1 : null,
                    (int)result.TotalCount);
            },
            deps: new object[] { selfPuuid ?? string.Empty, filter, committedSearch, refreshNonce });

        // 平滑无闪烁缓存：静默刷新或对局更新时，若 InfiniteResource.Items 在新第一页拉取中
        // 临时为空，继续回退使用上一轮有效卡片列表，避免退化到骨架屏产生剧烈视觉闪烁。
        // 当且仅当筛选 Tab 或搜索词变化时才清空缓存，重新展示骨架。
        var querySignature = $"{selfPuuid ?? string.Empty}|{filter}|{committedSearch}";
        var lastQuerySignatureRef = UseRef(querySignature);
        var lastKnownPlayersRef = UseRef<IReadOnlyList<SavedPlayerRecord>?>(null);
        var lastKnownTotalRef = UseRef<long?>(null);

        if (lastQuerySignatureRef.Current != querySignature)
        {
            lastQuerySignatureRef.Current = querySignature;
            lastKnownPlayersRef.Current = null;
            lastKnownTotalRef.Current = null;
        }

        List<SavedPlayerRecord> rawPlayers = [.. playersResource.Items.OfType<SavedPlayerRecord>()];
        long rawTotalCount = playersResource.TotalCount ?? 0;
        bool isCompletedSuccess = playersResource.LoadState is not LoadState.Loading and not LoadState.Error;

        // 仅在加载中/出错时回退旧缓存防闪烁；成功返回空数组时必须接受 0 条结果，
        // 避免删除最后一条或清除最后一个标记后仍残留旧数据与旧计数。
        if (rawPlayers.Count > 0 || isCompletedSuccess)
        {
            lastKnownPlayersRef.Current = rawPlayers;
            lastKnownTotalRef.Current = rawTotalCount;
        }

        bool hasCachedPlayers = lastKnownPlayersRef.Current is { Count: > 0 };
        IReadOnlyList<SavedPlayerRecord> players = rawPlayers.Count > 0
            ? rawPlayers
            : (lastKnownPlayersRef.Current ?? rawPlayers);
        long totalCount = rawPlayers.Count > 0
            ? rawTotalCount
            : (lastKnownTotalRef.Current ?? rawTotalCount);

        bool isRefreshing = playersResource.LoadState is LoadState.Loading && (hasCachedPlayers || rawPlayers.Count > 0);
        bool loading = accountLoading
            || (selfPuuid is not null && players.Count == 0 && playersResource.LoadState is LoadState.Loading);
        bool loadingMore = rawPlayers.Count > 0 && playersResource.LoadState is LoadState.Loading;

        // 滚动到底自动加载（替代原「加载更多玩家」按钮）：距底部不足阈值即触发下一页。
        // FetchNext 自带 no-op（非 Idle 或无更多页直接返回），持续向下滚动时允许 IsIntermediate 预取；
        // 失败态仅在停稳后走 Retry，防止惯性滚动期间连续重试错误请求。
        var playersScrollerRef = UseRef<Microsoft.UI.Xaml.Controls.ScrollViewer?>(null);
        void OnPlayersListScrolled(Microsoft.UI.Xaml.Controls.ScrollViewerViewChangedEventArgs args)
        {
            var scroller = playersScrollerRef.Current;
            if (scroller is null
                || scroller.ExtentHeight <= 0
                || scroller.VerticalOffset + scroller.ViewportHeight < scroller.ExtentHeight - NearBottomThresholdPx)
            {
                return;
            }

            if (playersResource.LoadState is LoadState.Error)
            {
                if (!args.IsIntermediate)
                {
                    playersResource.Retry();
                }
            }
            else
            {
                playersResource.FetchNext();
            }
        }

        // 列表加载失败：一次性 toast（LoadState 值相等，同一失败不重复弹）
        UseEffect(
            () =>
            {
                if (playersResource.LoadState is LoadState.Error e)
                {
                    toast.Error($"加载路人集失败: {e.Exception.Message}");
                }

                return static () => { };
            },
            playersResource.LoadState);

        // 相遇对局（第二个 infinite）：展开某人时拉第一页，「加载更多」翻页；收起返回空页
        var gamesResource = UseInfiniteResource<EncounteredGameRecord, int?>(
            async (cursor, ct) =>
            {
                if (expanded is not { } target)
                {
                    return new Page<EncounteredGameRecord, int?>(EmptyGames, null, 0);
                }

                int page = cursor ?? 1;
                var result = await store.QueryEncounteredGamesAsync(target.Puuid, target.SelfPuuid, page, GamesPageSize, ct);
                bool hasMore = (long)page * GamesPageSize < result.TotalCount;
                return new Page<EncounteredGameRecord, int?>(
                    result.Items,
                    hasMore ? page + 1 : null,
                    (int)result.TotalCount);
            },
            deps: new object[] { expanded?.Puuid ?? string.Empty, expanded?.SelfPuuid ?? string.Empty, expanded?.Nonce ?? 0 });

        List<EncounteredGameRecord> encounteredGames = [.. gamesResource.Items.OfType<EncounteredGameRecord>()];
        long encounteredTotal = gamesResource.TotalCount ?? 0;
        bool gamesLoading = gamesResource.LoadState is LoadState.Loading;

        // 标记保存 / 删除 / 导入 / 导出（UseMutation）：成功后 toast + Refresh 回第一页
        var saveTagMutation = UseMutation<(SavedPlayerRecord Player, string Tag), object?>(
            mutator: async (input, ct) =>
            {
                string tag = input.Tag.Trim();
                await store.SaveTagAsync(input.Player.Puuid, input.Player.SelfPuuid, string.IsNullOrEmpty(tag) ? null : tag, ct);
                return null;
            },
            options: new MutationOptions<(SavedPlayerRecord Player, string Tag), object?>(
                OnSuccess: (_, _) =>
                {
                    setEditingPuuid(null);
                    toast.Success("标记已更新");
                    playersResource.Refresh();
                },
                OnError: (ex, input) =>
                {
                    services.LoggerFactory.CreateLogger(nameof(SavedPlayersPage))
                        .LogWarning(ex, "保存玩家 {SummonerName} 标记失败", input.Player.SummonerName);
                    toast.Error($"保存标记失败: {ex.Message}");
                }));

        var deleteMutation = UseMutation<SavedPlayerRecord, object?>(
            mutator: async (player, ct) =>
            {
                await store.DeletePlayerAsync(player.Puuid, player.SelfPuuid, ct);
                return null;
            },
            options: new MutationOptions<SavedPlayerRecord, object?>(
                OnSuccess: (_, player) =>
                {
                    if (expanded?.Puuid == player.Puuid)
                    {
                        setExpanded(null);
                    }

                    toast.Success($"已删除玩家 {player.SummonerName}");
                    playersResource.Refresh();
                },
                OnError: (ex, player) =>
                {
                    services.LoggerFactory.CreateLogger(nameof(SavedPlayersPage))
                        .LogWarning(ex, "删除玩家 {SummonerName} 失败", player.SummonerName);
                    toast.Error($"删除玩家失败: {ex.Message}");
                }));

        var exportMutation = UseMutation<string?, string>(
            mutator: (puuid, ct) => SavedPlayersLoaders.ExportAsync(store, puuid, ct),
            options: new MutationOptions<string?, string>(
                OnSuccess: (path, _) =>
                {
                    if (!string.IsNullOrEmpty(path))
                    {
                        toast.Success($"已成功导出到: {path}");
                    }
                },
                OnError: (ex, _) => toast.Error($"导出失败: {ex.Message}")));

        var importMutation = UseMutation<string?, int?>(
            mutator: (puuid, ct) => SavedPlayersLoaders.ImportAsync(store, puuid, ct),
            options: new MutationOptions<string?, int?>(
                OnSuccess: (count, _) =>
                {
                    if (count is > 0)
                    {
                        toast.Success($"成功导入 {count} 名标记玩家");
                        playersResource.Refresh();
                    }
                },
                OnError: (ex, _) => toast.Error($"导入失败: {ex.Message}")));

        void OnSearchInputChanged(string text) => setSearchDraft(text);

        void OnSearchSubmitted() => setCommittedSearch(searchDraft.Trim());

        void OnClearSearch()
        {
            setSearchDraft(string.Empty);
            setCommittedSearch(string.Empty);
        }

        void ToggleExpand(SavedPlayerRecord player)
        {
            expandNonceRef.Current += 1;
            setExpanded(expanded?.Puuid == player.Puuid
                ? null
                : new ExpandedTarget(player.Puuid, player.SelfPuuid, expandNonceRef.Current));
        }

        void HandleSaveTag(SavedPlayerRecord player)
        {
            if (saveTagMutation.IsPending) return;
            _ = saveTagMutation.RunAsync((player, editingTag));
        }

        void HandleConfirmDelete(SavedPlayerRecord player)
        {
            if (!ReferenceEquals(pendingDeleteRef.Current, player) || deleteMutation.IsPending) return;
            SetPendingDelete(null);
            _ = deleteMutation.RunAsync(player);
        }

        var i18n = AppHost.CurrentI18n;
        string T(string key, string fallback) => i18n?.T(key, fallback) ?? fallback;

        void HandleExport() => _ = exportMutation.RunAsync(selfPuuid);

        void HandleImport() => _ = importMutation.RunAsync(selfPuuid);

        return Grid(
            [GridSize.Star()],
            [GridSize.Auto, GridSize.Auto, GridSize.Star()],
            [
                // 1. 页头 Header（带刷新与导入导出）
                SavedPlayersVisuals.RenderHeader(totalCount, HandleManualRefresh, isRefreshing, HandleImport, HandleExport, palette)
                    .Padding(new Thickness(24, 24, 24, 12))
                    .Grid(row: 0),

                // 2. 工具栏 Toolbar（防抖搜索与清空、分类筛选）
                SavedPlayersVisuals.RenderToolbar(
                    searchDraft,
                    OnSearchInputChanged,
                    OnSearchSubmitted,
                    OnClearSearch,
                    filter,
                    setFilter,
                    palette)
                    .Padding(new Thickness(24, 8, 24, 0))
                    .Grid(row: 1),

                // 3. 列表区域（滚动到底自动加载玩家；相遇历史展开后仍由卡片内按钮翻页）
                SavedPlayersMotion.List(
                    SavedPlayersVisuals.RenderList(
                        players,
                        totalCount,
                        loading,
                        loadingMore,
                        playersScrollerRef,
                        OnPlayersListScrolled,
                        committedSearch,
                        OnClearSearch,
                        expanded?.Puuid,
                        encounteredGames,
                        encounteredTotal,
                        gamesLoading,
                        _ => gamesResource.FetchNext(),
                        editingPuuid,
                        editingTag,
                        setEditingTag,
                        setEditingPuuid,
                        SetPendingDelete,
                        ToggleExpand,
                        HandleSaveTag,
                        palette,
                        _rowLayout),
                    SavedPlayersMotion.BuildListTrigger(
                        selfPuuid,
                        filter,
                        committedSearch,
                        motionNonce,
                        !loading && players.Count > 0),
                    reducedMotion || highContrast)
                    .Grid(row: 2),
                pendingDelete is { } target
                    ? ConfirmationDialog.Render(
                        T("savedPlayersPage.deleteConfirmTitle", "删除玩家记录"),
                        Body(T("savedPlayersPage.deleteConfirmMessage", "确定删除 {name} 及其所有相遇记录吗？此操作无法撤销。").Replace("{name}", target.SummonerName)).TextWrapping(),
                        T("savedPlayersPage.deleteConfirmButton", "确认删除"),
                        T("savedPlayersPage.cancel", "取消"),
                        true, () => HandleConfirmDelete(target), () => SetPendingDelete(null), palette,
                        !deleteMutation.IsPending)
                    : null,
            ]
        );
    }
}
