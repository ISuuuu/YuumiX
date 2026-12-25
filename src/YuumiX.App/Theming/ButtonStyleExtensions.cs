using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;

namespace YuumiX.App.Theming;

/// <summary>
/// 按钮样式扩展方法（对齐 Fluent 3.0 按钮体系）。
/// </summary>
public static class ButtonStyleExtensions
{
    /// <summary>
    /// 次要/幽灵按钮（Subtle 样式）：透明背景，悬浮时微亮，用于次要操作、刷新、取消或卡片内辅助动作。
    /// </summary>
    public static ButtonElement GhostButton(this ButtonElement button) =>
        button.Resources(static resources => resources
            .Set("ButtonBackground", Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBackgroundPointerOver", Theme.Ref("SubtleFillColorSecondaryBrush"))
            .Set("ButtonBackgroundPressed", Theme.Ref("SubtleFillColorTertiaryBrush"))
            .Set("ButtonBorderBrush", Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrushPointerOver", Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrushPressed", Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrushDisabled", Theme.Ref("SubtleFillColorTransparentBrush")));

    /// <summary>
    /// 警示语义幽灵按钮（删除、清空等）：在单次 Resources 覆写中合并透明背景/边框与警示前景色，
    /// 避免在 <see cref="GhostButton"/> 后二次调用 Resources 覆盖透明边框资源导致退化为灰框按钮。
    /// </summary>
    public static ButtonElement GhostCriticalButton(this ButtonElement button) =>
        button
            .Foreground(Theme.SystemCritical)
            .Resources(static resources => resources
                .Set("ButtonBackground", Theme.Ref("SubtleFillColorTransparentBrush"))
                .Set("ButtonBackgroundPointerOver", Theme.Ref("SubtleFillColorSecondaryBrush"))
                .Set("ButtonBackgroundPressed", Theme.Ref("SubtleFillColorTertiaryBrush"))
                .Set("ButtonBorderBrush", Theme.Ref("SubtleFillColorTransparentBrush"))
                .Set("ButtonBorderBrushPointerOver", Theme.Ref("SubtleFillColorTransparentBrush"))
                .Set("ButtonBorderBrushPressed", Theme.Ref("SubtleFillColorTransparentBrush"))
                .Set("ButtonBorderBrushDisabled", Theme.Ref("SubtleFillColorTransparentBrush"))
                .Set("ButtonForegroundPointerOver", Theme.SystemCritical)
                .Set("ButtonForegroundPressed", Theme.SystemCritical));

    /// <summary>
    /// 双态切换按钮（Tab、筛选按钮等「选中态由 isSelected 驱动」的场景）的指针态资源：
    /// 选中时走强调色体系（AccentButton*），未选中时保持系统默认按钮的指针态。
    /// 必须用资源覆写而非本地 Background/Foreground 提供悬停反馈——
    /// WinUI 按钮的 PointerOver 视觉状态直接改写模板根 Border 的背景，本地值在悬停期间不生效。
    /// </summary>
    public static ButtonElement TogglePointerOverStates(this ButtonElement button, bool isSelected) =>
        button.Resources(resources => resources
            .Set("ButtonBackgroundPointerOver", Theme.Ref(isSelected ? "AccentButtonBackgroundPointerOver" : "ButtonBackgroundPointerOver"))
            .Set("ButtonBackgroundPressed", Theme.Ref(isSelected ? "AccentButtonBackgroundPressed" : "ButtonBackgroundPressed"))
            .Set("ButtonForegroundPointerOver", Theme.Ref(isSelected ? "AccentButtonForegroundPointerOver" : "ButtonForegroundPointerOver"))
            .Set("ButtonForegroundPressed", Theme.Ref(isSelected ? "AccentButtonForegroundPressed" : "ButtonForegroundPressed")));

    /// <summary>
    /// 卡片表面按钮：通过资源覆写完整定义 Normal / PointerOver / Pressed / Disabled 四态，
    /// 避免在 Button 上直接设本地 Background 覆盖悬停与按下反馈。
    /// </summary>
    public static ButtonElement CardSurfaceButton(this ButtonElement button) =>
        button.Resources(static resources => resources
            .Set("ButtonBackground", Theme.CardBackground)
            .Set("ButtonBackgroundPointerOver", Theme.SubtleFill)
            .Set("ButtonBackgroundPressed", Theme.Ref("SubtleFillColorTertiaryBrush"))
            .Set("ButtonBackgroundDisabled", Theme.Ref("ButtonBackgroundDisabled"))
            .Set("ButtonBorderBrush", Theme.CardStroke)
            .Set("ButtonBorderBrushPointerOver", Theme.ControlStroke)
            .Set("ButtonBorderBrushPressed", Theme.ControlStroke)
            .Set("ButtonBorderBrushDisabled", Theme.Ref("ButtonBorderBrushDisabled")));

    /// <summary>
    /// 可选中页签按钮：覆盖四态背景与边框资源，保证选中/未选中态悬停与禁用反馈均走原生主题令牌。
    /// </summary>
    public static ButtonElement SelectableTabButton(this ButtonElement button, bool isSelected, bool showBorderWhenSelected = true) =>
        button.Resources(resources => resources
            .Set("ButtonBackground", isSelected ? Theme.SubtleFill : Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBackgroundPointerOver", Theme.SubtleFill)
            .Set("ButtonBackgroundPressed", Theme.Ref("SubtleFillColorTertiaryBrush"))
            .Set("ButtonBackgroundDisabled", Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrush", isSelected && showBorderWhenSelected ? Theme.CardStroke : Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrushPointerOver", isSelected && showBorderWhenSelected ? Theme.ControlStroke : Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrushPressed", isSelected && showBorderWhenSelected ? Theme.ControlStroke : Theme.Ref("SubtleFillColorTransparentBrush"))
            .Set("ButtonBorderBrushDisabled", Theme.Ref("SubtleFillColorTransparentBrush")));

    /// <summary>
    /// 可选中卡片/筛选块按钮：支持选中强调色描边与未选中底色风格切换。
    /// </summary>
    public static ButtonElement SelectableCardButton(this ButtonElement button, bool isSelected, bool accentBorder = true, bool subtleWhenUnselected = true) =>
        button.Resources(resources => resources
            .Set("ButtonBackground", isSelected ? Theme.CardBackground : (subtleWhenUnselected ? Theme.SubtleFill : Theme.Ref("SubtleFillColorTransparentBrush")))
            .Set("ButtonBackgroundPointerOver", isSelected ? Theme.CardBackground : Theme.SubtleFill)
            .Set("ButtonBackgroundPressed", Theme.Ref("SubtleFillColorTertiaryBrush"))
            .Set("ButtonBackgroundDisabled", Theme.Ref("ButtonBackgroundDisabled"))
            .Set("ButtonBorderBrush", isSelected ? (accentBorder ? Theme.Accent : Theme.CardStroke) : (subtleWhenUnselected ? Theme.CardStroke : Theme.Ref("SubtleFillColorTransparentBrush")))
            .Set("ButtonBorderBrushPointerOver", isSelected ? (accentBorder ? Theme.Accent : Theme.ControlStroke) : Theme.ControlStroke)
            .Set("ButtonBorderBrushPressed", isSelected ? (accentBorder ? Theme.Accent : Theme.ControlStroke) : Theme.ControlStroke)
            .Set("ButtonBorderBrushDisabled", Theme.Ref("ButtonBorderBrushDisabled")));

    /// <summary>
    /// 着色语义表面按钮（如红蓝阵营胶囊按钮）：将业务底色/描边与悬停/按下态统一收进 Resources。
    /// </summary>
    public static ButtonElement TintedSurfaceButton(this ButtonElement button, string background, string border, string hoverBackground, string pressedBackground) =>
        button.Resources(resources => resources
            .Set("ButtonBackground", background)
            .Set("ButtonBackgroundPointerOver", hoverBackground)
            .Set("ButtonBackgroundPressed", pressedBackground)
            .Set("ButtonBackgroundDisabled", Theme.Ref("ButtonBackgroundDisabled"))
            .Set("ButtonBorderBrush", border)
            .Set("ButtonBorderBrushPointerOver", border)
            .Set("ButtonBorderBrushPressed", border)
            .Set("ButtonBorderBrushDisabled", Theme.Ref("ButtonBorderBrushDisabled")));
}
