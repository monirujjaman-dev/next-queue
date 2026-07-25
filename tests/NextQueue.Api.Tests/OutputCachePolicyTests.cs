using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NextQueue.Api.Infrastructure;

namespace NextQueue.Api.Tests;

public sealed class OutputCachePolicyTests
{
    [Fact]
    public void AuthenticatedGet_IsCacheable()
    {
        var context = CreateContext(
            HttpMethods.Get,
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, "VIEWER"));

        Assert.True(AuthenticatedOutputCachePolicy.CanCacheRequest(context));
    }

    [Fact]
    public void AnonymousOrMutatingRequest_IsNotCacheable()
    {
        var anonymous = new DefaultHttpContext();
        anonymous.Request.Method = HttpMethods.Get;
        var authenticatedPost = CreateContext(
            HttpMethods.Post,
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()));

        Assert.False(AuthenticatedOutputCachePolicy.CanCacheRequest(anonymous));
        Assert.False(
            AuthenticatedOutputCachePolicy.CanCacheRequest(authenticatedPost));
    }

    [Fact]
    public void RoleCacheKey_IsStableAndIdentityIndependent()
    {
        var first = CreateContext(
            HttpMethods.Get,
            new Claim(ClaimTypes.NameIdentifier, "first"),
            new Claim(ClaimTypes.Role, "VIEWER"),
            new Claim(ClaimTypes.Role, "AUDITOR"));
        var second = CreateContext(
            HttpMethods.Get,
            new Claim(ClaimTypes.NameIdentifier, "second"),
            new Claim(ClaimTypes.Role, "AUDITOR"),
            new Claim(ClaimTypes.Role, "VIEWER"));

        var firstKey = AuthenticatedOutputCachePolicy.GetRoleCacheKey(first.User);
        var secondKey = AuthenticatedOutputCachePolicy.GetRoleCacheKey(second.User);

        Assert.Equal("AUDITOR|VIEWER", firstKey);
        Assert.Equal(firstKey, secondKey);
    }

    private static DefaultHttpContext CreateContext(
        string method,
        params Claim[] claims)
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(claims, authenticationType: "TEST"))
        };
        context.Request.Method = method;
        return context;
    }
}
