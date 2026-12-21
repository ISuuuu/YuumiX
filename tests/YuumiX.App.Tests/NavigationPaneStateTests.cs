using Microsoft.UI.Xaml.Controls;
using Xunit;
using YuumiX.App.Shell;

namespace YuumiX.App.Tests;

public sealed class NavigationPaneStateTests
{
    [Fact]
    public void EvaluateInitialLoad_ExpandedPreferredOpenAndAlreadyOpen_DoesNotDefer()
    {
        var state = new NavigationPaneState(initialPreferredOpen: true);

        var (targetOpen, requiresDeferredOpen) = state.EvaluateInitialLoad(
            NavigationViewDisplayMode.Expanded,
            currentIsPaneOpen: true);

        Assert.True(targetOpen);
        Assert.False(requiresDeferredOpen);
        Assert.True(state.PreferredExpandedOpen);
        Assert.Equal(NavigationViewDisplayMode.Expanded, state.CurrentDisplayMode);
    }

    [Fact]
    public void EvaluateInitialLoad_ExpandedPreferredOpenButCurrentlyClosed_DefersOpen()
    {
        var state = new NavigationPaneState(initialPreferredOpen: true);

        var (targetOpen, requiresDeferredOpen) = state.EvaluateInitialLoad(
            NavigationViewDisplayMode.Expanded,
            currentIsPaneOpen: false);

        Assert.True(targetOpen);
        Assert.True(requiresDeferredOpen);
        Assert.True(state.PreferredExpandedOpen);
    }

    [Fact]
    public void EvaluateInitialLoad_ExpandedPreferredClosed_ClosesSynchronously()
    {
        var state = new NavigationPaneState(initialPreferredOpen: false);

        var (targetOpen, requiresDeferredOpen) = state.EvaluateInitialLoad(
            NavigationViewDisplayMode.Expanded,
            currentIsPaneOpen: true);

        Assert.False(targetOpen);
        Assert.False(requiresDeferredOpen);
        Assert.False(state.PreferredExpandedOpen);
    }

    [Theory]
    [InlineData(NavigationViewDisplayMode.Compact)]
    [InlineData(NavigationViewDisplayMode.Minimal)]
    public void EvaluateInitialLoad_NarrowModeWithPreferredOpen_StaysClosedWithoutOverwritingPreference(
        NavigationViewDisplayMode mode)
    {
        var state = new NavigationPaneState(initialPreferredOpen: true);

        var (targetOpen, requiresDeferredOpen) = state.EvaluateInitialLoad(mode, currentIsPaneOpen: true);

        Assert.False(targetOpen);
        Assert.False(requiresDeferredOpen);
        Assert.True(state.PreferredExpandedOpen);
        Assert.Equal(mode, state.CurrentDisplayMode);
    }

    [Fact]
    public void EvaluatePaneOpenChanged_BeforeInitialized_IsIgnored()
    {
        var state = new NavigationPaneState(initialPreferredOpen: true);

        var (shouldApplyVisual, targetOpen, shouldPersist) = state.EvaluatePaneOpenChanged(
            open: false,
            NavigationViewDisplayMode.Expanded,
            actualWidth: 1200);

        Assert.False(shouldApplyVisual);
        Assert.False(targetOpen);
        Assert.False(shouldPersist);
        Assert.True(state.PreferredExpandedOpen);
    }

    [Fact]
    public void EvaluatePaneOpenChanged_ExpandedWideUserToggle_UpdatesPreferenceAndPersists()
    {
        var state = new NavigationPaneState(initialPreferredOpen: true)
        {
            Initialized = true,
            CurrentDisplayMode = NavigationViewDisplayMode.Expanded,
        };

        var closeResult = state.EvaluatePaneOpenChanged(
            open: false,
            NavigationViewDisplayMode.Expanded,
            actualWidth: 1200);

        Assert.True(closeResult.ShouldApplyVisual);
        Assert.False(closeResult.TargetOpen);
        Assert.True(closeResult.ShouldPersist);
        Assert.False(state.PreferredExpandedOpen);

        var openResult = state.EvaluatePaneOpenChanged(
            open: true,
            NavigationViewDisplayMode.Expanded,
            actualWidth: ShellNavigation.ExpandedModeThresholdWidth);

        Assert.True(openResult.ShouldApplyVisual);
        Assert.True(openResult.TargetOpen);
        Assert.True(openResult.ShouldPersist);
        Assert.True(state.PreferredExpandedOpen);
    }

