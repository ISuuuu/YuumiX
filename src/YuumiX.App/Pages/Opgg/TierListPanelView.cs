using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.Core.Features.Opgg.Models;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Opgg;

public sealed class TierListPanelProps
{
    public required IReadOnlyList<TierListItem> Items { get; init; }
    public required IReadOnlyDictionary<int, string> ChampionsMap { get; init; }
    public required bool IsDark { get; init; }
    public required Action<int> OnSelectChampion { get; init; }
}

/// <summary>
/// 梯队排行榜视图（表头、Tier 染色卡片行、T1~T4 徽标、Counter 头像组）。
/// </summary>
public sealed class TierListPanelView : Component<TierListPanelProps>
{
    // 复用同一 StackLayout 实例：避免每次 Render() 新建 Layout 触发 ItemsRepeater 重建项容器。
    private readonly Microsoft.UI.Xaml.Controls.StackLayout _rowLayout = new()
    {
        Orientation = Microsoft.UI.Xaml.Controls.Orientation.Vertical,
        Spacing = 3,
    };

    public override Element Render()
    {
        // 根布局必须是 Grid 而非 VStack：StackPanel 会以无限高度测量子级，
        // ScrollViewer 拿不到有界高度就永远不滚动，内容直接溢出窗口被裁掉。
        // 注意 Reactor 的 Grid 工厂第一参数是**列**、第二参数才是行。
        return Grid(
            [GridSize.Star()],
            [GridSize.Auto, GridSize.Star()],
            [
                RenderHeader().Grid(0, 0),
                (ScrollViewer(
                    Border(
                        ItemsRepeater(
                            Props.Items,
                            item => $"tier-row-{item.Id}",
                            (item, index) => RenderRow(item, index))
                        with
                        {
                            Layout = _rowLayout
                        }
                    )
                    .Padding(new Thickness(12, 6, 12, 16))
                ) with
                {
                    HorizontalScrollBarVisibility = Microsoft.UI.Xaml.Controls.ScrollBarVisibility.Disabled,
                })
                .HorizontalScrollMode(Microsoft.UI.Xaml.Controls.ScrollMode.Disabled)
                .IsTabStop(true)
                .Grid(1, 0)
            ]
        );
    }

    private static Element RenderHeader() =>
        Border(
            Grid(
                [
                    GridSize.Px(34),   // #
                    GridSize.Star(),   // 英雄
                    GridSize.Px(54),   // Tier
                    GridSize.Px(68),   // 胜率
                    GridSize.Px(68),   // 登场率
                    GridSize.Px(68),   // 禁用率
                    GridSize.Px(64),   // KDA
                    GridSize.Px(96)    // 劣势对抗
                ],
                [GridSize.Auto],
                [
                    Caption("#")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 0),

                    Caption(Composition.AppHost.Services?.I18n.T("opgg.tierList.champion", "英雄") ?? "英雄")
                        .Foreground(Theme.SecondaryText)
                        .Grid(0, 1),

                    Caption("Tier")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 2),

                    Caption(Composition.AppHost.Services?.I18n.T("opgg.tierList.winRate", "胜率") ?? "胜率")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 3),

