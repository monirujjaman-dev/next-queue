using System.Text;
using FluentValidation;
using NextQueue.Application.Abstractions;
using NextQueue.Domain.Queues;

namespace NextQueue.Application.Queues;

public sealed record CreateQueueCommand(
    string Name,
    string DisplayName,
    string? Description,
    ProcessingMode ProcessingMode,
    int MaxConcurrency,
    int BatchSize,
    int LeaseSeconds,
    int HeartbeatSeconds,
    int MaxAttempts,
    BackoffStrategy BackoffStrategy,
    int InitialRetryDelaySeconds,
    int MaximumRetryDelaySeconds) : ICommand<QueueDefinitionModel>;

public sealed class CreateQueueCommandValidator : AbstractValidator<CreateQueueCommand>
{
    public CreateQueueCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .Matches("^[A-Za-z][A-Za-z0-9._-]{2,99}$");
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(1_000);
        RuleFor(x => x.MaxConcurrency).InclusiveBetween(1, 10_000);
        RuleFor(x => x.BatchSize).InclusiveBetween(1, 1_000);
        RuleFor(x => x.LeaseSeconds).InclusiveBetween(15, 86_400);
        RuleFor(x => x.HeartbeatSeconds)
            .GreaterThanOrEqualTo(5)
            .Must((command, heartbeat) => heartbeat * 3 <= command.LeaseSeconds)
            .WithMessage("HeartbeatSeconds must be no more than one third of LeaseSeconds.");
        RuleFor(x => x.MaxAttempts).InclusiveBetween(1, 100);
        RuleFor(x => x.InitialRetryDelaySeconds).InclusiveBetween(1, 86_400);
        RuleFor(x => x.MaximumRetryDelaySeconds)
            .GreaterThanOrEqualTo(x => x.InitialRetryDelaySeconds)
            .LessThanOrEqualTo(604_800);
    }
}

