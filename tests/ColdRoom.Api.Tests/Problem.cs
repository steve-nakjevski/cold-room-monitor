using System.Net;
using System.Text.Json;

namespace ColdRoom.Api.Tests;

/// <summary>Checks that an answer is an RFC 9457 problem and hands back its fields.</summary>
public static class Problem
{
    public static async Task<JsonElement> ReadAsync(
        HttpResponseMessage response, HttpStatusCode status, CancellationToken cancellationToken)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var problem = document.RootElement.Clone();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        return problem;
    }
}
