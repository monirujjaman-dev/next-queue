namespace NextQueue.Infrastructure.Caching;

public sealed class HybridRepositoryCacheOptions
{
    public const string SectionName = "Caching:Hybrid";

    public bool Enabled { get; set; } = true;
    public int ExpirationSeconds { get; set; } = 300;
    public int LocalExpirationSeconds { get; set; } = 30;
    public int MaximumPayloadBytes { get; set; } = 1_048_576;
    public int MaximumKeyLength { get; set; } = 512;
}

internal static class QueueDefinitionCacheNames
{
    public const string AllTag = "next-queue:queue-definitions";
    public const string ListKey = "next-queue:repository:queue-definitions:list";

    public static string ByNameKey(string normalizedName) =>
        $"next-queue:repository:queue-definitions:name:{normalizedName}";

    public static string ByNameTag(string normalizedName) =>
        $"next-queue:queue-definition:{normalizedName}";
}
