using NextQueue.Application.Abstractions;

namespace NextQueue.Application.Queues;

public sealed record GetQueuesQuery : IQuery<IReadOnlyList<QueueDefinitionModel>>;

internal sealed class GetQueuesQueryHandler(IQueueDefinitionReadRepository repository)
    : IRequestHandler<GetQueuesQuery, IReadOnlyList<QueueDefinitionModel>>
{
    public Task<IReadOnlyList<QueueDefinitionModel>> HandleAsync(
        GetQueuesQuery request,
        CancellationToken cancellationToken) =>
        repository.ListAsync(cancellationToken);
}

public sealed record GetQueueQuery(string Name) : IQuery<QueueDefinitionModel?>;

internal sealed class GetQueueQueryHandler(IQueueDefinitionReadRepository repository)
    : IRequestHandler<GetQueueQuery, QueueDefinitionModel?>
{
    public Task<QueueDefinitionModel?> HandleAsync(
        GetQueueQuery request,
        CancellationToken cancellationToken) =>
        repository.FindByNameAsync(
            NextQueue.Domain.Queues.QueueDefinition.NormalizeName(request.Name),
            cancellationToken);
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

public sealed record GetDashboardTotalsQuery : IQuery<DashboardTotals>;

internal sealed class GetDashboardTotalsQueryHandler(IQueueReadService readService)
    : IRequestHandler<GetDashboardTotalsQuery, DashboardTotals>
{
    public Task<DashboardTotals> HandleAsync(
        GetDashboardTotalsQuery request,
        CancellationToken cancellationToken) =>
        readService.GetDashboardTotalsAsync(cancellationToken);
}

public sealed record GetWorkerHealthQuery : IQuery<WorkerHealth>;

internal sealed class GetWorkerHealthQueryHandler(IQueueReadService readService)
    : IRequestHandler<GetWorkerHealthQuery, WorkerHealth>
{
    public Task<WorkerHealth> HandleAsync(
        GetWorkerHealthQuery request,
        CancellationToken cancellationToken) =>
        readService.GetWorkerHealthAsync(cancellationToken);
}

public sealed record GetQueueHealthQuery : IQuery<IReadOnlyList<QueueHealth>>;

internal sealed class GetQueueHealthQueryHandler(IQueueReadService readService)
    : IRequestHandler<GetQueueHealthQuery, IReadOnlyList<QueueHealth>>
{
    public Task<IReadOnlyList<QueueHealth>> HandleAsync(
        GetQueueHealthQuery request,
        CancellationToken cancellationToken) =>
        readService.GetQueueHealthAsync(cancellationToken);
}

public sealed record GetThroughputQuery : IQuery<IReadOnlyList<ThroughputPoint>>;

internal sealed class GetThroughputQueryHandler(IQueueReadService readService)
    : IRequestHandler<GetThroughputQuery, IReadOnlyList<ThroughputPoint>>
{
    public Task<IReadOnlyList<ThroughputPoint>> HandleAsync(
        GetThroughputQuery request,
        CancellationToken cancellationToken) =>
        readService.GetThroughputAsync(cancellationToken);
}
