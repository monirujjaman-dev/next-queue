using NextQueue.Application.Abstractions;

namespace NextQueue.Application.Queues;

public sealed record GetQueuesQuery : IQuery<IReadOnlyList<QueueDefinitionModel>>;

internal sealed class GetQueuesQueryHandler(IQueueDefinitionRepository repository)
    : IRequestHandler<GetQueuesQuery, IReadOnlyList<QueueDefinitionModel>>
{
    public async Task<IReadOnlyList<QueueDefinitionModel>> HandleAsync(
        GetQueuesQuery request,
        CancellationToken cancellationToken) =>
        (await repository.ListAsync(cancellationToken)).Select(QueueMapping.ToModel).ToList();
}

public sealed record GetQueueQuery(string Name) : IQuery<QueueDefinitionModel?>;

internal sealed class GetQueueQueryHandler(IQueueDefinitionRepository repository)
    : IRequestHandler<GetQueueQuery, QueueDefinitionModel?>
{
    public async Task<QueueDefinitionModel?> HandleAsync(
        GetQueueQuery request,
        CancellationToken cancellationToken)
    {
        var queue = await repository.FindByNameAsync(
            NextQueue.Domain.Queues.QueueDefinition.NormalizeName(request.Name),
            cancellationToken);
        return queue?.ToModel();
    }
}

public sealed record GetDashboardQuery : IQuery<DashboardSummary>;

internal sealed class GetDashboardQueryHandler(IQueueReadService readService)
    : IRequestHandler<GetDashboardQuery, DashboardSummary>
{
    public Task<DashboardSummary> HandleAsync(
        GetDashboardQuery request,
        CancellationToken cancellationToken) =>
        readService.GetDashboardAsync(cancellationToken);
}
