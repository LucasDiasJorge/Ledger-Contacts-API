using Ledger;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LedgerContactsApi.Tests;

/// <summary>
/// Sobe a API em memória com o ledger falso no lugar do cliente gRPC
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public FakeLedgerClient Ledger { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
            services.AddSingleton<LedgerService.LedgerServiceClient>(Ledger));
    }
}
