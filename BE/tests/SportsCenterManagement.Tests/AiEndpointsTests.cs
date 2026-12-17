using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Application.Contracts.Ai;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Ai;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class AiEndpointsTests
{
    private const string MemberEmail = "ai-member@example.test";
    private const string CoachEmail = "ai-coach@example.test";

    [Theory]
    [InlineData("""{"type":"GroupClass","value":4}""", "4 buổi/kỳ")]
    [InlineData("""{"type":"GroupClass","weeklyLimit":1}""", "tối đa 1 buổi/tuần")]
    [InlineData("""{"type":"GroupClass","value":10,"weeklyLimit":2}""", "10 buổi/kỳ, tối đa 2 buổi/tuần")]
    [InlineData("""{"type":"GroupClass","isUnlimited":true}""", "Không giới hạn lớp")]
    [InlineData("""{"type":"GymAccess","isUnlimited":true}""", "Có quyền tập gym, không đăng ký lớp")]
    [InlineData("""{"type":"PersonalTraining","value":8}""", "Không có quyền đăng ký lớp")]
    public async Task AssistantUsesPurchasedLimitsBeforeScheduledPlan(string benefit, string expected)
    {
        var fake = new FakeAiChatClient("QA");
        using var factory = CreateFactory(fake);
        var user = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var member = await SeedMemberAsync(factory, user.Id, "QA Member");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var now = DateTime.UtcNow;
        foreach (var scheduled in new[] { true, false })
        {
            db.Memberships.Add(new Membership
            {
                MembershipId = Guid.NewGuid(), MemberId = member, PlanId = Guid.NewGuid(),
                MembershipNumber = scheduled ? "QA-FUTURE" : "QA-NOW",
                PlanNameAtPurchase = scheduled ? "Future plan" : "Purchased plan",
                BenefitsAtPurchaseJson = scheduled ? "[]" : $"[{benefit}]",
                StartAt = now.AddDays(scheduled ? 1 : -1), EndAt = now.AddDays(scheduled ? 31 : 1),
                Status = scheduled ? "Scheduled" : "Active",
            });
        }
        await db.SaveChangesAsync();
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var response = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "Gói của tôi cho học mấy buổi?" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Purchased plan", fake.LastPrompt!.UserPrompt);
        Assert.Contains($"Quyền khi mua: {expected}.", fake.LastPrompt.UserPrompt);
    }

    [Fact]
    public async Task MemberAnswerUsesTheSignedInMembersOwnRecords()
    {
        var fake = new FakeAiChatClient("Dạ, bạn chưa có buổi tập nào sắp tới.");
        using var factory = CreateFactory(fake);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var otherUser = await TestApiFactory.CreateUserAsync(factory, "ai-other@example.test", "Member");
        await SeedMemberAsync(factory, memberUser.Id, "Nguyen Van A");
        var otherId = await SeedMemberAsync(factory, otherUser.Id, "Other Member");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/assistant",
            new { memberId = otherId, question = "Lịch tập tuần này của tôi?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AiAssistantResponse>();
        Assert.NotNull(body);
        Assert.Equal("Dạ, bạn chưa có buổi tập nào sắp tới.", body.Answer);

        var prompt = fake.LastPrompt;
        Assert.NotNull(prompt);
        Assert.Contains("SportHub", prompt.UserPrompt);
        Assert.Contains("12 giờ", prompt.UserPrompt);
        Assert.Contains("Nguyen Van A", prompt.UserPrompt);
        Assert.DoesNotContain("Other Member", prompt.UserPrompt);
        Assert.Contains("Lịch tập tuần này của tôi?", prompt.UserPrompt);
    }

    [Fact]
    public async Task CoachCannotUseTheMemberAssistant()
    {
        var fake = new FakeAiChatClient("unused");
        using var factory = CreateFactory(fake);
        await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var client = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "Xin chào" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(fake.LastPrompt);
    }

    [Fact]
    public async Task MemberCannotUseTheCoachRecommendation()
    {
        var fake = new FakeAiChatClient("{}");
        using var factory = CreateFactory(fake);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var memberId = await SeedMemberAsync(factory, memberUser.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/workout-recommendation",
            new { studentId = memberId, goal = "Giảm mỡ", level = "Cơ bản", durationMins = 60, sessionsPerWeek = 3 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(fake.LastPrompt);
    }

    [Fact]
    public async Task CoachGetsACleanSuggestionForAnAssignedStudent()
    {
        var fake = new FakeAiChatClient("""
            ```json
            {
              "title": "Lộ trình giảm mỡ",
              "level": "Intermediate",
              "goal": "Giảm mỡ an toàn",
              "durationWeeks": 99,
              "focusSummary": "Toàn thân",
              "markdown": "",
              "exercises": [
                { "name": "Squat", "sets": 99, "reps": 12, "note": "Giữ lưng thẳng" },
                { "name": "Plank", "sets": 3, "reps": "40 giây", "note": "Siết cơ bụng" },
                { "name": "Lunge", "sets": 3, "reps": "10 lần mỗi chân", "note": "Bước dài" },
                { "name": "Push Up", "sets": 3, "reps": "8-12 lần", "note": "Hạ ngực gần sàn" },
                { "name": "Deadlift", "sets": 3, "reps": "8 lần", "note": "Giữ lưng trung tính" }
              ]
            }
            ```
            """);
        using var factory = CreateFactory(fake);
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var seeded = await SeedCoachAndMemberAsync(factory, memberUser.Id, coachUser.Id, linked: true);
        using var client = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/workout-recommendation",
            new
            {
                studentId = seeded.MemberId,
                goal = "Giảm mỡ",
                level = "Trung bình",
                durationMins = 60,
                sessionsPerWeek = 3,
                healthNotes = "Đau gối nhẹ",
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AiWorkoutRecommendationResponse>();
        Assert.NotNull(body);
        Assert.Equal("Lộ trình giảm mỡ", body.Title);
        Assert.Equal("Trung bình", body.Level);
        Assert.Equal(12, body.DurationWeeks);
        Assert.Equal(5, body.Exercises.Count);
        Assert.Equal(10, body.Exercises[0].Sets);
        Assert.Equal("12", body.Exercises[0].Reps);
        Assert.False(string.IsNullOrWhiteSpace(body.Markdown));

        var prompt = fake.LastPrompt;
        Assert.NotNull(prompt);
        Assert.Contains("DANH MỤC BÀI TẬP", prompt.UserPrompt);
        Assert.Contains("Đau gối nhẹ", prompt.UserPrompt);
        Assert.Contains("Nguyen Van A", prompt.UserPrompt);
        Assert.Contains("Bạn là huấn luyện viên", prompt.SystemPrompt);
    }

    [Fact]
    public async Task CoachCannotRecommendForAStudentTheyDoNotTrain()
    {
        var fake = new FakeAiChatClient("{}");
        using var factory = CreateFactory(fake);
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var seeded = await SeedCoachAndMemberAsync(factory, memberUser.Id, coachUser.Id, linked: false);
        using var client = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/workout-recommendation",
            new { studentId = seeded.MemberId, goal = "Giảm mỡ", level = "Cơ bản", durationMins = 60, sessionsPerWeek = 3 });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(AiErrorCodes.Forbidden, await CodeOfAsync(response));
        Assert.Null(fake.LastPrompt);
    }

    [Fact]
    public async Task MissingApiKeyReturnsServiceUnavailable()
    {
        using var factory = TestApiFactory.Create();
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await SeedMemberAsync(factory, memberUser.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "Xin chào" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(AiErrorCodes.Disabled, await CodeOfAsync(response));
    }

    [Fact]
    public async Task UpstreamFailureReturnsServiceUnavailable()
    {
        var fake = new FakeAiChatClient(_ => throw new HttpRequestException("upstream"));
        using var factory = CreateFactory(fake);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await SeedMemberAsync(factory, memberUser.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "Xin chào" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(AiErrorCodes.UpstreamUnavailable, await CodeOfAsync(response));
    }

    [Fact]
    public async Task UnusableCoachJsonReturnsServiceUnavailable()
    {
        var fake = new FakeAiChatClient("{\"title\":\"Thiếu bài tập\"}");
        using var factory = CreateFactory(fake);
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var seeded = await SeedCoachAndMemberAsync(factory, memberUser.Id, coachUser.Id, linked: true);
        using var client = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/workout-recommendation",
            new { studentId = seeded.MemberId, goal = "Giảm mỡ", level = "Cơ bản", durationMins = 60, sessionsPerWeek = 3 });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(AiErrorCodes.InvalidOutput, await CodeOfAsync(response));
    }

    [Fact]
    public async Task SecondQuestionInsideOneMinuteIsRateLimited()
    {
        var fake = new FakeAiChatClient("Dạ.");
        using var factory = CreateFactory(fake, requestsPerMinute: 1);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await SeedMemberAsync(factory, memberUser.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var first = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "Câu một" });
        var second = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "Câu hai" });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(AiErrorCodes.RateLimited, await CodeOfAsync(second));
    }

    [Fact]
    public async Task EmptyQuestionIsRejectedBeforeTheProviderIsCalled()
    {
        var fake = new FakeAiChatClient("unused");
        using var factory = CreateFactory(fake);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await SeedMemberAsync(factory, memberUser.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync("/api/v1/ai/assistant", new { question = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(fake.LastPrompt);
    }

    private static WebApplicationFactory<Program> CreateFactory(
        FakeAiChatClient fake,
        int requestsPerMinute = 50)
        => TestApiFactory.Create()
            .WithWebHostBuilder(builder => builder
                .UseSetting("Ai:Enabled", "true")
                .UseSetting("Ai:ApiKey", "test-key")
                .UseSetting("Ai:RequestsPerMinute", requestsPerMinute.ToString(CultureInfo.InvariantCulture))
                .ConfigureServices(services =>
                {
                    services.RemoveAll<IAiChatClient>();
                    services.AddSingleton<IAiChatClient>(fake);
                }));

    private static async Task<Guid> SeedMemberAsync(
        WebApplicationFactory<Program> factory,
        string userId,
        string fullName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"AI-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = userId,
            FullName = fullName,
            PhoneNumber = "0900000000",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member.MemberId;
    }

    private static async Task<(Guid MemberId, Guid CoachId)> SeedCoachAndMemberAsync(
        WebApplicationFactory<Program> factory,
        string memberUserId,
        string coachUserId,
        bool linked)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"AI-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = memberUserId,
            FullName = "Nguyen Van A",
            PhoneNumber = "0900000000",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        var coach = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = coachUserId,
            FullName = "Tran Coach",
            PhoneNumber = "0911111111",
            Email = "coach@example.test",
            Position = "Coach",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        db.Employees.Add(coach);
        if (linked)
        {
            db.PTSessions.Add(new PTSession
            {
                PTSessionId = Guid.NewGuid(),
                PTNumber = $"PT-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
                MemberId = member.MemberId,
                CoachId = coach.EmployeeId,
                MembershipId = Guid.NewGuid(),
                StartAt = DateTime.UtcNow.AddDays(1),
                EndAt = DateTime.UtcNow.AddDays(1).AddHours(1),
                Status = "Confirmed",
                CreatedAt = DateTime.UtcNow,
            });
        }

        db.Activities.Add(new Activity
        {
            ActivityId = Guid.NewGuid(),
            ActivityType = "Exercise",
            Code = $"EX-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            Name = "Squat",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return (member.MemberId, coach.EmployeeId);
    }

    private static async Task<string> CodeOfAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("code", out var code) && code.ValueKind is not JsonValueKind.Null)
        {
            var value = code.GetString();
            if (value is not null)
            {
                return value;
            }
        }

        throw new InvalidOperationException("No problem details returned.");
    }
}

internal sealed class FakeAiChatClient : IAiChatClient
{
    private readonly Func<AiChatPrompt, string> _responder;

    public FakeAiChatClient(string answer)
        : this(_ => answer)
    {
    }

    public FakeAiChatClient(Func<AiChatPrompt, string> responder) => _responder = responder;

    public AiChatPrompt? LastPrompt { get; private set; }

    public Task<AiChatCompletion> CompleteAsync(
        AiChatPrompt prompt,
        CancellationToken cancellationToken = default)
    {
        LastPrompt = prompt;
        return Task.FromResult(new AiChatCompletion(_responder(prompt), 10, 5));
    }
}