    [Theory]
    [InlineData(NavigationViewDisplayMode.Compact, 1200)]
    [InlineData(NavigationViewDisplayMode.Expanded, 900)]
    public void EvaluatePaneOpenChanged_ShrinkingRaceCondition_DoesNotOverwritePreference(
        NavigationViewDisplayMode liveMode,
        double actualWidth)
    {
        var state = new NavigationPaneState(initialPreferredOpen: true)
        {
            Initialized = true,
            CurrentDisplayMode = NavigationViewDisplayMode.Expanded,
        };

        var (shouldApplyVisual, targetOpen, shouldPersist) = state.EvaluatePaneOpenChanged(
            open: false,
            liveMode,
            actualWidth);

        Assert.True(shouldApplyVisual);
        Assert.False(targetOpen);
        Assert.False(shouldPersist);
        Assert.True(state.PreferredExpandedOpen);
    }

    [Theory]
    [InlineData(NavigationViewDisplayMode.Compact, true)]
    [InlineData(NavigationViewDisplayMode.Compact, false)]
    [InlineData(NavigationViewDisplayMode.Minimal, true)]
    [InlineData(NavigationViewDisplayMode.Minimal, false)]
    public void EvaluatePaneOpenChanged_NarrowModeOverlayToggle_UpdatesVisualOnly(
        NavigationViewDisplayMode mode,
        bool open)
    {
        var state = new NavigationPaneState(initialPreferredOpen: true)
        {
            Initialized = true,
            CurrentDisplayMode = mode,
        };

        var (shouldApplyVisual, targetOpen, shouldPersist) = state.EvaluatePaneOpenChanged(
            open,
            mode,
            actualWidth: 800);

        Assert.True(shouldApplyVisual);
        Assert.Equal(open, targetOpen);
        Assert.False(shouldPersist);
        Assert.True(state.PreferredExpandedOpen);
    }

    [Fact]
    public void EvaluatePaneOpenChanged_WhilePersistSuppressed_UpdatesVisualOnly()
    {
        var state = new NavigationPaneState(initialPreferredOpen: false)
        {
            Initialized = true,
            CurrentDisplayMode = NavigationViewDisplayMode.Expanded,
        };

        state.BeginSuppressPersist();
        var (shouldApplyVisual, targetOpen, shouldPersist) = state.EvaluatePaneOpenChanged(
            open: true,
            NavigationViewDisplayMode.Expanded,
            actualWidth: 1200);
        state.EndSuppressPersist();

        Assert.True(shouldApplyVisual);
        Assert.True(targetOpen);
        Assert.False(shouldPersist);
        Assert.False(state.PreferredExpandedOpen);
        Assert.False(state.IsPersistSuppressed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvaluateDisplayModeChanged_ReturningToExpanded_ReconcilesToPreferredState(bool preferredOpen)
    {
        var state = new NavigationPaneState(initialPreferredOpen: preferredOpen)
        {
            Initialized = true,
            CurrentDisplayMode = NavigationViewDisplayMode.Compact,
        };

        var (shouldReconcilePane, targetOpen) = state.EvaluateDisplayModeChanged(
            NavigationViewDisplayMode.Expanded,
            currentIsPaneOpen: !preferredOpen);

        Assert.True(shouldReconcilePane);
        Assert.Equal(preferredOpen, targetOpen);
        Assert.Equal(NavigationViewDisplayMode.Expanded, state.CurrentDisplayMode);
    }

    [Theory]
    [InlineData(NavigationViewDisplayMode.Compact)]
    [InlineData(NavigationViewDisplayMode.Minimal)]
    public void EvaluateDisplayModeChanged_EnteringNarrowMode_DoesNotOverwritePreference(
        NavigationViewDisplayMode mode)
    {
        var state = new NavigationPaneState(initialPreferredOpen: true)
        {
            Initialized = true,
            CurrentDisplayMode = NavigationViewDisplayMode.Expanded,
        };

        var (shouldReconcilePane, _) = state.EvaluateDisplayModeChanged(mode, currentIsPaneOpen: false);

        Assert.False(shouldReconcilePane);
        Assert.True(state.PreferredExpandedOpen);
        Assert.Equal(mode, state.CurrentDisplayMode);
    }

    [Fact]
    public void EndSuppressPersist_NeverDropsBelowZero()
    {
        var state = new NavigationPaneState(initialPreferredOpen: true);

        state.EndSuppressPersist();
        state.BeginSuppressPersist();

        Assert.True(state.IsPersistSuppressed);
        state.EndSuppressPersist();
        Assert.False(state.IsPersistSuppressed);
    }
}
