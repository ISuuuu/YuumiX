using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.Core.Features.SavedPlayers.Models;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.SavedPlayers;

/// <summary>
/// 路人集页的页头、工具栏与列表容器（自 <c>SavedPlayersPage</c> 拆出，R14）。
/// </summary>
internal static class SavedPlayersVisuals
{
    private static readonly IReadOnlyList<EncounteredGameRecord> EmptyGames = [];

    /// <summary>顶部标题、胶囊 Badge 与刷新/导入/导出按钮组</summary>
    internal static Element RenderHeader(
        long totalCount,
        Action onRefresh,
        bool isRefreshing,
        Action onImport,
        Action onExport,
        YuumiPalette palette)
    {
        var i18n = Composition.AppHost.Services?.I18n;
        var title = i18n?.T("savedPlayersPage.title", "路人集") ?? "路人集";
        var desc = i18n?.T("savedPlayersPage.desc", "对局结束后自动记录同局的队友与对手，可添加标记以便选人阶段提醒") ?? "对局结束后自动记录同局的队友与对手，可添加标记以便选人阶段提醒";
        var refreshBtnText = isRefreshing
            ? (i18n?.T("savedPlayersPage.refreshing", "正在刷新...") ?? "正在刷新...")
            : (i18n?.T("savedPlayersPage.refresh", "刷新") ?? "刷新");
        var importBtnText = i18n?.T("savedPlayersPage.import", "导入标记") ?? "导入标记";
        var exportBtnText = i18n?.T("savedPlayersPage.export", "导出标记") ?? "导出标记";

        var badge = totalCount > 0
            ? Badge.Create(
                Caption($"{totalCount}")
                    .SemiBold()
                    .Foreground(Theme.Accent)
                    .Margin(4, 1),
                Theme.CardBackground,
                Theme.Accent)
              .VerticalAlignment(VerticalAlignment.Center)
            : null;

        var actions = HStack(
            8,
            Button(refreshBtnText, onRefresh)
                .AutomationName(refreshBtnText)
                .IsEnabled(!isRefreshing)
                .Padding(12, 5),
            Button(importBtnText, onImport)
                .AutomationName(importBtnText)
                .Padding(12, 5),
            Button(exportBtnText, onExport)
                .AutomationName(exportBtnText)
                .Padding(12, 5)
        );

        return PageHeaders.PageHeader(
            title,
            description: desc,
            badge: badge,
            actions: actions,
            includeBottomMargin: false);
    }

    /// <summary>搜索框与筛选 Tabs</summary>
    internal static Element RenderToolbar(
        string searchDraft,
        Action<string> onSearchInput,
        Action onSearchSubmit,
        Action onClearSearch,
        string filter,
        Action<string> setFilter,
        YuumiPalette palette)
    {
        var i18n = Composition.AppHost.Services?.I18n;
        var placeholder = i18n?.T("savedPlayersPage.searchPlaceholder", "搜索召唤师名称、TagLine 或标记...") ?? "搜索召唤师名称、TagLine 或标记...";
        var filterAllText = i18n?.T("savedPlayersPage.filterAll", "全部") ?? "全部";
        var filterTaggedText = i18n?.T("savedPlayersPage.filterTagged", "标记玩家") ?? "标记玩家";
        var filterMultipleText = i18n?.T("savedPlayersPage.filterMultiple", "多次相遇") ?? "多次相遇";

        var clearBtn = !string.IsNullOrEmpty(searchDraft)
            ? Button(
                Caption(Icons.Cancel)
                    .FontFamily(Icons.FontFamily)
                    .Foreground(Theme.SecondaryText),
                onClearSearch)
                .GhostButton()
                .CornerRadius(YuumiTheme.ControlRadius)
                .Width(32)
                .Height(32)
                .Padding(new Thickness(0))
                .ToolTip("清空搜索")
                .AutomationName("清空搜索")
                .VerticalAlignment(VerticalAlignment.Center)
            : null;

        var searchBox = HStack(
            8,
            TextBox(
                searchDraft,
                onSearchInput,
                placeholder
            )
            .AutomationName("搜索召唤师名称、TagLine 或标记")
            .Width(280)
            .Height(32),
            clearBtn
        )
        .VerticalAlignment(VerticalAlignment.Center);

        var filterGroup = HStack(
            8,
            RenderFilterButton(filterAllText, "all", filter, setFilter),
            RenderFilterButton(filterTaggedText, "tagged", filter, setFilter),
            RenderFilterButton(filterMultipleText, "multiple", filter, setFilter)
        );

        return Grid(
            [GridSize.Auto, GridSize.Star()],
            [GridSize.Auto],
            [
                searchBox.Grid(column: 0),
                filterGroup.HorizontalAlignment(HorizontalAlignment.Right).Grid(column: 1),
            ]
        )
        .Margin(0, 0, 0, 12);
    }

