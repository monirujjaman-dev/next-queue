namespace NextQueue.Worker.Processing;

public sealed class WorkerOptions
{
    public const string SectionName = "Worker";
    public string InstanceName { get; init; } = "worker";
    public int MaxConcurrency { get; init; }
    public int EffectiveMaxConcurrency =>
        MaxConcurrency > 0 ? MaxConcurrency : Environment.ProcessorCount;
    public int MinimumPollMilliseconds { get; init; } = 100;
    public int MaximumPollMilliseconds { get; init; } = 5_000;
    public int QueueRefreshSeconds { get; init; } = 10;
    public int ShutdownGraceSeconds { get; init; } = 30;
}
