using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using YuumiX.App.Composition;
using YuumiX.App.Controls;
using YuumiX.App.Theming;
using YuumiX.App.Windowing;
using YuumiX.Core.Common;
using YuumiX.Core.Persistence;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Pages.Settings.Sections;

/// <summary>
/// <summary>
/// 设置页「外观与个性化」分组：Mica 背景 / 主题模式 / 界面缩放 / 语言设置 / 战绩卡片配色 / 死亡数字配色。
/// 颜色改动统一出口：先落内存与主题状态（界面即时生效），再由页面的防抖回调落盘。
/// </summary>
internal static class AppearanceSection
{
    private static readonly string[] ThemeModeLabels = ["浅色", "深色", "跟随系统"];
    private static readonly string[] ThemeModeValues = ["Light", "Dark", "Auto"];

    private static readonly string[] DpiScaleLabels = ["跟随系统", "100%", "125%", "150%"];
    private static readonly string[] DpiScaleValues = ["Auto", "100", "125", "150"];

    private static readonly string[] LanguageLabels = ["跟随系统", "简体中文", "繁體中文", "English"];
    private static readonly string[] LanguageValues = ["Auto", "zh_CN", "zh_TW", "en_US"];

    public static Element Render(SettingsUi ui, Action<string> requestColorCommit)
    {
        var config = ui.Config;
        var i18n = ui.Services.I18n;

        var themeModeLabels = new[]
        {
            i18n.T("settings.themeModeLight", "浅色"),
            i18n.T("settings.themeModeDark", "深色"),
            i18n.T("settings.themeModeAuto", "跟随系统"),
        };
        var dpiScaleLabels = new[]
        {
            i18n.T("settings.dpiScaleAuto", "跟随系统"),
            "100%", "125%", "150%",
        };
        var languageLabels = new[]
        {
            i18n.T("settings.langAuto", "跟随系统"),
            "简体中文", "繁體中文", "English",
        };

        var themeModeCard = SettingsCardKit.Card(
            i18n.T("settings.themeModeTitle", "主题模式"),
            i18n.T("settings.themeModeDesc", "浅色 / 深色 / 跟随系统主题自适应切换"),
            PixelComboBox.Render(themeModeLabels, SettingsVisuals.IndexOf(ThemeModeValues, config.Personalization.ThemeMode, ThemeModeValues.Length - 1), index =>
            {
                if (index < 0 || index >= ThemeModeValues.Length)
                {
                    return;
                }

                config.Personalization.ThemeMode = ThemeModeValues[index];
                ui.Theme.Apply(config.Personalization);
                ui.Commit(nameof(PersonalizationConfig.ThemeMode));
            }, automationName: "主题模式选择", width: 160),
            headerIcon: SettingsCardKit.Glyph(Icons.ColorPalette));

        var dpiScaleCard = SettingsCardKit.Card(
            i18n.T("settings.dpiScaleTitle", "界面缩放"),
            i18n.T("settings.dpiScaleDesc", "调整应用界面基础显示比例与窗口尺寸"),
            PixelComboBox.Render(dpiScaleLabels, SettingsVisuals.IndexOf(DpiScaleValues, config.Personalization.DpiScale, 0), index =>
            {
                if (index < 0 || index >= DpiScaleValues.Length)
                {
                    return;
                }

                var scaleValue = DpiScaleValues[index];
                var scaleLabel = dpiScaleLabels[index];
                config.Personalization.DpiScale = scaleValue;
                ui.Commit(nameof(PersonalizationConfig.DpiScale));
                AppHost.Scale.SetScale(scaleValue);

                var window = ui.Window ?? ReactorApp.PrimaryWindow;
                if (window is not null)
                {
                    var (width, height) = WindowMetrics.CalculateWindowSize(scaleValue);
                    WindowMetrics.ApplyScaleAndRestoreIfMaximized(window, scaleValue);
                    ui.Toast.Success($"界面缩放已设为 {scaleLabel}，窗口尺寸已调整为 {width}×{height}");
                }
                else
                {
                    ui.Toast.Success($"界面缩放已设为 {scaleLabel}");
                }
            }, automationName: "界面缩放选择", width: 160),
            headerIcon: SettingsCardKit.Glyph(Icons.Zoom));

        var languageCard = SettingsCardKit.Card(
            i18n.T("settings.langTitle", "语言设置"),
            i18n.T("settings.langDesc", "选择应用界面显示语言"),
            PixelComboBox.Render(languageLabels, SettingsVisuals.IndexOf(LanguageValues, config.Personalization.Language, 0), index =>
            {
                if (index < 0 || index >= LanguageValues.Length)
                {
                    return;
                }

                var lang = LanguageValues[index];
                config.Personalization.Language = lang;
                ui.Commit(nameof(PersonalizationConfig.Language));
                AppHost.ApplyPrimaryLanguageOverride(lang);
                ui.Services.I18n.SetLanguage(lang);
                ui.Toast.Success(i18n.T("settings.langSaved", "语言已更新并即时生效"));
            }, automationName: "语言选择", width: 160),
            headerIcon: SettingsCardKit.Glyph(Icons.Globe));

        return VStack(4,
            SettingsCardKit.Toggle(
                i18n.T("settings.micaTitle", "Mica 背景"),
                i18n.T("settings.micaDesc", "使用系统亚克力/云母材质作为窗口背景 · 即时生效"),
                config.Personalization.MicaEnabled,
                v =>
                {
                    config.Personalization.MicaEnabled = v;
                    ui.Theme.Apply(config.Personalization);
                    ui.Commit(nameof(PersonalizationConfig.MicaEnabled));
                },
                headerIcon: SettingsCardKit.Glyph(Icons.Brightness)),
            themeModeCard,
            dpiScaleCard,
            languageCard,
            // 强调色跟随系统，原「主题强调色」卡片已删除；这里只剩业务配色（战绩卡片 / 死亡数字）。
            CardColorEditor(ui, requestColorCommit),
            DeathColorEditor(ui, requestColorCommit));
    }