                    Caption(Composition.AppHost.Services?.I18n.T("opgg.tierList.pickRate", "登场率") ?? "登场率")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 4),

                    Caption(Composition.AppHost.Services?.I18n.T("opgg.tierList.banRate", "禁用率") ?? "禁用率")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 5),

                    Caption("KDA")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 6),

                    Caption(Composition.AppHost.Services?.I18n.T("opgg.tierList.counters", "劣势对抗") ?? "劣势对抗")
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .Grid(0, 7)
                ]
            )
        )
        .Padding(new Thickness(24, 8, 24, 8))
        .BorderThickness(new Thickness(0, 0, 0, 1))
        .WithBorder(Theme.CardStroke, 1);

    private Element RenderRow(TierListItem item, int index)
    {
        var champName = Props.ChampionsMap.TryGetValue(item.Id, out var name) && !string.IsNullOrWhiteSpace(name)
            ? name
            : item.Name;

        var bg = OpggVisuals.GetTierCardBackground(item.Tier, Props.IsDark);
        var border = OpggVisuals.GetTierCardBorder(item.Tier, Props.IsDark);

        return Component<TierListRow, TierListRowProps>(
                new TierListRowProps(item, index, champName, bg, border, () => Props.OnSelectChampion(item.Id)))
            .WithKey($"tier-row-{item.Id}");
    }

    private sealed record TierListRowProps(
        TierListItem Item,
        int Index,
        string ChampName,
        string CardBackground,
        string CardBorder,
        Action OnSelect);

    private sealed record TierListRowContentProps(
        TierListItem Item,
        int Index,
        string ChampName);

    private sealed class TierListRowContent : Component<TierListRowContentProps>
    {
        public override Element Render()
        {
            var item = Props.Item;
            return Grid(
                [
                    GridSize.Px(34),   // #
                    GridSize.Star(),   // 英雄
                    GridSize.Px(54),   // Tier
                    GridSize.Px(68),   // 胜率
                    GridSize.Px(68),   // 登场率
                    GridSize.Px(68),   // 禁用率
                    GridSize.Px(64),   // KDA
                    GridSize.Px(96)    // 劣势对抗
                ],
                [GridSize.Auto],
                [
                    // 1. 排名序号
                    Caption((Props.Index + 1).ToString())
                        .SemiBold()
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .VAlign(VerticalAlignment.Center)
                        .Grid(0, 0),

                    // 2. 英雄头像与名称（Grid Star 列给予有限宽度，避免 HStack 吞掉 TextTrimming）
                    (Grid(
                        [GridSize.Auto, GridSize.Star()],
                        [GridSize.Auto],
                        [
                            Component<LcuImage, LcuImageProps>(
                                new LcuImageProps($"/lol-game-data/assets/v1/champion-icons/{item.Id}.png", 34, CornerRadius: 17))
                                .Grid(0, 0),
                            BodyStrong(Props.ChampName)
                                .TextTrimming(TextTrimming.CharacterEllipsis)
                                .VAlign(VerticalAlignment.Center)
                                .WithToolTip(TextBlock(Props.ChampName))
                                .Grid(0, 1),
                        ]) with { ColumnSpacing = 8 })
                    .VAlign(VerticalAlignment.Center)
                    .Grid(0, 1),

                    // 3. Tier 盾牌徽章
                    RenderTierBadge(item.Tier).Grid(0, 2),

                    // 4. 胜率
                    Caption(OpggVisuals.FormatPercent(item.WinRate))
                        .SemiBold()
                        .HAlign(HorizontalAlignment.Center)
                        .VAlign(VerticalAlignment.Center)
                        .Grid(0, 3),

                    // 5. 登场率
                    Caption(OpggVisuals.FormatPercent(item.PickRate))
                        .SemiBold()
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .VAlign(VerticalAlignment.Center)
                        .Grid(0, 4),

                    // 6. 禁用率
                    Caption(OpggVisuals.FormatPercent(item.BanRate))
                        .SemiBold()
                        .Foreground(Theme.SecondaryText)
                        .HAlign(HorizontalAlignment.Center)
                        .VAlign(VerticalAlignment.Center)
                        .Grid(0, 5),

                    // 7. KDA
                    Caption(OpggVisuals.FormatKda(item.Kda))
                        .SemiBold()
                        .HAlign(HorizontalAlignment.Center)
                        .VAlign(VerticalAlignment.Center)
                        .Grid(0, 6),

                    // 8. 劣势对抗 (Counters)
                    HStack(3,
                        item.Counters.Take(3).Select(cid =>
                            Component<LcuImage, LcuImageProps>(
                                new LcuImageProps($"/lol-game-data/assets/v1/champion-icons/{cid}.png", 22, CornerRadius: 11))
                                .WithKey($"counter-{cid}")
                        ).ToArray()
                    )
                    .HAlign(HorizontalAlignment.Center)
                    .VAlign(VerticalAlignment.Center)
                    .Grid(0, 7)
                ]
            );
        }
    }

    private sealed class TierListRow : Component<TierListRowProps>
    {
        public override Element Render()
        {
            var (isHovered, setIsHovered) = UseState(false);
            var (isPressed, setIsPressed) = UseState(false);
            var pressedRef = UseRef(false);

            var content = Component<TierListRowContent, TierListRowContentProps>(
                new TierListRowContentProps(Props.Item, Props.Index, Props.ChampName));

            var overlayFill = isPressed
                ? Theme.Ref("SubtleFillColorTertiaryBrush")
                : isHovered
                    ? Theme.SubtleFill
                    : Theme.Ref("SubtleFillColorTransparentBrush");

            var inner = Border(content)
                .Padding(new Thickness(12, 6, 12, 6))
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(overlayFill);

            var outer = Border(inner)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Props.CardBackground);

            outer = isHovered || isPressed
                ? outer.WithBorder(Theme.ControlStroke, 1)
                : outer.WithBorder(Props.CardBorder, 1);

            return outer
                .IsTabStop(true)
                .AutomationName($"查看 {Props.ChampName} 攻略")
                .OnPointerEntered((_, _) => setIsHovered(true))
                .OnPointerExited((_, _) =>
                {
                    pressedRef.Current = false;
                    setIsPressed(false);
                    setIsHovered(false);
                })
                .OnPointerPressed((_, args) =>
                {
                    if (args.GetCurrentPoint(null).Properties.PointerUpdateKind
                        == Microsoft.UI.Input.PointerUpdateKind.LeftButtonPressed)
                    {
                        pressedRef.Current = true;
                        setIsPressed(true);
                    }
                })
                .OnPointerReleased((_, args) =>
                {
                    bool wasPressed = pressedRef.Current;
                    pressedRef.Current = false;
                    setIsPressed(false);
                    if (wasPressed && args.GetCurrentPoint(null).Properties.PointerUpdateKind
                        == Microsoft.UI.Input.PointerUpdateKind.LeftButtonReleased)
                    {
                        Props.OnSelect();
                    }
                })
                .OnPointerCanceled((_, _) =>
                {
                    pressedRef.Current = false;
                    setIsPressed(false);
                })
                .OnPointerCaptureLost((_, _) =>
                {
                    pressedRef.Current = false;
                    setIsPressed(false);
                })
                .OnKeyDown((_, args) =>
                {
                    if (args.Key is Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)
                    {
                        Props.OnSelect();
                        args.Handled = true;
                    }
                });
        }
    }

    private static Element RenderTierBadge(string? tier)
    {
        var t = (tier ?? "").Trim();
        if (AppAssets.TierIconUris.TryGetValue(t, out var uri) && !string.IsNullOrWhiteSpace(uri))
        {
            return Image(uri)
                .AutomationName("Tier徽标")
                .Width(22)
                .Height(22)
                .HAlign(HorizontalAlignment.Center)
                .VAlign(VerticalAlignment.Center);
        }

        var badgeColor = OpggVisuals.GetTierBadgeColor(tier);
        var label = string.IsNullOrWhiteSpace(t) ? "-" : (t == "0" ? "1" : t);

        return Border(
            Caption(label)
                .SemiBold()
                .Foreground("#FFFFFF")
                .HAlign(HorizontalAlignment.Center)
                .VAlign(VerticalAlignment.Center)
        )
        .MinWidth(24)
        .MinHeight(22)
        .Padding(4, 1)
        .CornerRadius(YuumiTheme.ControlRadius)
        .Background(badgeColor)
        .HAlign(HorizontalAlignment.Center)
        .VAlign(VerticalAlignment.Center);
    }
}
