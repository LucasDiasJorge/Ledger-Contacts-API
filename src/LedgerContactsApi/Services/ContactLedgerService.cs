using System.Text.Json;
using LedgerContactsApi.Models;

namespace LedgerContactsApi.Services;

/// <summary>
/// Serviço que abstrai o backend gRPC do ledger de contatos
/// </summary>
public class ContactLedgerService
{
    private readonly ILogger<ContactLedgerService> _logger;
    private readonly LedgerGrpcClient _grpcClient;
    private readonly TimeProvider _timeProvider;

    public ContactLedgerService(ILogger<ContactLedgerService> logger, LedgerGrpcClient grpcClient, TimeProvider timeProvider)
    {
        _logger = logger;
        _grpcClient = grpcClient;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// Cria um novo grafo no backend gRPC
    /// </summary>
    public async Task<ApiResponse<GraphInfo>> CreateGraphAsync(CreateGraphRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Criando grafo: {GraphId}", request.GraphId);

        Ledger.GraphType grpcType = MapToGrpcGraphType(request.GraphType);
        Ledger.CreateGraphResponse response = await _grpcClient.CreateGraphAsync(
            request.GraphId,
            grpcType,
            request.Description,
            cancellationToken);

        GraphInfo? graphInfo = null;
        if (response.Success)
        {
            graphInfo = await FetchGraphDetailsAsync(request.GraphId, cancellationToken);
        }

        return new ApiResponse<GraphInfo>
        {
            Success = response.Success,
            Message = response.Message,
            Data = graphInfo
        };
    }

    /// <summary>
    /// Adiciona um novo bloco com contato ao grafo remoto
    /// </summary>
    public async Task<ApiResponse<Block>> AddBlockAsync(AddBlockRequest request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Adicionando bloco ao grafo: {GraphId}", request.GraphId);

        if (string.IsNullOrEmpty(request.Contact.Id))
        {
            request.Contact.Id = Guid.NewGuid().ToString();
        }
        request.Contact.CreatedAt = _timeProvider.GetUtcNow().ToUnixTimeSeconds();

        string contactData = JsonSerializer.Serialize(request.Contact);
        Ledger.AddBlockResponse response = await _grpcClient.AddBlockAsync(
            request.GraphId,
            contactData,
            request.CrossReferences,
            cancellationToken);

        return new ApiResponse<Block>
        {
            Success = response.Success,
            Message = response.Message,
            Data = response.Block != null ? MapBlock(response.Block) : null
        };
    }

    /// <summary>
    /// Obtém um bloco por hash
    /// </summary>
    public async Task<ApiResponse<Block>> GetBlockAsync(string graphId, string hash, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Buscando bloco: GraphId={GraphId}, Hash={Hash}", graphId, hash);

        Ledger.GetBlockResponse response = await _grpcClient.GetBlockAsync(graphId, hash, cancellationToken);
        return new ApiResponse<Block>
        {
            Success = response.Success,
            Message = response.Message,
            Data = response.Block != null ? MapBlock(response.Block) : null
        };
    }

    /// <summary>
    /// Obtém o último bloco de um grafo
    /// </summary>
    public async Task<ApiResponse<Block>> GetLatestBlockAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Buscando último bloco: GraphId={GraphId}", graphId);

        Ledger.GetBlockResponse response = await _grpcClient.GetLatestBlockAsync(graphId, cancellationToken);
        return new ApiResponse<Block>
        {
            Success = response.Success,
            Message = response.Message,
            Data = response.Block != null ? MapBlock(response.Block) : null
        };
    }

    /// <summary>
    /// Obtém informações detalhadas do grafo
    /// </summary>
    public async Task<ApiResponse<GraphInfo>> GetGraphInfoAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Buscando informações do grafo: {GraphId}", graphId);

