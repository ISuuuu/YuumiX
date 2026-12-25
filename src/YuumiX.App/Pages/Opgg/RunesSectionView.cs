using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.Core.Features.Opgg.Models;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Opgg;

public sealed class RunesSectionProps
{
    public required IReadOnlyList<OpggRunePreset> Runes { get; init; }
    public required IReadOnlyList<PerkStyle> PerkStyles { get; init; }
    public required IReadOnlyDictionary<int, PerkDetail> PerkDetails { get; init; }
    public required IReadOnlyDictionary<int, string> RunesMap { get; init; }
    public required Action<OpggRunePreset> OnApplyRune { get; init; }
}

/// <summary>
/// 符文推荐卡片：双符文树（主副系） + 属性碎片 + 3 套预设切换 + 一键应用按钮。
/// </summary>
public sealed class RunesSectionView : Component<RunesSectionProps>
{
    public override Element Render()
    {
        if (Props.Runes.Count == 0) return Empty();

        var (selectedIdx, setSelectedIdx) = UseState(0);
        var highContrast = UseHighContrast();
        if (selectedIdx >= Props.Runes.Count)
        {
            selectedIdx = 0;
        }

        var activeRune = Props.Runes[selectedIdx];
        var primaryStyle = Props.PerkStyles.FirstOrDefault(s => s.Id == activeRune.PrimaryPageId);
        var secondaryStyle = Props.PerkStyles.FirstOrDefault(s => s.Id == activeRune.SecondaryPageId);

        if (primaryStyle is null || secondaryStyle is null)
        {
            return Empty();
        }

        return Border(
            Grid(
                [GridSize.Star(), GridSize.Px(180)],
                [GridSize.Auto],
                [
                    // 左侧：三列符文树
                    RenderRuneTree(primaryStyle, secondaryStyle, activeRune, highContrast).Grid(0, 0),

                    // 右侧：预设切换与一键应用
                    RenderPresetsPane(activeRune, selectedIdx, setSelectedIdx).Grid(0, 1)
                ]
            )
        )
        .Margin(new Thickness(12, 6, 12, 6))
        .Padding(new Thickness(16, 12, 16, 12))
        .CornerRadius(YuumiTheme.OverlayRadius)
        .Background(Theme.CardBackground)
        .WithBorder(Theme.CardStroke, 1);
    }

    private Element RenderRuneTree(PerkStyle primaryStyle, PerkStyle secondaryStyle, OpggRunePreset activeRune, bool highContrast)
    {
        return Grid(
            [GridSize.Star(), GridSize.Star(), GridSize.Star()],
            [GridSize.Auto],
            [
                // 1. 主系列 (前4层插槽)
                VStack(8,
                    // 流派头
                    HStack(6,
                        Component<LcuImage, LcuImageProps>(new LcuImageProps(primaryStyle.IconPath, 24)),
                        Caption(primaryStyle.Name)
                            .VAlign(VerticalAlignment.Center)
                    ).HAlign(HorizontalAlignment.Center),

                    // 4 层插槽
                    VStack(6,
                        primaryStyle.Slots.Take(4).Select((slot, sIdx) =>
                            HStack(6,
                                slot.Perks.Select(perkId =>
                                    RenderPerkItem(perkId, activeRune.PrimaryRuneIds.Contains(perkId), isKeystone: sIdx == 0, isShard: false, highContrast)
                                        .WithKey($"perk-{perkId}")
                                ).ToArray()
                            ).HAlign(HorizontalAlignment.Center).WithKey($"prim-slot-{sIdx}")
                        ).ToArray()
                    )
                )
                .HAlign(HorizontalAlignment.Center)
                .Grid(0, 0),

                // 2. 副系列 (跳过基石，取接下来 3 层插槽)
                VStack(8,
                    HStack(6,
                        Component<LcuImage, LcuImageProps>(new LcuImageProps(secondaryStyle.IconPath, 24)),
                        Caption(secondaryStyle.Name)
                            .VAlign(VerticalAlignment.Center)
                    ).HAlign(HorizontalAlignment.Center),

                    VStack(6,
                        secondaryStyle.Slots.Skip(1).Take(3).Select((slot, sIdx) =>
                            HStack(6,
                                slot.Perks.Select(perkId =>
                                    RenderPerkItem(perkId, activeRune.SecondaryRuneIds.Contains(perkId), isKeystone: false, isShard: false, highContrast)
                                        .WithKey($"perk-{perkId}")
                                ).ToArray()
                            ).HAlign(HorizontalAlignment.Center).WithKey($"sec-slot-{sIdx}")
                        ).ToArray()
                    )
                )
                .HAlign(HorizontalAlignment.Center)
                .Grid(0, 1),

                // 3. 属性碎片列 (Slots 4~6)
                VStack(8,
                    // 顶部空白占位，使碎片行与副系底部对齐
                    Border(Empty()).Height(24),

                    VStack(8,
                        primaryStyle.Slots.Skip(4).Take(3).Select((slot, sIdx) =>
                            HStack(6,
                                slot.Perks.Select(perkId =>
                                    RenderPerkItem(perkId, activeRune.StatModIds.Contains(perkId), isKeystone: false, isShard: true, highContrast)
                                        .WithKey($"perk-{perkId}")
                                ).ToArray()
                            ).HAlign(HorizontalAlignment.Center).WithKey($"shard-slot-{sIdx}")
                        ).ToArray()
                    )
                )
                .HAlign(HorizontalAlignment.Center)
                .Grid(0, 2)
            ]
        );
    }