    internal static ButtonElement RenderFilterButton(string label, string key, string filter, Action<string> setFilter)
    {
        var isSelected = filter == key;
        var button = Button(label, () => setFilter(key))
            .AutomationName(label)
            .Padding(12, 5)
            .CornerRadius(YuumiTheme.ControlRadius)
            .Background(isSelected ? Theme.Accent : Theme.Ref("ButtonBackground"))
            .Foreground(isSelected ? Theme.Ref("TextOnAccentFillColorPrimaryBrush") : Theme.PrimaryText);

        return button.TogglePointerOverStates(isSelected);
    }

    /// <summary>
    /// 卡片列表视图与分页（空态三分支：加载中 / 搜索无结果 / 无记录）。
    /// 加载更多由页面在 <see cref="ScrollViewer"/> 的 ViewChanged 里自动触发：
    /// 这里只负责把滚动控件捕获进 <paramref name="scrollerRef"/> 并转发滚动事件，
    /// 底部不再提供手动按钮，仅保留加载中提示与「已加载全部」尾标。
    /// </summary>
    internal static Element RenderList(
        IReadOnlyList<SavedPlayerRecord> players,
        long totalCount,
        bool loading,
        bool loadingMore,
        Ref<Microsoft.UI.Xaml.Controls.ScrollViewer?> scrollerRef,
        Action<Microsoft.UI.Xaml.Controls.ScrollViewerViewChangedEventArgs> onViewChanged,
        string committedSearch,
        Action onClearSearch,
        string? expandedPuuid,
        IReadOnlyList<EncounteredGameRecord> encounteredGames,
        long encounteredTotal,
        bool gamesLoading,
        Action<SavedPlayerRecord> onLoadMoreGames,
        string? editingPuuid,
        string editingTag,
        Action<string> setEditingTag,
        Action<string?> setEditingPuuid,
        Action<SavedPlayerRecord> onRequestDelete,
        Action<SavedPlayerRecord> onToggleExpand,
        Action<SavedPlayerRecord> onSaveTag,
        YuumiPalette palette,
        Microsoft.UI.Xaml.Controls.StackLayout? rowLayout = null)
    {
        if (loading && players.Count == 0)
        {
            // 加载中且暂无数据时直接用卡片骨架占位：与真实卡片同结构（头像 + 名字 + 右侧操作），
            // 列表到达时整列原地填充，消除白屏与高度跳变。
            return SkeletonList();
        }

        if (players.Count == 0)
        {
            if (!string.IsNullOrEmpty(committedSearch))
            {
                return VStack(
                    8,
                    BodyStrong($"未找到与 “{committedSearch}” 相关的玩家")
                        .Foreground(Theme.SecondaryText)
                        .HorizontalAlignment(HorizontalAlignment.Center),
                    Button("清空搜索条件", onClearSearch)
                        .Padding(12, 5)
                        .HorizontalAlignment(HorizontalAlignment.Center)
                        .AutomationName("清空搜索条件")
                )
                .HorizontalAlignment(HorizontalAlignment.Center)
                .VerticalAlignment(VerticalAlignment.Center)
                .Padding(new Thickness(24, 0, 24, 48));
            }

            return VStack(
                6,
                BodyStrong("暂无路人玩家记录")
                    .Foreground(Theme.SecondaryText)
                    .HorizontalAlignment(HorizontalAlignment.Center),
                Body("对局结束后同局的队友与对手会自动出现在这里")
                    .Foreground(Theme.SecondaryText)
                    .HorizontalAlignment(HorizontalAlignment.Center)
            )
            .HorizontalAlignment(HorizontalAlignment.Center)
            .VerticalAlignment(VerticalAlignment.Center)
            .Padding(new Thickness(24, 0, 24, 48));
        }

        var repeaterElement = ItemsRepeater(
            players,
            p => p.Puuid,
            (p, _) =>
            {
                bool isExpanded = expandedPuuid == p.Puuid;
                bool isEditing = editingPuuid == p.Puuid;
                return SavedPlayerCard.Render(
                    p,
                    isExpanded,
                    isExpanded ? encounteredGames : EmptyGames,
                    isExpanded ? encounteredTotal : 0,
                    isExpanded && gamesLoading,
                    () => onLoadMoreGames(p),
                    isEditing,
                    isEditing ? editingTag : string.Empty,
                    setEditingTag,
                    setEditingPuuid,
                    () => onRequestDelete(p),
                    () => onToggleExpand(p),
                    () => onSaveTag(p),
                    palette
                ).WithKey(p.Puuid);
            });
        if (rowLayout is not null)
        {
            repeaterElement = repeaterElement with { Layout = rowLayout };
        }

        // 列表底部状态：翻页由页面在滚动到底时自动触发，这里只做提示
        Element? footerSentinel = null;
        if (loadingMore)
        {
            footerSentinel = HStack(
                8,
                ProgressRing().Width(16).Height(16).IsActive(true),
                Body("正在加载更多玩家...").Foreground(Theme.SecondaryText)
            )
            .HorizontalAlignment(HorizontalAlignment.Center)
            .Margin(0, 8, 0, 16);
        }
        else if (players.Count >= totalCount && totalCount > 0)
        {
            footerSentinel = Body("已加载全部玩家记录")
                .Foreground(Theme.SecondaryText)
                .HorizontalAlignment(HorizontalAlignment.Center)
                .Margin(0, 8, 0, 16);
        }

        // 固定使用 Grid 作为 ScrollViewer 的唯一直接子元素，避免 footerSentinel 显隐切换根类型导致 ItemsRepeater 重建
        var listBody = (Grid(
            [GridSize.Star()],
            [GridSize.Auto, GridSize.Auto],
            [
                repeaterElement.Grid(row: 0),
                footerSentinel?.Grid(row: 1),
            ]) with
        {
            RowSpacing = 8,
        })
        .HAlign(HorizontalAlignment.Stretch)
        .Padding(new Thickness(24, 0, 24, 48));

        return (ScrollViewer(listBody) with
        {
            HorizontalScrollBarVisibility = Microsoft.UI.Xaml.Controls.ScrollBarVisibility.Disabled,
        })
        .HorizontalScrollMode(Microsoft.UI.Xaml.Controls.ScrollMode.Disabled)
        .IsTabStop(true)
        // .Set 仅捕获控件引用供页面读滚动偏移，不写任何属性（控件走池回收，属性写入须走修饰符）；
        // Set 每次重渲染重放，池化换控件后引用也随之刷新。
        .Set(sv => scrollerRef.Current = sv)
        .ViewChanged(onViewChanged);
    }

