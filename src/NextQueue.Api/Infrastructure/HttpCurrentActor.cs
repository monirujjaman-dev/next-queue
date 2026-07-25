using System.Security.Claims;
using NextQueue.Application.Abstractions;

namespace NextQueue.Api.Infrastructure;

internal sealed class HttpCurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    private HttpContext? Context => accessor.HttpContext;
    public Guid? UserId =>
        Guid.TryParse(Context?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var value)
            ? value
            : null;
    public string Name => Context?.User.Identity?.Name ?? "ANONYMOUS";
    public string? CorrelationId => Context?.TraceIdentifier;
    public string? TraceId => System.Diagnostics.Activity.Current?.TraceId.ToString();
    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();
}
