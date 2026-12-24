using Grpc.Core;
using Ledger;

namespace LedgerContactsApi.Tests;

/// <summary>
/// Ledger em memória com o mesmo comportamento do Ledger-GRPC: o gênese ocupa a altura 0 e conta em
/// total_blocks, e "não encontrado" volta como success = false, não como exceção.
/// </summary>
public class FakeLedgerClient : LedgerService.LedgerServiceClient
{
    public const string InternalDetail = "detalhe interno 10.0.0.7";

    private readonly Dictionary<string, FakeGraph> _graphs = new();
    private int _nextHash;

    /// <summary>Quando definido, toda chamada lança RpcException com este status.</summary>
    public StatusCode? FailWith { get; set; }

    /// <summary>Simula disco com defeito: gravar e ler intervalo voltam com success = false, sem exceção.</summary>
    public bool BrokenStorage { get; set; }

    /// <summary>Uma entrada por chamada recebida, inclusive as que falham.</summary>
    public List<(string Method, CallOptions Options)> Calls { get; } = new();

    public CreateGraphRequest? LastCreateGraph { get; private set; }

    /// <summary>Grava direto no ledger, sem passar pela API.</summary>
    public Block Append(string graphId, string data)
    {
        List<Block> blocks = _graphs[graphId].Blocks;
        Block block = new()
        {
            Hash = $"hash-{++_nextHash}",
            PreviousHash = blocks.Count == 0 ? "0" : blocks[^1].Hash,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Data = data,
            Height = (ulong)blocks.Count,
            GraphId = graphId
        };
        blocks.Add(block);
        return block;
    }

    public void Seed(string graphId, GraphType type = GraphType.Identity, string description = "")
    {
        _graphs.Add(graphId, new FakeGraph(type, description));
        Append(graphId, "Genesis Block");
    }

    public override AsyncUnaryCall<CreateGraphResponse> CreateGraphAsync(CreateGraphRequest request, CallOptions options) =>
        Reply("CreateGraph", options, () =>
        {
            LastCreateGraph = request;
            if (_graphs.ContainsKey(request.GraphId))
            {
                return new CreateGraphResponse { Message = $"Graph '{request.GraphId}' already exists" };
            }
            if (BrokenStorage)
            {
                return new CreateGraphResponse { Message = $"Failed to save graph: {InternalDetail}" };
            }

            Seed(request.GraphId, request.GraphType, request.Description);
            return new CreateGraphResponse
            {
                Success = true,
                Message = "Graph created successfully",
                GraphInfo = Info(request.GraphId)
            };
        });

    public override AsyncUnaryCall<AddBlockResponse> AddBlockAsync(AddBlockRequest request, CallOptions options) =>
        Reply("AddBlock", options, () =>
        {
            if (!_graphs.ContainsKey(request.GraphId))
            {
                return new AddBlockResponse { Message = $"Graph '{request.GraphId}' not found" };
            }
            if (BrokenStorage)
            {
                return new AddBlockResponse { Message = $"Failed to persist block: {InternalDetail}" };
            }

            Block block = Append(request.GraphId, request.Data);
            block.CrossReferences.AddRange(request.CrossReferences);
            return new AddBlockResponse { Success = true, Message = "Block added successfully", Block = block };
        });

    public override AsyncUnaryCall<GetBlockResponse> GetBlockAsync(GetBlockRequest request, CallOptions options) =>
        Reply("GetBlock", options, () =>
        {
            Block? block = BlocksOf(request.GraphId).FirstOrDefault(b => b.Hash == request.Hash);
            return block == null
                ? new GetBlockResponse { Message = "Block not found" }
                : new GetBlockResponse { Success = true, Message = "Block found", Block = block };
        });

