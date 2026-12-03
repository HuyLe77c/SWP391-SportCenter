using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SportsCenterManagement.Tests;

public sealed class SecurityReadinessTests
{
    [Fact]
    public async Task UnsignedAndMalformedJwtNeverGrantProtectedAccess()
    {
        using var factory=TestApiFactory.Create();using var client=factory.CreateClient();
        var unsigned=Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"alg\":\"none\",\"typ\":\"JWT\"}")).TrimEnd('=')+"."
            +Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"sub\":\"attacker\",\"role\":\"CenterManager\",\"exp\":4102444800}")).TrimEnd('=')+".";
        foreach(var token in new[]{unsigned,"malformed.jwt.value"})
        {
            client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);
            var response=await client.GetAsync("/api/v1/members");
            Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(401,json.RootElement.GetProperty("status").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("code").GetString()));
        }
    }

    [Theory]
    [InlineData("{\"login\":}","application/json",HttpStatusCode.BadRequest)]
    [InlineData("plain text","text/plain",HttpStatusCode.UnsupportedMediaType)]
    public async Task InvalidProtocolPayloadFailsSafely(string body,string mediaType,HttpStatusCode expected)
    {
        using var factory=TestApiFactory.Create();using var client=factory.CreateClient();
        var response=await client.PostAsync("/api/v1/auth/login",new StringContent(body,Encoding.UTF8,mediaType));
        Assert.Equal(expected,response.StatusCode);
        var content=await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("StackTrace",content,StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PasswordHash",content,StringComparison.OrdinalIgnoreCase);
    }
}
