using System.Net;
using System.Net.Http.Json;
using SportsCenterManagement.Application.Contracts.Rooms;

namespace SportsCenterManagement.Tests;

public sealed class RoomsEndpointsTests
{
    private const string ManagerEmail = "rooms-manager@example.test";
    private const string ReceptionistEmail = "rooms-receptionist@example.test";
    private const string CoachEmail = "rooms-coach@example.test";

    [Fact]
    public async Task ManagerCreatesUpdatesFiltersAndTogglesRooms()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
            
        var createStudioResponse = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            code = "studio-a",
            name = "Studio A",
            capacity = 20,
            description = "Main group fitness studio",
        });

        Assert.Equal(HttpStatusCode.Created, createStudioResponse.StatusCode);
        var studio = await createStudioResponse.Content.ReadFromJsonAsync<RoomResponse>();
        Assert.NotNull(studio);
        Assert.Equal("STUDIO-A", studio.Code);
        Assert.Equal("Studio A", studio.Name);
        Assert.Equal(20, studio.Capacity);
        Assert.True(studio.IsActive);

        var createPtZoneResponse = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            name = "PT Zone 1",
            capacity = 4,
            description = "Personal training corner",
        });

        Assert.Equal(HttpStatusCode.Created, createPtZoneResponse.StatusCode);
        var ptZone = await createPtZoneResponse.Content.ReadFromJsonAsync<RoomResponse>();
        Assert.NotNull(ptZone);
        Assert.StartsWith("RM-", ptZone.Code);

        var listed = await manager.GetFromJsonAsync<RoomPageResponse>(
            "/api/v1/rooms?minCapacity=10&sortBy=capacity&sortDirection=desc");
        Assert.NotNull(listed);
        Assert.Equal(1, listed.TotalCount);
        Assert.Equal(studio.RoomId, listed.Items.Single().RoomId);

        var fetched = await manager.GetFromJsonAsync<RoomResponse>($"/api/v1/rooms/{studio.RoomId}");
        Assert.NotNull(fetched);
        Assert.Equal(studio.RoomId, fetched.RoomId);

        var updateResponse = await manager.PatchAsJsonAsync($"/api/v1/rooms/{studio.RoomId}", new
        {
            name = "Studio A Deluxe",
            capacity = 25,
            description = "Expanded studio with mirrors",
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<RoomResponse>();
        Assert.NotNull(updated);
        Assert.Equal("Studio A Deluxe", updated.Name);
        Assert.Equal(25, updated.Capacity);
        Assert.Equal("Expanded studio with mirrors", updated.Description);

        var deactivateResponse = await manager.PostAsync($"/api/v1/rooms/{studio.RoomId}/deactivate", null);
        Assert.Equal(HttpStatusCode.NoContent, deactivateResponse.StatusCode);

        var activeOnly = await manager.GetFromJsonAsync<RoomPageResponse>("/api/v1/rooms?isActive=true");
        Assert.NotNull(activeOnly);
        Assert.Equal(1, activeOnly.TotalCount);
        Assert.Equal(ptZone.RoomId, activeOnly.Items.Single().RoomId);

        var activateResponse = await manager.PostAsync($"/api/v1/rooms/{studio.RoomId}/activate", null);
        Assert.Equal(HttpStatusCode.NoContent, activateResponse.StatusCode);

        var reactivated = await manager.GetFromJsonAsync<RoomResponse>($"/api/v1/rooms/{studio.RoomId}");
        Assert.NotNull(reactivated);
        Assert.True(reactivated.IsActive);

        var deleteResponse = await manager.DeleteAsync($"/api/v1/rooms/{ptZone.RoomId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var deletedGet = await manager.GetAsync($"/api/v1/rooms/{ptZone.RoomId}");
        Assert.Equal(HttpStatusCode.NotFound, deletedGet.StatusCode);
    }

    [Fact]
    public async Task OnlyManagersCanMutateRoomsWhileAuthenticatedUsersCanRead()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, ReceptionistEmail, "Receptionist");
        await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");

        using var anonymous = factory.CreateClient();
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var receptionist = await TestApiFactory.ClientForAsync(factory, ReceptionistEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var createResponse = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            name = "Boxing Ring",
            capacity = 12,
        });
        var room = await createResponse.Content.ReadFromJsonAsync<RoomResponse>();
        Assert.NotNull(room);

        var anonymousList = await anonymous.GetAsync("/api/v1/rooms");
        var receptionistList = await receptionist.GetAsync("/api/v1/rooms");
        var coachDetail = await coach.GetAsync($"/api/v1/rooms/{room.RoomId}");

        var receptionistCreate = await receptionist.PostAsJsonAsync("/api/v1/rooms", new
        {
            name = "Unauthorized Room",
            capacity = 10,
        });
        var coachUpdate = await coach.PatchAsJsonAsync($"/api/v1/rooms/{room.RoomId}", new
        {
            name = "Hacked Name",
        });
        var receptionistDeactivate = await receptionist.PostAsync($"/api/v1/rooms/{room.RoomId}/deactivate", null);
        var coachActivate = await coach.PostAsync($"/api/v1/rooms/{room.RoomId}/activate", null);
        var receptionistDelete = await receptionist.DeleteAsync($"/api/v1/rooms/{room.RoomId}");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, receptionistList.StatusCode);
        Assert.Equal(HttpStatusCode.OK, coachDetail.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, coachUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistDeactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, coachActivate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistDelete.StatusCode);
    }

    [Fact]
    public async Task DuplicateCodeOrNameAndInvalidInputReturnExpectedErrors()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var firstResponse = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            code = "YOGA-1",
            name = "Yoga Hall 1",
            capacity = 16,
        });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var first = await firstResponse.Content.ReadFromJsonAsync<RoomResponse>();
        Assert.NotNull(first);

        var secondResponse = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            code = "YOGA-2",
            name = "Yoga Hall 2",
            capacity = 18,
        });
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var second = await secondResponse.Content.ReadFromJsonAsync<RoomResponse>();
        Assert.NotNull(second);

        var duplicateCode = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            code = "yoga-1",
            name = "Yoga Hall 3",
            capacity = 10,
        });
        var duplicateName = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            code = "YOGA-3",
            name = "Yoga Hall 1",
            capacity = 10,
        });
        var duplicateUpdateName = await manager.PatchAsJsonAsync($"/api/v1/rooms/{second.RoomId}", new
        {
            name = "Yoga Hall 1",
        });
        var zeroCapacity = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            name = "Invalid Room",
            capacity = 0,
        });
        var blankName = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            name = "   ",
            capacity = 5,
        });
        var missingGet = await manager.GetAsync($"/api/v1/rooms/{Guid.NewGuid()}");
        var missingPatch = await manager.PatchAsJsonAsync($"/api/v1/rooms/{Guid.NewGuid()}", new { capacity = 8 });
        var missingActivate = await manager.PostAsync($"/api/v1/rooms/{Guid.NewGuid()}/activate", null);
        var missingDelete = await manager.DeleteAsync($"/api/v1/rooms/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Conflict, duplicateCode.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicateName.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicateUpdateName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, zeroCapacity.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, blankName.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingGet.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingPatch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingActivate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
    }
}

