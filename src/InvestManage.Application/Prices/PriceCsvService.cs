using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using InvestManage.Application.Common;
using InvestManage.Domain.Prices;

namespace InvestManage.Application.Prices;

public sealed record PriceCsvRow(int Line, DateOnly PriceDate, decimal Price, PriceType Type);
public sealed record PriceCsvIssue(int Line, string Message);
public sealed record PriceCsvPreview(IReadOnlyList<PriceCsvRow> Rows, IReadOnlyList<PriceCsvIssue> Issues)
{
    public bool CanImport => Rows.Count > 0 && Issues.Count == 0;
}

public sealed class PriceCsvService(IPriceHistoryRepository repository)
{
    private const string Source = "CSV";

    public async Task<PriceCsvPreview> PreviewAsync(Guid investmentItemId, string csv,
        CancellationToken cancellationToken = default)
    {
        var item = await repository.FindItemAsync(investmentItemId, cancellationToken)
            ?? throw new ResourceNotFoundException("Investment item", investmentItemId);
        if (string.IsNullOrWhiteSpace(csv)) return new PriceCsvPreview([], [new PriceCsvIssue(1, "CSV content is empty.")]);

        var rows = new List<PriceCsvRow>();
        var issues = new List<PriceCsvIssue>();
        using var reader = new StringReader(csv);
        using var parser = new TextFieldParser(reader) { TextFieldType = FieldType.Delimited, HasFieldsEnclosedInQuotes = true };
        parser.SetDelimiters(",");
        try
        {
            if (parser.EndOfData || !IsHeader(parser.ReadFields()))
                return new PriceCsvPreview([], [new PriceCsvIssue(1, "Expected header: Date,Price,Type.")]);

            while (!parser.EndOfData)
            {
                var line = (int)parser.LineNumber;
                var fields = parser.ReadFields();
                if (fields is not { Length: 3 } ||
                    !DateOnly.TryParseExact(fields[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var date) ||
                    !decimal.TryParse(fields[1].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var price) ||
                    !Enum.TryParse<PriceType>(fields[2].Trim(), true, out var type) || !Enum.IsDefined(type) ||
                    price <= 0 || price >= 100_000_000_000m || DecimalPlaces(price) > item.PricePrecision)
                {
                    issues.Add(new PriceCsvIssue(line, "Expected YYYY-MM-DD, positive price within investment precision, and a supported price type."));
                    continue;
                }

                rows.Add(new PriceCsvRow(line, date, price, type));
            }
        }
        catch (MalformedLineException exception)
        {
            issues.Add(new PriceCsvIssue((int)exception.LineNumber, "Malformed CSV row."));
        }

        foreach (var duplicate in rows.GroupBy(row => (row.PriceDate, row.Type)).Where(group => group.Count() > 1))
            issues.Add(new PriceCsvIssue(duplicate.Last().Line, "Duplicate date and price type in the CSV file."));

        var existing = await repository.ListBySourceAsync(investmentItemId, Source, cancellationToken);
        var existingKeys = existing.Select(price => (price.PriceDate, price.Type)).ToHashSet();
        foreach (var row in rows.Where(row => existingKeys.Contains((row.PriceDate, row.Type))))
            issues.Add(new PriceCsvIssue(row.Line, "This CSV price already exists. Correct it manually or remove the row."));

        return new PriceCsvPreview(rows, issues);
    }

    public async Task<int> ImportAsync(Guid investmentItemId, string csv, CancellationToken cancellationToken = default)
    {
        var preview = await PreviewAsync(investmentItemId, csv, cancellationToken);
        if (!preview.CanImport)
            throw new ApplicationValidationException(new Dictionary<string, string[]>
            {
                ["csv"] = preview.Issues.Select(issue => $"Line {issue.Line}: {issue.Message}").ToArray()
            });

        foreach (var row in preview.Rows)
            repository.Add(new PriceHistory(Guid.NewGuid(), investmentItemId, row.PriceDate, row.Price, row.Type, Source));
        await repository.SaveChangesAsync(cancellationToken);
        return preview.Rows.Count;
    }

    private static bool IsHeader(string[]? fields) => fields is { Length: 3 } &&
        fields[0].Trim().Equals("Date", StringComparison.OrdinalIgnoreCase) &&
        fields[1].Trim().Equals("Price", StringComparison.OrdinalIgnoreCase) &&
        fields[2].Trim().Equals("Type", StringComparison.OrdinalIgnoreCase);

    private static int DecimalPlaces(decimal value) => (decimal.GetBits(value)[3] >> 16) & 0x7F;
}
