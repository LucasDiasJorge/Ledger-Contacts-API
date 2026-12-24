using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Grpc.Core;

namespace LedgerContactsApi.Tests;

public class ApiTests : IDisposable
{
    private static readonly object ValidBlock = new { contact = new { name = "Ana", email = "ana@exemplo.com", phone = "11 99999-9999" } };

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _http;

    public ApiTests()
    {
        _http = _factory.CreateClient();
    }

    private FakeLedgerClient Ledger => _factory.Ledger;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task FluxoCompleto_CriaGrafoGravaContatoELe()
    {
        HttpResponseMessage created = await _http.PostAsJsonAsync("/api/graphs",
            new { graphId = "contatos", graphType = 1, description = "Meus contatos" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        HttpResponseMessage added = await _http.PostAsJsonAsync("/api/graphs/contatos/blocks", ValidBlock);
        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        string hash = (await ReadJson(added)).GetProperty("data").GetProperty("hash").GetString()!;

        JsonElement block = (await GetJson($"/api/graphs/contatos/blocks/{hash}")).GetProperty("data");
        Assert.Equal(1, block.GetProperty("height").GetInt32());

        JsonElement contact = (await GetJson($"/api/graphs/contatos/contacts/{hash}")).GetProperty("data");
        Assert.Equal("ana@exemplo.com", contact.GetProperty("email").GetString());

        JsonElement contacts = (await GetJson("/api/graphs/contatos/contacts")).GetProperty("data");
        Assert.Equal("Ana", Assert.Single(contacts.EnumerateArray()).GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("contatos")]
    [InlineData("contatos de São Paulo")]
    public async Task AdicionarBloco_LocationLevaAoBlocoCriado(string graphId)
    {
        Ledger.Seed(graphId);

        HttpResponseMessage added = await _http.PostAsJsonAsync($"/api/graphs/{Uri.EscapeDataString(graphId)}/blocks", ValidBlock);

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        string location = added.Headers.Location!.OriginalString;
        Assert.True(Ascii.IsValid(location), $"O Kestrel recusa cabeçalho fora de ASCII: {location}");
        string hash = (await ReadJson(added)).GetProperty("data").GetProperty("hash").GetString()!;
        JsonElement block = (await GetJson(location)).GetProperty("data");
        Assert.Equal(hash, block.GetProperty("hash").GetString());
    }

    [Theory]
    [InlineData("GET", "/api/graphs/nada")]
    [InlineData("GET", "/api/graphs/nada/verify")]
    [InlineData("POST", "/api/graphs/nada/blocks")]
    [InlineData("GET", "/api/graphs/nada/blocks/latest")]
    [InlineData("GET", "/api/graphs/nada/blocks/range?startHeight=0&endHeight=5")]
    [InlineData("GET", "/api/graphs/nada/blocks/hash-1")]
    [InlineData("GET", "/api/graphs/nada/contacts")]
    [InlineData("GET", "/api/graphs/nada/contacts/hash-1")]
    [InlineData("GET", "/api/graphs/contatos/blocks/nada")]
    [InlineData("GET", "/api/graphs/contatos/contacts/nada")]
    public async Task GrafoOuHashInexistente_Devolve404(string method, string url)
    {
        Ledger.Seed("contatos");

        HttpResponseMessage response = await Send(method, url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"contact":{"email":"ana@exemplo.com"}}""")]
    [InlineData("""{"contact":{"name":"   ","email":"ana@exemplo.com"}}""")]
    [InlineData("""{"contact":{"name":"Ana"}}""")]
    [InlineData("""{"contact":{"name":"Ana","email":"ana.exemplo.com"}}""")]
    [InlineData("""{"contact":{}}""")]
    [InlineData("""{"contact":null}""")]
    [InlineData("{}")]
    [InlineData("""{"contact":{"name":"Ana","email":"ana@exemplo.com"},"crossReferences":[null]}""")]
    public async Task BlocoInvalido_Devolve400SemChamarOLedger(string body)
    {
        Ledger.Seed("contatos");

        HttpResponseMessage response = await _http.PostAsync("/api/graphs/contatos/blocks",
            new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Ledger.Calls);
    }

    [Fact]
    public async Task GrafoDuplicado_Devolve400()
    {
        Ledger.Seed("contatos");

        HttpResponseMessage response = await Send("POST", "/api/graphs");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/graphs")]
    [InlineData("POST", "/api/graphs/existente/blocks")]
    [InlineData("GET", "/api/graphs/existente/blocks/range?startHeight=0&endHeight=5")]
    [InlineData("GET", "/api/graphs/existente/contacts")]
    public async Task LedgerFalhaSemLancarExcecao_Devolve502(string method, string url)
    {
        Ledger.Seed("existente");
        Ledger.Append("existente", """{"Name":"Ana","Email":"ana@exemplo.com"}""");
        Ledger.BrokenStorage = true;

        HttpResponseMessage response = await Send(method, url);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.DoesNotContain(FakeLedgerClient.InternalDetail, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("GET", "/api/grpc/health")]
    [InlineData("POST", "/api/graphs")]
    [InlineData("GET", "/api/graphs")]
    [InlineData("GET", "/api/graphs/contatos")]
    [InlineData("GET", "/api/graphs/contatos/verify")]
    [InlineData("GET", "/api/graphs/validate/all")]
    [InlineData("POST", "/api/graphs/contatos/blocks")]
    [InlineData("GET", "/api/graphs/contatos/blocks/latest")]
    [InlineData("GET", "/api/graphs/contatos/blocks/range?startHeight=0&endHeight=5")]
    [InlineData("GET", "/api/graphs/contatos/blocks/hash-1")]
    [InlineData("GET", "/api/graphs/contatos/contacts")]
    [InlineData("GET", "/api/graphs/contatos/contacts/hash-1")]
    public async Task LedgerForaDoAr_Devolve503(string method, string url)
    {
        Ledger.Seed("contatos");
        Ledger.FailWith = StatusCode.Unavailable;

        HttpResponseMessage response = await Send(method, url);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.False((await ReadJson(response)).GetProperty("success").GetBoolean());
    }

    [Theory]
    [InlineData(StatusCode.Unavailable, 503)]
    [InlineData(StatusCode.DeadlineExceeded, 504)]
    [InlineData(StatusCode.NotFound, 404)]
    [InlineData(StatusCode.InvalidArgument, 400)]
    [InlineData(StatusCode.Internal, 502)]
    [InlineData(StatusCode.Unknown, 502)]
    public async Task StatusGrpc_ViraStatusHttpSemExporOErroInterno(StatusCode grpc, int http)
    {
        Ledger.FailWith = grpc;

        HttpResponseMessage response = await _http.GetAsync("/api/graphs/contatos");

        Assert.Equal(http, (int)response.StatusCode);
        Assert.DoesNotContain(FakeLedgerClient.InternalDetail, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_ComLedgerNoAr_Devolve200()
    {
        JsonElement body = await GetJson("/api/grpc/health");

        Assert.True(body.GetProperty("success").GetBoolean());
    }

    [Theory]
    [InlineData("latest", "GetLatestBlock")]
    [InlineData("range?startHeight=0&endHeight=1", "GetBlockRange")]
    [InlineData("hash-1", "GetBlock")]
    public async Task RotasDeBloco_NaoSaoConfundidasComHash(string path, string expectedCall)
    {
        Ledger.Seed("contatos");

        HttpResponseMessage response = await _http.GetAsync($"/api/graphs/contatos/blocks/{path}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedCall, Assert.Single(Ledger.Calls).Method);
    }

    [Fact]
    public async Task Range_IncluiAsDuasPontasEIgnoraAlturasInexistentes()
    {
        Ledger.Seed("contatos");
        Ledger.Append("contatos", "{}");
        Ledger.Append("contatos", "{}");

        JsonElement closed = await GetJson("/api/graphs/contatos/blocks/range?startHeight=0&endHeight=1");
        JsonElement beyond = await GetJson("/api/graphs/contatos/blocks/range?startHeight=2&endHeight=9");
        JsonElement empty = await GetJson("/api/graphs/contatos/blocks/range?startHeight=8&endHeight=9");

        Assert.Equal(2, closed.GetProperty("data").GetArrayLength());
        Assert.Equal(1, beyond.GetProperty("data").GetArrayLength());
        Assert.Equal(0, empty.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task ListarGrafos_NaoInventaOQueOLedgerNaoInformou()
    {
        Ledger.Seed("contatos");

        JsonElement body = await GetJson("/api/graphs");

        JsonElement graph = Assert.Single(body.GetProperty("data").EnumerateArray());
        Assert.Equal("contatos", graph.GetProperty("graphId").GetString());
        Assert.Equal(JsonValueKind.Null, graph.GetProperty("isValid").ValueKind);
        Assert.Equal(JsonValueKind.Null, graph.GetProperty("createdAt").ValueKind);
    }

    [Fact]
    public async Task ObterGrafo_DevolveValidadeEDataInformadasPeloLedger()
    {
        Ledger.Seed("contatos");

        JsonElement graph = (await GetJson("/api/graphs/contatos")).GetProperty("data");

        Assert.True(graph.GetProperty("isValid").GetBoolean());
        Assert.True(graph.GetProperty("createdAt").GetInt64() > 0);
    }

    [Fact]
    public async Task ChamadasAoLedger_TemPrazoECancelamento()
    {
        Ledger.Seed("contatos");
        DateTime before = DateTime.UtcNow;

        await _http.GetAsync("/api/graphs/contatos");

        CallOptions options = Assert.Single(Ledger.Calls).Options;
        Assert.InRange(options.Deadline!.Value, before.AddSeconds(4), DateTime.UtcNow.AddSeconds(5));
        Assert.True(options.CancellationToken.CanBeCanceled);
    }

    private Task<HttpResponseMessage> Send(string method, string url)
    {
        if (method == "GET")
        {
            return _http.GetAsync(url);
        }

        object body = url == "/api/graphs" ? new { graphId = "contatos", graphType = 1 } : ValidBlock;
        return _http.PostAsJsonAsync(url, body);
    }

    private async Task<JsonElement> GetJson(string url)
    {
        HttpResponseMessage response = await _http.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJson(response);
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