    public override AsyncUnaryCall<GetBlockResponse> GetLatestBlockAsync(GetLatestBlockRequest request, CallOptions options) =>
        Reply("GetLatestBlock", options, () =>
        {
            Block? block = BlocksOf(request.GraphId).LastOrDefault();
            return block == null
                ? new GetBlockResponse { Message = "No blocks in graph" }
                : new GetBlockResponse { Success = true, Message = "Latest block found", Block = block };
        });

    // Como no servidor, um grafo inexistente devolve success = true e nenhum bloco
    public override AsyncUnaryCall<GetBlockRangeResponse> GetBlockRangeAsync(GetBlockRangeRequest request, CallOptions options) =>
        Reply("GetBlockRange", options, () =>
        {
            if (BrokenStorage)
            {
                return new GetBlockRangeResponse();
            }

            GetBlockRangeResponse response = new() { Success = true };
            response.Blocks.AddRange(BlocksOf(request.GraphId)
                .Where(b => b.Height >= request.StartHeight && b.Height <= request.EndHeight));
            return response;
        });

    public override AsyncUnaryCall<GetGraphInfoResponse> GetGraphInfoAsync(GetGraphInfoRequest request, CallOptions options) =>
        Reply("GetGraphInfo", options, () => _graphs.TryGetValue(request.GraphId, out FakeGraph? graph)
            ? new GetGraphInfoResponse
            {
                Success = true,
                GraphId = request.GraphId,
                GraphType = graph.Type,
                TotalBlocks = (ulong)graph.Blocks.Count,
                LatestHash = graph.Blocks[^1].Hash,
                CreatedAt = graph.Blocks[0].Timestamp,
                IsValid = true
            }
            : new GetGraphInfoResponse { GraphId = request.GraphId });

    public override AsyncUnaryCall<ListGraphsResponse> ListGraphsAsync(ListGraphsRequest request, CallOptions options) =>
        Reply("ListGraphs", options, () =>
        {
            ListGraphsResponse response = new();
            response.Graphs.AddRange(_graphs.Keys.Select(Info));
            return response;
        });

    public override AsyncUnaryCall<VerifyGraphResponse> VerifyGraphAsync(VerifyGraphRequest request, CallOptions options) =>
        Reply("VerifyGraph", options, () => _graphs.ContainsKey(request.GraphId)
            ? new VerifyGraphResponse { Success = true, IsValid = true, Message = "Graph is valid" }
            : new VerifyGraphResponse { Message = $"Graph '{request.GraphId}' not found" });

    public override AsyncUnaryCall<CrossValidateResponse> CrossValidateGraphsAsync(CrossValidateRequest request, CallOptions options) =>
        Reply("CrossValidateGraphs", options, () =>
        {
            CrossValidateResponse response = new() { Success = true, AllValid = true, Message = "All graphs are valid" };
            foreach (string id in _graphs.Keys)
            {
                response.GraphStatuses.Add(id, true);
            }
            return response;
        });

    private IEnumerable<Block> BlocksOf(string graphId) =>
        _graphs.TryGetValue(graphId, out FakeGraph? graph) ? graph.Blocks : [];

    private GraphInfo Info(string graphId)
    {
        FakeGraph graph = _graphs[graphId];
        return new GraphInfo
        {
            GraphId = graphId,
            GraphType = graph.Type,
            TotalBlocks = (ulong)graph.Blocks.Count,
            Description = graph.Description
        };
    }

    private AsyncUnaryCall<T> Reply<T>(string method, CallOptions options, Func<T> handler)
    {
        Calls.Add((method, options));
        Status status = FailWith is { } code ? new Status(code, InternalDetail) : Status.DefaultSuccess;
        Task<T> response = FailWith == null
            ? Task.FromResult(handler())
            : Task.FromException<T>(new RpcException(status));

        return new AsyncUnaryCall<T>(
            response,
            Task.FromResult(new Metadata()),
            () => status,
            () => new Metadata(),
            () => { });
    }

    private sealed record FakeGraph(GraphType Type, string Description)
    {
        public List<Block> Blocks { get; } = new();
    }
}
