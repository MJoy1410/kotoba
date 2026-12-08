using Kotoba.Api.Authentication;

namespace Kotoba.IntegrationTests.Authentication;

public sealed class GoogleFlowStoreTests
{
    [Fact]
    public void ExpiredAndReplayedFlowsCannotBeConsumed()
    {
        var clock = new ManualClock();
        var flows = new GoogleFlowStore(clock);
        var consumed = flows.Create();
        Assert.True(flows.Consume(consumed));
        Assert.False(flows.Consume(consumed));
        var expired = flows.Create();
        clock.Now = clock.Now.AddMinutes(5);
        Assert.False(flows.Consume(expired));
        Assert.False(flows.Consume("unknown"));
        Assert.False(flows.Consume(null));
    }

    [Fact]
    public async Task OnlyOneConcurrentCompletionCanConsumeAFlow()
    {
        var flows = new GoogleFlowStore(TimeProvider.System);
        var id = flows.Create();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => flows.Consume(id))));
        Assert.Single(results, value => value);
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
