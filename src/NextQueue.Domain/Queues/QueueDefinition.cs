using System.Text.RegularExpressions;
using NextQueue.Domain.Common;

namespace NextQueue.Domain.Queues;

public sealed partial class QueueDefinition : AuditableEntity<int>
{
    private QueueDefinition() { }

    private QueueDefinition(
        string name,
        string displayName,
        string? description,
        ProcessingMode processingMode,
        int maxConcurrency,
        int batchSize,
        int leaseSeconds,
        int heartbeatSeconds,
        int maxAttempts,
        BackoffStrategy backoffStrategy,
        int initialRetryDelaySeconds,
        int maximumRetryDelaySeconds,
        DateTime utcNow)
    {
        Name = NormalizeName(name);
        DisplayName = displayName.Trim();
        Description = description?.Trim();
        ProcessingMode = processingMode;
        MaxConcurrency = maxConcurrency;
        BatchSize = batchSize;
        LeaseSeconds = leaseSeconds;
        HeartbeatSeconds = heartbeatSeconds;
        MaxAttempts = maxAttempts;
        BackoffStrategy = backoffStrategy;
        InitialRetryDelaySeconds = initialRetryDelaySeconds;
        MaximumRetryDelaySeconds = maximumRetryDelaySeconds;
        IsEnabled = true;
        CreatedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
        ValidateConfiguration();
    }

    public string Name { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public ProcessingMode ProcessingMode { get; private set; }
    public bool IsEnabled { get; private set; }
    public bool IsPaused { get; private set; }
    public int MaxConcurrency { get; private set; }
    public int BatchSize { get; private set; }
    public int LeaseSeconds { get; private set; }
    public int HeartbeatSeconds { get; private set; }
    public int MaxAttempts { get; private set; }
    public BackoffStrategy BackoffStrategy { get; private set; }
    public int InitialRetryDelaySeconds { get; private set; }
    public int MaximumRetryDelaySeconds { get; private set; }
    public int PayloadLimitBytes { get; private set; } = 262_144;
    public int HotRetentionDays { get; private set; } = 7;
    public int ArchiveRetentionDays { get; private set; } = 90;

    public static QueueDefinition Create(
        string name,
        string displayName,
        string? description,
        ProcessingMode processingMode,
        int maxConcurrency,
        int batchSize,
        int leaseSeconds,
        int heartbeatSeconds,
        int maxAttempts,
        BackoffStrategy backoffStrategy,
        int initialRetryDelaySeconds,
        int maximumRetryDelaySeconds,
        DateTime utcNow) =>
        new(name, displayName, description, processingMode, maxConcurrency, batchSize,
            leaseSeconds, heartbeatSeconds, maxAttempts, backoffStrategy,
            initialRetryDelaySeconds, maximumRetryDelaySeconds, EnsureUtc(utcNow));

    public void Update(
        string displayName,
        string? description,
        int maxConcurrency,
        int batchSize,
        int leaseSeconds,
        int heartbeatSeconds,
        int maxAttempts,
        BackoffStrategy backoffStrategy,
        int initialRetryDelaySeconds,
        int maximumRetryDelaySeconds,
        int payloadLimitBytes,
        int hotRetentionDays,
        int archiveRetentionDays,
        DateTime utcNow)
    {
        DisplayName = displayName.Trim();
        Description = description?.Trim();
        MaxConcurrency = maxConcurrency;
        BatchSize = batchSize;
        LeaseSeconds = leaseSeconds;
        HeartbeatSeconds = heartbeatSeconds;
        MaxAttempts = maxAttempts;
        BackoffStrategy = backoffStrategy;
        InitialRetryDelaySeconds = initialRetryDelaySeconds;
        MaximumRetryDelaySeconds = maximumRetryDelaySeconds;
        PayloadLimitBytes = payloadLimitBytes;
        HotRetentionDays = hotRetentionDays;
        ArchiveRetentionDays = archiveRetentionDays;
        UpdatedAtUtc = EnsureUtc(utcNow);
        ValidateConfiguration();
    }

    public void Pause(DateTime utcNow)
    {
        IsPaused = true;
        UpdatedAtUtc = EnsureUtc(utcNow);
    }

    public void Resume(DateTime utcNow)
    {
        IsPaused = false;
        UpdatedAtUtc = EnsureUtc(utcNow);
    }

    public void SetEnabled(bool enabled, DateTime utcNow)
    {
        IsEnabled = enabled;
        UpdatedAtUtc = EnsureUtc(utcNow);
    }

    public static string NormalizeName(string name)
    {
        var normalized = name.Trim().ToUpperInvariant();
        if (!NamePattern().IsMatch(normalized))
        {
            throw new ArgumentException(
                "Queue name must be 3-100 characters and contain only A-Z, 0-9, dot, underscore, or hyphen.",
                nameof(name));
        }

        return normalized;
    }

    private void ValidateConfiguration()
    {
        if (string.IsNullOrWhiteSpace(DisplayName) || DisplayName.Length > 150)
            throw new ArgumentException("Display name is required and cannot exceed 150 characters.");
        if (MaxConcurrency is < 1 or > 10_000)
            throw new ArgumentOutOfRangeException(nameof(MaxConcurrency));
        if (BatchSize is < 1 or > 1_000)
            throw new ArgumentOutOfRangeException(nameof(BatchSize));
        if (LeaseSeconds is < 15 or > 86_400)
            throw new ArgumentOutOfRangeException(nameof(LeaseSeconds));
        if (HeartbeatSeconds < 5 || HeartbeatSeconds * 3 > LeaseSeconds)
            throw new ArgumentException("Heartbeat must be at least 5 seconds and no more than one third of the lease.");
        if (MaxAttempts is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(MaxAttempts));
        if (InitialRetryDelaySeconds is < 1 or > 86_400 ||
            MaximumRetryDelaySeconds < InitialRetryDelaySeconds)
            throw new ArgumentException("Retry delay range is invalid.");
        if (PayloadLimitBytes is < 1_024 or > 1_048_576)
            throw new ArgumentOutOfRangeException(nameof(PayloadLimitBytes));
        if (HotRetentionDays is < 1 or > 365 || ArchiveRetentionDays < HotRetentionDays)
            throw new ArgumentException("Retention range is invalid.");
    }

    private static DateTime EnsureUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc
            ? value
            : throw new ArgumentException("DateTime value must be UTC.");

    [GeneratedRegex("^[A-Z][A-Z0-9._-]{2,99}$", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