    /// <summary>颜色改动统一出口：先落到内存配置与主题状态（界面即时生效），再由防抖 effect 落盘。</summary>
    private static void ApplyColor(SettingsUi ui, string field, string value, Action<string> assign, Action<string> requestColorCommit)
    {
        assign(value);
        ui.Theme.Apply(ui.Config.Personalization);
        requestColorCommit(field);
    }

    private static Element CardColorEditor(SettingsUi ui, Action<string> requestColorCommit)
    {
        var i18n = ui.Services.I18n;
        var items = new ColorSwatchTabItem[]
        {
            new(
                nameof(PersonalizationConfig.WinCardColor),
                i18n.T("settings.winCard", "胜利卡片"),
                i18n.T("settings.winCardDesc", "战绩列表里胜利一方的色条与文字颜色"),
                ui.Config.Personalization.WinCardColor,
                YuumiTheme.WinCard,
                WithAlpha: true,
                c => ColorHex.ToArgb(c.A, c.R, c.G, c.B),
                v => ApplyColor(ui, nameof(PersonalizationConfig.WinCardColor), v, x => ui.Config.Personalization.WinCardColor = x, requestColorCommit)),
            new(
                nameof(PersonalizationConfig.LoseCardColor),
                i18n.T("settings.loseCard", "失败卡片"),
                i18n.T("settings.loseCardDesc", "战绩列表里失败一方的色条与文字颜色"),
                ui.Config.Personalization.LoseCardColor,
                YuumiTheme.LoseCard,
                WithAlpha: true,
                c => ColorHex.ToArgb(c.A, c.R, c.G, c.B),
                v => ApplyColor(ui, nameof(PersonalizationConfig.LoseCardColor), v, x => ui.Config.Personalization.LoseCardColor = x, requestColorCommit)),
            new(
                nameof(PersonalizationConfig.RemakeCardColor),
                i18n.T("settings.remakeCard", "重开卡片"),
                i18n.T("settings.remakeCardDesc", "战绩列表里重赛一方的色条与文字颜色"),
                ui.Config.Personalization.RemakeCardColor,
                YuumiTheme.RemakeCard,
                WithAlpha: true,
                c => ColorHex.ToArgb(c.A, c.R, c.G, c.B),
                v => ApplyColor(ui, nameof(PersonalizationConfig.RemakeCardColor), v, x => ui.Config.Personalization.RemakeCardColor = x, requestColorCommit)),
        };

        return SettingsCardKit.Expander(
            i18n.T("settings.cardColorTitle", "战绩卡片配色"),
            i18n.T("settings.cardColorDesc", "胜利、失败与重开卡片的底色与透明度"),
            SettingsStatus.Custom,
            headerControl: null,
            innerContent: Component<ColorPickerTabGroup, ColorPickerTabGroupProps>(new ColorPickerTabGroupProps(
                items,
                i18n.T("settings.resetColors", "恢复默认"),
                () =>
                {
                    ui.Config.Personalization.WinCardColor = YuumiTheme.WinCard;
                    ui.Config.Personalization.LoseCardColor = YuumiTheme.LoseCard;
                    ui.Config.Personalization.RemakeCardColor = YuumiTheme.RemakeCard;
                    ui.Theme.Apply(ui.Config.Personalization);
                    requestColorCommit(nameof(PersonalizationConfig.WinCardColor));
                })),
            headerIcon: SettingsCardKit.Glyph(Icons.ColorPalette),
            statusText: i18n.T("settings.cardColorStatusSet", "自定义配色"));
    }

