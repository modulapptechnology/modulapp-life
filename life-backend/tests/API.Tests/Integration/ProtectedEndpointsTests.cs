using System.Net;
using System.Net.Http.Json;
using Life.API.Tests.Support;

namespace Life.API.Tests.Integration;

[Collection(DatabaseApiCollection.Name)]
public class ProtectedEndpointsTests(DatabaseApiFactory api)
{
    private const string _workspaceId = "00000000-0000-0000-0000-0000000000a1";

    [Theory]
    [InlineData("GET", "/api/v1/Workspaces")]
    [InlineData("POST", "/api/v1/Workspaces")]
    [InlineData("GET", $"/api/v1/Workspaces/{_workspaceId}")]
    [InlineData("PUT", $"/api/v1/Workspaces/{_workspaceId}")]
    [InlineData("POST", $"/api/v1/Workspaces/{_workspaceId}/archive")]
    [InlineData("POST", $"/api/v1/workspaces/{_workspaceId}/sync")]
    [InlineData("POST", "/api/v1/Auth/change-password")]
    public async Task ProtectedEndpoint_WithoutAuthentication_Returns401(string method, string route)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), route)
        {
            Content = JsonContent.Create(new { }),
        };

        var response = await api.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
