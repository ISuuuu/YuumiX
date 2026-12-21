using System.Text.Json;
using Xunit;
using YuumiX.Core.Features.AramData;
using YuumiX.Core.Features.Match;
using YuumiX.Core.Lcu;

namespace YuumiX.Core.Tests;

public sealed class MemoryCacheBoundsTests
{
    [Fact]
    public async Task MatchService_EvictsOverflowDetailsBeyondCap()
    {
        string gameBody = GameBodyOf("top-solo");
        using var transport = new StaticTransport(gameBody);
        var service = new MatchService(() => transport);

        int total = MatchService.MaxCachedDetails + 15;
        for (int i = 1; i <= total; i++)
        {
            var detail = await service.GetMatchDetailAsync(i);
            Assert.NotNull(detail);
        }

        Assert.True(service.CachedDetailCount <= MatchService.MaxCachedDetails);
    }

    [Fact]
    public async Task MatchService_EvictsOverflowPlayerPoolsBeyondCap()
    {
        using var transport = new StaticTransport("""{"games":{"gameCount":0,"games":[]}}""");
        var service = new MatchService(() => transport);

        int total = MatchService.MaxCachedPlayers + 8;
        for (int i = 1; i <= total; i++)
        {
            await service.GetMatchHistoryAsync($"puuid-{i}", 0, 19);
        }

        Assert.True(service.CachedPlayerCount <= MatchService.MaxCachedPlayers);
    }

    [Fact]
    public async Task AramDataClient_EvictsOverflowShardCacheBeyondCap()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"yuumix_shard_bound_{Guid.NewGuid():N}");
        try
        {
            string versionDir = Path.Combine(tempDir, "versions", "1.0.0");
            string shardsDir = Path.Combine(versionDir, "champion-shards");
            Directory.CreateDirectory(shardsDir);

            int total = AramDataClient.MaxCachedShards + 4;
            var champions = new List<AramChampionSummary>(total);
            var shardMap = new Dictionary<int, string>();

            for (int i = 1; i <= total; i++)
            {
                string relPath = $"champion-shards/shard-{i}.json";
                await File.WriteAllTextAsync(
                    Path.Combine(tempDir, "versions", "1.0.0", relPath.Replace('/', Path.DirectorySeparatorChar)),
                    "{\"champions\":{\"" + i + "\":{\"builds\":[],\"augments\":[]}}}");
                champions.Add(new AramChampionSummary(i, $"Champ{i}", string.Empty, 0.5, 0.1, 1));
                shardMap[i] = relPath;
            }

            var dataset = new AramLoadedDataset(
                BaseUrl: "http://127.0.0.1:0",
                DataVersion: "1.0.0",
                GamePatch: "16.1",
                Champions: champions,
                Items: new Dictionary<int, AramItemInfo>(),
                Augments: new Dictionary<int, AramAugmentInfo>(),
                ChampionShardMap: shardMap,
                FromLocalCache: true);

            using var client = new AramDataClient(cacheRootDir: tempDir);
            for (int i = 1; i <= total; i++)
            {
                var detail = await client.LoadChampionDetailAsync(dataset, i);
                Assert.Equal(i, detail.Champion.Id);
            }

            Assert.True(client.CachedShardCount <= AramDataClient.MaxCachedShards);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static string GameBodyOf(string fixtureName)
    {
        using JsonDocument document = JsonDocument.Parse(MatchFixtures.ByName(fixtureName).ReadText());
        return document.RootElement.GetProperty("games").GetProperty("games")[0].GetRawText();
    }

    private sealed class StaticTransport(string body) : ILcuTransport
    {
        public Task<LcuResponse> SendAsync(LcuRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new LcuResponse(200, body));

        public void Dispose() { }
    }
}