    private static Element DeathColorEditor(SettingsUi ui, Action<string> requestColorCommit)
    {
        var i18n = ui.Services.I18n;
        var items = new ColorSwatchTabItem[]
        {
            new(
                nameof(PersonalizationConfig.LightDeathsNumberColor),
                i18n.T("settings.lightMode", "浅色主题"),
                i18n.T("settings.lightDeathDesc", "浅色主题下每局死亡数的颜色"),
                ui.Config.Personalization.LightDeathsNumberColor,
                YuumiTheme.LightDeath,
                WithAlpha: false,
                c => ColorHex.ToArgb(0xFF, c.R, c.G, c.B),
                v => ApplyColor(ui, nameof(PersonalizationConfig.LightDeathsNumberColor), v, x => ui.Config.Personalization.LightDeathsNumberColor = x, requestColorCommit)),
            new(
                nameof(PersonalizationConfig.DarkDeathsNumberColor),
                i18n.T("settings.darkMode", "深色主题"),
                i18n.T("settings.darkDeathDesc", "深色主题下每局死亡数的颜色"),
                ui.Config.Personalization.DarkDeathsNumberColor,
                YuumiTheme.DarkDeath,
                WithAlpha: false,
                c => ColorHex.ToArgb(0xFF, c.R, c.G, c.B),
                v => ApplyColor(ui, nameof(PersonalizationConfig.DarkDeathsNumberColor), v, x => ui.Config.Personalization.DarkDeathsNumberColor = x, requestColorCommit)),
        };

        return SettingsCardKit.Expander(
            i18n.T("settings.deathColorTitle", "死亡数字配色"),
            i18n.T("settings.deathColorDesc", "战绩列表与详情中死亡数字的颜色"),
            SettingsStatus.Custom,
            headerControl: null,
            innerContent: Component<ColorPickerTabGroup, ColorPickerTabGroupProps>(new ColorPickerTabGroupProps(
                items,
                i18n.T("settings.resetColors", "恢复默认"),
                () =>
                {
                    ui.Config.Personalization.LightDeathsNumberColor = YuumiTheme.LightDeath;
                    ui.Config.Personalization.DarkDeathsNumberColor = YuumiTheme.DarkDeath;
                    ui.Theme.Apply(ui.Config.Personalization);
                    requestColorCommit(nameof(PersonalizationConfig.LightDeathsNumberColor));
                })),
            headerIcon: SettingsCardKit.Glyph(Icons.ColorPalette),
            statusText: i18n.T("settings.deathColorStatusSet", "自定义配色"));
    }
}

