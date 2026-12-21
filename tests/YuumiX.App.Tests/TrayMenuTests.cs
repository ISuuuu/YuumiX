using Xunit;
using YuumiX.App.Navigation;
using YuumiX.App.Shell;
using YuumiX.Core.Localization;

namespace YuumiX.App.Tests;

public sealed class TrayMenuTests
{
    [Fact]
    public void BuildTrayMenuItems_Default_ContainsExpectedOrderAndSeparators()
    {
        var i18n = new I18nService(SupportedLanguages.ZhCn);
        var items = ShellNavigationItems(i18n, hideSavedPlayers: false);

        Assert.Equal(
            [
                (int)TrayMenuAction.Home,
                0,
                (int)TrayMenuAction.Career,
                (int)TrayMenuAction.Search,
                (int)TrayMenuAction.GameInfo,
                (int)TrayMenuAction.SavedPlayers,
                (int)TrayMenuAction.Tools,
                0,
                (int)TrayMenuAction.Settings,
                0,
                (int)TrayMenuAction.Exit,
            ],
            items.Select(i => i.IsSeparator ? 0 : i.CommandId).ToArray());

        Assert.Equal("打开主页", items[0].Label);
        Assert.Equal("对局信息", items[4].Label);
        Assert.Equal("退出", items[^1].Label);
    }

    [Fact]
    public void BuildTrayMenuItems_HideSavedPlayers_OmitsSavedPlayers()
    {
        var i18n = new I18nService(SupportedLanguages.ZhCn);
        var items = ShellNavigationItems(i18n, hideSavedPlayers: true);

        Assert.DoesNotContain(items, i => !i.IsSeparator && i.CommandId == (int)TrayMenuAction.SavedPlayers);
    }

    [Fact]
    public void BuildTrayMenuItems_English_HasNoChineseCharacters()
    {
        var i18n = new I18nService(SupportedLanguages.EnUs);
        var items = ShellNavigationItems(i18n, hideSavedPlayers: false);

        foreach (var item in items.Where(i => !i.IsSeparator))
        {
            Assert.True(item.CommandId > 0);
            Assert.False(string.IsNullOrWhiteSpace(item.Label));
            Assert.DoesNotMatch(@"[\u4e00-\u9fa5]", item.Label);
        }

        Assert.Equal("Open Home", items[0].Label);
        Assert.Equal("Exit", items[^1].Label);
    }

    [Fact]
    public void BuildTrayMenuItems_NonSeparatorCommandIds_AreUniqueAndPositive()
    {
        var i18n = new I18nService(SupportedLanguages.ZhTw);
        var commandIds = ShellNavigationItems(i18n, hideSavedPlayers: false)
            .Where(i => !i.IsSeparator)
            .Select(i => i.CommandId)
            .ToArray();

        Assert.All(commandIds, id => Assert.True(id > 0));
        Assert.Equal(commandIds.Length, commandIds.Distinct().Count());
    }

    [Fact]
    public void ResolveTrayRoute_PageActions_ReturnExpectedRoute()
    {
        (TrayMenuAction Action, Type ExpectedType)[] cases =
        [
            (TrayMenuAction.Home, typeof(AppRoute.HomeRoute)),
            (TrayMenuAction.Career, typeof(AppRoute.CareerRoute)),
            (TrayMenuAction.Search, typeof(AppRoute.SearchRoute)),
            (TrayMenuAction.GameInfo, typeof(AppRoute.GameInfoRoute)),
            (TrayMenuAction.SavedPlayers, typeof(AppRoute.SavedPlayersRoute)),
            (TrayMenuAction.Tools, typeof(AppRoute.ToolsRoute)),
            (TrayMenuAction.Settings, typeof(AppRoute.SettingsRoute)),
        ];

        foreach (var (action, expectedType) in cases)
        {
            var route = ShellWindowLifecycle.ResolveTrayRoute(action);
            Assert.NotNull(route);
            Assert.IsType(expectedType, route);
        }
    }

    [Fact]
    public void ResolveTrayRoute_NonPageActions_ReturnNull()
    {
        Assert.Null(ShellWindowLifecycle.ResolveTrayRoute(TrayMenuAction.None));
        Assert.Null(ShellWindowLifecycle.ResolveTrayRoute(TrayMenuAction.Exit));
    }

    private static YuumiX.App.Windowing.TrayMenuItem[] ShellNavigationItems(I18nService i18n, bool hideSavedPlayers) =>
        ShellWindowLifecycle.BuildTrayMenuItems(i18n, hideSavedPlayers);
}
