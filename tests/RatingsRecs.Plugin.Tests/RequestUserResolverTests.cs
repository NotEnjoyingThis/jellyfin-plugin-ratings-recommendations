using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.RatingsRecs.Api;
using Jellyfin.Plugin.RatingsRecs.Compat;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace RatingsRecs.Plugin.Tests;

// docs/REVIEW.md QUAL-10: who may act on which user (every endpoint goes through this resolver).
public class RequestUserResolverTests
{
    private static readonly User Alice = NewUser("alice");
    private static readonly User Bob = NewUser("bob");
    private static readonly User Admin = NewUser("admin");

    public static TheoryData<string, string?, string?> Cases => new()
    {
        // caller, requested user, expected result (null = refused)
        { "alice", null, "alice" },
        { "alice", "alice", "alice" },
        { "alice", "bob", null },
        { "admin", "bob", "bob" },
        { "apikey", "bob", "bob" },
        { "apikey", null, null },
        { "admin", "nobody", null },
    };

    public static TheoryData<string, string?, int?> ControllerCases => new()
    {
        // caller, requested user, expected status (null = the user is resolved)
        { "alice", null, null },
        { "alice", "bob", 403 },
        { "admin", "bob", null },
        { "apikey", null, 400 },
        { "admin", "nobody", 404 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task OnlyAdministratorsAndApiKeysActOnOtherUsers(string caller, string? requested, string? expected)
    {
        var auth = caller == "apikey" ? new AuthorizationInfo { IsApiKey = true } : new AuthorizationInfo { User = ByName(caller) };
        var resolver = new RequestUserResolver(new FixedAuth(auth), new Users());
        Guid? requestedId = requested is null ? null : ByName(requested)?.Id ?? Guid.NewGuid();

        var user = await resolver.ResolveAsync(new DefaultHttpContext(), requestedId);

        Assert.Equal(expected, user?.Username);
    }

    // docs/REVIEW-2.md C-3: the controller variant applies the same rule and says why it refused.
    [Theory]
    [MemberData(nameof(ControllerCases))]
    public async Task ControllerVariant_RefusesWithTheRightStatus(string caller, string? requested, int? expected)
    {
        var resolver = new RequestUserResolver(new FixedAuth(Auth(caller)), new Users());
        var controller = new EmptyController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { RequestServices = new ServiceCollection().AddMvcCore().Services.BuildServiceProvider() },
            },
        };
        Guid? requestedId = requested is null ? null : ByName(requested)?.Id ?? Guid.NewGuid();

        var (user, error) = await resolver.ResolveAsync(controller, requestedId);

        Assert.Equal(expected, (error as ObjectResult)?.StatusCode);
        Assert.Equal(expected is null, user is not null);
    }

    [Theory]
    [InlineData("alice", false)]
    [InlineData("admin", true)]
    [InlineData("apikey", true)]
    public async Task IsAdministrator_AcceptsAdministratorsAndApiKeys(string caller, bool expected)
    {
        var resolver = new RequestUserResolver(new FixedAuth(Auth(caller)), new Users());

        Assert.Equal(expected, await resolver.IsAdministratorAsync(new DefaultHttpContext()));
    }

    private static AuthorizationInfo Auth(string caller) => caller == "apikey" ? new AuthorizationInfo { IsApiKey = true } : new AuthorizationInfo { User = ByName(caller) };

    private static User? ByName(string name) => new[] { Alice, Bob, Admin }.FirstOrDefault(u => u.Username == name);

    private static User NewUser(string name) => new(name, "Jellyfin.Server.Implementations.Users.DefaultAuthenticationProvider", "Jellyfin.Server.Implementations.Users.DefaultPasswordResetProvider");

    private sealed class EmptyController : ControllerBase
    {
    }

    private sealed class FixedAuth(AuthorizationInfo info) : IAuthorizationContext
    {
        public Task<AuthorizationInfo> GetAuthorizationInfo(HttpContext requestContext) => Task.FromResult(info);

        public Task<AuthorizationInfo> GetAuthorizationInfo(HttpRequest requestContext) => Task.FromResult(info);
    }

    private sealed class Users : IUserGateway
    {
        public User? GetUser(Guid id) => new[] { Alice, Bob, Admin }.FirstOrDefault(u => u.Id == id);

        public IReadOnlyList<User> GetUsers() => [Alice, Bob, Admin];

        public bool IsAdministrator(User user) => ReferenceEquals(user, Admin);
    }
}
