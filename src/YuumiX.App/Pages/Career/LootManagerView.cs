using System.Globalization;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.Core.Features.Career.Models;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Career;

/// <summary>
/// 批量操作确认弹窗的描述数据（分解 / 重铸 / 升级共用）。
/// 弹窗本身由 <see cref="LootManagerView.RenderConfirmDialog"/> 渲染，
/// 明细行（种类数、预计精粹、组数、保留未配对数、操作说明）由页面按操作类型装配。
/// </summary>
public sealed record LootConfirmDialog(
    string Title,
    string Message,
    IReadOnlyList<(string Label, string Value)> Details,
    Action OnConfirm);

/// <summary>
/// 战利品管理视图，对应原 <c>LootManagerTab.vue</c> 与 docs/pic/生涯-战利品.png。
/// 包含两块主要面板：
/// 1. 材料面板：宝箱/法球/钥匙碎片开启与合成（点击卡片弹数量选择弹窗，对齐旧版 openLootModal）；
/// 2. 碎片库存管理面板：类型/拥有状态/价值过滤与批量操作栏。
/// 单件数量弹窗与批量确认弹窗的渲染也在本类（<see cref="RenderOpenQuantityDialog"/> /
/// <see cref="RenderConfirmDialog"/>），由页面承载。
/// </summary>
internal static class LootManagerView
{
    /// <summary>
    /// 4 列栅格单卡宽。栅格排在 <c>Card(padding: 16)</c> 内部，容器内边距必须扣掉：
    /// (1000 − 32 − 3×12)/4 = 233，4 张加间隙正好等于卡片内容宽 968。
    /// 此前写死 220（总宽 916）比「生涯战绩」窄 84，整页右侧留白、与另两个页签对不齐。
    /// </summary>
    private static readonly double CardWidth = CareerVisuals.GridCardWidth(4, 16);

    /// <summary>战利品各区块卡片的内边距（旧版 16）。</summary>
    private const double SectionPadding = 16;

    /// <summary>类型筛选项，顺序对齐旧版：全部/英雄/皮肤/表情/守卫/图标/永恒星碑/材料宝箱（裁决：补 ETERNAL）。</summary>
    public static readonly string[] TypeFilters =
    [
        "全部", "英雄", "皮肤", "表情", "守卫", "图标", "永恒星碑", "材料/宝箱"
    ];

    /// <summary>永恒星碑在 TypeFilters 中的下标（FilterInventory 同步使用）。</summary>
    public const int TypeFilterEternal = 6;

    public static readonly string[] OwnedFilters =
    [
        "全部", "已拥有", "未拥有"
    ];

    public static readonly string[] ValueTypeFilters =
    [
        "分解收益", "商城售价"
    ];

    public static readonly string[] OperatorFilters =
    [
        "小于等于 (<=)", "大于等于 (>=)", "等于 (=)"
    ];

    public static Element Render(
        PlayerLootOverview? loot,
        YuumiPalette palette,
        Action onRefresh,
        Action onOpenAll,
        Action<OpenableLootItem>? onOpenItem = null,
        int typeFilterIndex = 0,
        Action<int>? onTypeFilterChanged = null,
        int ownedFilterIndex = 0,
        Action<int>? onOwnedFilterChanged = null,
        int valueTypeIndex = 0,
        Action<int>? onValueTypeChanged = null,
        int operatorIndex = 0,
        Action<int>? onOperatorChanged = null,
        string valueThreshold = "",
        Action<string>? onValueThresholdChanged = null,
        IReadOnlySet<string>? selectedLootIds = null,
        Action<string>? onToggleSelect = null,
        Action? onSelectAllFiltered = null,
        Action? onClearSelection = null,
        Action? onDisenchant = null,
        Action? onReroll = null,
        Action? onUpgrade = null,
        LootOperationProgress? progress = null,
        string? operationNotice = null,
        bool isLoaded = true)
    {
        return VStack(16,
            RenderMaterialsSection(loot, palette, onRefresh, onOpenAll, onOpenItem, isLoaded),
            RenderInventorySection(
                loot,
                palette,
                onRefresh,
                typeFilterIndex,
                onTypeFilterChanged,
                ownedFilterIndex,
                onOwnedFilterChanged,
                valueTypeIndex,
                onValueTypeChanged,
                operatorIndex,
                onOperatorChanged,
                valueThreshold,
                onValueThresholdChanged,
                selectedLootIds,
                onToggleSelect,
                onSelectAllFiltered,
                onClearSelection,
                onDisenchant,
                onReroll,
                onUpgrade,
                progress,
                operationNotice,
                isLoaded));
    }

