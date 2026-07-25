using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using NextQueue.Api.Infrastructure;
using NextQueue.Application.Abstractions;
using NextQueue.Application.Queues;
using NextQueue.Domain.Auditing;
using NextQueue.Domain.Queues;
using NextQueue.Infrastructure.Identity;
using NextQueue.Infrastructure.Persistence;
using NextQueue.Infrastructure.Time;

namespace NextQueue.Api.Endpoints;

internal static class NextQueueEndpoints
{
    public static IEndpointRouteBuilder MapNextQueueEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/api/v1");
        MapAuthentication(api);
        MapQueues(api);
        MapOperations(api);
        MapAdministration(api);
        return endpoints;
    }

    private static void MapAuthentication(RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");

        auth.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { token = tokens.RequestToken });
        }).AllowAnonymous();

        auth.MapPost("/login", async (
            LoginRequest request,
            HttpContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var user = string.IsNullOrWhiteSpace(request.Email) ||
                       string.IsNullOrWhiteSpace(request.Password)
                ? null
                : await userManager.FindByEmailAsync(request.Email);
            var result = user is not null && user.IsActive
                ? await signInManager.PasswordSignInAsync(
                    user, request.Password, request.RememberMe, lockoutOnFailure: true)
                : Microsoft.AspNetCore.Identity.SignInResult.Failed;

            dbContext.UserEventLogs.Add(UserEventLog.Create(
                user?.Id,
                result.Succeeded ? "LOGIN_SUCCEEDED" : "LOGIN_FAILED",
                result.Succeeded,
                result.IsLockedOut ? "Account locked." : null,
                context.TraceIdentifier,
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString(),
                DateTime.UtcNow));

            if (result.Succeeded && user is not null)
            {
                user.LastLoginAtUtc = DateTime.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
                var roles = await userManager.GetRolesAsync(user);
                return Results.Ok(ToCurrentUser(user, roles));
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return result.IsLockedOut
                ? Results.Problem(statusCode: 423, title: "Account locked")
                : Results.Problem(statusCode: 401, title: "Invalid credentials");
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireRateLimiting("login")
        .AllowAnonymous();

        auth.MapPost("/logout", async (
            HttpContext context,
            SignInManager<ApplicationUser> signInManager,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var userId = TryGetUserId(context.User);
            await signInManager.SignOutAsync();
            dbContext.UserEventLogs.Add(UserEventLog.Create(
                userId, "LOGOUT", true, null, context.TraceIdentifier,
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString(), DateTime.UtcNow));
            await dbContext.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization();

        auth.MapPost("/change-password", async (
            ChangePasswordRequest request,
            HttpContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var user = await userManager.GetUserAsync(context.User);
            if (user is null) return Results.Unauthorized();
            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                string.IsNullOrWhiteSpace(request.NewPassword))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["password"] = ["Current and new passwords are required."]
                });
            if (request.NewPassword != request.ConfirmPassword)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["confirmPassword"] = ["Passwords do not match."]
                });

            var result = await userManager.ChangePasswordAsync(
                user, request.CurrentPassword, request.NewPassword);
            dbContext.UserEventLogs.Add(UserEventLog.Create(
                user.Id,
                result.Succeeded ? "PASSWORD_CHANGED" : "PASSWORD_CHANGE_FAILED",
                result.Succeeded,
                result.Succeeded ? null : "Password policy or current password validation failed.",
                context.TraceIdentifier,
                context.Connection.RemoteIpAddress?.ToString(),
                context.Request.Headers.UserAgent.ToString(),
                DateTime.UtcNow));

            if (!result.Succeeded)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return Results.ValidationProblem(
                    result.Errors.GroupBy(x => x.Code)
                        .ToDictionary(x => x.Key, x => x.Select(y => y.Description).ToArray()));
            }

            user.MustChangePassword = false;
            await dbContext.SaveChangesAsync(cancellationToken);
            await signInManager.RefreshSignInAsync(user);
            return Results.NoContent();
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization();

        auth.MapGet("/me", async (
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager) =>
        {
            var user = await userManager.GetUserAsync(principal);
            if (user is null) return Results.Unauthorized();
            return Results.Ok(ToCurrentUser(user, await userManager.GetRolesAsync(user)));
        }).RequireAuthorization();
    }

    private static void MapQueues(RouteGroupBuilder api)
    {
        var queues = api.MapGroup("/queues").RequireAuthorization();

        queues.MapGet("/", async (
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            Results.Ok(await dispatcher.SendAsync<GetQueuesQuery, IReadOnlyList<QueueDefinitionModel>>(
                new GetQueuesQuery(), cancellationToken)))
            .CacheOutput(OutputCachePolicyNames.QueueDefinitions);

        queues.MapPost("/", async (
            CreateQueueRequest request,
            HttpContext context,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
        {
            var result = await dispatcher.SendAsync<CreateQueueCommand, QueueDefinitionModel>(
                new CreateQueueCommand(
                    request.Name, request.DisplayName, request.Description, request.ProcessingMode,
                    request.MaxConcurrency, request.BatchSize, request.LeaseSeconds,
                    request.HeartbeatSeconds, request.MaxAttempts, request.BackoffStrategy,
                    request.InitialRetryDelaySeconds, request.MaximumRetryDelaySeconds),
                cancellationToken);
            context.Response.Headers.ETag = QuoteEtag(result.RowVersion);
            return Results.Created($"/api/v1/queues/{result.Name}", result);
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .AddEndpointFilter<QueueOutputCacheEvictionFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        queues.MapGet("/{queueName}", async (
            string queueName,
            HttpContext context,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
        {
            var result = await dispatcher.SendAsync<GetQueueQuery, QueueDefinitionModel?>(
                new GetQueueQuery(queueName), cancellationToken);
            if (result is null) return Results.NotFound();
            context.Response.Headers.ETag = QuoteEtag(result.RowVersion);
            return Results.Ok(result);
        })
        .CacheOutput(OutputCachePolicyNames.QueueDefinitions);

        queues.MapPut("/{queueName}", async (
            string queueName,
            UpdateQueueRequest request,
            HttpContext context,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
        {
            var ifMatch = context.Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(ifMatch))
                return Results.Problem(
                    statusCode: StatusCodes.Status428PreconditionRequired,
                    title: "If-Match is required.");

            var result = await dispatcher.SendAsync<UpdateQueueCommand, QueueDefinitionModel>(
                new UpdateQueueCommand(
                    queueName,
                    ifMatch.Trim().Trim('"'),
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
                    request.ArchiveRetentionDays),
                cancellationToken);
            context.Response.Headers.ETag = QuoteEtag(result.RowVersion);
            return Results.Ok(result);
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .AddEndpointFilter<QueueOutputCacheEvictionFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        queues.MapDelete("/{queueName}", async (
            string queueName,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            await dispatcher.SendAsync<SetQueueEnabledCommand, bool>(
                new SetQueueEnabledCommand(queueName, false), cancellationToken)
                ? Results.NoContent()
                : Results.NotFound())
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .AddEndpointFilter<QueueOutputCacheEvictionFilter>()
            .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        queues.MapPost("/{queueName}/enable", async (
            string queueName,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            await dispatcher.SendAsync<SetQueueEnabledCommand, bool>(
                new SetQueueEnabledCommand(queueName, true), cancellationToken)
                ? Results.NoContent()
                : Results.NotFound())
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .AddEndpointFilter<QueueOutputCacheEvictionFilter>()
            .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        queues.MapPost("/{queueName}/pause", async (
            string queueName,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            await dispatcher.SendAsync<SetQueuePauseCommand, bool>(
                new SetQueuePauseCommand(queueName, true), cancellationToken)
                ? Results.NoContent()
                : Results.NotFound())
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .AddEndpointFilter<QueueOutputCacheEvictionFilter>()
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Operator));

        queues.MapPost("/{queueName}/resume", async (
            string queueName,
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            await dispatcher.SendAsync<SetQueuePauseCommand, bool>(
                new SetQueuePauseCommand(queueName, false), cancellationToken)
                ? Results.NoContent()
                : Results.NotFound())
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .AddEndpointFilter<QueueOutputCacheEvictionFilter>()
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Operator));

        queues.MapPost("/{queueName}/items", EnqueueAsync)
            .RequireRateLimiting("enqueue")
            .AllowAnonymous();
    }

    private static async Task<IResult> EnqueueAsync(
        string queueName,
        EnqueueRequest request,
        HttpContext context,
        IApiClientService apiClientService,
        IAntiforgery antiforgery,
        IRequestDispatcher dispatcher,
        CancellationToken cancellationToken)
    {
        Guid producerId;
        var apiKey = context.Request.Headers["X-API-Key"].ToString();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            var client = await apiClientService.AuthenticateAsync(
                apiKey, queueName, requiresEnqueue: true, cancellationToken);
            if (client is null) return Results.Unauthorized();
            producerId = client.ClientId;
        }
        else
        {
            if (context.User.Identity?.IsAuthenticated != true ||
                !(context.User.IsInRole(ApplicationRoles.Admin) ||
                  context.User.IsInRole(ApplicationRoles.Operator)))
                return Results.Unauthorized();
            await antiforgery.ValidateRequestAsync(context);
            producerId = TryGetUserId(context.User)!.Value;
        }

        var idempotencyKey = context.Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return Results.Problem(
                statusCode: 400,
                title: "Idempotency-Key header is required.");

        var result = await dispatcher.SendAsync<EnqueueQueueItemCommand, EnqueueResult>(
            new EnqueueQueueItemCommand(
                producerId, queueName, request.MessageType, request.SchemaVersion,
                request.Payload.GetRawText(), idempotencyKey,
                request.CorrelationId ?? context.TraceIdentifier,
                request.Priority, request.AvailableAtUtc),
            cancellationToken);
        return result.IsDuplicate
            ? Results.Ok(result)
            : Results.Accepted($"/api/v1/items/{result.QueueItemId}", result);
    }

    private static void MapOperations(RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", async (
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            Results.Ok(await dispatcher.SendAsync<GetDashboardQuery, DashboardSummary>(
                new GetDashboardQuery(), cancellationToken)))
            .RequireAuthorization()
            .CacheOutput(OutputCachePolicyNames.Dashboard);

        var dashboard = api.MapGroup("/dashboard").RequireAuthorization();
        dashboard.MapGet("/totals", async (
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            Results.Ok(await dispatcher.SendAsync<GetDashboardTotalsQuery, DashboardTotals>(
                new GetDashboardTotalsQuery(), cancellationToken)))
            .CacheOutput(OutputCachePolicyNames.Dashboard);
        dashboard.MapGet("/workers", async (
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            Results.Ok(await dispatcher.SendAsync<GetWorkerHealthQuery, WorkerHealth>(
                new GetWorkerHealthQuery(), cancellationToken)))
            .CacheOutput(OutputCachePolicyNames.Dashboard);
        dashboard.MapGet("/queues", async (
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            Results.Ok(await dispatcher.SendAsync<GetQueueHealthQuery, IReadOnlyList<QueueHealth>>(
                new GetQueueHealthQuery(), cancellationToken)))
            .CacheOutput(OutputCachePolicyNames.Dashboard);
        dashboard.MapGet("/throughput", async (
            IRequestDispatcher dispatcher,
            CancellationToken cancellationToken) =>
            Results.Ok(await dispatcher.SendAsync<GetThroughputQuery, IReadOnlyList<ThroughputPoint>>(
                new GetThroughputQuery(), cancellationToken)))
            .CacheOutput(OutputCachePolicyNames.Dashboard);

        var items = api.MapGroup("/items").RequireAuthorization();
        items.MapGet("/", async (
            string? queueName,
            QueueItemStatus? status,
            string? messageType,
            string? correlationId,
            DateTime? fromUtc,
            DateTime? toUtc,
            long? beforeId,
            int? take,
            IQueueReadService readService,
            CancellationToken cancellationToken) =>
            Results.Ok(await readService.SearchItemsAsync(
                new QueueItemSearch(
                    queueName, status, messageType, correlationId, fromUtc, toUtc,
                    beforeId, take ?? 50),
                cancellationToken)));

        items.MapGet("/{publicId:guid}", async (
            Guid publicId,
            HttpContext context,
            ClaimsPrincipal principal,
            IQueueReadService readService,
            CancellationToken cancellationToken) =>
        {
            var includePayload =
                principal.IsInRole(ApplicationRoles.Admin) ||
                principal.IsInRole(ApplicationRoles.Operator) ||
                principal.IsInRole(ApplicationRoles.Auditor);
            var result = await readService.GetItemAsync(publicId, includePayload, cancellationToken);
            if (result is null) return Results.NotFound();
            context.Response.Headers.ETag = QuoteEtag(result.RowVersion);
            return Results.Ok(result);
        });

        items.MapPut("/{publicId:guid}", async (
            Guid publicId,
            UpdateQueueItemRequest request,
            HttpContext context,
            IRequestDispatcher dispatcher,
            IQueueReadService readService,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var ifMatch = context.Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(ifMatch))
                return Results.Problem(
                    statusCode: StatusCodes.Status428PreconditionRequired,
                    title: "If-Match is required.");

            await dispatcher.SendAsync<UpdatePendingQueueItemCommand, bool>(
                new UpdatePendingQueueItemCommand(
                    publicId,
                    ifMatch.Trim().Trim('"'),
                    request.Payload.GetRawText(),
                    request.CorrelationId,
                    request.Priority,
                    request.AvailableAtUtc),
                cancellationToken);
            await AddUserEventAsync(
                dbContext,
                context,
                "QUEUE_ITEM_UPDATED",
                true,
                publicId.ToString(),
                cancellationToken);

            var result = await readService.GetItemAsync(
                publicId,
                includePayload: true,
                cancellationToken);
            if (result is null) return Results.NotFound();
            context.Response.Headers.ETag = QuoteEtag(result.RowVersion);
            return Results.Ok(result);
        })
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Operator));

        items.MapPost("/{publicId:guid}/cancel", async (
            Guid publicId,
            HttpContext context,
            IQueueOperations operations,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (!await operations.RequestCancellationAsync(publicId, cancellationToken))
                return Results.NotFound();
            await AddUserEventAsync(
                dbContext, context, "QUEUE_ITEM_CANCELLED", true, publicId.ToString(),
                cancellationToken);
            return Results.NoContent();
        })
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Operator));

        items.MapPost("/{publicId:guid}/replay", async (
            Guid publicId,
            HttpContext context,
            ClaimsPrincipal principal,
            IQueueOperations operations,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var replayId = await operations.ReplayDeadLetterAsync(
                publicId, principal.Identity?.Name ?? "UNKNOWN", cancellationToken);
            if (!replayId.HasValue) return Results.NotFound();
            await AddUserEventAsync(
                dbContext,
                context,
                "DEAD_LETTER_REPLAYED",
                true,
                $"{publicId}->{replayId.Value}",
                cancellationToken);
            return Results.Accepted(
                $"/api/v1/items/{replayId.Value}",
                new { queueItemId = replayId });
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(
            ApplicationRoles.Admin, ApplicationRoles.Operator));

        api.MapGet("/workers", async (
            IQueueReadService readService,
            CancellationToken cancellationToken) =>
            Results.Ok(await readService.GetWorkersAsync(cancellationToken)))
            .RequireAuthorization()
            .CacheOutput(OutputCachePolicyNames.Operational);

        api.MapGet("/schedules", () => Results.Ok(new[]
        {
            new { name = "RECOVER_EXPIRED_LEASES", cron = "0 * * * * *", enabled = true, owner = "TickerQ" },
            new { name = "ROLLUP_QUEUE_METRICS", cron = "15 * * * * *", enabled = true, owner = "TickerQ" },
            new { name = "ARCHIVE_TERMINAL_ITEMS", cron = "0 5 * * * *", enabled = true, owner = "TickerQ" },
            new { name = "PURGE_EXPIRED_ARCHIVE", cron = "0 30 2 * * *", enabled = true, owner = "TickerQ" }
        }))
            .RequireAuthorization()
            .CacheOutput(OutputCachePolicyNames.Reference);

        api.MapGet("/system/time-zone", (SystemTimeZone timeZone) =>
            Results.Ok(new
            {
                windowsId = timeZone.WindowsId,
                ianaId = timeZone.IanaId,
                currentUtc = DateTime.UtcNow
            }))
            .RequireAuthorization()
            .CacheOutput(OutputCachePolicyNames.Operational);
    }

    private static void MapAdministration(RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin");

        admin.MapGet("/audit-logs", async (
            int? take,
            long? beforeId,
            IQueueReadService readService,
            CancellationToken cancellationToken) =>
            Results.Ok(await readService.GetAuditLogAsync(take ?? 50, beforeId, cancellationToken)))
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Auditor));

        admin.MapGet("/audit-logs/{id:long}", async (
            long id,
            IQueueReadService readService,
            CancellationToken cancellationToken) =>
        {
            var result = await readService.GetAuditLogDetailAsync(id, cancellationToken);
            return result is null ? Results.NotFound() : Results.Ok(result);
        })
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Auditor));

        admin.MapGet("/user-events", async (
            int? take,
            long? beforeId,
            IQueueReadService readService,
            CancellationToken cancellationToken) =>
            Results.Ok(await readService.GetUserEventsAsync(take ?? 50, beforeId, cancellationToken)))
            .RequireAuthorization(policy => policy.RequireRole(
                ApplicationRoles.Admin, ApplicationRoles.Auditor));

        admin.MapPost("/api-clients", async (
            CreateApiClientRequest request,
            HttpContext context,
            IApiClientService service,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var result = await service.CreateAsync(
                request.Name, request.QueueNames, request.ExpiresAtUtc, cancellationToken);
            await AddUserEventAsync(
                dbContext, context, "API_KEY_CREATED", true, result.ClientId.ToString(),
                cancellationToken);
            return Results.Ok(result);
        })
            .AddEndpointFilter<AntiforgeryEndpointFilter>()
            .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapGet("/api-clients", async (
            IApiClientService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(cancellationToken)))
            .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapPut("/api-clients/{clientId:guid}/queue-scopes", async (
            Guid clientId,
            UpdateApiClientQueueScopesRequest request,
            HttpContext context,
            IApiClientService service,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var ifMatch = context.Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(ifMatch))
                return Results.Problem(
                    statusCode: StatusCodes.Status428PreconditionRequired,
                    title: "If-Match is required.");

            var result = await service.UpdateQueueScopesAsync(
                clientId,
                request.QueueNames,
                ifMatch.Trim().Trim('"'),
                cancellationToken);
            if (result is null) return Results.NotFound();

            await AddUserEventAsync(
                dbContext,
                context,
                "API_KEY_QUEUE_SCOPES_UPDATED",
                true,
                clientId.ToString(),
                cancellationToken);
            context.Response.Headers.ETag = QuoteEtag(result.RowVersion);
            return Results.Ok(result);
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapPost("/api-clients/{clientId:guid}/rotate", async (
            Guid clientId,
            RotateApiClientRequest request,
            HttpContext context,
            IApiClientService service,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var result = await service.RotateAsync(
                clientId, request.ExpiresAtUtc, cancellationToken);
            if (result is null) return Results.NotFound();
            await AddUserEventAsync(
                dbContext, context, "API_KEY_ROTATED", true, clientId.ToString(),
                cancellationToken);
            return Results.Ok(result);
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapDelete("/api-clients/{clientId:guid}", async (
            Guid clientId,
            HttpContext context,
            IApiClientService service,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (!await service.DisableAsync(clientId, cancellationToken))
                return Results.NotFound();
            await AddUserEventAsync(
                dbContext, context, "API_KEY_DISABLED", true, clientId.ToString(),
                cancellationToken);
            return Results.NoContent();
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapGet("/users", async (
            UserManager<ApplicationUser> userManager,
            CancellationToken cancellationToken) =>
        {
            var users = await userManager.Users
                .OrderBy(x => x.Email)
                .ToListAsync(cancellationToken);
            var result = new List<object>(users.Count);
            foreach (var user in users)
            {
                result.Add(new
                {
                    user.Id,
                    user.Email,
                    user.DisplayName,
                    user.IsActive,
                    user.MustChangePassword,
                    user.LastLoginAtUtc,
                    user.CreatedAtUtc,
                    Roles = await userManager.GetRolesAsync(user)
                });
            }
            return Results.Ok(result);
        }).RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapPost("/users", async (
            CreateUserRequest request,
            HttpContext context,
            UserManager<ApplicationUser> userManager,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.DisplayName) ||
                request.DisplayName.Trim().Length > 150 ||
                string.IsNullOrWhiteSpace(request.TemporaryPassword) ||
                request.Roles is null ||
                request.Roles.Count == 0 ||
                request.Roles.Any(role => !ApplicationRoles.All.Contains(role)))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["user"] = ["Email, display name, temporary password, and at least one known role are required."]
                });

            var user = new ApplicationUser
            {
                Id = Guid.CreateVersion7(),
                Email = request.Email.Trim(),
                UserName = request.Email.Trim(),
                EmailConfirmed = true,
                DisplayName = request.DisplayName.Trim(),
                IsActive = true,
                MustChangePassword = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            var result = await userManager.CreateAsync(user, request.TemporaryPassword);
            if (!result.Succeeded) return Results.ValidationProblem(
                result.Errors.GroupBy(x => x.Code)
                    .ToDictionary(x => x.Key, x => x.Select(y => y.Description).ToArray()));
            await userManager.AddToRolesAsync(user, request.Roles);
            await AddUserEventAsync(
                dbContext, context, "USER_CREATED", true, user.Id.ToString(),
                cancellationToken);
            return Results.Created($"/api/v1/admin/users/{user.Id}", new { user.Id });
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapPut("/users/{userId:guid}/roles", async (
            Guid userId,
            UpdateUserRolesRequest request,
            HttpContext context,
            UserManager<ApplicationUser> userManager,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var roles = request.Roles?
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? [];
            if (roles.Length == 0 || roles.Any(role => !ApplicationRoles.All.Contains(role)))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["roles"] = ["Select one or more known roles."]
                });
            if (TryGetUserId(context.User) == userId &&
                !roles.Contains(ApplicationRoles.Admin))
                return Results.Problem(
                    statusCode: 409,
                    title: "Cannot remove your own administrator role.");

            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null) return Results.NotFound();
            var before = await userManager.GetRolesAsync(user);
            var remove = before.Except(roles, StringComparer.OrdinalIgnoreCase).ToArray();
            var add = roles.Except(before, StringComparer.OrdinalIgnoreCase).ToArray();
            if (remove.Length > 0)
            {
                var removal = await userManager.RemoveFromRolesAsync(user, remove);
                if (!removal.Succeeded)
                    return Results.ValidationProblem(removal.Errors
                        .GroupBy(x => x.Code)
                        .ToDictionary(x => x.Key, x => x.Select(y => y.Description).ToArray()));
            }
            if (add.Length > 0)
            {
                var addition = await userManager.AddToRolesAsync(user, add);
                if (!addition.Succeeded)
                    return Results.ValidationProblem(addition.Errors
                        .GroupBy(x => x.Code)
                        .ToDictionary(x => x.Key, x => x.Select(y => y.Description).ToArray()));
            }

            dbContext.AuditLogs.Add(AuditLog.Create(
                TryGetUserId(context.User),
                context.User.Identity?.Name ?? "UNKNOWN",
                "ROLE_ASSIGNMENT",
                nameof(ApplicationUser),
                userId.ToString(),
                System.Text.Json.JsonSerializer.Serialize(new { Roles = before }),
                System.Text.Json.JsonSerializer.Serialize(new { Roles = roles }),
                context.TraceIdentifier,
                System.Diagnostics.Activity.Current?.TraceId.ToString(),
                context.Connection.RemoteIpAddress?.ToString(),
                DateTime.UtcNow));
            await AddUserEventAsync(
                dbContext, context, "USER_ROLES_CHANGED", true, userId.ToString(),
                cancellationToken);
            return Results.NoContent();
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));

        admin.MapPost("/users/{userId:guid}/{action:regex(^(enable|disable)$)}", async (
            Guid userId,
            string action,
            HttpContext context,
            UserManager<ApplicationUser> userManager,
            NextQueueDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            if (TryGetUserId(context.User) == userId && action == "disable")
                return Results.Problem(
                    statusCode: 409,
                    title: "Cannot disable your own account.");
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null) return Results.NotFound();
            user.IsActive = action == "enable";
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return Results.ValidationProblem(result.Errors
                    .GroupBy(x => x.Code)
                    .ToDictionary(x => x.Key, x => x.Select(y => y.Description).ToArray()));
            await AddUserEventAsync(
                dbContext,
                context,
                user.IsActive ? "USER_ENABLED" : "USER_DISABLED",
                true,
                userId.ToString(),
                cancellationToken);
            return Results.NoContent();
        })
        .AddEndpointFilter<AntiforgeryEndpointFilter>()
        .RequireAuthorization(policy => policy.RequireRole(ApplicationRoles.Admin));
    }

    private static Guid? TryGetUserId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static string QuoteEtag(string rowVersion) => $"\"{rowVersion}\"";

    private static async Task AddUserEventAsync(
        NextQueueDbContext dbContext,
        HttpContext context,
        string eventType,
        bool succeeded,
        string? detail,
        CancellationToken cancellationToken)
    {
        dbContext.UserEventLogs.Add(UserEventLog.Create(
            TryGetUserId(context.User),
            eventType,
            succeeded,
            detail,
            context.TraceIdentifier,
            context.Connection.RemoteIpAddress?.ToString(),
            context.Request.Headers.UserAgent.ToString(),
            DateTime.UtcNow));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static object ToCurrentUser(ApplicationUser user, IEnumerable<string> roles) => new
    {
        user.Id,
        user.Email,
        user.DisplayName,
        user.MustChangePassword,
        roles
    };

    private sealed record LoginRequest(string Email, string Password, bool RememberMe);

    private sealed record ChangePasswordRequest(
        string CurrentPassword,
        string NewPassword,
        string ConfirmPassword);

    private sealed record CreateQueueRequest(
        string Name,
        string DisplayName,
        string? Description,
        ProcessingMode ProcessingMode = ProcessingMode.AtLeastOnce,
        int MaxConcurrency = 8,
        int BatchSize = 8,
        int LeaseSeconds = 120,
        int HeartbeatSeconds = 30,
        int MaxAttempts = 5,
        BackoffStrategy BackoffStrategy = BackoffStrategy.Exponential,
        int InitialRetryDelaySeconds = 10,
        int MaximumRetryDelaySeconds = 900);

    private sealed record EnqueueRequest(
        string MessageType,
        int SchemaVersion,
        System.Text.Json.JsonElement Payload,
        string? CorrelationId,
        short Priority = 50,
        DateTime? AvailableAtUtc = null);

    private sealed record UpdateQueueRequest(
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
        int ArchiveRetentionDays);

    private sealed record UpdateQueueItemRequest(
        System.Text.Json.JsonElement Payload,
        string? CorrelationId,
        short Priority,
        DateTime AvailableAtUtc);

    private sealed record CreateApiClientRequest(
        string Name,
        IReadOnlyCollection<string> QueueNames,
        DateTime? ExpiresAtUtc);

    private sealed record UpdateApiClientQueueScopesRequest(
        IReadOnlyCollection<string> QueueNames);

    private sealed record RotateApiClientRequest(DateTime? ExpiresAtUtc);

    private sealed record CreateUserRequest(
        string Email,
        string DisplayName,
        string TemporaryPassword,
        IReadOnlyCollection<string> Roles);

    private sealed record UpdateUserRolesRequest(IReadOnlyCollection<string> Roles);
}
