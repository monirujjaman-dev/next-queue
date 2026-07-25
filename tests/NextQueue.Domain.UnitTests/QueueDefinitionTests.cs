using NextQueue.Domain.Queues;

namespace NextQueue.Domain.UnitTests;

public sealed class QueueDefinitionTests
{
    [Fact]
    public void Create_NormalizesName_AndAppliesEnterpriseDefaults()
    {
        var queue = Create("orders.process");

        Assert.Equal("ORDERS.PROCESS", queue.Name);
        Assert.True(queue.IsEnabled);
        Assert.False(queue.IsPaused);
        Assert.Equal(262_144, queue.PayloadLimitBytes);
        Assert.Equal(7, queue.HotRetentionDays);
        Assert.Equal(90, queue.ArchiveRetentionDays);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("contains spaces")]
    [InlineData("_starts-wrong")]
    public void Create_RejectsInvalidNames(string name)
    {
        Assert.Throws<ArgumentException>(() => Create(name));
    }

    [Fact]
    public void Create_RejectsHeartbeatLongerThanOneThirdOfLease()
    {
        Assert.Throws<ArgumentException>(() => QueueDefinition.Create(
            "TEST.QUEUE", "Test", null, ProcessingMode.AtLeastOnce,
            8, 8, 60, 30, 5, BackoffStrategy.Exponential, 10, 900, DateTime.UtcNow));
    }

    [Fact]
    public void PauseAndResume_ChangeOnlyOperationalState()
    {
        var queue = Create("TEST.QUEUE");
        queue.Pause(DateTime.UtcNow);
        Assert.True(queue.IsPaused);
        queue.Resume(DateTime.UtcNow);
        Assert.False(queue.IsPaused);
    }

    [Theory]
    [InlineData(BackoffStrategy.Fixed, 5, 10)]
    [InlineData(BackoffStrategy.Linear, 5, 50)]
    [InlineData(BackoffStrategy.Exponential, 5, 160)]
    [InlineData(BackoffStrategy.Exponential, 20, 900)]
    public void RetryDelay_UsesConfiguredStrategyAndCap(
        BackoffStrategy strategy,
        int attempt,
        int expectedSeconds)
    {
        var delay = QueueItem.CalculateRetryDelay(strategy, attempt, 10, 900);
        Assert.Equal(expectedSeconds, delay.TotalSeconds);
    }

    private static QueueDefinition Create(string name) =>
        QueueDefinition.Create(
            name, "Test queue", "For unit tests", ProcessingMode.AtLeastOnce,
            8, 8, 120, 30, 5, BackoffStrategy.Exponential, 10, 900, DateTime.UtcNow);
}