    /// <summary>区块一：材料（可开启战利品）卡片面板。</summary>
    private static Element RenderMaterialsSection(
        PlayerLootOverview? loot,
        YuumiPalette palette,
        Action onRefresh,
        Action onOpenAll,
        Action<OpenableLootItem>? onOpenItem,
        bool isLoaded = true)
    {
        // 头部左右分栏的基准宽 = 卡片内容宽（1000 − 16×2），与外侧 Card 同宽，
        // 这样「刷新列表」与「全部开启」分列首尾，正好贴住卡片左右内边距。
        double totalWidth = CareerVisuals.CardInnerWidth(SectionPadding);
        const double RightBtnWidth = 110;
        double leftHeaderWidth = totalWidth - RightBtnWidth;

        string keysText = isLoaded && loot is not null ? $"x{loot.TotalKeys}" : "x—";
        Element leftHeader = HStack(12,
            HStack(8,
                Body(Icons.Package)
                    .FontFamily(Icons.FontFamily)
                    .Foreground(Theme.SecondaryText)
                    .VAlign(VerticalAlignment.Center),
                BodyStrong("材料")
                    .VAlign(VerticalAlignment.Center))
                .VAlign(VerticalAlignment.Center),
            Button(Body("刷新列表"), onRefresh).MinHeight(32).Padding(12, 0).AutomationName("刷新材料列表"),
            Border(HStack(4,
                    Caption(Icons.Key)
                        .FontFamily(Icons.FontFamily)
                        .Foreground(CareerVisuals.GoldColor)
                        .VAlign(VerticalAlignment.Center),
                    Caption(keysText).SemiBold().Foreground(CareerVisuals.GoldColor))
                .VAlign(VerticalAlignment.Center))
                .Padding(8, 3)
                .CornerRadius(YuumiTheme.ControlRadius)
                .Background(CareerVisuals.WithAlpha(CareerVisuals.GoldColor, 0x1F))
                .WithBorder(CareerVisuals.WithAlpha(CareerVisuals.GoldColor, 0x33), 1)
                .VAlign(VerticalAlignment.Center))
            .VAlign(VerticalAlignment.Center);

        Element rightHeader = Button(Body("全部开启"), onOpenAll)
            .Width(RightBtnWidth)
            .MinHeight(32)
            .Padding(16, 0)
            .IsEnabled(isLoaded && loot is not null)
            .HAlign(HorizontalAlignment.Right)
            .VAlign(VerticalAlignment.Center)
            .AutomationName("全部开启战利品");

        Element header = HStack(0,
            leftHeader.Width(leftHeaderWidth),
            rightHeader);

        if (!isLoaded || loot is null)
        {
            Element loadingPlaceholder = HStack(8,
                ProgressRing().Width(16).Height(16).IsActive(true).VAlign(VerticalAlignment.Center),
                Body(isLoaded ? "未能读取战利品材料数据" : "正在读取战利品材料…").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center))
                .HAlign(HorizontalAlignment.Center)
                .Padding(24);

            return CareerVisuals.Card(
                VStack(16, header, loadingPlaceholder),
                padding: SectionPadding);
        }

        // D1：不再回退样例数据，空态直接说明"没有可开启的材料"。
        IReadOnlyList<OpenableLootItem> items = loot.OpenableItems;

        const int columns = 4;
        var rows = new List<Element>();
        for (int i = 0; i < items.Count; i += columns)
        {
            var rowCards = new List<Element>();
            for (int col = 0; col < columns; col++)
            {
                int index = i + col;
                if (index < items.Count)
                {
                    rowCards.Add(MaterialCard(items[index], palette, onOpenItem)
                        .WithKey(items[index].LootId)
                        .Width(CardWidth));
                }
            }

            rows.Add(HStack(CareerVisuals.CardGap, rowCards.ToArray()).WithKey($"mat_row_{i}"));
        }

        if (rows.Count == 0)
        {
            rows.Add(Border(
                Caption("没有可开启的宝箱、法球或钥匙碎片")
                    .Foreground(Theme.SecondaryText)
                    .HAlign(HorizontalAlignment.Center))
                .Padding(20));
        }

