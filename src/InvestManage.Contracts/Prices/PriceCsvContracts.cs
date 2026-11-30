namespace InvestManage.Contracts.Prices;

public sealed record PriceCsvRequest(string Csv);
public sealed record PriceCsvRowResponse(int Line, DateOnly PriceDate, decimal Price, PriceType Type);
public sealed record PriceCsvIssueResponse(int Line, string Message);
public sealed record PriceCsvPreviewResponse(IReadOnlyList<PriceCsvRowResponse> Rows,
    IReadOnlyList<PriceCsvIssueResponse> Issues, bool CanImport);
public sealed record PriceCsvImportResponse(int ImportedCount);
