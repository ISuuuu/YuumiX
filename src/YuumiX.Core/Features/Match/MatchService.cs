using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using YuumiX.Core.Common;
using YuumiX.Core.Features.Match.Models;
using YuumiX.Core.Lcu;
using YuumiX.Core.Lcu.Sgp;
using YuumiX.Core.Parsers;

namespace YuumiX.Core.Features.Match;

/// <summary>
/// <see cref="IMatchService"/> 的 LCU 实现：取数、分页、去重缓存、状态推送。
///
/// 四条实现纪律（对应 <see cref="IMatchService"/> 的契约）：
/// <list type="number">
///   <item><b>复用 <c>LcuConnection.Transport</c></b>，不自建 <c>HttpClient</c>：
///         并发限流（<c>ApiConcurrencyNumber</c>）与证书忽略都在传输层，
///         绕开它等于把"客户端被自己打满"这个老问题重新引入。用提供器是因为重连会换传输层。</item>
///   <item><b>失败不抛异常。</b>界面不该为战绩写 try/catch：列表失败给空页、详情失败给 <c>null</c>，
///         原因经 <see cref="Status"/> 推送。唯一的例外是取消（<see cref="OperationCanceledException"/> 照常抛）。</item>
///   <item><b>详情按 gameId 缓存，但"查询者胜负"不缓存。</b>同一局对 A 是胜、对 B 是负，
///         缓存整份结果会把 A 的结论发给 B。故缓存与查询者无关的版本，胜负按 puuid 现场补算。</item>
///   <item><b>同参数并发只打一次 HTTP。</b>两个组件同时要第 1 页时共享一次请求；
///         请求结束即移出表，下一次调用重新取——缓存只在"飞行中"存在，不会端出过期数据。</item>
/// </list>
/// </summary>
public sealed class MatchService : IMatchService
{
    /// <summary>列表路径模板（参数：puuid、begIndex、endIndex）。</summary>
    internal const string HistoryPathTemplate =
        "/lol-match-history/v1/products/lol/{0}/matches?begIndex={1}&endIndex={2}";

    /// <summary>详情路径模板（参数：gameId）。</summary>
    internal const string DetailPathTemplate = "/lol-match-history/v1/games/{0}";

    /// <summary>
    /// 战绩池的新鲜度窗口。超出该时长后，下一次「首页」请求会丢弃池子并重新拉取。
    /// 与 <c>CareerService.DefaultCacheTtl</c> 保持同一量级：进程内缓存同样需要过期，否则
    /// 「应用常开 → 连打几局 → 首次进生涯」会拿到几小时前的列表（实测 22:27 建池、23:00 返回旧数据）。
    /// </summary>
    public static readonly TimeSpan DefaultHistoryTtl = TimeSpan.FromSeconds(60);

    private readonly Func<ILcuTransport?> _transportProvider;
    private readonly ISgpService? _sgpService;
    private readonly Func<LcuCredentials?>? _credentialsProvider;
    private readonly ILogger<MatchService>? _logger;
    private readonly EventStream<MatchServiceStatus> _status;
    private readonly TimeSpan _historyTtl;
    private readonly TimeProvider _time;

    /// <summary>对局详情缓存上限；超出后按 FIFO 淘汰较早已完成条目，避免常驻内存线性增长。</summary>
    internal const int MaxCachedDetails = 200;

    /// <summary>玩家战绩池缓存上限；超出后淘汰最久未刷新且当前空闲的池子。</summary>
    internal const int MaxCachedPlayers = 32;

    /// <summary>详情缓存：已结束的对局不会变，可以长期复用，直到超出上限或 <see cref="InvalidateCache"/>。</summary>
    private readonly ConcurrentDictionary<long, Lazy<Task<MatchDetail?>>> _details = new();
    private readonly ConcurrentQueue<long> _detailOrder = new();

    /// <summary>飞行中的分页请求：同参数并发共享一次 HTTP，结束后立即移除。</summary>
    private readonly ConcurrentDictionary<string, Lazy<Task<MatchHistoryPage>>> _pages = new(StringComparer.Ordinal);

