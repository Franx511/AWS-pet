namespace ContractHub.Modules.Contracts;

// Minimal stand-in for real document upload (Textract/S3, Week 22) — exists in Week 3
// only to give Contract a child collection to demonstrate N+1 with.
internal sealed class ContractDocument
{
    public Guid Id { get; }
    public Guid ContractId { get; }
    public string FileName { get; } = string.Empty;
    public DateTimeOffset UploadedAtUtc { get; }

    private ContractDocument()
    {
    }

    internal ContractDocument(Guid id, Guid contractId, string fileName, DateTimeOffset uploadedAtUtc)
    {
        Id = id;
        ContractId = contractId;
        FileName = fileName;
        UploadedAtUtc = uploadedAtUtc;
    }
}
