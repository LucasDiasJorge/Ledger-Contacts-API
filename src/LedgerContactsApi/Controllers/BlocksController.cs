using Microsoft.AspNetCore.Mvc;
using LedgerContactsApi.Models;
using LedgerContactsApi.Services;

namespace LedgerContactsApi.Controllers;

[ApiController]
[Route("api/graphs/{graphId}/blocks")]
public class BlocksController : ControllerBase
{
    private readonly ContactLedgerService _service;
    private readonly ILogger<BlocksController> _logger;

    public BlocksController(ContactLedgerService service, ILogger<BlocksController> logger)
    {
        _service = service;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<Block>>> AddBlock(string graphId, [FromBody] AddBlockRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP POST /api/graphs/{GraphId}/blocks", graphId);
        if (request.CrossReferences.Contains(null!))
        {
            ModelState.AddModelError(nameof(request.CrossReferences), "As referências não podem ser nulas");
            return ValidationProblem();
        }

        request.GraphId = graphId;
        ApiResponse<Block> result = await _service.AddBlockAsync(request, cancellationToken);
        if (result.Success)
        {
            return Created($"/api/graphs/{Uri.EscapeDataString(graphId)}/blocks/{result.Data?.Hash}", result);
        }

        // O ledger não diz por que recusou. Se o grafo existe, o contato já foi validado e a falha é do ledger
        ApiResponse<GraphInfo> graph = await _service.GetGraphInfoAsync(graphId, cancellationToken);
        if (!graph.Success)
        {
            return NotFound(result);
        }

        result.Message = "O ledger não gravou o bloco";
        return StatusCode(StatusCodes.Status502BadGateway, result);
    }

    [HttpGet("latest")]
    public async Task<ActionResult<ApiResponse<Block>>> GetLatestBlock(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs/{GraphId}/blocks/latest", graphId);
        ApiResponse<Block> result = await _service.GetLatestBlockAsync(graphId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpGet("{hash}")]
    public async Task<ActionResult<ApiResponse<Block>>> GetBlock(string graphId, string hash, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs/{GraphId}/blocks/{Hash}", graphId, hash);
        ApiResponse<Block> result = await _service.GetBlockAsync(graphId, hash, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpGet("range")]
    public async Task<ActionResult<ApiResponse<List<Block>>>> GetBlockRange(string graphId, [FromQuery] ulong startHeight, [FromQuery] ulong endHeight, CancellationToken cancellationToken)
    {
        _logger.LogInformation("HTTP GET /api/graphs/{GraphId}/blocks/range - {Start}-{End}", graphId, startHeight, endHeight);
        ApiResponse<List<Block>> result = await _service.GetBlockRangeAsync(graphId, startHeight, endHeight, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }
}
