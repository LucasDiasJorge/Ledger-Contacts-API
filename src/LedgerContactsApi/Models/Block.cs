namespace LedgerContactsApi.Models;

/// <summary>
/// Representa um bloco no ledger de contatos
/// </summary>
public class Block
{
    public string Hash { get; set; } = string.Empty;
    public string PreviousHash { get; set; } = string.Empty;
    public long Timestamp { get; set; }
    public ulong Nonce { get; set; }
    public string Data { get; set; } = string.Empty;
    public ulong Height { get; set; }
    public string GraphId { get; set; } = string.Empty;
    public List<string> CrossReferences { get; set; } = new List<string>();
}