    /// <summary>
    /// 玩家战绩池缓存：按 puuid 存储已拉取并去重的战绩流。
    /// 首页 20 场优先由 SGP 提供（分路字段完整），SGP 不可用/超时才退回 LCU；
    /// 第 2 页起继续按批次向后拉取。
    /// </summary>
    private sealed class PlayerMatchState
    {
        public List<MatchSummary> Games { get; } = [];
        public HashSet<long> SeenGameIds { get; } = [];
        public int LoadedGameIndex { get; set; }
        public int? TotalCount { get; set; }
        public bool HasReachedEnd { get; set; }

        /// <summary>池子首页数据的写入时刻（UTC ticks）；<see cref="long.MinValue"/> 表示尚未写入。</summary>
        public long RefreshedAtTicks { get; set; } = long.MinValue;

        public SemaphoreSlim Lock { get; } = new(1, 1);
    }

    private readonly ConcurrentDictionary<string, PlayerMatchState> _playerStates = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="transportProvider">当前传输层（来自 <c>LcuConnection.Transport</c>）；未连接时返回 <c>null</c>。</param>
    /// <param name="sgpService">可选 SGP 腾讯国服外网服务，用于超出 20 条战绩后的增量分页拉取。</param>
    /// <param name="credentialsProvider">可选连接凭证提供器（获取当前大区标识）。</param>
    /// <param name="logger">可选日志。</param>
    /// <param name="historyTtl">战绩池新鲜度窗口；传 <see cref="TimeSpan.Zero"/> 关闭复用（每次首页都重取，测试用）。</param>
    /// <param name="timeProvider">可选时钟（测试注入）。</param>
    public MatchService(
        Func<ILcuTransport?> transportProvider,
        ISgpService? sgpService = null,
        Func<LcuCredentials?>? credentialsProvider = null,
        ILogger<MatchService>? logger = null,
        TimeSpan? historyTtl = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(transportProvider);

        _transportProvider = transportProvider;
        _sgpService = sgpService;
        _credentialsProvider = credentialsProvider;
        _logger = logger;
        _historyTtl = historyTtl ?? DefaultHistoryTtl;
        _time = timeProvider ?? TimeProvider.System;
        _status = new EventStream<MatchServiceStatus>(
            ex => _logger?.LogWarning(ex, "战绩状态观察者抛出异常，已隔离"));
    }

    public EventStream<MatchServiceStatus> Status => _status;

    /// <summary>当前缓存的详情条数（诊断与测试用）。</summary>
    internal int CachedDetailCount => _details.Count;

    /// <summary>当前缓存的玩家战绩池数量（诊断与测试用）。</summary>
    internal int CachedPlayerCount => _playerStates.Count;

    /// <summary>当前飞行中的分页请求数（诊断与测试用）。</summary>
    internal int InFlightPageCount => _pages.Count;

    public async Task<MatchHistoryPage> GetMatchHistoryAsync(
        string puuid,
        int beginIndex,
        int endIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(puuid);
        ArgumentOutOfRangeException.ThrowIfNegative(beginIndex);

        if (endIndex < beginIndex)
        {
            throw new ArgumentOutOfRangeException(nameof(endIndex), endIndex, "结束下标不能小于起始下标");
        }

        string key = string.Create(CultureInfo.InvariantCulture, $"{puuid}|{beginIndex}|{endIndex}");

        Lazy<Task<MatchHistoryPage>> entry = _pages.GetOrAdd(
            key,
            _ => new Lazy<Task<MatchHistoryPage>>(
                () => FetchPageAsync(puuid, beginIndex, endIndex, cancellationToken),
                LazyThreadSafetyMode.ExecutionAndPublication));

        try
        {
            return await entry.Value.ConfigureAwait(false);
        }
        finally
        {
            // 只移除自己那一项：并发场景下后来者可能已经放进新的 Lazy
            _pages.TryRemove(new KeyValuePair<string, Lazy<Task<MatchHistoryPage>>>(key, entry));
        }
    }

    public Task<MatchDetail?> GetMatchDetailAsync(
        long gameId,
        string? queriedPuuid = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gameId);
        cancellationToken.ThrowIfCancellationRequested();

