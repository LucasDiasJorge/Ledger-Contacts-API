using System.Text.Json;
using LedgerContactsApi.Models;
using LedgerContactsApi.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace LedgerContactsApi.Tests;

public class ContactLedgerServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly FakeLedgerClient _ledger = new();
    private readonly ContactLedgerService _service;

    public ContactLedgerServiceTests()
    {
        LedgerGrpcClient client = new(NullLogger<LedgerGrpcClient>.Instance, _ledger, new ConfigurationBuilder().Build());
        _service = new ContactLedgerService(NullLogger<ContactLedgerService>.Instance, client, new FixedTime());
        _ledger.Seed("contatos");
    }

    [Fact]
    public async Task ListarContatos_SoComGenese_DevolveListaVazia()
    {
        ApiResponse<List<Contact>> result = await _service.ListContactsAsync("contatos", CancellationToken.None);

        Assert.True(result.Success);
        Assert.Empty(result.Data!);
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{"valor":10}""")]
    public async Task ListarContatos_IgnoraBlocoQueNaoEContato(string data)
    {
        _ledger.Append("contatos", """{"Name":"Ana","Email":"ana@exemplo.com"}""");
        string hash = _ledger.Append("contatos", data).Hash;
        _ledger.Append("contatos", """{"Name":"Bia","Email":"bia@exemplo.com"}""");

        ApiResponse<List<Contact>> list = await _service.ListContactsAsync("contatos", CancellationToken.None);
        ApiResponse<Contact> single = await _service.GetContactFromBlockAsync("contatos", hash, CancellationToken.None);

        Assert.Equal(["Ana", "Bia"], list.Data!.Select(c => c.Name));
        Assert.False(single.Success);
    }

    [Fact]
    public async Task ListarContatos_MantemContatoAntigoIncompleto()
    {
        _ledger.Append("contatos", """{"Name":"Ana","Email":""}""");

        ApiResponse<List<Contact>> result = await _service.ListContactsAsync("contatos", CancellationToken.None);

        Assert.Equal("Ana", Assert.Single(result.Data!).Name);
    }

    [Fact]
    public async Task AdicionarBloco_SemId_GeraUm()
    {
        Contact saved = await AddAndReadBack(new Contact { Name = "Ana", Email = "ana@exemplo.com" });

        Assert.True(Guid.TryParse(saved.Id, out _));
    }

    [Fact]
    public async Task AdicionarBloco_ComId_Preserva()
    {
        Contact saved = await AddAndReadBack(new Contact { Id = "meu-id", Name = "Ana", Email = "ana@exemplo.com" });

        Assert.Equal("meu-id", saved.Id);
    }

    [Fact]
    public async Task AdicionarBloco_CreatedAtVemDoServidor()
    {
        Contact saved = await AddAndReadBack(new Contact { Name = "Ana", Email = "ana@exemplo.com", CreatedAt = 1 });

        Assert.Equal(Now.ToUnixTimeSeconds(), saved.CreatedAt);
    }

    [Theory]
    [InlineData(GraphType.Transaction, Ledger.GraphType.Transaction)]
    [InlineData(GraphType.Identity, Ledger.GraphType.Identity)]
    [InlineData(GraphType.Asset, Ledger.GraphType.Asset)]
    [InlineData(GraphType.Audit, Ledger.GraphType.Audit)]
    [InlineData(GraphType.Custom, Ledger.GraphType.Custom)]
    public async Task TipoDeGrafo_EConvertidoNosDoisSentidos(GraphType api, Ledger.GraphType grpc)
    {
        ApiResponse<GraphInfo> created = await _service.CreateGraphAsync(new CreateGraphRequest { GraphId = "novo", GraphType = api }, CancellationToken.None);

        Assert.Equal(grpc, _ledger.LastCreateGraph!.GraphType);
        Assert.Equal(api, created.Data!.GraphType);
    }

    private async Task<Contact> AddAndReadBack(Contact contact)
    {
        ApiResponse<Block> added = await _service.AddBlockAsync(new AddBlockRequest { GraphId = "contatos", Contact = contact }, CancellationToken.None);
        return JsonSerializer.Deserialize<Contact>(added.Data!.Data)!;
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