/// <summary>单取色器切换选项卡的数据项。</summary>
public sealed record ColorSwatchTabItem(
    string Field,
    string Label,
    string Description,
    string Current,
    string ResetValue,
    bool WithAlpha,
    Func<Windows.UI.Color, string> ToStorage,
    Action<string> OnChanged);

/// <summary><see cref="ColorPickerTabGroup"/> 组件属性。</summary>
public sealed record ColorPickerTabGroupProps(
    IReadOnlyList<ColorSwatchTabItem> Items,
    string ResetLabel,
    Action OnReset);

/// <summary>
/// 配色编辑选项卡组：顶部色块按钮切换当前项，下方仅挂载单个 <c>ColorPicker</c>，
/// 避免在收窄后的 880px 列宽下横向并排多个取色器导致裁切或高度过高。
/// </summary>
public sealed class ColorPickerTabGroup : Component<ColorPickerTabGroupProps>
{
    public override Element Render()
    {
        var (selectedIndex, setSelectedIndex) = UseState(0);
        var items = Props.Items;
        if (items.Count == 0)
        {
            return Empty();
        }

        var safeIndex = Math.Clamp(selectedIndex, 0, items.Count - 1);
        var active = items[safeIndex];
        var normalized = ColorHex.NormalizeArgb(active.Current, active.ResetValue);
        ColorHex.TryParseArgb(active.Current, out var a, out var r, out var g, out var b);

        var tabButtons = new Element[items.Count];
        for (var i = 0; i < items.Count; i++)
        {
            var idx = i;
            var item = items[i];
            var isSelected = i == safeIndex;
            var itemNormalized = ColorHex.NormalizeArgb(item.Current, item.ResetValue);

            var button = Button(
                HStack(8,
                    Border(Empty())
                        .Width(20)
                        .Height(16)
                        .CornerRadius(YuumiTheme.ControlRadius)
                        .Background(itemNormalized)
                        .WithBorder(Theme.CardStroke, 1)
                        .VAlign(VerticalAlignment.Center),
                    Body(item.Label).VAlign(VerticalAlignment.Center)),
                () => setSelectedIndex(idx))
                .CornerRadius(YuumiTheme.ControlRadius)
                .Padding(new Thickness(12, 8, 12, 8))
                .AutomationName(item.Label);

            tabButtons[i] = isSelected
                ? button.Background(Theme.SubtleFill).WithBorder(Theme.Accent, 1)
                : button;
        }

        var picker = ColorPicker(
            Windows.UI.Color.FromArgb(a, r, g, b),
            color =>
            {
                var next = active.ToStorage(color);
                if (ColorHex.NormalizeArgb(next, active.ResetValue) == normalized)
                {
                    return;
                }

                active.OnChanged(next);
            });

        if (active.WithAlpha)
        {
            picker = picker.AlphaEnabled(true);
        }

        return VStack(16,
            (Grid(
                [GridSize.Star(), GridSize.Auto],
                [GridSize.Auto],
                [
                    HStack(8, tabButtons).VAlign(VerticalAlignment.Center).Grid(0, 0),
                    Button(Props.ResetLabel, Props.OnReset)
                        .VAlign(VerticalAlignment.Center)
                        .AutomationName(Props.ResetLabel)
                        .Grid(0, 1),
                ]) with
            { ColumnSpacing = 16 }),
            VStack(8,
                Grid(
                    [GridSize.Auto, GridSize.Star(), GridSize.Auto],
                    [GridSize.Auto],
                    [
                        SettingsVisuals.ColorSwatch(normalized).Grid(0, 0),
                        BodyStrong(active.Label).VAlign(VerticalAlignment.Center).Margin(left: 8).Grid(0, 1),
                        Caption(normalized).Foreground(Theme.SecondaryText).VAlign(VerticalAlignment.Center).Grid(0, 2),
                    ]),
                Caption(active.Description).Foreground(Theme.SecondaryText).TextWrapping(),
                picker.MaxWidth(320).HAlign(HorizontalAlignment.Left).AutomationName(active.Label).WithKey(active.Field)));
    }
}
