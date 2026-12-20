using Grpc.Net.Client;
using Ledger;

namespace LedgerContactsApi.Services;

/// <summary>
/// Cliente gRPC para comunicação com o serviço Ledger-GRPC externo
/// </summary>
public class LedgerGrpcClient : IDisposable
{
    private readonly ILogger<LedgerGrpcClient> _logger;
    private readonly GrpcChannel _channel;
    private readonly Ledger.LedgerService.LedgerServiceClient _client;
    private readonly string _serverAddress;

    public LedgerGrpcClient(ILogger<LedgerGrpcClient> logger, IConfiguration configuration)
    {
        _logger = logger;
        // "BlockchainServerAddress" é a chave anterior à renomeação para Ledger-Contacts-API; continua aceita
        _serverAddress = configuration.GetValue<string>("GrpcSettings:LedgerServerAddress")
            ?? configuration.GetValue<string>("GrpcSettings:BlockchainServerAddress")
            ?? "http://localhost:50051";
        
        _logger.LogInformation("Inicializando cliente gRPC para: {ServerAddress}", _serverAddress);
        
        _channel = GrpcChannel.ForAddress(_serverAddress);
        _client = new Ledger.LedgerService.LedgerServiceClient(_channel);
        
        _logger.LogInformation("Cliente gRPC inicializado com sucesso");
    }

    /// <summary>
    /// Cria um novo grafo no servidor do ledger
    /// </summary>
    public async Task<Ledger.CreateGraphResponse> CreateGraphAsync(string graphId, Ledger.GraphType graphType, string description)
    {
        _logger.LogInformation("gRPC: Criando grafo - GraphId={GraphId}, Type={GraphType}", graphId, graphType);

        Ledger.CreateGraphRequest request = new Ledger.CreateGraphRequest
        {
            GraphId = graphId,
            GraphType = graphType,
            Description = description
        };

        try
        {
            Ledger.CreateGraphResponse response = await _client.CreateGraphAsync(request);
            _logger.LogInformation("gRPC: Grafo criado - Success={Success}, Message={Message}", response.Success, response.Message);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao criar grafo");
            throw;
        }
    }

    /// <summary>
    /// Adiciona um novo bloco ao grafo
    /// </summary>
    public async Task<Ledger.AddBlockResponse> AddBlockAsync(string graphId, string data, List<string>? crossReferences = null)
    {
        _logger.LogInformation("gRPC: Adicionando bloco - GraphId={GraphId}", graphId);

        Ledger.AddBlockRequest request = new Ledger.AddBlockRequest
        {
            GraphId = graphId,
            Data = data
        };

        if (crossReferences != null)
        {
            request.CrossReferences.AddRange(crossReferences);
        }

        try
        {
            Ledger.AddBlockResponse response = await _client.AddBlockAsync(request);
            _logger.LogInformation("gRPC: Bloco adicionado - Success={Success}, Hash={Hash}", 
                response.Success, response.Block?.Hash ?? "N/A");
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao adicionar bloco");
            throw;
        }
    }

    /// <summary>
    /// Obtém um bloco pelo hash
    /// </summary>
    public async Task<Ledger.GetBlockResponse> GetBlockAsync(string graphId, string hash)
    {
        _logger.LogInformation("gRPC: Obtendo bloco - GraphId={GraphId}, Hash={Hash}", graphId, hash);

        Ledger.GetBlockRequest request = new Ledger.GetBlockRequest
        {
            GraphId = graphId,
            Hash = hash
        };

        try
        {
            Ledger.GetBlockResponse response = await _client.GetBlockAsync(request);
            _logger.LogInformation("gRPC: Bloco obtido - Success={Success}", response.Success);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao obter bloco");
            throw;
        }
    }

    /// <summary>
    /// Obtém o último bloco do grafo
    /// </summary>
    public async Task<Ledger.GetBlockResponse> GetLatestBlockAsync(string graphId)
    {
        _logger.LogInformation("gRPC: Obtendo último bloco - GraphId={GraphId}", graphId);

        Ledger.GetLatestBlockRequest request = new Ledger.GetLatestBlockRequest
        {
            GraphId = graphId
        };

        try
        {
            Ledger.GetBlockResponse response = await _client.GetLatestBlockAsync(request);
            _logger.LogInformation("gRPC: Último bloco obtido - Success={Success}, Hash={Hash}", 
                response.Success, response.Block?.Hash ?? "N/A");
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao obter último bloco");
            throw;
        }
    }

