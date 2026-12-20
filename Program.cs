using Microsoft.OpenApi.Models;
using LedgerContactsApi.Services;

namespace LedgerContactsApi;

public class Program
{
    public static void Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        // Configura logging
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();
        builder.Logging.SetMinimumLevel(LogLevel.Information);

        // Registra serviços
        builder.Services.AddSingleton<LedgerGrpcClient>();
        builder.Services.AddSingleton<ContactLedgerService>();

        // Controllers + Swagger
        builder.Services.AddControllers();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Ledger Contacts API",
                Version = "v1",
                Description = "REST facade for the Ledger-GRPC service"
            });
        });

        WebApplication app = builder.Build();

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "Ledger Contacts API v1");
            options.RoutePrefix = string.Empty;
        });

        app.UseHttpsRedirection();

        app.MapControllers();

        app.Run();
    }
}
