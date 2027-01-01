using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MoissonMontreal.Api.Authorization;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class PermissionTests(PermissionsApiFactory factory) : IClassFixture<PermissionsApiFactory>
{
    private const string ProtectedEndpoint = "/test/permissions/approve-receipts-level-1";

    private static readonly string[] AllPermissions =
    [
        Permissions.ManageDonations, Permissions.ManageDonors, Permissions.ManageReceipts,
        Permissions.ApproveReceiptsLevel1, Permissions.ApproveReceiptsLevel2, Permissions.ApproveReceiptsLevel3,
        Permissions.ViewHistory, Permissions.ExportData,
        Permissions.ManageAccounts, Permissions.ManagePriceGrid, Permissions.ManageQualityPercentages,
    ];

    private static readonly Dictionary<string, string[]> PrdPermissionsByRole = new()
    {
        [RoleCodes.Philanthropy] = [Permissions.ManageDonations, Permissions.ManageDonors, Permissions.ManageReceipts],
        [RoleCodes.SupplyDirector] = [Permissions.ApproveReceiptsLevel1],
        [RoleCodes.Finance] = [Permissions.ApproveReceiptsLevel2, Permissions.ViewHistory, Permissions.ExportData],
        [RoleCodes.ExecutiveDirector] = [Permissions.ApproveReceiptsLevel3, Permissions.ViewHistory],
        [RoleCodes.Admin] = AllPermissions,
    };

    public static TheoryData<string, string> RolesAndPermissions()
    {
        var data = new TheoryData<string, string>();
        foreach (var role in PrdPermissionsByRole.Keys)
        {
            foreach (var permission in AllPermissions)
            {
                data.Add(role, permission);
            }
        }

        return data;
    }

    [Fact]
    public async Task RoleCodes_MatchTheRolesInTheDatabase()
    {
        await using var context = factory.CreateDbContext();

        var codes = await context.Roles.OrderBy(r => r.Id).Select(r => r.Code).ToListAsync();

        Assert.Equal([RoleCodes.Philanthropy, RoleCodes.SupplyDirector, RoleCodes.Finance, RoleCodes.Admin, RoleCodes.ExecutiveDirector], codes);
    }

    [Fact]
    public void AllPermissions_MatchesThePermissionsInAllowedRoles()
    {
        Assert.Equivalent(Permissions.AllowedRoles.Keys, AllPermissions, strict: true);
    }

    [Theory]
    [MemberData(nameof(RolesAndPermissions))]
    public async Task Policy_FollowsThePrdTable(string role, string permission)
    {
        await factory.ReplaceUsersWithAsync(role);

        var allowed = await AuthorizeAsync(permission);

        Assert.Equal(PrdPermissionsByRole[role].Contains(permission), allowed);
    }

    [Fact]
    public async Task Policy_IgnoresRolesFromTheToken()
    {
        await factory.ReplaceUsersWithAsync(RoleCodes.Philanthropy);

        var allowed = await AuthorizeAsync(Permissions.ManageAccounts, tokenRole: RoleCodes.Admin);

        Assert.False(allowed);
    }

    [Theory]
    [InlineData(RoleCodes.SupplyDirector)]
    [InlineData(RoleCodes.Admin)]
    public async Task ProtectedEndpoint_ReturnsOk_WhenRoleIsAllowed(string role)
    {
        await factory.ReplaceUsersWithAsync(role);

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(RoleCodes.Philanthropy)]
    [InlineData(RoleCodes.Finance)]
    public async Task ProtectedEndpoint_ReturnsForbidden_WhenRoleIsNotAllowed(string role)
    {
        await factory.ReplaceUsersWithAsync(role);

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_ReturnsForbidden_WhenUserHasNoAccount()
    {
        await factory.RemoveAllUsersAsync();

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_ReturnsForbidden_WhenAccessWasRemoved()
    {
        await factory.ReplaceUsersWithAsync(RoleCodes.Admin, isActive: false);

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_ReturnsUnauthorized_WhenTokenIsMissing()
    {
        await factory.ReplaceUsersWithAsync(RoleCodes.Admin);

        var response = await GetProtectedEndpointAsync(token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_LinksTheAccount_OnFirstPermissionCheck()
    {
        await factory.ReplaceUsersWithAsync(RoleCodes.SupplyDirector, isLinked: false);

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var context = factory.CreateDbContext();
        var user = await context.Users.SingleAsync();
        Assert.Equal(Guid.Parse(AuthenticatedApiFactory.ObjectId), user.EntraObjectId);
    }

    [Fact]
    public async Task ProtectedEndpoint_LinksTheAccountWithPreferredUsername_WhenTokenHasNoEmail()
    {
        await factory.ReplaceUsersWithAsync(
            RoleCodes.SupplyDirector, isLinked: false, email: AuthenticatedApiFactory.PreferredUsername);

        var response = await GetProtectedEndpointAsync(factory.CreateToken(email: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var context = factory.CreateDbContext();
        var user = await context.Users.SingleAsync();
        Assert.Equal(Guid.Parse(AuthenticatedApiFactory.ObjectId), user.EntraObjectId);
    }

    [Fact]
    public async Task ProtectedEndpoint_LinksTheAccountButReturnsForbidden_WhenAccountIsInactive()
    {
        await factory.ReplaceUsersWithAsync(RoleCodes.SupplyDirector, isActive: false, isLinked: false);

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var context = factory.CreateDbContext();
        var user = await context.Users.SingleAsync();
        Assert.Equal(Guid.Parse(AuthenticatedApiFactory.ObjectId), user.EntraObjectId);
    }

    [Fact]
    public async Task ProtectedEndpoint_ReturnsForbidden_WhenEmailIsLinkedToAnotherMicrosoftAccount()
    {
        var otherObjectId = Guid.NewGuid();
        await factory.ReplaceUsersWithAsync(RoleCodes.SupplyDirector, linkedObjectId: otherObjectId);

        var response = await GetProtectedEndpointAsync(factory.CreateToken());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var context = factory.CreateDbContext();
        var user = await context.Users.SingleAsync();
        Assert.Equal(otherObjectId, user.EntraObjectId);
    }

    [Fact]
    public async Task UserLookup_QueriesTheDatabaseOncePerRequest()
    {
        await factory.ReplaceUsersWithAsync(RoleCodes.Philanthropy);
        var principal = CreatePrincipal();

        using (var request = factory.Services.CreateScope())
        {
            var userLookup = request.ServiceProvider.GetRequiredService<UserLookupService>();
            Assert.NotNull(await userLookup.FindActiveUserAsync(principal));

            await factory.RemoveAllUsersAsync();

            Assert.NotNull(await userLookup.FindActiveUserAsync(principal));
        }

        using (var nextRequest = factory.Services.CreateScope())
        {
            var userLookup = nextRequest.ServiceProvider.GetRequiredService<UserLookupService>();
            Assert.Null(await userLookup.FindActiveUserAsync(principal));
        }
    }

    private static ClaimsPrincipal CreatePrincipal(string? tokenRole = null)
    {
        var claims = new List<Claim>
        {
            new("oid", AuthenticatedApiFactory.ObjectId),
            new("scp", "access_as_user"),
        };
        if (tokenRole is not null)
        {
            claims.Add(new Claim("roles", tokenRole));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
    }

    private async Task<bool> AuthorizeAsync(string permission, string? tokenRole = null)
    {
        var user = CreatePrincipal(tokenRole);
        using var scope = factory.Services.CreateScope();
        var authorization = scope.ServiceProvider.GetRequiredService<IAuthorizationService>();

        var result = await authorization.AuthorizeAsync(user, permission);
        return result.Succeeded;
    }

    private async Task<HttpResponseMessage> GetProtectedEndpointAsync(string? token)
    {
        using var client = factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.GetAsync(ProtectedEndpoint);
    }
}
