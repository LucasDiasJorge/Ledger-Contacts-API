using Grpc.Core;
using LedgerContactsApi.Models;
using Microsoft.AspNetCore.Diagnostics;

namespace LedgerContactsApi.Services;

/// <summary>
/// Converte as falhas do ledger em status HTTP, sem expor a mensagem interna
/// </summary>
public class LedgerExceptionHandler : IExceptionHandler
{
    private readonly ILogger<LedgerExceptionHandler> _logger;

    public LedgerExceptionHandler(ILogger<LedgerExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not RpcException rpc)
        {
            return false;
        }

        if (context.RequestAborted.IsCancellationRequested)
        {
            // O cliente desistiu: não há a quem responder, e não é erro do ledger
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        (int status, string message) = rpc.StatusCode switch
        {
            StatusCode.Unavailable => (StatusCodes.Status503ServiceUnavailable, "Ledger indisponível"),
            StatusCode.DeadlineExceeded => (StatusCodes.Status504GatewayTimeout, "O ledger não respondeu a tempo"),
            StatusCode.NotFound => (StatusCodes.Status404NotFound, "Não encontrado no ledger"),
            StatusCode.InvalidArgument => (StatusCodes.Status400BadRequest, "O ledger recusou os dados enviados"),
            _ => (StatusCodes.Status502BadGateway, "Falha no ledger")
        };

        _logger.LogError(rpc, "Falha gRPC {GrpcStatus} em {Method} {Path}",
            rpc.StatusCode, context.Request.Method, context.Request.Path);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(
            new ApiResponse<object> { Success = false, Message = message }, cancellationToken);
        return true;
    }
}