        return CareerVisuals.Card(
            VStack(16, header, VStack(12, rows.ToArray())),
            padding: SectionPadding);
    }

    private static Element MaterialCard(
        OpenableLootItem item,
        YuumiPalette palette,
        Action<OpenableLootItem>? onOpenItem)
    {
        Element thumb = !string.IsNullOrWhiteSpace(item.TilePath)
            ? Component<LcuImage, LcuImageProps>(new LcuImageProps(item.TilePath, 50, 8))
            : Border(
                Subtitle(item.IsKeyFragment ? Icons.Key : Icons.Package)
                    .FontFamily(Icons.FontFamily)
                    .Foreground(Theme.SecondaryText)
                    .HAlign(HorizontalAlignment.Center)
                    .VAlign(VerticalAlignment.Center))
                .Width(50)
                .Height(50)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.CardStroke, 1);

        Element badge = item.IsKeyFragment
            ? Border(Caption("3合1合成").Foreground(CareerVisuals.WinText))
                .Padding(4, 2)
                .CornerRadius(YuumiTheme.ControlRadius)
                .Background(CareerVisuals.WithAlpha(CareerVisuals.WinText, 0x1F))
            : item.NeedKey
                ? Border(Caption("需要钥匙").Foreground(CareerVisuals.GoldColor))
                    .Padding(4, 2)
                    .CornerRadius(YuumiTheme.ControlRadius)
                    .Background(CareerVisuals.WithAlpha(CareerVisuals.GoldColor, 0x1F))
                : Border(Caption("无需钥匙").Foreground(Theme.SecondaryText))
                    .Padding(4, 2)
                    .CornerRadius(YuumiTheme.ControlRadius)
                    .Background(Theme.SubtleFill);

        Element rightContent = VStack(6,
            HStack(0,
                Caption(item.Name)
                    .Width(95)
                    .VAlign(VerticalAlignment.Center),
                Border(Caption($"x{item.Count}")
                        .SemiBold()
                        .Foreground(Theme.Accent))
                    .Padding(4, 1)
                    .CornerRadius(YuumiTheme.ControlRadius)
                    .Background(Theme.SubtleFill)
                    .Width(35)
                    .HAlign(HorizontalAlignment.Right)
                    .VAlign(VerticalAlignment.Center)),
            HStack(0,
                badge.Width(75).VAlign(VerticalAlignment.Center),
                Caption(item.IsKeyFragment ? "点击合成" : "点击开启")
                    .Foreground(Theme.SecondaryText)
                    .Width(55)
                    .HAlign(HorizontalAlignment.Right)
                    .VAlign(VerticalAlignment.Center)));

        // 对齐旧版：点击整张卡片弹出数量选择弹窗（openLootModal），而不是直接执行开启。
        Element cardContent = HStack(12,
            thumb.VAlign(VerticalAlignment.Center),
            rightContent.Width(130).VAlign(VerticalAlignment.Center));

        return Border(
                Button(cardContent, () => onOpenItem?.Invoke(item))
                    .HAlign(HorizontalAlignment.Stretch)
                    .CardSurfaceButton()
                    .AutomationName($"{(item.IsKeyFragment ? "合成" : "开启")} {item.Name}"))
            .Padding(4)
            .CornerRadius(YuumiTheme.OverlayRadius)
            .WithBorder(Theme.CardStroke, 1);
    }

    /// <summary>区块二：碎片库存管理面板。</summary>
    private static Element RenderInventorySection(
        PlayerLootOverview? loot,
        YuumiPalette palette,
        Action onRefresh,
        int typeFilterIndex,
        Action<int>? onTypeFilterChanged,
        int ownedFilterIndex,
        Action<int>? onOwnedFilterChanged,
        int valueTypeIndex,
        Action<int>? onValueTypeChanged,
        int operatorIndex,
        Action<int>? onOperatorChanged,
        string valueThreshold,
        Action<string>? onValueThresholdChanged,
        IReadOnlySet<string>? selectedLootIds,
        Action<string>? onToggleSelect,
        Action? onSelectAllFiltered,
        Action? onClearSelection,
        Action? onDisenchant,
        Action? onReroll,
        Action? onUpgrade,
        LootOperationProgress? progress,
        string? operationNotice,
        bool isLoaded = true)
    {
        double totalWidth = CareerVisuals.CardInnerWidth(SectionPadding);
        const double CurrencyWidth = 320;
        double leftHeaderWidth = totalWidth - CurrencyWidth;

        // 头部：标题与精粹余额左右分离
        Element leftHeader = HStack(12,
            HStack(8,
                Body(Icons.Library)
                    .FontFamily(Icons.FontFamily)
                    .Foreground(Theme.SecondaryText)
                    .VAlign(VerticalAlignment.Center),
                BodyStrong("碎片库存管理")
                    .VAlign(VerticalAlignment.Center))
                .VAlign(VerticalAlignment.Center),
            Button(Body("刷新库存"), onRefresh).MinHeight(32).Padding(12, 0).AutomationName("刷新碎片库存"))
            .VAlign(VerticalAlignment.Center);

        string blueText = isLoaded && loot is not null ? loot.BlueEssence.ToString(CultureInfo.InvariantCulture) : "—";
        string orangeText = isLoaded && loot is not null ? loot.OrangeEssence.ToString(CultureInfo.InvariantCulture) : "—";

        Element rightCurrency = HStack(12,
            Border(HStack(6,
                    EssenceDot(CareerVisuals.BlueEssenceColor),
                    Caption(blueText).SemiBold().Foreground(CareerVisuals.BlueEssenceColor))
                .VAlign(VerticalAlignment.Center))
                .Padding(8, 6)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(CareerVisuals.WithAlpha(CareerVisuals.BlueEssenceColor, 0x1A))
                .WithBorder(CareerVisuals.WithAlpha(CareerVisuals.BlueEssenceColor, 0x33), 1),
            Border(HStack(6,
                    EssenceDot(CareerVisuals.OrangeEssenceColor),
                    Caption(orangeText).SemiBold().Foreground(CareerVisuals.OrangeEssenceColor))
                .VAlign(VerticalAlignment.Center))
                .Padding(8, 6)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(CareerVisuals.WithAlpha(CareerVisuals.OrangeEssenceColor, 0x1A))
                .WithBorder(CareerVisuals.WithAlpha(CareerVisuals.OrangeEssenceColor, 0x33), 1))
            .HAlign(HorizontalAlignment.Right)
            .VAlign(VerticalAlignment.Center);

        Element header = HStack(0,
            leftHeader.Width(leftHeaderWidth),
            rightCurrency.Width(CurrencyWidth));

        bool controlsEnabled = isLoaded && loot is not null;

        // 水平紧凑筛选工具栏
        Element filterBar = HStack(16,
            HStack(6,
                Caption("碎片类型").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center),
                PixelComboBox.Render(TypeFilters, typeFilterIndex, idx => onTypeFilterChanged?.Invoke(idx), automationName: "碎片类型", width: 110, isEnabled: controlsEnabled)),
            HStack(6,
                Caption("拥有状态").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center),
                PixelComboBox.Render(OwnedFilters, ownedFilterIndex, idx => onOwnedFilterChanged?.Invoke(idx), automationName: "拥有状态", width: 100, isEnabled: controlsEnabled)),
            HStack(6,
                Caption("价值基准").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center),
                PixelComboBox.Render(ValueTypeFilters, valueTypeIndex, idx => onValueTypeChanged?.Invoke(idx), automationName: "价值基准", width: 110, isEnabled: controlsEnabled)),
            HStack(6,
                Caption("价值").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center),
                PixelComboBox.Render(OperatorFilters, operatorIndex, idx => onOperatorChanged?.Invoke(idx), automationName: "价值运算符", width: 156, isEnabled: controlsEnabled),
                TextBox(valueThreshold, text => onValueThresholdChanged?.Invoke(text), "不限").Width(80).Height(30).IsEnabled(controlsEnabled).AutomationName("价值阈值")))
            .VAlign(VerticalAlignment.Center);

        if (!isLoaded || loot is null)
        {
            Element loadingPlaceholder = HStack(8,
                ProgressRing().Width(16).Height(16).IsActive(true).VAlign(VerticalAlignment.Center),
                Body(isLoaded ? "未能读取碎片库存数据" : "正在读取碎片库存…").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center))
                .HAlign(HorizontalAlignment.Center)
                .Padding(24);

            Element disabledFooter = HStack(0,
                HStack(12,
                    Button(Body("选择当前所有过滤项")).MinHeight(32).Padding(12, 0).IsEnabled(false).AutomationName("选择当前所有过滤项"),
                    Button(Body("清空已选")).MinHeight(32).Padding(12, 0).IsEnabled(false).AutomationName("清空已选"),
                    Caption("未选择任何碎片").Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center))
                    .Width(500)
                    .VAlign(VerticalAlignment.Center),
                HStack(8,
                    Button(Body("分解"))
                        .MinWidth(70)
                        .MinHeight(32)
                        .Padding(12, 0)
                        .IsEnabled(false)
                        .AutomationName("批量分解"),
                    Button(Body("重铸 (3合1)"))
                        .MinWidth(104)
                        .MinHeight(32)
                        .Padding(12, 0)
                        .IsEnabled(false)
                        .AutomationName("批量重随"),
                    Button(Body("升级 / 解锁"))
                        .MinHeight(32)
                        .Padding(12, 0)
                        .IsEnabled(false)
                        .AutomationName("批量升级解锁"))
                    .Width(416)
                    .HAlign(HorizontalAlignment.Right)
                    .VAlign(VerticalAlignment.Center));

            return CareerVisuals.Card(
                VStack(16,
                    header,
                    Border(filterBar)
                        .Padding(12, 8)
                        .CornerRadius(YuumiTheme.OverlayRadius)
                        .Background(Theme.SubtleFill)
                        .WithBorder(Theme.CardStroke, 1),
                    loadingPlaceholder,
                    disabledFooter),
                padding: SectionPadding);
        }

        // D1：不再回退样例数据。
        IReadOnlyList<LootInventoryItem> rawInventory = loot.InventoryItems;

        IReadOnlyList<LootInventoryItem> filteredInventory = FilterInventory(
            rawInventory,
            typeFilterIndex,
            ownedFilterIndex,
            valueTypeIndex,
            operatorIndex,
            valueThreshold);

        const int columns = 4;
        var rows = new List<Element>();
        for (int i = 0; i < filteredInventory.Count; i += columns)
        {
            var rowCards = new List<Element>();
            for (int col = 0; col < columns; col++)
            {
                int index = i + col;
                if (index < filteredInventory.Count)
                {
                    bool isSelected = selectedLootIds?.Contains(filteredInventory[index].LootId) == true;
                    rowCards.Add(InventoryCard(filteredInventory[index], isSelected, palette, onToggleSelect)
                        .WithKey(filteredInventory[index].LootId)
                        .Width(CardWidth));
                }
            }

            rows.Add(HStack(CareerVisuals.CardGap, rowCards.ToArray()).WithKey($"inv_row_{i}"));
        }

        // 统计选中项
        int selectedCount = 0;
        int estBlue = 0;
        int estOrange = 0;
        if (selectedLootIds is not null && selectedLootIds.Count > 0)
        {
            foreach (var item in rawInventory)
            {
                if (selectedLootIds.Contains(item.LootId))
                {
                    selectedCount += item.Count;
                    if (item.IsChampion)
                    {
                        estBlue += item.DisenchantValue * item.Count;
                    }
                    else
                    {
                        estOrange += item.DisenchantValue * item.Count;
                    }
                }
            }
        }

        string selectionDesc = selectedCount > 0
            ? $"已选 {selectedCount} 个 (预计可分解: 蓝色精粹 {estBlue}, 橙色精粹 {estOrange})"
            : "未选择任何碎片";

        Element countText = selectedCount > 0
            ? Caption(selectionDesc).Foreground(Theme.Accent).VAlign(VerticalAlignment.Center)
            : Caption(selectionDesc).Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center);

        // 重铸按钮：与旧版 canReroll 同口径——存在可重随的选中项即可点；
        // 点下去却凑不齐一组时由页面给出「无法重随」提示（裁决：不再静默 return）。
        bool canReroll = CanReroll(rawInventory, selectedLootIds ?? new HashSet<string>(StringComparer.Ordinal));

        // 底部工具栏
        Element footer = HStack(0,
            HStack(12,
                Button(Body("选择当前所有过滤项"), () => onSelectAllFiltered?.Invoke()).MinHeight(32).Padding(12, 0).AutomationName("选择当前所有过滤项"),
                Button(Body("清空已选"), () => onClearSelection?.Invoke()).MinHeight(32).Padding(12, 0).AutomationName("清空已选"),
                countText)
                .Width(500)
                .VAlign(VerticalAlignment.Center),
            HStack(8,
                Button(Body("分解"), () => onDisenchant?.Invoke())
                    .MinWidth(70)
                    .MinHeight(32)
                    .Padding(12, 0)
                    .IsEnabled(selectedCount > 0)
                    .AutomationName("批量分解"),
                Button(Body("重铸 (3合1)"), () => onReroll?.Invoke())
                    .MinWidth(104)
                    .MinHeight(32)
                    .Padding(12, 0)
                    .IsEnabled(canReroll)
                    .AutomationName("批量重随"),
                Button(Body("升级 / 解锁"), () => onUpgrade?.Invoke())
                    .MinHeight(32)
                    .Padding(12, 0)
                    .IsEnabled(selectedCount > 0)
                    .AutomationName("批量升级解锁"))
                .Width(416)
                .HAlign(HorizontalAlignment.Right)
                .VAlign(VerticalAlignment.Center));

        // 操作进度指示条
        Element? progressBanner = null;
        if (progress is not null)
        {
            progressBanner = Border(
                HStack(12,
                    Caption($"正在处理... ({progress.Current}/{progress.Total}) {progress.ItemName}: {progress.RewardDesc}")
                        .Foreground(Theme.Accent)
                        .VAlign(VerticalAlignment.Center)))
                .Padding(8, 6)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.Accent, 1);
        }
        else if (!string.IsNullOrWhiteSpace(operationNotice))
        {
            progressBanner = Border(
                Caption(operationNotice)
                    .TextWrapping()
                    .Foreground(CareerVisuals.WinText))
                .Padding(8, 6)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(CareerVisuals.WithAlpha(CareerVisuals.WinText, 0x1A))
                .WithBorder(CareerVisuals.WinText, 1);
        }

        var sectionChildren = new List<Element>
        {
            header,
            Border(filterBar)
                .Padding(12, 8)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.CardStroke, 1),
        };

        if (progressBanner is not null)
        {
            sectionChildren.Add(progressBanner);
        }

        if (rows.Count > 0)
        {
            sectionChildren.Add(VStack(12, rows.ToArray()));
        }
        else
        {
            sectionChildren.Add(Border(
                Caption("没有符合当前过滤条件的碎片")
                    .Foreground(Theme.SecondaryText)
                    .HAlign(HorizontalAlignment.Center))
                .Padding(20));
        }

        sectionChildren.Add(Divider());
        sectionChildren.Add(footer);

        return CareerVisuals.Card(
            VStack(16, sectionChildren.ToArray()),
            padding: SectionPadding);
    }

    private static Element InventoryCard(
        LootInventoryItem item,
        bool isSelected,
        YuumiPalette palette,
        Action<string>? onToggleSelect)
    {
        Element thumb = !string.IsNullOrWhiteSpace(item.TilePath)
            ? Component<LcuImage, LcuImageProps>(new LcuImageProps(item.TilePath, 44, 6))
            : Border(
                Subtitle(item.IsChampion ? Icons.Shield : Icons.ColorPalette)
                    .FontFamily(Icons.FontFamily)
                    .Foreground(Theme.SecondaryText)
                    .HAlign(HorizontalAlignment.Center)
                    .VAlign(VerticalAlignment.Center))
                .Width(44)
                .Height(44)
                .CornerRadius(YuumiTheme.OverlayRadius)
                .Background(Theme.SubtleFill)
                .WithBorder(Theme.CardStroke, 1);

        string valueColor = item.IsChampion
            ? CareerVisuals.BlueEssenceColor
            : CareerVisuals.OrangeEssenceColor;

        Element rightContent = VStack(4,
            HStack(0,
                Caption(item.ItemDesc)
                    .Width(95)
                    .VAlign(VerticalAlignment.Center),
                Border(Caption($"x{item.Count}")
                        .SemiBold()
                        .Foreground(Theme.Accent))
                    .Padding(4, 1)
                    .CornerRadius(YuumiTheme.ControlRadius)
                    .Background(Theme.SubtleFill)
                    .Width(35)
                    .HAlign(HorizontalAlignment.Right)
                    .VAlign(VerticalAlignment.Center)),
            HStack(0,
                (item.IsOwned
                        ? Border(Caption("已拥有").Foreground(CareerVisuals.WinText).HAlign(HorizontalAlignment.Center))
                            .Background(CareerVisuals.WithAlpha(CareerVisuals.WinText, 0x14))
                        : Border(Caption("未拥有").Foreground(Theme.SecondaryText).HAlign(HorizontalAlignment.Center))
                            .Background(Theme.SubtleFill))
                    .Padding(4, 1)
                    .CornerRadius(YuumiTheme.ControlRadius)
                    .Width(50)
                    .VAlign(VerticalAlignment.Center),
                HStack(4,
                        EssenceDot(valueColor),
                        Caption(item.DisenchantValue.ToString(CultureInfo.InvariantCulture))
                            .SemiBold()
                            .Foreground(valueColor))
                    .Width(80)
                    .HAlign(HorizontalAlignment.Right)
                    .VAlign(VerticalAlignment.Center)));

        Element checkBadge = isSelected
            ? Border(Caption(Icons.CheckMark).FontFamily(Icons.FontFamily).Foreground(CareerVisuals.WinText))
                .Padding(4, 1)
                .CornerRadius(YuumiTheme.ControlRadius)
                .Background(CareerVisuals.WithAlpha(CareerVisuals.WinText, 0x33))
                .HAlign(HorizontalAlignment.Right)
                .VAlign(VerticalAlignment.Top)
            : Empty();

        Element cardContent = Grid(
            [GridSize.Auto],
            [GridSize.Auto],
            [
                HStack(8,
                    thumb.VAlign(VerticalAlignment.Center),
                    rightContent.Width(130).VAlign(VerticalAlignment.Center)),
                checkBadge,
            ]);

        Element cardBorder = Border(
            Button(cardContent, () => onToggleSelect?.Invoke(item.LootId))
                .HAlign(HorizontalAlignment.Stretch)
                .CardSurfaceButton()
                .AutomationName($"选择碎片 {item.ItemDesc}"))
            .Padding(4)
            .CornerRadius(YuumiTheme.OverlayRadius);

        // 选中态只换描边颜色、不改粗细：1px → 2px 会让卡片高度多出 2px，
        // 点一下整列卡片都跟着挪一下，看起来也在闪；选中与否另有右上角 ✓ 角标。
        return cardBorder.WithBorder(isSelected ? Theme.Accent : Theme.CardStroke, 1);
    }

    private static Element EssenceDot(string color) =>
        Border(Empty())
            .Width(8)
            .Height(8)
            .CornerRadius(YuumiTheme.PillRadius)
            .Background(color)
            .VAlign(VerticalAlignment.Center);

    public static IReadOnlyList<LootInventoryItem> FilterInventory(
        IReadOnlyList<LootInventoryItem> items,
        int typeFilterIndex,
        int ownedFilterIndex,
        int valueTypeIndex,
        int operatorIndex,
        string valueThreshold)
    {
        IEnumerable<LootInventoryItem> result = items;

        if (typeFilterIndex > 0)
        {
            result = typeFilterIndex switch
            {
                1 => result.Where(i => i.DisplayCategories.Contains("CHAMPION", StringComparison.OrdinalIgnoreCase)),
                2 => result.Where(i => i.DisplayCategories.Contains("SKIN", StringComparison.OrdinalIgnoreCase)),
                3 => result.Where(i => i.DisplayCategories.Contains("EMOTE", StringComparison.OrdinalIgnoreCase)),
                4 => result.Where(i => i.DisplayCategories.Contains("WARD", StringComparison.OrdinalIgnoreCase)),
                5 => result.Where(i => i.DisplayCategories.Contains("ICON", StringComparison.OrdinalIgnoreCase) || i.DisplayCategories.Contains("SUMMONERICON", StringComparison.OrdinalIgnoreCase)),
                // 永恒星碑：对齐旧版口径，lootType 含 STATSTONE 即命中
                TypeFilterEternal => result.Where(i => i.IsStatstone),
                7 => result.Where(i => i.DisplayCategories.Contains("MATERIAL", StringComparison.OrdinalIgnoreCase) || i.DisplayCategories.Contains("CHEST", StringComparison.OrdinalIgnoreCase)),
                _ => result,
            };
        }

        if (ownedFilterIndex == 1)
        {
            result = result.Where(i => i.IsOwned);
        }
        else if (ownedFilterIndex == 2)
        {
            result = result.Where(i => !i.IsOwned);
        }

        if (int.TryParse(valueThreshold, out int threshold))
        {
            result = result.Where(i =>
            {
                int val = valueTypeIndex == 1 ? i.Value : i.DisenchantValue;
                return operatorIndex switch
                {
                    0 => val <= threshold,
                    1 => val >= threshold,
                    2 => val == threshold,
                    _ => true,
                };
            });
        }

        // 默认按价值降序：排序基准跟上方「价值基准」联动（0=分解收益，1=商城售价），
        // 卡片上展示的正是分解收益，最值钱的碎片排在最前；同值保持客户端原顺序（OrderBy 稳定）。
        return result
            .OrderByDescending(i => valueTypeIndex == 1 ? i.Value : i.DisenchantValue)
            .ToList();
    }

    /// <summary>批量操作是否排除该物品（材料/宝箱/法球/货币，与旧版 canUpgrade / canReroll 的排除口径一致）。</summary>
    private static bool IsBulkExcluded(LootInventoryItem item)
    {
        string category = item.DisplayCategories.ToUpperInvariant();
        return category.Contains("MATERIAL", StringComparison.Ordinal)
            || category.Contains("CHEST", StringComparison.Ordinal)
            || category.Contains("ORB", StringComparison.Ordinal)
            || category.Contains("CURRENCY", StringComparison.Ordinal);
    }

    /// <summary>
    /// 是否存在可重随的选中项（旧版 <c>canReroll</c> 同口径）：
    /// 至少一个选中项既不是永恒星碑、也不是材料/宝箱类。
    /// </summary>
    public static bool CanReroll(IReadOnlyList<LootInventoryItem> inventory, IReadOnlySet<string> selectedLootIds)
    {
        foreach (var item in inventory)
        {
            if (selectedLootIds.Contains(item.LootId) && !item.IsStatstone && !IsBulkExcluded(item))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 重铸计划：按碎片类别（<c>displayCategories</c>）分组，每类凑 3 的倍数后摊平成 lootId 列表。
    /// 客户端的重随配方槽位放的是「同类道具池」，同类不同碎片可以混成一组；
    /// 按 lootId 分组会要求同一件碎片有 3 个，皮肤碎片几乎永远凑不齐。
    /// 返回送审的 lootId 列表与「组数 / 消耗总数 / 保留未配对数」。
    /// </summary>
    public static (IReadOnlyList<string> LootIds, int Groups, int Consumed, int Remaining) PlanReroll(
        IReadOnlyList<LootInventoryItem> inventory,
        IReadOnlySet<string> selectedLootIds)
    {
        var lootIds = new List<string>();
        int remaining = 0;
        foreach (var group in inventory
            .Where(i => selectedLootIds.Contains(i.LootId) && !i.IsStatstone && !IsBulkExcluded(i))
            .GroupBy(i => i.DisplayCategories, StringComparer.OrdinalIgnoreCase))
        {
            var flat = new List<string>();
            foreach (var item in group)
            {
                for (int i = 0; i < item.Count; i++)
                {
                    flat.Add(item.LootId);
                }
            }

            int usable = flat.Count / 3 * 3;
            lootIds.AddRange(flat.Take(usable));
            remaining += flat.Count % 3;
        }

        return (lootIds, lootIds.Count / 3, lootIds.Count, remaining);
    }

    /// <summary>
    /// 单件数量选择弹窗（裁决：对齐旧版 openLootModal）——
    /// 预览 + 名称 + 拥有数；needKey 时显示钥匙行；数量范围按物品类型限定，
    /// 最大值 ≤ 0 显示不足提示；确认按钮文案「开始合成 (N) / 开始开启 (N)」。
    /// </summary>
    public static Element RenderOpenQuantityDialog(
        OpenableLootItem item,
        int quantity,
        YuumiPalette palette,
        Action<int>? onQuantityChanged,
        Action onConfirm,
        Action onCancel)
    {
        bool isFragment = item.IsKeyFragment;
        int maxQuantity = MaxOpenQuantity(item);

        string keyName = item.KeyLootId == "MATERIAL_key_premium" ? T("career.lootMasterworkKey", "杰作钥匙") : T("career.lootHextechKey", "海克斯科技钥匙");
        string title = isFragment ? T("career.lootForgeTitle", "批量合成 - {name}").Replace("{name}", item.Name) : T("career.lootOpenTitle", "批量开启 - {name}").Replace("{name}", item.Name);
        string confirmText = isFragment
            ? T("career.lootStartForge", "开始合成 ({count})").Replace("{count}", quantity.ToString(CultureInfo.InvariantCulture))
            : T("career.lootStartOpen", "开始开启 ({count})").Replace("{count}", quantity.ToString(CultureInfo.InvariantCulture));
        string insufficientHint = maxQuantity <= 0
            ? isFragment
                ? T("career.lootInsufficientFragments", "钥匙碎片不足 3 个，无法合成")
                : item.NeedKey
                    ? T("career.lootInsufficientKeys", "钥匙不足，无法开启")
                    : string.Empty
            : string.Empty;
        var bodyChildren = new List<Element>
        {
            HStack(12,
                // 预览图：tilePath 走 LcuImage（ADR-01）；缺失时 Icon 给占位块
                Search.SearchVisuals.Icon(item.TilePath, 50, 8).VAlign(VerticalAlignment.Center),
                VStack(4,
                    BodyStrong(item.Name),
                    Caption(T("career.lootOwned", "拥有: x{count}").Replace("{count}", item.Count.ToString(CultureInfo.InvariantCulture)))
                        .Foreground(Theme.SecondaryText))
                    .VAlign(VerticalAlignment.Center)),
        };

        if (item.NeedKey && item.KeyLootId is not null)
        {
            bodyChildren.Add(HStack(8,
                Caption(T("career.lootNeedsKey", "需要钥匙")).Foreground(Theme.SecondaryText),
                Caption(T("career.lootKeyCount", "{name} x{count}（拥有：{owned}）").Replace("{name}", keyName).Replace("{count}", quantity.ToString(CultureInfo.InvariantCulture)).Replace("{owned}", item.KeyCount.ToString(CultureInfo.InvariantCulture)))
                    .Foreground(Theme.SecondaryText)));
        }

        bodyChildren.Add(HStack(8,
            Caption(isFragment ? T("career.lootForgeQuantity", "合成次数") : T("career.lootOpenQuantity", "开启数量")).Foreground(Theme.SecondaryText),
            NumberBox(quantity, v =>
            {
                if (double.IsNaN(v))
                {
                    return;
                }

                // NumberBox 不暴露范围属性，范围在回调里 Math.Clamp（既有坑表约定）
                int next = (int)Math.Clamp(v, 1, Math.Max(maxQuantity, 1));
                if (next == quantity)
                {
                    return;
                }

                onQuantityChanged?.Invoke(next);
            }).Width(120).AutomationName(isFragment ? T("career.lootForgeQuantity", "合成次数") : T("career.lootOpenQuantity", "开启数量"))));

        if (maxQuantity <= 0)
        {
            bodyChildren.Add(Caption(insufficientHint)
                .Foreground(Theme.SystemCritical));
        }

        return ConfirmationDialog.Render(title, VStack(12, bodyChildren.ToArray()), confirmText,
            T("career.lootCancel", "取消"), true, onConfirm, onCancel, palette, maxQuantity > 0);
    }

    /// <summary>单件可开启的最大数量：钥匙碎片 = ⌊count/3⌋，needKey = min(count, 钥匙数)，其余 = count。</summary>
    public static int MaxOpenQuantity(OpenableLootItem item) =>
        item.IsKeyFragment
            ? item.Count / 3
            : item.NeedKey
                ? Math.Min(item.Count, item.KeyCount)
                : item.Count;

    /// <summary>批量操作确认弹窗：标题 + 说明 + 明细行（Label : Value）+ 取消 / 确定执行。</summary>
    public static Element RenderConfirmDialog(
        LootConfirmDialog dialog,
        YuumiPalette palette,
        Action onCancel)
    {
        var bodyChildren = new List<Element>
        {
            Body(dialog.Message).TextWrapping(),
        };

        foreach (var (label, value) in dialog.Details)
        {
            bodyChildren.Add(HStack(8,
                Caption(label).Foreground(Theme.SecondaryText),
                Caption(value).HAlign(HorizontalAlignment.Right))
                .HAlign(HorizontalAlignment.Stretch));
        }

        return ConfirmationDialog.Render(dialog.Title, VStack(12, bodyChildren.ToArray()),
            T("career.lootConfirm", "确定执行"), T("career.lootCancel", "取消"),
            true, dialog.OnConfirm, onCancel, palette);
    }

    private static string T(string key, string fallback) => Composition.AppHost.CurrentI18n?.T(key, fallback) ?? fallback;

    /// <summary>分隔线。</summary>
    private static Element Divider() =>
        Border(Empty()).Height(1).Background(Theme.DividerStroke).HAlign(HorizontalAlignment.Stretch);

}