    /// <summary>
    /// Obtém informações do grafo
    /// </summary>
    public async Task<Ledger.GetGraphInfoResponse> GetGraphInfoAsync(string graphId)
    {
        _logger.LogInformation("gRPC: Obtendo info do grafo - GraphId={GraphId}", graphId);

        Ledger.GetGraphInfoRequest request = new Ledger.GetGraphInfoRequest
        {
            GraphId = graphId
        };

        try
        {
            Ledger.GetGraphInfoResponse response = await _client.GetGraphInfoAsync(request);
            _logger.LogInformation("gRPC: Info do grafo obtida - Success={Success}, TotalBlocks={TotalBlocks}", 
                response.Success, response.TotalBlocks);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao obter info do grafo");
            throw;
        }
    }

    /// <summary>
    /// Lista todos os grafos
    /// </summary>
    public async Task<Ledger.ListGraphsResponse> ListGraphsAsync()
    {
        _logger.LogInformation("gRPC: Listando grafos");

        Ledger.ListGraphsRequest request = new Ledger.ListGraphsRequest();

        try
        {
            Ledger.ListGraphsResponse response = await _client.ListGraphsAsync(request);
            _logger.LogInformation("gRPC: Grafos listados - Total={Total}", response.Graphs.Count);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao listar grafos");
            throw;
        }
    }

    /// <summary>
    /// Verifica a integridade do grafo
    /// </summary>
    public async Task<Ledger.VerifyGraphResponse> VerifyGraphAsync(string graphId)
    {
        _logger.LogInformation("gRPC: Verificando grafo - GraphId={GraphId}", graphId);

        Ledger.VerifyGraphRequest request = new Ledger.VerifyGraphRequest
        {
            GraphId = graphId
        };

        try
        {
            Ledger.VerifyGraphResponse response = await _client.VerifyGraphAsync(request);
            _logger.LogInformation("gRPC: Verificação concluída - IsValid={IsValid}", response.IsValid);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao verificar grafo");
            throw;
        }
    }

    /// <summary>
    /// Valida todos os grafos
    /// </summary>
    public async Task<Ledger.CrossValidateResponse> CrossValidateGraphsAsync()
    {
        _logger.LogInformation("gRPC: Validando todos os grafos");

        Ledger.CrossValidateRequest request = new Ledger.CrossValidateRequest();

        try
        {
            Ledger.CrossValidateResponse response = await _client.CrossValidateGraphsAsync(request);
            _logger.LogInformation("gRPC: Validação cruzada concluída - AllValid={AllValid}", response.AllValid);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro na validação cruzada");
            throw;
        }
    }

    /// <summary>
    /// Obtém blocos por range de altura
    /// </summary>
    public async Task<Ledger.GetBlockRangeResponse> GetBlockRangeAsync(string graphId, ulong startHeight, ulong endHeight)
    {
        _logger.LogInformation("gRPC: Obtendo blocos por range - GraphId={GraphId}, Start={Start}, End={End}", 
            graphId, startHeight, endHeight);

        Ledger.GetBlockRangeRequest request = new Ledger.GetBlockRangeRequest
        {
            GraphId = graphId,
            StartHeight = startHeight,
            EndHeight = endHeight
        };

        try
        {
            Ledger.GetBlockRangeResponse response = await _client.GetBlockRangeAsync(request);
            _logger.LogInformation("gRPC: Blocos obtidos - Total={Total}", response.Blocks.Count);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "gRPC: Erro ao obter blocos por range");
            throw;
        }
    }

    /// <summary>
    /// Verifica se o servidor está acessível
    /// </summary>
    public async Task<bool> IsServerAvailableAsync()
    {
        _logger.LogInformation("gRPC: Verificando disponibilidade do servidor");

        try
        {
            await ListGraphsAsync();
            _logger.LogInformation("gRPC: Servidor disponível");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "gRPC: Servidor indisponível");
            return false;
        }
    }

    public void Dispose()
    {
        _logger.LogInformation("gRPC: Encerrando conexão com o servidor");
        _channel.Dispose();
    }
}
