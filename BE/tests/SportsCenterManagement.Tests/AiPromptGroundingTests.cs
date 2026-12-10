using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Ai;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

/// <summary>
/// Guards the grounding text that every AI call ships to Groq: the answer must see the centre
/// rules, and the whole request must stay inside the free token budget.
/// </summary>
public sealed class AiPromptGroundingTests
{
    private const string MemberEmail = "prompt-member@example.test";
    private const string CoachEmail = "prompt-coach@example.test";

    /// <summary>Free-tier input allowance per minute. Keep the whole request well under it.</summary>
    private const int FreeTokensPerMinute = 8_000;

    /// <summary>Output cap from Ai:MaxOutputTokens. Must fit the whole workout JSON.</summary>
    private const int MaxOutputTokens = 1_600;

    [Fact]
    public void OutputCapLeavesRoomForTheWorkoutJson()
    {
        // A cap near 700 tokens cuts the JSON in the middle, so the coach endpoint fails.
        Assert.True(new AiOptions().MaxOutputTokens >= 1_200);
    }

    [Fact]
    public async Task MemberPromptCarriesTheCancellationAndOpeningHourRules()
    {
        var fake = new FakeAiChatClient("Dạ, trung tâm mở cửa 06:00 - 22:00.");
        using var factory = CreateFactory(fake);
        var user = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await SeedMemberAsync(factory, user.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/assistant",
            new { question = "Tôi hủy buổi trước bao lâu và trung tâm mở cửa mấy giờ?" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var prompt = fake.LastPrompt;
        Assert.NotNull(prompt);

        // Cancellation rule: at least 12 hours before the session starts.
        Assert.Contains("12 giờ", prompt.UserPrompt);
        Assert.Contains("hủy", prompt.UserPrompt);

        // Opening hours: 06:00 - 22:00 Vietnam time.
        Assert.Contains("06:00", prompt.UserPrompt);
        Assert.Contains("22:00", prompt.UserPrompt);

        // The model must know today's local date so "today" and "this week" resolve.
        Assert.Contains("Hôm nay:", prompt.UserPrompt);

        // Safety rules and the grounding block must stay in every request.
        Assert.Contains("KIẾN THỨC DỰ ÁN", prompt.UserPrompt);
        Assert.Contains("Không bịa giá", prompt.UserPrompt);
        Assert.Contains("Không chẩn đoán bệnh", prompt.SystemPrompt);
        Assert.Contains("tiếng Việt", prompt.SystemPrompt);
    }

    [Fact]
    public async Task MemberPromptStaysInsideTheFreeTokenBudget()
    {
        var fake = new FakeAiChatClient("Dạ.");
        using var factory = CreateFactory(fake);
        var user = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        await SeedMemberAsync(factory, user.Id, "Nguyen Van A");
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/assistant",
            new { question = "Cho tôi biết gói tập, lịch tập sắp tới và giáo án hiện tại của tôi." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var prompt = Assert.IsType<AiChatPrompt>(fake.LastPrompt);
        AssertInsideFreeBudget(prompt);
    }

    [Fact]
    public async Task CoachPromptStaysInsideTheFreeTokenBudget()
    {
        var fake = new FakeAiChatClient("""
            {
              "title": "Lộ trình giảm mỡ",
              "level": "Cơ bản",
              "goal": "Giảm mỡ",
              "durationWeeks": 4,
              "focusSummary": "Toàn thân",
              "markdown": "### Tuần 1",
              "exercises": [
                { "name": "Squat", "sets": 3, "reps": "10 lần", "note": "" },
                { "name": "Plank", "sets": 3, "reps": "40 giây", "note": "" },
                { "name": "Lunge", "sets": 3, "reps": "10 lần", "note": "" }
              ]
            }
            """);
        using var factory = CreateFactory(fake);
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var seeded = await SeedCoachAndMemberAsync(factory, memberUser.Id, coachUser.Id);
        using var client = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            "/api/v1/ai/workout-recommendation",
            new
            {
                studentId = seeded,
                goal = "Giảm mỡ",
                level = "Cơ bản",
                durationMins = 60,
                sessionsPerWeek = 3,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var prompt = Assert.IsType<AiChatPrompt>(fake.LastPrompt);
        AssertInsideFreeBudget(prompt);

        // The workout is built with the centre rules and the current day in view.
        Assert.Contains("Hôm nay:", prompt.UserPrompt);
        Assert.Contains("06:00", prompt.UserPrompt);
        Assert.Contains("22:00", prompt.UserPrompt);
    }

    private static void AssertInsideFreeBudget(AiChatPrompt prompt)
    {
        var tokens = EstimateTokens(prompt);
        Assert.True(
            tokens < FreeTokensPerMinute,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Prompt needs about {tokens} tokens, too close to the {FreeTokensPerMinute} token free limit."));
    }

    /// <summary>
    /// Rough, deliberately pessimistic token count: Vietnamese text splits into more pieces than
    /// English, so one token per 1.5 characters over-counts instead of under-counts.
    /// </summary>
    private static int EstimateTokens(AiChatPrompt prompt)
    {
        var chars = prompt.SystemPrompt.Length + prompt.UserPrompt.Length;
        var inputTokens = (int)Math.Ceiling(chars / 1.5);
        return inputTokens + MaxOutputTokens;
    }

    private static WebApplicationFactory<Program> CreateFactory(FakeAiChatClient fake)
        => TestApiFactory.Create()
            .WithWebHostBuilder(builder => builder
                .UseSetting("Ai:Enabled", "true")
                .UseSetting("Ai:ApiKey", "test-key")
                .UseSetting("Ai:MaxOutputTokens", MaxOutputTokens.ToString(CultureInfo.InvariantCulture))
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

    private static async Task<Guid> SeedCoachAndMemberAsync(
        WebApplicationFactory<Program> factory,
        string memberUserId,
        string coachUserId)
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

        // A full exercise catalogue, as in production, so the prompt size is realistic.
        for (var index = 0; index < 20; index++)
        {
            db.Activities.Add(new Activity
            {
                ActivityId = Guid.NewGuid(),
                ActivityType = "Exercise",
                Code = $"EX-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
                Name = $"Bài tập mẫu số {index}",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            });
        }

        await db.SaveChangesAsync();
        return member.MemberId;
    }
}
