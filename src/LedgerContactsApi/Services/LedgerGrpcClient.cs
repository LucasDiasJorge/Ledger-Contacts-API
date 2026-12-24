using Grpc.Core;

namespace LedgerContactsApi.Services;

/// <summary>
/// Cliente gRPC para comunicação com o serviço Ledger-GRPC externo
/// </summary>
public class LedgerGrpcClient
{
    private readonly ILogger<LedgerGrpcClient> _logger;
    private readonly Ledger.LedgerService.LedgerServiceClient _client;
    private readonly TimeSpan _deadline;

    public LedgerGrpcClient(ILogger<LedgerGrpcClient> logger, Ledger.LedgerService.LedgerServiceClient client, IConfiguration configuration)
    {
        _logger = logger;
        _client = client;
        _deadline = TimeSpan.FromSeconds(configuration.GetValue("GrpcSettings:DeadlineSeconds", 5.0));
    }

    /// <summary>
    /// Cria um novo grafo no servidor do ledger
    /// </summary>
    public async Task<Ledger.CreateGraphResponse> CreateGraphAsync(string graphId, Ledger.GraphType graphType, string description, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Criando grafo - GraphId={GraphId}, Type={GraphType}", graphId, graphType);

        Ledger.CreateGraphRequest request = new Ledger.CreateGraphRequest
        {
            GraphId = graphId,
            GraphType = graphType,
            Description = description
        };

        Ledger.CreateGraphResponse response = await _client.CreateGraphAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Grafo criado - Success={Success}, Message={Message}", response.Success, response.Message);
        return response;
    }

    /// <summary>
    /// Adiciona um novo bloco ao grafo
    /// </summary>
    public async Task<Ledger.AddBlockResponse> AddBlockAsync(string graphId, string data, List<string> crossReferences, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Adicionando bloco - GraphId={GraphId}", graphId);

        Ledger.AddBlockRequest request = new Ledger.AddBlockRequest
        {
            GraphId = graphId,
            Data = data
        };
        request.CrossReferences.AddRange(crossReferences);

        Ledger.AddBlockResponse response = await _client.AddBlockAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Bloco adicionado - Success={Success}, Hash={Hash}", 
            response.Success, response.Block?.Hash ?? "N/A");
        return response;
    }

    /// <summary>
    /// Obtém um bloco pelo hash
    /// </summary>
    public async Task<Ledger.GetBlockResponse> GetBlockAsync(string graphId, string hash, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Obtendo bloco - GraphId={GraphId}, Hash={Hash}", graphId, hash);

        Ledger.GetBlockRequest request = new Ledger.GetBlockRequest
        {
            GraphId = graphId,
            Hash = hash
        };

        Ledger.GetBlockResponse response = await _client.GetBlockAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Bloco obtido - Success={Success}", response.Success);
        return response;
    }

    /// <summary>
    /// Obtém o último bloco do grafo
    /// </summary>
    public async Task<Ledger.GetBlockResponse> GetLatestBlockAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Obtendo último bloco - GraphId={GraphId}", graphId);

        Ledger.GetLatestBlockRequest request = new Ledger.GetLatestBlockRequest
        {
            GraphId = graphId
        };

        Ledger.GetBlockResponse response = await _client.GetLatestBlockAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Último bloco obtido - Success={Success}, Hash={Hash}", 
            response.Success, response.Block?.Hash ?? "N/A");
        return response;
    }

    /// <summary>
    /// Obtém informações do grafo
    /// </summary>
    public async Task<Ledger.GetGraphInfoResponse> GetGraphInfoAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Obtendo info do grafo - GraphId={GraphId}", graphId);

        Ledger.GetGraphInfoRequest request = new Ledger.GetGraphInfoRequest
        {
            GraphId = graphId
        };

        Ledger.GetGraphInfoResponse response = await _client.GetGraphInfoAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Info do grafo obtida - Success={Success}, TotalBlocks={TotalBlocks}", 
            response.Success, response.TotalBlocks);
        return response;
    }

    /// <summary>
    /// Lista todos os grafos
    /// </summary>
    public async Task<Ledger.ListGraphsResponse> ListGraphsAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Listando grafos");

        Ledger.ListGraphsRequest request = new Ledger.ListGraphsRequest();

        Ledger.ListGraphsResponse response = await _client.ListGraphsAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Grafos listados - Total={Total}", response.Graphs.Count);
        return response;
    }

    /// <summary>
    /// Verifica a integridade do grafo
    /// </summary>
    public async Task<Ledger.VerifyGraphResponse> VerifyGraphAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Verificando grafo - GraphId={GraphId}", graphId);

        Ledger.VerifyGraphRequest request = new Ledger.VerifyGraphRequest
        {
            GraphId = graphId
        };

        Ledger.VerifyGraphResponse response = await _client.VerifyGraphAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Verificação concluída - IsValid={IsValid}", response.IsValid);
        return response;
    }

    /// <summary>
    /// Valida todos os grafos
    /// </summary>
    public async Task<Ledger.CrossValidateResponse> CrossValidateGraphsAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Validando todos os grafos");

        Ledger.CrossValidateRequest request = new Ledger.CrossValidateRequest();

        Ledger.CrossValidateResponse response = await _client.CrossValidateGraphsAsync(request, Options(cancellationToken));
        _logger.LogInformation("gRPC: Validação cruzada concluída - AllValid={AllValid}", response.AllValid);
        return response;
    }

    /// <summary>
    /// Obtém blocos por range de altura
    /// </summary>
    public async Task<Ledger.GetBlockRangeResponse> GetBlockRangeAsync(string graphId, ulong startHeight, ulong endHeight, CancellationToken cancellationToken)
    {
        _logger.LogInformation("gRPC: Obtendo blocos por range - GraphId={GraphId}, Start={Start}, End={End}", 
            graphId, startHeight, endHeight);

        Ledger.GetBlockRangeRequest request = new Ledger.GetBlockRangeRequest
        {
            GraphId = graphId,
            StartHeight = startHeight,
            EndHeight = endHeight
        };

        Ledger.GetBlockRangeResponse response = await _client.GetBlockRangeAsync(request, Options(cancellationToken));
        if (!response.Success)
        {
            // Aqui success = false é sempre erro interno do ledger: altura ou grafo inexistente volta como sucesso
            throw new RpcException(new Status(StatusCode.Internal, "GetBlockRange devolveu success = false"));
        }

        _logger.LogInformation("gRPC: Blocos obtidos - Total={Total}", response.Blocks.Count);
        return response;
    }

    private CallOptions Options(CancellationToken cancellationToken) =>
        new(deadline: DateTime.UtcNow.Add(_deadline), cancellationToken: cancellationToken);
}