    private Element RenderPerkItem(int perkId, bool isActive, bool isKeystone, bool isShard, bool highContrast)
    {
        double size = isKeystone ? 38 : (isShard ? 20 : 28);
        double iconSize = isKeystone ? 34 : (isShard ? 18 : 24);
        double radius = size / 2;

        var iconPath = Props.RunesMap.TryGetValue(perkId, out var path) && !string.IsNullOrWhiteSpace(path)
            ? path
            : $"/lol-game-data/assets/v1/perks/{perkId}.png";

        Props.PerkDetails.TryGetValue(perkId, out var detail);
        var tooltipText = detail is not null
            ? (string.IsNullOrWhiteSpace(detail.CleanedDesc) ? detail.Name : $"{detail.Name}\n{detail.CleanedDesc}")
            : $"Perk {perkId}";

        var item = Border(
            Component<LcuImage, LcuImageProps>(new LcuImageProps(iconPath, iconSize, CornerRadius: iconSize / 2))
                .HAlign(HorizontalAlignment.Center)
                .VAlign(VerticalAlignment.Center)
        )
        .Width(size)
        .Height(size)
        .CornerRadius(radius)
        .WithToolTip(Caption(tooltipText).TextWrapping());

        if (isActive)
        {
            item = item
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.Accent, isShard ? 1 : 2);
        }
        else if (!highContrast)
        {
            item = item.Opacity(isShard ? 0.3 : 0.35);
        }

        return item;
    }

    private Element RenderPresetsPane(OpggRunePreset activeRune, int selectedIdx, Action<int> onSelect)
    {
        var i18n = Composition.AppHost.Services?.I18n;
        var recommendedTitle = i18n?.T("opgg.runes.recommendedTitle", "推荐符文配置") ?? "推荐符文配置";
        var applyBtnText = i18n?.T("opgg.runes.applyBtn", "设为当前符文页") ?? "设为当前符文页";
        var matchesUnit = i18n?.T("common.matches", "场") ?? "场";

        return Border(
            VStack(8,
                BodyStrong(recommendedTitle)
                    .Foreground(Theme.SecondaryText)
                    .Margin(new Thickness(4, 0, 0, 4)),

                VStack(4,
                    Props.Runes.Take(3).Select((rune, idx) =>
                    {
                        bool isSelected = idx == selectedIdx;
                        var styleIconPath = Props.PerkStyles.FirstOrDefault(s => s.Id == rune.PrimaryPageId)?.IconPath
                            ?? $"/lol-game-data/assets/v1/perk-images/Styles/{rune.PrimaryPageId}.png";

                        return Component<RunePresetRow, RunePresetRowProps>(
                            new RunePresetRowProps(
                                Index: idx,
                                StyleIconPath: styleIconPath,
                                RatioText: OpggVisuals.FormatRatio(rune.Win, rune.Play),
                                PlayText: $"{rune.Play} {matchesUnit}",
                                PickRateText: OpggVisuals.FormatPercent(rune.PickRate),
                                IsSelected: isSelected,
                                OnSelect: () => onSelect(idx)))
                            .WithKey($"preset-{idx}");
                    }).ToArray()
                ),

                Border(Empty()).Height(6),

                Button(
                    Caption(applyBtnText),
                    () => Props.OnApplyRune(activeRune))
                    .AccentButton()
                    .MinHeight(32)
                    .HAlign(HorizontalAlignment.Stretch)
                    .AutomationName("一键应用符文页按钮")
            )
        )
        .Padding(new Thickness(12, 0, 0, 0))
        .BorderThickness(new Thickness(1, 0, 0, 0))
        .WithBorder(Theme.CardStroke, 1);
    }

    private sealed record RunePresetRowProps(
        int Index,
        string StyleIconPath,
        string RatioText,
        string PlayText,
        string PickRateText,
        bool IsSelected,
        Action OnSelect);

    private sealed class RunePresetRow : Component<RunePresetRowProps>
    {
        public override Element Render()
        {
            var (isHovered, setIsHovered) = UseState(false);
            var (isPressed, setIsPressed) = UseState(false);
            var pressedRef = UseRef(false);

            var ratioText = Caption(Props.RatioText)
                .SemiBold()
                .Foreground(Theme.PrimaryText);

            var playCountText = Caption(Props.PlayText)
                .Foreground(Theme.SecondaryText);

            var pickRateText = Caption(Props.PickRateText)
                .SemiBold()
                .Foreground(Theme.SecondaryText)
                .VAlign(VerticalAlignment.Center)
                .Grid(0, 2);

            var bg = isPressed
                ? Theme.Ref("SubtleFillColorTertiaryBrush")
                : Props.IsSelected || isHovered
                    ? Theme.SubtleFill
                    : Theme.Ref("SubtleFillColorTransparentBrush");

            var itemBorder = Border(
                Grid(
                    [GridSize.Auto, GridSize.Star(), GridSize.Auto],
                    [GridSize.Auto],
                    [
                        Component<LcuImage, LcuImageProps>(new LcuImageProps(Props.StyleIconPath, 22))
                            .VAlign(VerticalAlignment.Center)
                            .Grid(0, 0),

                        VStack(1, ratioText, playCountText)
                            .Margin(new Thickness(6, 0, 0, 0))
                            .VAlign(VerticalAlignment.Center)
                            .Grid(0, 1),

                        pickRateText
                    ]
                )
            )
            .Padding(new Thickness(8, 6, 8, 6))
            .CornerRadius(YuumiTheme.OverlayRadius)
            .Background(bg);

            itemBorder = Props.IsSelected
                ? itemBorder.WithBorder(OpggVisuals.OpggBrandColor, 1)
                : itemBorder.WithBorder(isHovered || isPressed ? Theme.ControlStroke : Theme.CardStroke, 1);

            return itemBorder
                .IsTabStop(true)
                .AutomationName($"符文方案 {Props.Index + 1}，胜率 {Props.RatioText}")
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
}
