using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SportsCenterManagement.Application.Contracts.Members;

namespace SportsCenterManagement.Tests;

public sealed class MembersEndpointsTests
{
    private const string ManagerEmail = "member-manager@example.test";
    private const string MemberEmail = "member-user@example.test";
    private const string OtherMemberEmail = "other-member@example.test";

    [Fact]
    public async Task ManagerCreatesMemberAndReadsItBack()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var created = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Nguyen Van A",
            phoneNumber = "0901234567",
            email = "member.a@example.test",
            address = "Ho Chi Minh City",
            gender = "Male",
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.NotNull(body);
        Assert.StartsWith("MB-", body.MemberNumber);
        Assert.NotNull(created.Headers.Location);

        var fetched = await manager.GetAsync(created.Headers.Location);
        var fetchedBody = await fetched.Content.ReadFromJsonAsync<MemberResponse>();

        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal(body.MemberId, fetchedBody!.MemberId);
        Assert.Equal("Nguyen Van A", fetchedBody.FullName);
    }

    [Fact]
    public async Task AnonymousAndMembersCannotListMembers()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var anonymous = factory.CreateClient();
        using var member = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var anonymousResponse = await anonymous.GetAsync("/api/v1/members");
        var memberResponse = await member.GetAsync("/api/v1/members");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberResponse.StatusCode);
    }

    [Fact]
    public async Task MemberReadsOwnProfileOnly()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var other = await TestApiFactory.ClientForAsync(factory, OtherMemberEmail, TestApiFactory.Password);

        var own = await CreateMemberAsync(manager, "0901111111", memberUser.Id);
        var foreign = await CreateMemberAsync(manager, "0902222222", null);

        var ownResponse = await member.GetAsync($"/api/v1/members/{own.MemberId}");
        var foreignResponse = await member.GetAsync($"/api/v1/members/{foreign.MemberId}");
        var otherResponse = await other.GetAsync($"/api/v1/members/{foreign.MemberId}");

        Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherResponse.StatusCode);
    }

    [Fact]
    public async Task ManagerBlocksAndActivatesMember()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        var member = await CreateMemberAsync(manager, "0903333333", null);

        var block = await manager.PostAsJsonAsync(
            $"/api/v1/members/{member.MemberId}/block",
            new { reason = "Repeated policy violations" });
        var afterBlock = await manager.GetFromJsonAsync<MemberResponse>($"/api/v1/members/{member.MemberId}");
        var activate = await manager.PostAsync($"/api/v1/members/{member.MemberId}/activate", null);
        var afterActivate = await manager.GetFromJsonAsync<MemberResponse>($"/api/v1/members/{member.MemberId}");

        Assert.Equal(HttpStatusCode.NoContent, block.StatusCode);
        Assert.Equal("Blocked", afterBlock!.Status);
        Assert.Equal(HttpStatusCode.NoContent, activate.StatusCode);
        Assert.Equal("Active", afterActivate!.Status);
    }

    [Fact]
    public async Task InvalidPageSizeIsRejected()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.GetAsync("/api/v1/members?pageSize=500");
        var list = await manager.GetFromJsonAsync<MemberPageResponse>("/api/v1/members?search=Nguyen");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, list is null ? HttpStatusCode.BadRequest : HttpStatusCode.OK);
        Assert.Equal(20, list!.PageSize);
    }

    [Fact]
    public async Task UnknownMemberReturnsNotFoundCode()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.GetAsync($"/api/v1/members/{Guid.NewGuid()}");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            MemberErrorCodes.NotFound,
            document.RootElement.GetProperty("code").GetString());
    }

    private static async Task<MemberResponse> CreateMemberAsync(
        HttpClient manager,
        string phoneNumber,
        string? userId)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Member " + phoneNumber,
            phoneNumber,
            userId,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var member = await response.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.NotNull(member);
        return member;
    }
}