        GraphInfo? info = await FetchGraphDetailsAsync(graphId, cancellationToken);
        bool success = info != null;
        return new ApiResponse<GraphInfo>
        {
            Success = success,
            Message = success ? "Informações do grafo encontradas" : "Grafo não encontrado",
            Data = info
        };
    }

    /// <summary>
    /// Lista todos os grafos cadastrados
    /// </summary>
    public async Task<ApiResponse<List<GraphInfo>>> ListGraphsAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Listando grafos");

        Ledger.ListGraphsResponse response = await _grpcClient.ListGraphsAsync(cancellationToken);
        List<GraphInfo> data = response.Graphs
            .Select(MapGraphInfo)
            .ToList();

        return new ApiResponse<List<GraphInfo>>
        {
            Success = true,
            Message = $"Total de {data.Count} grafo(s) encontrado(s)",
            Data = data
        };
    }

    /// <summary>
    /// Verifica a integridade de um grafo
    /// </summary>
    public async Task<VerifyGraphResponse> VerifyGraphAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Verificando grafo: {GraphId}", graphId);

        Ledger.VerifyGraphResponse response = await _grpcClient.VerifyGraphAsync(graphId, cancellationToken);
        return new VerifyGraphResponse
        {
            Success = response.Success,
            IsValid = response.IsValid,
            Message = response.Message,
            Errors = response.Errors.ToList()
        };
    }

    /// <summary>
    /// Executa validação cruzada de todos os grafos
    /// </summary>
    public async Task<CrossValidateResponse> CrossValidateGraphsAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Validando todos os grafos");

        Ledger.CrossValidateResponse response = await _grpcClient.CrossValidateGraphsAsync(cancellationToken);
        return new CrossValidateResponse
        {
            Success = response.Success,
            AllValid = response.AllValid,
            Message = response.Message,
            GraphStatuses = response.GraphStatuses.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        };
    }

    /// <summary>
    /// Obtém blocos por range de altura
    /// </summary>
    public async Task<ApiResponse<List<Block>>> GetBlockRangeAsync(string graphId, ulong startHeight, ulong endHeight, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Buscando blocos: GraphId={GraphId}, Start={Start}, End={End}",
            graphId, startHeight, endHeight);

        Ledger.GetBlockRangeResponse response = await _grpcClient.GetBlockRangeAsync(graphId, startHeight, endHeight, cancellationToken);
        List<Block> blocks = response.Blocks.Select(MapBlock).ToList();

        // O ledger responde sucesso e nenhum bloco também quando o grafo não existe
        if (blocks.Count == 0 && await FetchGraphDetailsAsync(graphId, cancellationToken) == null)
        {
            return Failure<List<Block>>("Grafo não encontrado");
        }

        return new ApiResponse<List<Block>>
        {
            Success = true,
            Message = $"{blocks.Count} bloco(s) encontrado(s)",
            Data = blocks
        };
    }

    /// <summary>
    /// Obtém o contato armazenado em um bloco específico
    /// </summary>
    public async Task<ApiResponse<Contact>> GetContactFromBlockAsync(string graphId, string hash, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Extraindo contato: GraphId={GraphId}, Hash={Hash}", graphId, hash);

        ApiResponse<Block> blockResponse = await GetBlockAsync(graphId, hash, cancellationToken);
        if (!blockResponse.Success || blockResponse.Data == null)
        {
            return new ApiResponse<Contact>
            {
                Success = false,
                Message = blockResponse.Message
            };
        }

        Contact? contact = ParseContact(blockResponse.Data.Data);
        return contact == null
            ? Failure<Contact>("O bloco não contém um contato")
            : new ApiResponse<Contact>
            {
                Success = true,
                Message = "Contato encontrado",
                Data = contact
            };
    }

    /// <summary>
    /// Lista todos os contatos gravados em um grafo
    /// </summary>
    public async Task<ApiResponse<List<Contact>>> ListContactsAsync(string graphId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("[gRPC] Listando contatos: GraphId={GraphId}", graphId);

        GraphInfo? info = await FetchGraphDetailsAsync(graphId, cancellationToken);
        if (info == null)
        {
            return new ApiResponse<List<Contact>>
            {
                Success = false,
                Message = "Grafo não encontrado"
            };
        }

        ulong totalBlocks = info.TotalBlocks;
        if (totalBlocks <= 1)
        {
            return new ApiResponse<List<Contact>>
            {
                Success = true,
                Message = "Nenhum contato encontrado",
                Data = new List<Contact>()
            };
        }

        Ledger.GetBlockRangeResponse response = await _grpcClient.GetBlockRangeAsync(graphId, 1, totalBlocks, cancellationToken);
        List<Contact> contacts = new List<Contact>();

        foreach (Ledger.Block block in response.Blocks)
        {
            Contact? contact = ParseContact(block.Data);
            if (contact == null)
            {
                _logger.LogWarning("Bloco sem contato válido: {Hash}", block.Hash);
                continue;
            }
            contacts.Add(contact);
        }

        return new ApiResponse<List<Contact>>
        {
            Success = true,
            Message = $"{contacts.Count} contato(s) encontrado(s)",
            Data = contacts
        };
    }

    private async Task<GraphInfo?> FetchGraphDetailsAsync(string graphId, CancellationToken cancellationToken)
    {
        Ledger.GetGraphInfoResponse response = await _grpcClient.GetGraphInfoAsync(graphId, cancellationToken);
        if (!response.Success)
        {
            return null;
        }

        return new GraphInfo
        {
            GraphId = response.GraphId,
            GraphType = MapFromGrpcGraphType(response.GraphType),
            TotalBlocks = response.TotalBlocks,
            Description = string.Empty,
            LatestHash = response.LatestHash,
            CreatedAt = response.CreatedAt,
            IsValid = response.IsValid
        };
    }

    /// <summary>
    /// Lê o contato de um bloco. Devolve null se o conteúdo não é JSON ou não traz nenhum dado de contato.
    /// </summary>
    private static Contact? ParseContact(string data)
    {
        try
        {
            Contact? contact = JsonSerializer.Deserialize<Contact>(data);
            bool empty = contact == null
                || (string.IsNullOrWhiteSpace(contact.Name)
                    && string.IsNullOrWhiteSpace(contact.Email)
                    && string.IsNullOrWhiteSpace(contact.Phone));
            return empty ? null : contact;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // A listagem do ledger não traz LatestHash, CreatedAt nem IsValid
    private static GraphInfo MapGraphInfo(Ledger.GraphInfo info)
    {
        return new GraphInfo
        {
            GraphId = info.GraphId,
            GraphType = MapFromGrpcGraphType(info.GraphType),
            TotalBlocks = info.TotalBlocks,
            Description = info.Description,
            LatestHash = string.Empty
        };
    }

    private static Block MapBlock(Ledger.Block block)
    {
        return new Block
        {
            Hash = block.Hash,
            PreviousHash = block.PreviousHash,
            Timestamp = block.Timestamp,
            Nonce = block.Nonce,
            Data = block.Data,
            Height = block.Height,
            GraphId = block.GraphId,
            CrossReferences = block.CrossReferences.ToList()
        };
    }

    private static Ledger.GraphType MapToGrpcGraphType(GraphType type)
    {
        return type switch
        {
            GraphType.Transaction => Ledger.GraphType.Transaction,
            GraphType.Identity => Ledger.GraphType.Identity,
            GraphType.Asset => Ledger.GraphType.Asset,
            GraphType.Audit => Ledger.GraphType.Audit,
            GraphType.Custom => Ledger.GraphType.Custom,
            _ => Ledger.GraphType.Custom
        };
    }

    private static GraphType MapFromGrpcGraphType(Ledger.GraphType type)
    {
        return type switch
        {
            Ledger.GraphType.Transaction => GraphType.Transaction,
            Ledger.GraphType.Identity => GraphType.Identity,
            Ledger.GraphType.Asset => GraphType.Asset,
            Ledger.GraphType.Audit => GraphType.Audit,
            Ledger.GraphType.Custom => GraphType.Custom,
            _ => GraphType.Custom
        };
    }

    private static ApiResponse<T> Failure<T>(string message)
    {
        return new ApiResponse<T>
        {
            Success = false,
            Message = message
        };
    }
}
