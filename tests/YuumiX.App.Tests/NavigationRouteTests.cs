using Microsoft.UI.Reactor.Navigation;
using Xunit;
using YuumiX.App.Navigation;
using YuumiX.App.Shell;

namespace YuumiX.App.Tests;

public sealed class NavigationRouteTests
{
    [Fact]
    public void KeyFor_ParameterizedCareerRoute_ReturnsCareerKey()
    {
        var route = new AppRoute.CareerRoute("test-puuid-1234");
        Assert.Equal("Career", RouteCatalog.KeyFor(route));
    }

    [Fact]
    public void KeyFor_ParameterizedSearchRoute_ReturnsSearchKey()
    {
        var route = new AppRoute.SearchRoute("Test#TAG", "puuid-1234", 123456789L);
        Assert.Equal("Search", RouteCatalog.KeyFor(route));
    }

    [Fact]
    public void RouteGuard_SameModuleParameterizedRoute_DoesNotTriggerDefaultRouteOverride()
    {
        // 模拟：当前已导航到他人生涯
        AppRoute currentRoute = new AppRoute.CareerRoute("other-player-puuid");
        string selectedTag = "Career";

        // 验证：tag 属于同一模块时，守卫条件为 false，不会触发无参 CareerRoute 覆盖
        bool shouldNavigate = RouteCatalog.KeyFor(currentRoute) != selectedTag;
        Assert.False(shouldNavigate);
    }

    [Fact]
    public void RouteGuard_DifferentModule_TriggersNavigation()
    {
        // 模拟：当前在战绩查询，用户点击了侧边栏的"生涯"
        AppRoute currentRoute = new AppRoute.SearchRoute();
        string selectedTag = "Career";

        bool shouldNavigate = RouteCatalog.KeyFor(currentRoute) != selectedTag;
        Assert.True(shouldNavigate);

        var targetRoute = RouteCatalog.Resolve(selectedTag);
        Assert.IsType<AppRoute.CareerRoute>(targetRoute);
    }

    [Theory]
    [InlineData("Home")]
    [InlineData("Career")]
    [InlineData("Search")]
    [InlineData("GameInfo")]
    [InlineData("Settings")]
    [InlineData("Tools")]
    [InlineData("SavedPlayers")]
    [InlineData("Notice")]
    public void ResolvePageTransition_Connected_ReturnsEntrance(string key)
    {
        var route = RouteCatalog.Resolve(key)!;
        var transition = ShellNavigation.ResolvePageTransition(
            route,
            isClientConnected: true,
            reducedMotion: false,
            highContrast: false);

        Assert.Equal(NavigationTransition.Entrance(), transition);
    }

    [Theory]
    [InlineData("Home")]
    [InlineData("Career")]
    [InlineData("Search")]
    [InlineData("GameInfo")]
    public void ResolvePageTransition_DisconnectedOfflineRoutes_ReturnsNone(string key)
    {
        var route = RouteCatalog.Resolve(key)!;
        var transition = ShellNavigation.ResolvePageTransition(
            route,
            isClientConnected: false,
            reducedMotion: false,
            highContrast: false);

        Assert.Equal(NavigationTransition.None, transition);
    }

    [Theory]
    [InlineData("Settings")]
    [InlineData("Tools")]
    [InlineData("SavedPlayers")]
    [InlineData("Notice")]
    public void ResolvePageTransition_DisconnectedRealPages_ReturnsEntrance(string key)
    {
        var route = RouteCatalog.Resolve(key)!;
        var transition = ShellNavigation.ResolvePageTransition(
            route,
            isClientConnected: false,
            reducedMotion: false,
            highContrast: false);

        Assert.Equal(NavigationTransition.Entrance(), transition);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void ResolvePageTransition_ReducedMotionOrHighContrast_ReturnsNone(
        bool reducedMotion,
        bool highContrast,
        bool isClientConnected)
    {
        var transition = ShellNavigation.ResolvePageTransition(
            new AppRoute.SettingsRoute(),
            isClientConnected,
            reducedMotion,
            highContrast);

        Assert.Equal(NavigationTransition.None, transition);
    }
}
