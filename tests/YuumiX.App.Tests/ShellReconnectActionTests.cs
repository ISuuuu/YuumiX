using Microsoft.UI.Xaml.Controls;
using Xunit;
using YuumiX.App.Composition;
using YuumiX.App.Navigation;
using YuumiX.App.Shell;
using YuumiX.Core.Lcu;
using YuumiX.Core.Localization;

namespace YuumiX.App.Tests;

public sealed class ShellReconnectActionTests
{
    private sealed class StubTransport : ILcuTransport
    {
        public Func<LcuRequest, Task<LcuResponse>> Handler { get; set; } =
            _ => Task.FromResult(new LcuResponse(204, ""));

        public List<LcuRequest> Requests { get; } = [];

        public Task<LcuResponse> SendAsync(LcuRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Handler(request);
        }

        public void Dispose() { }
    }

    [Fact]
    public void HandleActionTag_ReconnectWhenDisconnected_ShowsErrorToastAndSkipsRequest()
    {
        var transport = new StubTransport();
        var toast = new ToastQueue();
        var i18n = new I18nService();

        ShellNavigation.HandleActionTag(
            SidebarTags.Reconnect,
            isClientConnected: false,
            transport,
            i18n,
            toast,
            _ => { },
            new ReconnectActionState());

        Assert.Empty(transport.Requests);
        var entry = Assert.Single(toast.Snapshot);
        Assert.Equal(InfoBarSeverity.Error, entry.Severity);
        Assert.Equal("请先连接客户端", entry.Message);
    }

    [Fact]
    public async Task FixInfiniteLoadingAsync_NullTransport_ShowsErrorToast()
    {
        var toast = new ToastQueue();
        var i18n = new I18nService();

        await ShellNavigation.FixInfiniteLoadingAsync(null, i18n, toast, new ReconnectActionState());

        var entry = Assert.Single(toast.Snapshot);
        Assert.Equal(InfoBarSeverity.Error, entry.Severity);
        Assert.Equal("请先连接客户端", entry.Message);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(204)]
    public async Task FixInfiniteLoadingAsync_Success_PostsPlayAgainAndShowsSuccessToast(int statusCode)
    {
        var transport = new StubTransport
        {
            Handler = _ => Task.FromResult(new LcuResponse(statusCode, "")),
        };
        var toast = new ToastQueue();
        var i18n = new I18nService();

        await ShellNavigation.FixInfiniteLoadingAsync(transport, i18n, toast, new ReconnectActionState());

        var req = Assert.Single(transport.Requests);
        Assert.Equal(HttpMethod.Post, req.Method);
        Assert.Equal("/lol-lobby/v2/play-again", req.Path);
        Assert.Equal("{}", req.JsonBody);

        var entry = Assert.Single(toast.Snapshot);
        Assert.Equal(InfoBarSeverity.Success, entry.Severity);
        Assert.Equal("已发送返回大厅指令", entry.Message);
    }

    [Fact]
    public async Task FixInfiniteLoadingAsync_HttpFailure_ShowsErrorToastWithStatusCode()
    {
        var transport = new StubTransport
        {
            Handler = _ => Task.FromResult(new LcuResponse(404, """{"message":"not found"}""")),
        };
        var toast = new ToastQueue();
        var i18n = new I18nService();

        await ShellNavigation.FixInfiniteLoadingAsync(transport, i18n, toast, new ReconnectActionState());

        var entry = Assert.Single(toast.Snapshot);
        Assert.Equal(InfoBarSeverity.Error, entry.Severity);
        Assert.Contains("404", entry.Message);
    }

    [Fact]
    public async Task FixInfiniteLoadingAsync_TransportThrows_ShowsErrorToast()
    {
        var transport = new StubTransport
        {
            Handler = _ => throw new InvalidOperationException("network down"),
        };
        var toast = new ToastQueue();
        var i18n = new I18nService();

        await ShellNavigation.FixInfiniteLoadingAsync(transport, i18n, toast, new ReconnectActionState());

        var entry = Assert.Single(toast.Snapshot);
        Assert.Equal(InfoBarSeverity.Error, entry.Severity);
        Assert.Contains("network down", entry.Message);
    }

    [Fact]
    public async Task FixInfiniteLoadingAsync_ConcurrentCalls_SuppressesDuplicateRequest()
    {
        var gate = new TaskCompletionSource<LcuResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new StubTransport
        {
            Handler = _ => gate.Task,
        };
        var toast = new ToastQueue();
        var i18n = new I18nService();
        var state = new ReconnectActionState();

        var first = ShellNavigation.FixInfiniteLoadingAsync(transport, i18n, toast, state);
        var second = ShellNavigation.FixInfiniteLoadingAsync(transport, i18n, toast, state);

        gate.SetResult(new LcuResponse(204, ""));
        await Task.WhenAll(first, second);

        Assert.Single(transport.Requests);
        Assert.Single(toast.Snapshot);
    }
}
