using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NextQueue.Api.Infrastructure;

namespace NextQueue.Api.Tests;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task ClientCancellation_IsNotReportedAsServerFailure()
    {
        var problemDetails = new RejectingProblemDetailsService();
        var handler = new GlobalExceptionHandler(
            problemDetails,
            NullLogger<GlobalExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        using var requestCancellation = new CancellationTokenSource();
        context.RequestAborted = requestCancellation.Token;
        requestCancellation.Cancel();

        var handled = await handler.TryHandleAsync(
            context,
            new OperationCanceledException(context.RequestAborted),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(499, context.Response.StatusCode);
        Assert.False(problemDetails.WasCalled);
    }

    private sealed class RejectingProblemDetailsService : IProblemDetailsService
    {
        public bool WasCalled { get; private set; }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            WasCalled = true;
            return ValueTask.FromResult(false);
        }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            WasCalled = true;
            return ValueTask.CompletedTask;
        }
    }
}
