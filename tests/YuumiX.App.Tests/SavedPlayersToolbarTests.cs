using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Xunit;
using YuumiX.App.Pages.SavedPlayers;
using YuumiX.App.Theming;
using YuumiX.Core.Features.SavedPlayers.Models;

namespace YuumiX.App.Tests;

public sealed class SavedPlayersToolbarTests
{
    [Fact]
    public void FilterButtons_KeepIdentityAndDispatchTheirOwnFilterAcrossSelections()
    {
        var selectedFilter = string.Empty;
        ButtonElement[] Render(string filter)
        {
            return new[] { "all", "tagged", "multiple" }
                .Select(key => SavedPlayersVisuals.RenderFilterButton(key, key, filter, value => selectedFilter = value))
                .ToArray();
        }

        var all = Render("all");
        var multiple = Render("multiple");
        Assert.Equal(3, all.Length);
        Assert.Equal(3, multiple.Length);
        Assert.Equal(all.Select(button => button.Key), multiple.Select(button => button.Key));
        var selectedResources = all[0].ResourceOverrides;
        var unselectedResources = multiple[0].ResourceOverrides;
        Assert.NotNull(selectedResources);
        Assert.NotNull(unselectedResources);
        Assert.Equal("AccentButtonBackgroundPressed", selectedResources.ThemeRefs["ButtonBackgroundPressed"].ResourceKey);
        Assert.Equal("ButtonBackgroundPressed", unselectedResources.ThemeRefs["ButtonBackgroundPressed"].ResourceKey);

        var expected = new[] { "all", "tagged", "multiple" };
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.IsType<Action>(all[i].OnClick)();
            Assert.Equal(expected[i], selectedFilter);
            Assert.IsType<Action>(multiple[i].OnClick)();
            Assert.Equal(expected[i], selectedFilter);
        }
    }

    [Fact]
    public void RenderList_UsesItemsRepeaterInsideStableGridAcrossLoadingMoreToggle()
    {
        var players = Enumerable.Range(0, 200)
            .Select(i => new SavedPlayerRecord
            {
                Puuid = $"p-{i:000}",
                SelfPuuid = "self-1",
                SummonerName = $"玩家{i:000}",
                TagLine = "CN1",
                ProfileIconId = 29,
                ChampionId = i % 100,
                EncounterCount = i % 3 + 1,
                LastMetAt = 1_700_000_000_000L + i * 1_000L,
            })
            .ToArray();

        var palette = new YuumiPalette
        {
            WinCard = YuumiTheme.WinCard,
            LoseCard = YuumiTheme.LoseCard,
            RemakeCard = YuumiTheme.RemakeCard,
            LightDeath = YuumiTheme.LightDeath,
            DarkDeath = YuumiTheme.DarkDeath,
            ThemeMode = "Light",
            MicaEnabled = false,
        };
        var scrollerRef = new Ref<Microsoft.UI.Xaml.Controls.ScrollViewer?>(null);

        Element Render(bool loadingMore) => SavedPlayersVisuals.RenderList(
            players,
            totalCount: 250,
            loading: false,
            loadingMore: loadingMore,
            scrollerRef: scrollerRef,
            onViewChanged: _ => { },
            committedSearch: string.Empty,
            onClearSearch: () => { },
            expandedPuuid: null,
            encounteredGames: [],
            encounteredTotal: 0,
            gamesLoading: false,
            onLoadMoreGames: _ => { },
            editingPuuid: null,
            editingTag: string.Empty,
            setEditingTag: _ => { },
            setEditingPuuid: _ => { },
            onRequestDelete: _ => { },
            onToggleExpand: _ => { },
            onSaveTag: _ => { },
            palette: palette,
            rowLayout: null);

        var idleTree = Assert.IsType<ScrollViewerElement>(Render(loadingMore: false));
        var loadingTree = Assert.IsType<ScrollViewerElement>(Render(loadingMore: true));

        var idleGrid = Assert.IsType<GridElement>(idleTree.Child);
        var loadingGrid = Assert.IsType<GridElement>(loadingTree.Child);

        var idleRepeater = Assert.IsType<ItemsRepeaterElement<SavedPlayerRecord>>(idleGrid.Children[0]);
        var loadingRepeater = Assert.IsType<ItemsRepeaterElement<SavedPlayerRecord>>(loadingGrid.Children[0]);

        Assert.Equal(200, idleRepeater.ItemCount);
        Assert.Equal(200, loadingRepeater.ItemCount);
    }
}
