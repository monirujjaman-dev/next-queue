using NextQueue.Application.Queues;

namespace NextQueue.Domain.UnitTests;

public sealed class QueueItemUpdateValidatorTests
{
    private readonly UpdatePendingQueueItemCommandValidator _validator = new();

    [Fact]
    public void ValidPendingItemEdit_PassesValidation()
    {
        var command = new UpdatePendingQueueItemCommand(
            Guid.NewGuid(),
            Convert.ToBase64String(new byte[8]),
            """{"orderId":42}""",
            "order-42",
            75,
            DateTime.SpecifyKind(new DateTime(2026, 7, 25, 12, 0, 0), DateTimeKind.Utc));

        Assert.True(_validator.Validate(command).IsValid);
    }

    [Fact]
    public void InvalidJsonPriorityAndNonUtcTime_AreRejected()
    {
        var command = new UpdatePendingQueueItemCommand(
            Guid.NewGuid(),
            Convert.ToBase64String(new byte[8]),
            "not-json",
            null,
            101,
            DateTime.SpecifyKind(new DateTime(2026, 7, 25, 12, 0, 0), DateTimeKind.Local));

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(command.Payload));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(command.Priority));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(command.AvailableAtUtc));
    }
}