internal sealed class CreateQueueCommandHandler(
    IQueueDefinitionRepository repository,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateQueueCommand, QueueDefinitionModel>
{
    public async Task<QueueDefinitionModel> HandleAsync(
        CreateQueueCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedName = QueueDefinition.NormalizeName(request.Name);
        if (await repository.FindByNameAsync(normalizedName, cancellationToken) is not null)
            throw new InvalidOperationException($"Queue '{normalizedName}' already exists.");

        var queue = QueueDefinition.Create(
            request.Name,
            request.DisplayName,
            request.Description,
            request.ProcessingMode,
            request.MaxConcurrency,
            request.BatchSize,
            request.LeaseSeconds,
            request.HeartbeatSeconds,
            request.MaxAttempts,
            request.BackoffStrategy,
            request.InitialRetryDelaySeconds,
            request.MaximumRetryDelaySeconds,
            DateTime.UtcNow);

        await repository.AddAsync(queue, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return queue.ToModel();
    }
}

public sealed record SetQueuePauseCommand(string QueueName, bool IsPaused) : ICommand<bool>;

internal sealed class SetQueuePauseCommandHandler(
    IQueueDefinitionRepository repository,
    IUnitOfWork unitOfWork) : IRequestHandler<SetQueuePauseCommand, bool>
{
    public async Task<bool> HandleAsync(SetQueuePauseCommand request, CancellationToken cancellationToken)
    {
        var queue = await repository.FindByNameAsync(
            QueueDefinition.NormalizeName(request.QueueName), cancellationToken);
        if (queue is null) return false;

        if (request.IsPaused) queue.Pause(DateTime.UtcNow);
        else queue.Resume(DateTime.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public sealed record SetQueueEnabledCommand(string QueueName, bool IsEnabled) : ICommand<bool>;

internal sealed class SetQueueEnabledCommandHandler(
    IQueueDefinitionRepository repository,
    IUnitOfWork unitOfWork) : IRequestHandler<SetQueueEnabledCommand, bool>
{
    public async Task<bool> HandleAsync(
        SetQueueEnabledCommand request,
        CancellationToken cancellationToken)
    {
        var queue = await repository.FindByNameAsync(
            QueueDefinition.NormalizeName(request.QueueName), cancellationToken);
        if (queue is null) return false;
        queue.SetEnabled(request.IsEnabled, DateTime.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public sealed record UpdateQueueCommand(
    string QueueName,
    string ExpectedRowVersion,
    string DisplayName,
    string? Description,
    int MaxConcurrency,
    int BatchSize,
    int LeaseSeconds,
    int HeartbeatSeconds,
    int MaxAttempts,
    BackoffStrategy BackoffStrategy,
    int InitialRetryDelaySeconds,
    int MaximumRetryDelaySeconds,
    int PayloadLimitBytes,
    int HotRetentionDays,
    int ArchiveRetentionDays) : ICommand<QueueDefinitionModel>;

public sealed class UpdateQueueCommandValidator : AbstractValidator<UpdateQueueCommand>
{
    public UpdateQueueCommandValidator()
    {
        RuleFor(x => x.QueueName).NotEmpty().Matches("^[A-Za-z][A-Za-z0-9._-]{2,99}$");
        RuleFor(x => x.ExpectedRowVersion).NotEmpty();
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(1_000);
        RuleFor(x => x.MaxConcurrency).InclusiveBetween(1, 10_000);
        RuleFor(x => x.BatchSize).InclusiveBetween(1, 1_000);
        RuleFor(x => x.LeaseSeconds).InclusiveBetween(15, 86_400);
        RuleFor(x => x.HeartbeatSeconds)
            .GreaterThanOrEqualTo(5)
            .Must((command, heartbeat) => heartbeat * 3 <= command.LeaseSeconds)
            .WithMessage("HeartbeatSeconds must be no more than one third of LeaseSeconds.");
        RuleFor(x => x.MaxAttempts).InclusiveBetween(1, 100);
        RuleFor(x => x.InitialRetryDelaySeconds).InclusiveBetween(1, 86_400);
        RuleFor(x => x.MaximumRetryDelaySeconds)
            .GreaterThanOrEqualTo(x => x.InitialRetryDelaySeconds)
            .LessThanOrEqualTo(604_800);
        RuleFor(x => x.PayloadLimitBytes).InclusiveBetween(1_024, 1_048_576);
        RuleFor(x => x.HotRetentionDays).InclusiveBetween(1, 365);
        RuleFor(x => x.ArchiveRetentionDays)
            .GreaterThanOrEqualTo(x => x.HotRetentionDays)
            .LessThanOrEqualTo(3_650);
    }
}

internal sealed class UpdateQueueCommandHandler(
    IQueueDefinitionRepository repository,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateQueueCommand, QueueDefinitionModel>
{
    public async Task<QueueDefinitionModel> HandleAsync(
        UpdateQueueCommand request,
        CancellationToken cancellationToken)
    {
        var queue = await repository.FindByNameAsync(
            QueueDefinition.NormalizeName(request.QueueName), cancellationToken)
            ?? throw new KeyNotFoundException($"Queue '{request.QueueName}' was not found.");

        byte[] expectedRowVersion;
        try
        {
            expectedRowVersion = Convert.FromBase64String(request.ExpectedRowVersion);
        }
        catch (FormatException exception)
        {
            throw new ArgumentException("If-Match must contain a valid row-version ETag.", exception);
        }
        if (!queue.RowVersion.SequenceEqual(expectedRowVersion))
            throw new ConcurrencyConflictException(
                "The queue configuration changed. Reload it and retry with the latest ETag.");

        queue.Update(
            request.DisplayName,
            request.Description,
            request.MaxConcurrency,
            request.BatchSize,
            request.LeaseSeconds,
            request.HeartbeatSeconds,
            request.MaxAttempts,
            request.BackoffStrategy,
            request.InitialRetryDelaySeconds,
            request.MaximumRetryDelaySeconds,
            request.PayloadLimitBytes,
            request.HotRetentionDays,
            request.ArchiveRetentionDays,
            DateTime.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return queue.ToModel();
    }
}

public sealed record EnqueueQueueItemCommand(
    Guid ProducerId,
    string QueueName,
    string MessageType,
    int SchemaVersion,
    string Payload,
    string IdempotencyKey,
    string? CorrelationId,
    short Priority,
    DateTime? AvailableAtUtc) : ICommand<EnqueueResult>;

public sealed class EnqueueQueueItemCommandValidator : AbstractValidator<EnqueueQueueItemCommand>
{
    public EnqueueQueueItemCommandValidator()
    {
        RuleFor(x => x.ProducerId).NotEmpty();
        RuleFor(x => x.QueueName).NotEmpty().Matches("^[A-Za-z][A-Za-z0-9._-]{2,99}$");
        RuleFor(x => x.MessageType).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SchemaVersion).InclusiveBetween(1, 32_767);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CorrelationId).MaximumLength(100);
        RuleFor(x => x.Priority).InclusiveBetween((short)0, (short)100);
        RuleFor(x => x.Payload)
            .NotEmpty()
            .Must(IsValidJson)
            .WithMessage("Payload must be valid JSON.")
            .Must(payload => Encoding.UTF8.GetByteCount(payload) <= 262_144)
            .WithMessage("Payload exceeds the 256 KB system limit.");
        RuleFor(x => x.AvailableAtUtc)
            .Must(value => value is null || value.Value.Kind == DateTimeKind.Utc)
            .WithMessage("AvailableAtUtc must be UTC.");
    }

    private static bool IsValidJson(string value)
    {
        try
        {
            using var _ = System.Text.Json.JsonDocument.Parse(value);
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }
}

internal sealed class EnqueueQueueItemCommandHandler(IQueueOperations operations)
    : IRequestHandler<EnqueueQueueItemCommand, EnqueueResult>
{
    public Task<EnqueueResult> HandleAsync(
        EnqueueQueueItemCommand request,
        CancellationToken cancellationToken) =>
        operations.EnqueueAsync(
            new EnqueueEnvelope(
                request.ProducerId,
                QueueDefinition.NormalizeName(request.QueueName),
                request.MessageType.Trim().ToUpperInvariant(),
                request.SchemaVersion,
                request.Payload,
                request.IdempotencyKey.Trim(),
                request.CorrelationId?.Trim(),
                request.Priority,
                request.AvailableAtUtc ?? DateTime.UtcNow),
            cancellationToken);
}

public sealed record UpdatePendingQueueItemCommand(
    Guid PublicId,
    string ExpectedRowVersion,
    string Payload,
    string? CorrelationId,
    short Priority,
    DateTime AvailableAtUtc) : ICommand<bool>;

public sealed class UpdatePendingQueueItemCommandValidator
    : AbstractValidator<UpdatePendingQueueItemCommand>
{
    public UpdatePendingQueueItemCommandValidator()
    {
        RuleFor(x => x.PublicId).NotEmpty();
        RuleFor(x => x.ExpectedRowVersion).NotEmpty();
        RuleFor(x => x.CorrelationId).MaximumLength(100);
        RuleFor(x => x.Priority).InclusiveBetween((short)0, (short)100);
        RuleFor(x => x.Payload)
            .NotEmpty()
            .Must(IsValidJson)
            .WithMessage("Payload must be valid JSON.")
            .Must(payload => Encoding.UTF8.GetByteCount(payload) <= 1_048_576)
            .WithMessage("Payload exceeds the one MB system limit.");
        RuleFor(x => x.AvailableAtUtc)
            .Must(value => value.Kind == DateTimeKind.Utc)
            .WithMessage("AvailableAtUtc must be UTC.");
    }

    private static bool IsValidJson(string value)
    {
        try
        {
            using var _ = System.Text.Json.JsonDocument.Parse(value);
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }
}

internal sealed class UpdatePendingQueueItemCommandHandler(
    IQueueOperations operations,
    ICurrentActor currentActor)
    : IRequestHandler<UpdatePendingQueueItemCommand, bool>
{
    public async Task<bool> HandleAsync(
        UpdatePendingQueueItemCommand request,
        CancellationToken cancellationToken)
    {
        byte[] expectedRowVersion;
        try
        {
            expectedRowVersion = Convert.FromBase64String(request.ExpectedRowVersion);
        }
        catch (FormatException exception)
        {
            throw new ArgumentException(
                "If-Match must contain a valid row-version ETag.",
                exception);
        }
        if (expectedRowVersion.Length != 8)
            throw new ArgumentException(
                "If-Match must contain an eight-byte SQL row-version ETag.");

        var outcome = await operations.UpdatePendingAsync(
            new PendingQueueItemUpdate(
                request.PublicId,
                expectedRowVersion,
                request.Payload,
                request.CorrelationId?.Trim(),
                request.Priority,
                request.AvailableAtUtc,
                currentActor.UserId,
                currentActor.Name,
                currentActor.CorrelationId,
                currentActor.TraceId,
                currentActor.IpAddress),
            cancellationToken);

        return outcome switch
        {
            QueueItemUpdateOutcome.Updated => true,
            QueueItemUpdateOutcome.NotFound => throw new KeyNotFoundException(
                $"Queue item '{request.PublicId}' was not found."),
            QueueItemUpdateOutcome.NotPending => throw new InvalidOperationException(
                "Only pending queue items can be edited."),
            QueueItemUpdateOutcome.ConcurrencyConflict =>
                throw new ConcurrencyConflictException(
                    "The queue item changed. Reload it and retry with the latest ETag."),
            _ => throw new InvalidOperationException("The queue item update was not completed.")
        };
    }
}

internal static class QueueMapping
{
    public static QueueDefinitionModel ToModel(this QueueDefinition queue) =>
        new(
            queue.Id,
            queue.Name,
            queue.DisplayName,
            queue.Description,
            queue.ProcessingMode,
            queue.IsEnabled,
            queue.IsPaused,
            queue.MaxConcurrency,
            queue.BatchSize,
            queue.LeaseSeconds,
            queue.HeartbeatSeconds,
            queue.MaxAttempts,
            queue.BackoffStrategy,
            queue.InitialRetryDelaySeconds,
            queue.MaximumRetryDelaySeconds,
            queue.PayloadLimitBytes,
            queue.HotRetentionDays,
            queue.ArchiveRetentionDays,
            Convert.ToBase64String(queue.RowVersion));
}