        var created = new Lazy<Task<MatchDetail?>>(
            () => FetchDetailAsync(gameId, CancellationToken.None),
            LazyThreadSafetyMode.ExecutionAndPublication);
        Lazy<Task<MatchDetail?>> entry = _details.GetOrAdd(gameId, created);
        if (ReferenceEquals(entry, created))
        {
            _detailOrder.Enqueue(gameId);
            EvictOverflowDetails(keepGameId: gameId);
        }

        Task<MatchDetail?> task = entry.Value;
        Task cleanup = task.ContinueWith(completed =>
        {
            if (!completed.IsCompletedSuccessfully || completed.Result is null)
            {
                // 等待者可能全部取消，仍须观察失败并只移除原条目。
                _ = completed.Exception;
                _details.TryRemove(new KeyValuePair<long, Lazy<Task<MatchDetail?>>>(gameId, entry));
            }
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        return ApplyQueriedPlayerAsync(task, cleanup, queriedPuuid, cancellationToken);
    }

    public void InvalidateCache()
    {
        int details = _details.Count;
        _details.Clear();
        while (_detailOrder.TryDequeue(out _))
        {
        }
        _pages.Clear();
        _playerStates.Clear();
        _logger?.LogDebug("战绩缓存已清空（详情 {Count} 条）", details);
    }

    private void EvictOverflowDetails(long keepGameId)
    {
        int attempts = _detailOrder.Count;
        while (_details.Count > MaxCachedDetails && attempts-- > 0 && _detailOrder.TryDequeue(out long oldestId))
        {
            if (oldestId == keepGameId)
            {
                _detailOrder.Enqueue(oldestId);
                continue;
            }

            if (_details.TryGetValue(oldestId, out var existing))
            {
                if (!existing.IsValueCreated || !existing.Value.IsCompleted)
                {
                    _detailOrder.Enqueue(oldestId);
                    continue;
                }

                _details.TryRemove(new KeyValuePair<long, Lazy<Task<MatchDetail?>>>(oldestId, existing));
            }
        }
    }

    private void EvictOverflowPlayerStates(string keepPuuid)
    {
        while (_playerStates.Count > MaxCachedPlayers)
        {
            string? candidateKey = null;
            PlayerMatchState? candidateState = null;
            long oldestTicks = long.MaxValue;

            foreach (var (key, value) in _playerStates)
            {
                if (string.Equals(key, keepPuuid, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (value.Lock.CurrentCount == 0)
                {
                    continue;
                }

                if (value.RefreshedAtTicks < oldestTicks)
                {
                    oldestTicks = value.RefreshedAtTicks;
                    candidateKey = key;
                    candidateState = value;
                }
            }

            if (candidateKey is null || candidateState is null)
            {
                break;
            }

            // 不强制 Dispose SemaphoreSlim，避免与并发等待者产生 ObjectDisposedException 竞态，交给 GC 回收。
            if (!_playerStates.TryRemove(new KeyValuePair<string, PlayerMatchState>(candidateKey, candidateState)))
            {
                break;
            }
        }
    }

    public void InvalidateHistoryCache()
    {
        int pools = _playerStates.Count;
        _pages.Clear();
        _playerStates.Clear();
        _logger?.LogDebug("战绩列表池已失效（{Count} 个玩家），下次首页请求将重新拉取", pools);
    }

    /// <summary>池子首页数据是否已超出新鲜度窗口（<see cref="TimeSpan.Zero"/> 视为永远过期）。</summary>
    private bool IsHistoryExpired(PlayerMatchState state)
    {
        if (_historyTtl <= TimeSpan.Zero)
        {
            return true;
        }

        if (state.RefreshedAtTicks == long.MinValue)
        {
            return true;
        }

        return _time.GetUtcNow().UtcTicks - state.RefreshedAtTicks >= _historyTtl.Ticks;
    }

    /// <summary>
    /// 丢弃池子里的列表数据，但保留锁实例（重建过程必须继续串行）。
    /// 已加载的深层分页一并清掉：对局顺序会因新对局插入而整体后移，保留旧下标比重新拉更危险。
    /// </summary>
    private static void ResetPool(PlayerMatchState state)
    {
        state.Games.Clear();
        state.SeenGameIds.Clear();
        state.LoadedGameIndex = 0;
        state.TotalCount = null;
        state.HasReachedEnd = false;
        state.RefreshedAtTicks = long.MinValue;
    }

    /// <summary>
    /// 分页结果的 <c>HasMore</c>：有 <c>gameCount</c> 时按总数判断；
    /// 没有时退回"本页是否填满"，宁可多翻一页也不要漏掉最后一页。
    /// </summary>
    internal static bool HasMore(int? totalCount, int beginIndex, int endIndex, int returnedCount)
    {
        if (totalCount is { } total)
        {
            return endIndex + 1 < total;
        }

        int requested = endIndex - beginIndex + 1;
        return requested > 0 && returnedCount >= requested;
    }

    private async Task<MatchHistoryPage> FetchPageAsync(
        string puuid,
        int beginIndex,
        int endIndex,
        CancellationToken cancellationToken)
    {
        var createdState = new PlayerMatchState();
        PlayerMatchState state = _playerStates.GetOrAdd(puuid, createdState);
        if (ReferenceEquals(state, createdState) && _playerStates.Count > MaxCachedPlayers)
        {
            EvictOverflowPlayerStates(puuid);
        }
        await state.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool fetchFailed = false;
            // 0. 新鲜度校验：只对「首页」生效。池子存在但已过期时整池重建，让首位数据来自服务端。
            //
            //    这是「打完几局点进生涯，看到的还是几小时前的列表」的根因所在：池子此前只有
            //    InvalidateCache 能清，而首屏加载（refreshToken=0）传的是 forceRefresh=false，
            //    于是应用常开时生涯页/战绩页/对局信息页共用同一份陈旧池子，永远发现不了新对局。
            if (beginIndex == 0 && IsHistoryExpired(state))
            {
                if (state.Games.Count > 0)
                {
                    _logger?.LogDebug(
                        "战绩池已过期（缓存 {Age} 秒，上限 {Ttl} 秒），重建首页数据（puuid={Puuid}）",
                        state.RefreshedAtTicks == long.MinValue
                            ? -1
                            : (_time.GetUtcNow().UtcTicks - state.RefreshedAtTicks) / TimeSpan.TicksPerSecond,
                        (long)_historyTtl.TotalSeconds,
                        puuid);
                }

                // 空池也一并复位：上次拉取失败时 HasReachedEnd 会被置位，不复位就再也不会重试。
                ResetPool(state);
            }

            // 0.1 大区与 SGP 可用性。首页取数也要用，故提到最前（原为第 2 步）。
            string? server = _credentialsProvider?.Invoke()?.Server;
            bool sgpAvailable = _sgpService is not null && _sgpService.IsSupported(server);

            // 1. 若当前池子为空且未标记到达尽头：首次拉取前 20 条。
            //
            //    **优先 SGP，失败退回 LCU**（2026-10-29 调整，原为 LCU 优先）：
            //    LCU 的 `lol-match-history` 参与者里只有 championId/spell1Id/spell2Id/stats/timeline，
            //    既没有 `individualPosition` 也没有 `teamPosition`，只剩 `timeline.lane/role` 可判分路；
            //    而国服 430（盲选匹配）的 `timeline.role` 对全部 10 人恒为 `SUPPORT`、`lane` 恒为 `NONE`，
            //    结果是把上路/中路/下路全判成辅助（见 MatchPositionResolver 类注释里的 40 局实测）。
            //    另外国服 LCU 本地历史会被截断（实测某账号只剩最近 4 局），按"返回不满即到底"的旧规则
            //    会让生涯页只剩 4 场，SGP 优先后这条规则对 SGP 生效，顺带修好截断。
            if (state.Games.Count == 0 && !state.HasReachedEnd)
            {
                int initialBeg = (beginIndex == 0) ? 0 : beginIndex;
                int initialEnd = (beginIndex == 0) ? 19 : endIndex;
                int initialCount = initialEnd - initialBeg + 1;

                IReadOnlyList<MatchSummary> initialGames = [];
                if (sgpAvailable)
                {
                    _status.Publish(MatchServiceStatus.Loading($"正在通过腾讯 SGP 接口查询第 {initialBeg + 1} 场起的数据"));
                    initialGames = await FetchSgpGamesWithTimeoutAsync(
                        server, puuid, initialBeg, initialCount, cancellationToken).ConfigureAwait(false);
                }

                if (initialGames.Count == 0)
                {
                    var (lcuGames, totalCount, succeeded) = await FetchLcuGamesAsync(puuid, initialBeg, initialEnd, cancellationToken).ConfigureAwait(false);
                    if (!succeeded)
                    {
                        return new MatchHistoryPage
                        {
                            Games = [],
                            BeginIndex = beginIndex,
                            EndIndex = endIndex,
                            TotalCount = state.TotalCount,
                            HasMore = false,
                            Succeeded = false,
                        };
                    }
                    if (totalCount.HasValue)
                    {
                        state.TotalCount = totalCount;
                    }

                    initialGames = lcuGames;
                }

                foreach (MatchSummary summary in initialGames)
                {
                    if (state.SeenGameIds.Add(summary.GameId))
                    {
                        state.Games.Add(summary);
                    }
                }

                state.LoadedGameIndex = Math.Max(initialEnd + 1, state.Games.Count);
                // 首次请求 0..19 若返回不满 20 条（例如只有 1 场），说明该账号全部战绩就只有这几场，直接标记到底
                if (initialGames.Count < initialCount)
                {
                    state.HasReachedEnd = true;
                }

                // 成功的空结果也缓存；读取失败在上方返回，不会阻止后续重试。
                state.RefreshedAtTicks = _time.GetUtcNow().UtcTicks;
            }

            // 当请求范围超出当前池子（例如生涯页 CareerGamesNumber > 20），
            // 或用户在战绩页翻到第 2 页（beginIndex >= 10）时，触发从 LoadedGameIndex 开始按批次拉取更多对局。
            const int loadMoreBatchSize = 30;
            while (!state.HasReachedEnd &&
                   (endIndex >= state.Games.Count || (beginIndex >= 10 && state.LoadedGameIndex <= 20)))
            {
                int fetchBeg = Math.Max(20, state.LoadedGameIndex);
                int fetchCount = loadMoreBatchSize;

                IReadOnlyList<MatchSummary> newBatch = [];

                if (sgpAvailable)
                {
                    _status.Publish(MatchServiceStatus.Loading($"正在通过腾讯 SGP 接口查询第 {fetchBeg + 1} 场起的数据"));
                    newBatch = await _sgpService!.GetMatchHistoryAsync(
                        server,
                        puuid,
                        fetchBeg,
                        fetchCount,
                        cancellationToken).ConfigureAwait(false);
                }

                // 若非腾讯服，或 SGP 未命中任何数据，则降级尝试 LCU
                if (newBatch.Count == 0)
                {
                    var (lcuBatch, _, succeeded) = await FetchLcuGamesAsync(
                        puuid,
                        fetchBeg,
                        fetchBeg + fetchCount - 1,
                        cancellationToken).ConfigureAwait(false);
                    if (!succeeded)
                    {
                        fetchFailed = true;
                        break;
                    }
                    newBatch = lcuBatch;
                }

                int addedCount = 0;
                foreach (MatchSummary summary in newBatch)
                {
                    if (state.SeenGameIds.Add(summary.GameId))
                    {
                        state.Games.Add(summary);
                        addedCount++;
                    }
                }

                state.LoadedGameIndex = fetchBeg + fetchCount;

                // 若两方都拉不到任何新对局，或返回不满预期条数，说明已触达服务端尽头
                if (addedCount == 0 || newBatch.Count < fetchCount)
                {
                    state.HasReachedEnd = true;
                    break;
                }
            }

            // 3. 切片返回
            if (beginIndex >= state.Games.Count)
            {
                if (!fetchFailed) _status.Publish(MatchServiceStatus.Loaded("已加载 0 场对局"));
                return new MatchHistoryPage
                {
                    Games = [],
                    BeginIndex = beginIndex,
                    EndIndex = endIndex,
                    TotalCount = state.TotalCount,
                    HasMore = false,
                    Succeeded = !fetchFailed,
                };
            }

            int countToTake = Math.Min(endIndex - beginIndex + 1, state.Games.Count - beginIndex);
            var slice = state.Games.GetRange(beginIndex, countToTake);

            // 核心修复：只要池子里还有后续数据，或者尚未确认到达远端尽头，就允许向后翻页！
            bool hasMore = (state.Games.Count > endIndex + 1) || (!state.HasReachedEnd);

            if (!fetchFailed) _status.Publish(MatchServiceStatus.Loaded($"已加载 {slice.Count} 场对局"));

            return new MatchHistoryPage
            {
                Games = slice,
                BeginIndex = beginIndex,
                EndIndex = endIndex,
                TotalCount = state.TotalCount,
                HasMore = hasMore,
                Succeeded = !fetchFailed,
            };
        }
        finally
        {
            state.Lock.Release();
        }
    }

    /// <summary>
    /// 首页 SGP 拉取的超时预算。LCU 本地历史是毫秒级，SGP 要走外网；SGP 不可达（断网/代理异常）时
    /// 不能让首屏陪 HttpClient 的 15 秒超时一起等，超时即视为失败并退回 LCU。
    /// </summary>
    private static readonly TimeSpan InitialSgpTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 带超时预算的 SGP 战绩拉取：外层取消照常抛，自身超时降级为空列表（交由调用方退回 LCU）。
    /// </summary>
    private async Task<IReadOnlyList<MatchSummary>> FetchSgpGamesWithTimeoutAsync(
        string? server,
        string puuid,
        int startIndex,
        int count,
        CancellationToken cancellationToken)
    {
        if (_sgpService is null)
        {
            return [];
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(InitialSgpTimeout);
        try
        {
            return await _sgpService
                .GetMatchHistoryAsync(server, puuid, startIndex, count, timeoutCts.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger?.LogWarning(
                "SGP 首页战绩拉取超过 {Timeout} 秒，退回 LCU（puuid={Puuid}）",
                InitialSgpTimeout.TotalSeconds,
                puuid);
            return [];
        }
    }

    private async Task<(IReadOnlyList<MatchSummary> Games, int? TotalCount, bool Succeeded)> FetchLcuGamesAsync(
        string puuid,
        int beginIndex,
        int endIndex,
        CancellationToken cancellationToken)
    {
        ILcuTransport? transport = _transportProvider();
        if (transport is null)
        {
            _status.Publish(MatchServiceStatus.Failed("客户端未连接，无法读取战绩"));
            return ([], null, false);
        }

        _status.Publish(MatchServiceStatus.Loading($"正在拉取第 {beginIndex}–{endIndex} 场"));

        string path = string.Format(
            CultureInfo.InvariantCulture,
            HistoryPathTemplate,
            Uri.EscapeDataString(puuid),
            beginIndex,
            endIndex);

        LcuResponse response;
        try
        {
            response = await transport.SendAsync(LcuRequest.Get(path), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _status.Publish(MatchServiceStatus.Idle);
            throw;
        }
        catch (LcuTransportException ex)
        {
            _logger?.LogWarning(ex, "读取战绩时 LCU 传输失败（puuid={Puuid}）", puuid);
            _status.Publish(MatchServiceStatus.Failed("读取战绩失败，请重试"));
            return ([], null, false);
        }

        if (response.IsNotFound)
        {
            _status.Publish(MatchServiceStatus.Failed("玩家不存在，或该账号的战绩不可见"));
            return ([], null, false);
        }

        if (!response.IsSuccess)
        {
            _status.Publish(MatchServiceStatus.Failed($"读取战绩失败（HTTP {response.StatusCode}）"));
            return ([], null, false);
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(response.Body);

            IReadOnlyList<MatchSummary> parsed = MatchParser.ParseHistory(document.RootElement);
            int? totalCount = MatchParser.ParseGameCount(document.RootElement);

            // 翻页边界上 LCU 偶发重复下发同一局：按 gameId 去重并保持原顺序
            var seen = new HashSet<long>();
            var games = new List<MatchSummary>(parsed.Count);
            foreach (MatchSummary summary in parsed)
            {
                if (seen.Add(summary.GameId))
                {
                    games.Add(summary);
                }
            }

            return (games, totalCount, true);
        }
        catch (JsonException ex)
        {
            _logger?.LogWarning(ex, "战绩载荷解析失败（{Bytes} 字节）", response.Body.Length);
            _status.Publish(MatchServiceStatus.Failed("战绩载荷解析失败，可能是客户端版本变更"));
            return ([], null, false);
        }
    }

    private async Task<MatchDetail?> FetchDetailAsync(long gameId, CancellationToken cancellationToken)
    {
        ILcuTransport? transport = _transportProvider();
        if (transport is null)
        {
            _status.Publish(MatchServiceStatus.Failed("客户端未连接，无法读取对局详情"));
            return null;
        }

        _status.Publish(MatchServiceStatus.Loading($"正在读取对局 {gameId} 的详情"));

        string path = string.Format(CultureInfo.InvariantCulture, DetailPathTemplate, gameId);

        LcuResponse response;
        try
        {
            response = await transport.SendAsync(LcuRequest.Get(path), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _status.Publish(MatchServiceStatus.Idle);
            throw;
        }
        catch (LcuTransportException ex)
        {
            _logger?.LogWarning(ex, "读取对局详情时 LCU 传输失败（GameId={GameId}）", gameId);
            _status.Publish(MatchServiceStatus.Failed("读取对局详情失败，请重试"));
            return null;
        }

        if (response.IsNotFound)
        {
            // 对局被清理或 gameId 归属其它大区，属常态：不能让详情失败污染列表状态
            _logger?.LogInformation("对局 {GameId} 详情不存在（HTTP 404）", gameId);
            _status.Publish(MatchServiceStatus.Failed($"未找到对局 {gameId}，可能已被客户端清理"));
            return null;
        }

        if (!response.IsSuccess)
        {
            _status.Publish(MatchServiceStatus.Failed($"读取对局详情失败（HTTP {response.StatusCode}）"));
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(response.Body);

            // 刻意不传 queriedPuuid：缓存里存的是与"谁在查"无关的版本
            MatchDetail? detail = MatchParser.ParseDetail(document.RootElement);
            if (detail is null)
            {
                _status.Publish(MatchServiceStatus.Failed($"对局 {gameId} 没有参与者数据"));
                return null;
            }

            _status.Publish(MatchServiceStatus.Loaded($"对局 {gameId} 详情已加载"));
            return detail;
        }
        catch (JsonException ex)
        {
            _logger?.LogWarning(ex, "对局详情载荷解析失败: {GameId}", gameId);
            _status.Publish(MatchServiceStatus.Failed("对局详情解析失败，可能是客户端版本变更"));
            return null;
        }
    }

    /// <summary>
    /// 等待详情并按查询者补算胜负。
    ///
    /// 详情缓存以 gameId 为键，而"这场对我是胜是负"取决于查询者，因此不能连结论一起缓存——
    /// 否则 A 先查过、B 再查同一局会看到 A 的胜负。
    /// </summary>
    private static async Task<MatchDetail?> ApplyQueriedPlayerAsync(
        Task<MatchDetail?> task,
        Task cleanup,
        string? queriedPuuid,
        CancellationToken cancellationToken)
    {
        await cleanup.WaitAsync(cancellationToken).ConfigureAwait(false);
        MatchDetail? detail = await task.ConfigureAwait(false);

        if (detail is null || string.IsNullOrEmpty(queriedPuuid))
        {
            return detail;
        }

        return detail with { QueriedPlayerWin = FindQueriedPlayerWin(detail, queriedPuuid) };
    }

    private static bool? FindQueriedPlayerWin(MatchDetail detail, string puuid)
    {
        foreach (MatchDetailTeam team in new[] { detail.Blue, detail.Red })
        {
            foreach (MatchDetailPlayer player in team.Players)
            {
                if (string.Equals(player.Puuid, puuid, StringComparison.Ordinal))
                {
                    return player.Win;
                }
            }
        }

        return null;
    }
}
