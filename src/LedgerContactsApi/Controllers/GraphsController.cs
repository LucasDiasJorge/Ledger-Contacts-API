using Microsoft.AspNetCore.Mvc;
using LedgerContactsApi.Models;
using LedgerContactsApi.Services;

namespace LedgerContactsApi.Controllers;

[ApiController]
[Route("api/graphs")]
public class GraphsController : ControllerBase
{
    private readonly ContactLedgerService _service;
    private readonly ILogger<GraphsController> _logger;

    public GraphsController(ContactLedgerService service, ILogger<GraphsController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<GraphInfo>>> CreateGraph([FromBody] CreateGraphRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP POST /api/graphs - GraphId={GraphId}", request.GraphId);
        ApiResponse<GraphInfo> result = await _service.CreateGraphAsync(request, cancellationToken);
        if (result.Success)
        {
            return Ok(result);
        }

        // O ledger não diz por que recusou. Se o grafo já existe, o pedido é duplicado; senão, a falha é do ledger
        ApiResponse<GraphInfo> existing = await _service.GetGraphInfoAsync(request.GraphId, cancellationToken);
        if (existing.Success)
        {
            return BadRequest(result);
        }

        result.Message = "O ledger não criou o grafo";
        return StatusCode(StatusCodes.Status502BadGateway, result);
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<GraphInfo>>>> ListGraphs(CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs");
        ApiResponse<List<GraphInfo>> result = await _service.ListGraphsAsync(cancellationToken);
        return Ok(result);
    }

    [HttpGet("{graphId}")]
    public async Task<ActionResult<ApiResponse<GraphInfo>>> GetGraph(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs/{GraphId}", graphId);
        ApiResponse<GraphInfo> result = await _service.GetGraphInfoAsync(graphId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpGet("{graphId}/verify")]
    public async Task<ActionResult<VerifyGraphResponse>> VerifyGraph(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs/{GraphId}/verify", graphId);
        VerifyGraphResponse result = await _service.VerifyGraphAsync(graphId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpGet("validate/all")]
    public async Task<ActionResult<CrossValidateResponse>> CrossValidateGraphs(CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs/validate/all");
        CrossValidateResponse result = await _service.CrossValidateGraphsAsync(cancellationToken);
        return result.Success ? Ok(result) : StatusCode(StatusCodes.Status502BadGateway, result);
    }
}