    /// <summary>
    /// 路人集卡片骨架：与 <c>SavedPlayerCard</c> 的收起态同结构——
    /// 40 头像圆 + 名字与标签两行条 + 右侧操作位靠右，padding 与圆角一致。
    /// 铺 4 张：够填满首屏视口，又不至于让骨架比真实列表长太多。
    /// </summary>
    private static Element SkeletonList(int count = 4)
    {
        var cards = new Element[count];
        for (int i = 0; i < count; i++)
        {
            cards[i] = Border(
                    Grid(
                        [GridSize.Auto, GridSize.Star(), GridSize.Auto],
                        [GridSize.Auto],
                        [
                            Border(Empty())
                                .Width(40)
                                .Height(40)
                                .CornerRadius(YuumiTheme.PillRadius)
                                .Background(Theme.SubtleFill)
                                .Margin(0, 0, 12, 0)
                                .Grid(row: 0, column: 0),
                            VStack(4,
                                Border(Empty())
                                    .Width(140)
                                    .Height(16)
                                    .CornerRadius(YuumiTheme.ControlRadius)
                                    .Background(Theme.SubtleFill)
                                    .HAlign(HorizontalAlignment.Left),
                                Border(Empty())
                                    .Width(64)
                                    .Height(14)
                                    .CornerRadius(YuumiTheme.ControlRadius)
                                    .Background(Theme.SubtleFill)
                                    .HAlign(HorizontalAlignment.Left))
                                .VAlign(VerticalAlignment.Center)
                                .Grid(row: 0, column: 1),
                            Border(Empty())
                                .Width(72)
                                .Height(20)
                                .CornerRadius(YuumiTheme.ControlRadius)
                                .Background(Theme.SubtleFill)
                                .VAlign(VerticalAlignment.Center)
                                .Grid(row: 0, column: 2),
                        ]))
                .Padding(12, 8)
                .Background(Theme.CardBackground)
                .WithBorder(Theme.CardStroke, 1)
                .CornerRadius(YuumiTheme.OverlayRadius);
        }

        return (ScrollViewer(
            VStack(cards)
                .Spacing(8)
                .HAlign(HorizontalAlignment.Stretch)
                .Padding(new Thickness(24, 0, 24, 48))) with
        {
            HorizontalScrollBarVisibility = Microsoft.UI.Xaml.Controls.ScrollBarVisibility.Disabled,
        })
        .HorizontalScrollMode(Microsoft.UI.Xaml.Controls.ScrollMode.Disabled)
        .IsTabStop(true);
    }
}
