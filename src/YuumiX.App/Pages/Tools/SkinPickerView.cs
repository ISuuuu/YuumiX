using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Layout;
using Microsoft.UI.Xaml;
using YuumiX.App.Controls;
using YuumiX.App.Pages.Tools.Sections;
using YuumiX.App.Theming;
using YuumiX.Core.Features.Tools.Models;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Tools;

/// <summary>
/// 皮肤选择器视图（1:1 对照 Yuumi `personalization.rs` 的 `render_profile_bg_card` 与 `render_skin_preview_modal`）。
/// 选择 / 预览 / 确认 / 回读分离：选英雄仅拉取真实皮肤列表与回读当前背景（零写入），
/// 上一个/下一个与缩略图仅改预览态，取消零写入并回滚预览到回读值，确认才写入并回读校验。
/// </summary>
internal static class SkinPickerView
{
    public static Element Render(
        ProfileBgUi state,
        IReadOnlyList<ChampionSummaryItem> champions,
        bool championsLoading,
        bool isLcuConnected,
        Action<bool> onChampPickerOpenChanged,
        Action<string> onChampSearchChanged,
        Action<int> onSelectChampion,
        Action onOpenModal,
        Action onCancelModal,
        Action onRetryLoad,
        Action onPrevSkin,
        Action onNextSkin,
        Action<int> onSelectPreviewIndex,
        Action<int> onConfirmApply)
    {
        var i18n = Composition.AppHost.Services?.I18n;
        var isEn = i18n?.CurrentLanguage == YuumiX.Core.Localization.SupportedLanguages.EnUs;

        int previewIdx = state.Skins.Count > 0
            ? Math.Clamp(state.PreviewIndex, 0, state.Skins.Count - 1)
            : 0;
        ChampionSkinItem? preview = state.Skins.Count > 0 ? state.Skins[previewIdx] : null;

        Element championPicker = ChampionPickerView.RenderSinglePicker(
            champions,
            state.SelectedChampionId,
            state.ChampPickerOpen,
            onOpenChanged: onChampPickerOpenChanged,
            onSelectChampion: onSelectChampion,
            searchQuery: state.ChampSearchQuery,
            onSearchQueryChanged: onChampSearchChanged,
            isLoading: championsLoading,
            isEnabled: isLcuConnected);

        var bodyChildren = new List<Element>
        {
            Caption(isEn ? "Choose a champion and skin splash art for your profile background:" : "选择背景展示的英雄与皮肤立绘:")
                .Foreground(Theme.SecondaryText),
            championPicker,
        };

        if (state.Loading)
        {
            bodyChildren.Add(
                Border(
                    Caption(isEn ? "Loading skins from client..." : "正在读取该英雄的真实皮肤列表…")
                        .Foreground(Theme.SecondaryText))
                .Padding(12, 12)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.CardStroke, 1)
                .HAlign(HorizontalAlignment.Stretch));
        }
        else if (!string.IsNullOrEmpty(state.LoadError))
        {
            bodyChildren.Add(
                Border(
                    Grid(
                        [GridSize.Star(), GridSize.Auto],
                        [GridSize.Auto],
                        [
                            Caption(state.LoadError)
                                .Foreground(Theme.SystemCritical)
                                .TextWrapping()
                                .VAlign(VerticalAlignment.Center)
                                .Margin(new Thickness(0, 0, 12, 0))
                                .Grid(row: 0, column: 0),
                            Button(isEn ? "Retry" : "重试加载", onRetryLoad)
                                .IsEnabled(isLcuConnected)
                                .AutomationName("重试加载皮肤列表")
                                .VAlign(VerticalAlignment.Center)
                                .Grid(row: 0, column: 1),
                        ]))
                .Padding(12, 12)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Theme.CardBackground)
                .WithBorder(Theme.SystemCritical, 1)
                .HAlign(HorizontalAlignment.Stretch));
        }
        else
        {
            bodyChildren.Add(RenderSummaryCard(state, preview, isLcuConnected, isEn, onOpenModal));
        }

        if (state.SkinModalOpen)
        {
            bodyChildren.Add(
                RenderPreviewModal(
                    state,
                    preview,
                    previewIdx,
                    isLcuConnected,
                    isEn,
                    onCancelModal,
                    onPrevSkin,
                    onNextSkin,
                    onSelectPreviewIndex,
                    onConfirmApply));
        }

        return VStack(12, bodyChildren.ToArray());
    }

    private static Element RenderSummaryCard(
        ProfileBgUi state,
        ChampionSkinItem? preview,
        bool isLcuConnected,
        bool isEn,
        Action onOpenModal)
    {
        string previewName = preview?.Name ?? (isEn ? "No skin loaded" : "未加载皮肤");
        string previewIdText = preview is not null
            ? (isEn
                ? $"Skin ID: {preview.Id}{(preview.IsBase ? " (Default)" : string.Empty)}"
                : $"皮肤 ID: {preview.Id}{(preview.IsBase ? "（默认原皮）" : string.Empty)}")
            : (isEn ? "Select a champion to load its skins" : "选英雄后自动加载真实皮肤列表");
        string currentBgText = state.CurrentSkinId is int curId
            ? (isEn ? $"Current background (verified): Skin ID {curId}" : $"当前主页背景（回读）: 皮肤 ID {curId}")
            : (isEn ? "Current background: Not loaded" : "当前主页背景: 未回读");
        string previewPath = preview?.LoadScreenPath ?? string.Empty;

        return Border(
            Grid(
                [GridSize.Auto, GridSize.Star(), GridSize.Auto],
                [GridSize.Auto],
                [
                    Component<LcuImage, LcuImageProps>(
                        new LcuImageProps(previewPath, Size: 48, CornerRadius: YuumiTheme.ControlRadius, Stretch: "UniformToFill"))
                        .VAlign(VerticalAlignment.Center)
                        .Grid(row: 0, column: 0),
                    VStack(2,
                        BodyStrong(previewName),
                        Caption(previewIdText).Foreground(Theme.SecondaryText),
                        Caption(currentBgText).Foreground(Theme.SecondaryText))
                        .VAlign(VerticalAlignment.Center)
                        .Margin(new Thickness(12, 0, 12, 0))
                        .Grid(row: 0, column: 1),
                    Button(isEn ? "Select Skin" : "选择皮肤", onOpenModal)
                        .AccentButton()
                        .IsEnabled(isLcuConnected)
                        .AutomationName("打开皮肤预览选择器")
                        .VAlign(VerticalAlignment.Center)
                        .Grid(row: 0, column: 2),
                ]))
            .Padding(12, 12)
            .CornerRadius(YuumiTheme.OverlayRadius)
            .Background(Theme.SubtleFill)
            .WithBorder(Theme.CardStroke, 1)
            .HAlign(HorizontalAlignment.Stretch);
    }

    /// <summary>内联皮肤预览确认面板（等价 Yuumi `render_skin_preview_modal`）。</summary>
    private static Element RenderPreviewModal(
        ProfileBgUi state,
        ChampionSkinItem? current,
        int idx,
        bool isLcuConnected,
        bool isEn,
        Action onCancelModal,
        Action onPrevSkin,
        Action onNextSkin,
        Action<int> onSelectPreviewIndex,
        Action<int> onConfirmApply)
    {
        int count = state.Skins.Count;
        string name = current?.Name ?? (isEn ? "No skins available" : "无可用皮肤");
        string idLabel = current is not null
            ? (isEn
                ? $"Skin ID: {current.Id}{(current.IsBase ? " (Default)" : string.Empty)}"
                : $"皮肤 ID: {current.Id}{(current.IsBase ? "（默认原皮）" : string.Empty)}")
            : (isEn ? "Select a champion first to load skins" : "请先选择英雄加载皮肤列表");
        string path = current?.LoadScreenPath ?? string.Empty;
        string countLabel = count > 0
            ? (isEn ? $"{idx + 1} / {count}" : $"第 {idx + 1} / {count} 款")
            : (isEn ? "0 / 0" : "第 0 / 0 款");

        bool canNavigate = count > 1 && !state.Applying;
        bool canConfirm = current is not null && isLcuConnected && !state.Applying;

        Element header = Grid(
            [GridSize.Star(), GridSize.Auto],
            [GridSize.Auto],
            [
                BodyStrong(isEn ? "Preview & Confirm Profile Background" : "预览并确认主页背景")
                    .VAlign(VerticalAlignment.Center)
                    .Grid(row: 0, column: 0),
                Button(Caption(Icons.Cancel).FontFamily(Icons.FontFamily), onCancelModal)
                    .GhostButton()
                    .CornerRadius(YuumiTheme.ControlRadius)
                    .Width(28)
                    .Height(28)
                    .Padding(new Thickness(0))
                    .ToolTip(isEn ? "Close without applying" : "关闭（不写入）")
                    .AutomationName("关闭皮肤预览面板")
                    .IsEnabled(!state.Applying)
                    .Grid(row: 0, column: 1),
            ]);

        Element mainPreview = Grid(
            [GridSize.Auto, GridSize.Star()],
            [GridSize.Auto],
            [
                Component<LcuImage, LcuImageProps>(
                    new LcuImageProps(path, Size: 96, CornerRadius: YuumiTheme.OverlayRadius, Stretch: "UniformToFill"))
                    .VAlign(VerticalAlignment.Center)
                    .Grid(row: 0, column: 0),
                VStack(4,
                    BodyStrong(name),
                    Caption(idLabel).Foreground(Theme.SecondaryText),
                    Caption(countLabel).Foreground(Theme.SecondaryText))
                    .VAlign(VerticalAlignment.Center)
                    .Margin(new Thickness(12, 0, 0, 0))
                    .Grid(row: 0, column: 1),
            ]);

        Element carouselBar = HStack(8,
            Button(
                HStack(4,
                    Caption(Icons.ChevronLeft).FontFamily(Icons.FontFamily).VAlign(VerticalAlignment.Center),
                    Caption(isEn ? "Previous" : "上一个").VAlign(VerticalAlignment.Center)),
                onPrevSkin)
                .IsEnabled(canNavigate)
                .AutomationName("上一款皮肤"),
            Button(
                HStack(4,
                    Caption(isEn ? "Next" : "下一个").VAlign(VerticalAlignment.Center),
                    Caption(Icons.ChevronRight).FontFamily(Icons.FontFamily).VAlign(VerticalAlignment.Center)),
                onNextSkin)
                .IsEnabled(canNavigate)
                .AutomationName("下一款皮肤"));

        var thumbItems = new Element[count];
        for (int i = 0; i < count; i++)
        {
            var skin = state.Skins[i];
            int capturedIndex = i;
            bool isActive = i == idx;

            thumbItems[i] = Button(
                Component<LcuImage, LcuImageProps>(
                    new LcuImageProps(skin.LoadScreenPath, Size: 40, CornerRadius: YuumiTheme.ControlRadius, Stretch: "UniformToFill")),
                () => onSelectPreviewIndex(capturedIndex))
                .Padding(2, 2)
                .CornerRadius(YuumiTheme.ControlRadius)
                .Background(isActive ? Theme.SubtleFill : Theme.Ref("SubtleFillColorTransparentBrush"))
                .BorderBrush(isActive ? Theme.Accent : Theme.ControlStroke)
                .BorderThickness(isActive ? 2 : 1)
                .IsEnabled(!state.Applying)
                .ToolTip($"{skin.Name} (ID: {skin.Id})")
                .AutomationName($"预览皮肤_{skin.Name}");
        }

        Element thumbnails = count > 0
            ? (FlexRow(thumbItems) with
            {
                Wrap = FlexWrap.Wrap,
                ColumnGap = 8,
                RowGap = 8,
            })
            : Empty();

        var children = new List<Element>
        {
            header,
            mainPreview,
            carouselBar,
        };

        if (count > 0)
        {
            children.Add(thumbnails);
        }

        if (!string.IsNullOrEmpty(state.ApplyError))
        {
            children.Add(
                Border(
                    Grid(
                        [GridSize.Star(), GridSize.Auto],
                        [GridSize.Auto],
                        [
                            Caption(state.ApplyError)
                                .Foreground(Theme.SystemCritical)
                                .TextWrapping()
                                .VAlign(VerticalAlignment.Center)
                                .Margin(new Thickness(0, 0, 8, 0))
                                .Grid(row: 0, column: 0),
                            Button(isEn ? "Retry Apply" : "重试应用", () =>
                            {
                                if (current is not null)
                                {
                                    onConfirmApply(current.Id);
                                }
                            })
                                .IsEnabled(canConfirm)
                                .AutomationName("重试应用主页背景")
                                .VAlign(VerticalAlignment.Center)
                                .Grid(row: 0, column: 1),
                        ]))
                .Padding(8, 8)
                .CornerRadius(YuumiTheme.ControlRadius)
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.SystemCritical, 1)
                .HAlign(HorizontalAlignment.Stretch));
        }

        children.Add(Border(Empty()).Height(1).Background(Theme.DividerStroke));
        children.Add(
            HStack(8,
                Button(isEn ? "Cancel" : "取消（不写入）", onCancelModal)
                    .IsEnabled(!state.Applying)
                    .AutomationName("取消应用主页背景"),
                Button(
                    state.Applying ? (isEn ? "Applying..." : "正在应用…") : (isEn ? "Confirm Apply" : "确认应用"),
                    () =>
                    {
                        if (current is not null)
                        {
                            onConfirmApply(current.Id);
                        }
                    })
                    .AccentButton()
                    .IsEnabled(canConfirm)
                    .AutomationName("确认应用主页背景"))
            .HAlign(HorizontalAlignment.Right));

        return Border(VStack(12, children.ToArray()))
            .Padding(12, 12)
            .CornerRadius(YuumiTheme.OverlayRadius)
            .Background(Theme.CardBackground)
            .WithBorder(Theme.Accent, 1)
            .HAlign(HorizontalAlignment.Stretch);
    }
}
