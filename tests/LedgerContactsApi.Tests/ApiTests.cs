using System.Net;
using System.Text.Json;

namespace LedgerContactsApi.Tests;

public class ApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _http;

    public ApiTests()
    {
        _http = _factory.CreateClient();
    }

    private FakeLedgerClient Ledger => _factory.Ledger;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task ListarGrafos_DevolveOsGrafosDoLedger()
    {
        Ledger.Seed("contatos");

        HttpResponseMessage response = await _http.GetAsync("/api/graphs");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement graph = Assert.Single((await ReadJson(response)).GetProperty("data").EnumerateArray());
        Assert.Equal("contatos", graph.GetProperty("graphId").GetString());
        Assert.Equal(1, graph.GetProperty("totalBlocks").GetInt32());
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
