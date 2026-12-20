using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Themia.AspNetCore.Exceptions;
using Themia.Logging;
using Themia.Logging.Abstractions;
using Themia.Mediator.Abstractions;
using Themia.Mediator.Pipelines;
using Themia.MultiTenancy;
using Themia.MultiTenancy.Abstractions;

namespace Themia.MultiTenancy.Mediator;

/// <summary>
/// Mediator pipeline behavior that enforces tenant presence: an unauthenticated principal yields
/// <see cref="UnauthorizedException"/> (HTTP 401); an authenticated principal with no resolved tenant
/// yields <see cref="ForbiddenException"/> (HTTP 403) and a warning. A request implementing
/// <see cref="ISkipTenantValidation"/> bypasses the guard, and a principal in a configured
/// <see cref="TenantGuardOptions.PrivilegedRoles"/> bypasses the tenant check. Register it to run early
/// in the pipeline (execution order follows registration order).
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public sealed class TenantGuardBehavior<TRequest, TResponse>(
    IHttpContextAccessor httpContextAccessor,
    ITenantAccessor tenantAccessor,
    IOptions<TenantGuardOptions> options,
    ILogger<TenantGuardBehavior<TRequest, TResponse>> logger,
    IOptions<ExceptionLogDetailOptions>? detail = null)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <inheritdoc />
    public async Task<TResponse> HandleAsync(
        TRequest request,
        RequestHandlerContinuation<TResponse> next,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(next);

        var skip = request is ISkipTenantValidation;
        var principal = httpContextAccessor.HttpContext?.User;

        // A resolved tenant that fails the consumer's validity check (e.g. a non-positive int id) is
        // treated as no tenant, so the guard denies it (403) rather than admitting an invalid tenant.
        var tenant = tenantAccessor.Current;
        if (tenant is not null && options.Value.TenantValidator is { } isUsable && !IsUsable(isUsable, tenant))
        {
            tenant = null;
        }

        var verdict = TenantGuard.Evaluate(principal, tenant, skip, options.Value.PrivilegedRoles);
        switch (verdict)
        {
            case TenantGuardVerdict.Allow:
                return await next(cancellationToken).ConfigureAwait(false);
            case TenantGuardVerdict.Unauthenticated:
                throw new UnauthorizedException("Authentication is required.");
            case TenantGuardVerdict.NoTenant:
                // Deliberate domain log at the decision point: carries the Mediator RequestType + roles
                // that the HTTP-boundary ProblemDetailsMiddleware (which also logs this ForbiddenException
                // at Warning) cannot see. The two are complementary and correlated by TraceId — this is
                // origin-context + boundary-mapping, not catch-rethrow double-logging.
                // No user identifier is logged (no PII); TraceId correlates this to the auth/access log.
                logger.LogWarning(
                    "Authenticated principal with no usable tenant for {RequestType} (Roles: {Roles}, TraceId: {TraceId})",
                    typeof(TRequest).Name,
                    Roles(principal),
                    Activity.Current?.Id ?? httpContextAccessor.HttpContext?.TraceIdentifier);
                throw new ForbiddenException("A tenant context is required for this request.");
            default:
                // Fail closed: only an explicit Allow proceeds. A verdict added to the enum later must
                // never slip through to next() — deny it here (mapped to 500) until handled explicitly.
                throw new InvalidOperationException($"Unhandled tenant guard verdict: {verdict}.");
        }
    }

    private static string Roles(ClaimsPrincipal? principal) =>
        principal is null ? string.Empty : string.Join(",", principal.FindAll(ClaimTypes.Role).Select(c => c.Value));

    private bool IsUsable(Func<TenantInfo, bool> validator, TenantInfo tenant)
    {
        try
        {
            return validator(tenant);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A throwing validator is a consumer bug — fail closed (treat the tenant as unusable → 403),
            // consistent with the Authorize-predicate-throws handling. OCE propagates as cancellation.
            logger.LogError(detail?.Value.IncludeExceptionDetail == true ? ex : MaskedException.From(ex), "TenantValidator threw for {RequestType}; treating the tenant as unusable.", typeof(TRequest).Name);
            return false;
        }
    }
}
