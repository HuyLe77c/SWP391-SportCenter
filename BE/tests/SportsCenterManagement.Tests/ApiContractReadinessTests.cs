using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Tests;

public sealed class ApiContractReadinessTests
{
    // §20.3: canonical wire format, independent of existing legacy domain fixtures.
    [Fact]
    public async Task CanonicalSuccessEnvelopeContainsDataAndPaginationMetadata()
    {
        using var factory = TestApiFactory.Create().WithWebHostBuilder(b => b.UseSetting("Api:LegacyResponses", "false"));
        await TestApiFactory.CreateUserAsync(factory,"contract.manager@example.test",BusinessRoles.CenterManager);
        using var client=factory.CreateClient();
        var login=await client.PostAsJsonAsync("/api/v1/auth/login",new {login="contract.manager@example.test",password=TestApiFactory.Password});
        Assert.Equal(HttpStatusCode.OK,login.StatusCode);
        using var body=JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("success").GetBoolean());
        Assert.Null(body.RootElement.GetProperty("errors").GetString());
        var token=body.RootElement.GetProperty("data").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);
        var response=await client.GetAsync("/api/v1/members?pageSize=2");
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        using var page=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Array,page.RootElement.GetProperty("data").ValueKind);
        Assert.Equal(2,page.RootElement.GetProperty("meta").GetProperty("pageSize").GetInt32());
        Assert.Equal(0,page.RootElement.GetProperty("meta").GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task EveryProtectedApiActionRejectsAnonymousRequests()
    {
        using var factory=TestApiFactory.Create(); using var client=factory.CreateClient();
        var explorer=factory.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>();
        var count=0;
        foreach(var api in explorer.ApiDescriptionGroups.Items.SelectMany(x=>x.Items))
        {
            if(api.RelativePath is null || !api.RelativePath.StartsWith("api/v1/",StringComparison.Ordinal)
                || api.ActionDescriptor.EndpointMetadata.OfType<AllowAnonymousAttribute>().Any()) continue;
            var path=Regex.Replace(api.RelativePath,@"\{[^}]+\}","00000000-0000-0000-0000-000000000001");
            using var request=new HttpRequestMessage(new HttpMethod(api.HttpMethod!),"/"+path);
            if(api.HttpMethod is "POST" or "PUT" or "PATCH") request.Content=JsonContent.Create(new {});
            var response=await client.SendAsync(request);
            Assert.True(response.StatusCode==HttpStatusCode.Unauthorized,$"{api.HttpMethod} {path}: {response.StatusCode}");
            count++;
        }
        Assert.True(count>60,$"Expected broad authorization sweep; tested{count} endpoints.");
    }

    [Theory]
    [InlineData("http://localhost:5173",true)]
    [InlineData("https://untrusted.example.test",false)]
    public async Task CorsAllowsConfiguredOriginsOnly(string origin,bool allowed)
    {
        using var factory=TestApiFactory.Create(); using var client=factory.CreateClient();
        using var request=new HttpRequestMessage(HttpMethod.Options,"/api/v1/members");
        request.Headers.Add("Origin",origin);request.Headers.Add("Access-Control-Request-Method","POST");
        var response=await client.SendAsync(request);
        Assert.Equal(allowed,response.Headers.Contains("Access-Control-Allow-Origin"));
        if(allowed) Assert.Equal(origin,Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task SwaggerSnapshotIsExportedFromRunningApi()
    {
        using var factory=TestApiFactory.Create().WithWebHostBuilder(b=>b.UseSetting("Api:LegacyResponses","false"));using var client=factory.CreateClient();
        var response=await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var json=await response.Content.ReadAsStringAsync(); using var document=JsonDocument.Parse(json);
        Assert.True(document.RootElement.GetProperty("paths").EnumerateObject().Count()>50);
        for(var root=new DirectoryInfo(AppContext.BaseDirectory);root is not null;root=root.Parent)
        {
            if(!File.Exists(Path.Combine(root.FullName,"SportsCenterManagement.sln"))) continue;
            var folder=Path.Combine(root.FullName,"docs/api");Directory.CreateDirectory(folder);
            var snapshot = Path.Combine(folder, "openapi.json");
            if (Environment.GetEnvironmentVariable("SPORTS_EXPORT_OPENAPI") == "1")
                await File.WriteAllTextAsync(snapshot, json);
            var published = await File.ReadAllTextAsync(snapshot);
            Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(
                System.Text.Json.Nodes.JsonNode.Parse(published), System.Text.Json.Nodes.JsonNode.Parse(json)),
                "OpenAPI is stale. Run this test explicitly with SPORTS_EXPORT_OPENAPI=1.");
            return;
        }
        Assert.Fail("Repository root not found for API handoff artifact.");
    }
}
