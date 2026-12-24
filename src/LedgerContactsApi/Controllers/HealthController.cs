using Microsoft.AspNetCore.Mvc;
using LedgerContactsApi.Services;

namespace LedgerContactsApi.Controllers;

[ApiController]
[Route("api/grpc")]
public class HealthController : ControllerBase
{
    private readonly LedgerGrpcClient _grpcClient;
    private readonly ILogger<HealthController> _logger;

    public HealthController(LedgerGrpcClient grpcClient, ILogger<HealthController> logger)
    {
        _grpcClient = grpcClient;
        _logger = logger;
    }

    [HttpGet("health")]
    public async Task<IActionResult> GetHealthAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/grpc/health");
        // Se o ledger não responder, o LedgerExceptionHandler devolve o status de erro
        await _grpcClient.ListGraphsAsync(cancellationToken);
        return Ok(new { success = true });
    }
}
