using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.UI.Reactor;
using Xunit;
using YuumiX.App.Controls;
using YuumiX.App.Pages.Tools;
using YuumiX.App.Theming;
using YuumiX.Core.Persistence;
using static Microsoft.UI.Reactor.Factories;

namespace YuumiX.App.Tests;

public sealed class ToolsVisualsTests
{
    private static readonly YuumiPalette Palette = new()
    {
        WinCard = "", LoseCard = "", RemakeCard = "", LightDeath = "", DarkDeath = "",
        ThemeMode = "Light", MicaEnabled = false,
    };

    private static ToolsUi CreateUi(bool isLcuConnected) => new(
        Config: new AppConfig(),
        Palette: Palette,
        Toast: null!,
        Tools: null!,
        FriendCleaner: null!,
        Connection: null!,
        Logger: NullLogger.Instance,
        IsLcuConnected: isLcuConnected,
        ExpandedKeys: new HashSet<string>(),
        SetExpanded: static (_, _) => { },
        Commit: static _ => { },
        I18n: null!);

    [Fact]
    public void ActionCard_Offline_DisablesSettingsCard()
    {
        var ui = CreateUi(isLcuConnected: false);
        var child = ToggleSwitch(false, static _ => { }).AutomationName("自动重连");

        var card = Assert.IsType<SettingsCardElement>(
            ToolsVisuals.ActionCard(ui, "自动重连", "描述", child));

        Assert.NotNull(card.Modifiers);
        Assert.False(card.Modifiers.IsEnabled);
    }

    [Fact]
    public void ActionCard_Online_EnablesSettingsCard_AndPreservesChildDisabledState()
    {
        var ui = CreateUi(isLcuConnected: true);
        var child = ElementExtensions.IsEnabled(Button("重启客户端", static () => { }), false);

        var card = Assert.IsType<SettingsCardElement>(
            ToolsVisuals.ActionCard(ui, "快速重启客户端", "描述", child));

        Assert.NotNull(card.Modifiers);
        Assert.True(card.Modifiers.IsEnabled);
        Assert.Same(child, card.Content);
        Assert.NotNull(child.Modifiers);
        Assert.False(child.Modifiers.IsEnabled);
    }

    [Theory]
    [InlineData(SettingsStatus.Enabled, false, SettingsStatus.Disabled)]
    [InlineData(SettingsStatus.Custom, false, SettingsStatus.Disabled)]
    [InlineData(SettingsStatus.Disabled, false, SettingsStatus.Disabled)]
    [InlineData(SettingsStatus.Enabled, true, SettingsStatus.Enabled)]
    [InlineData(SettingsStatus.Custom, true, SettingsStatus.Custom)]
    [InlineData(SettingsStatus.Disabled, true, SettingsStatus.Disabled)]
    public void ResolveCardStatus_OfflineAlwaysReturnsDisabled_OnlinePreservesStatus(
        SettingsStatus input,
        bool isLcuConnected,
        SettingsStatus expected)
    {
        Assert.Equal(expected, ToolsVisuals.ResolveCardStatus(input, isLcuConnected));
    }
}
