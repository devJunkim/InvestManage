using System.Collections.ObjectModel;
using System.Globalization;
using InvestManage.Client.Services;
using InvestManage.Contracts.Investments;
using InvestManage.Contracts.Prices;

namespace InvestManage.Wpf.ViewModels;

public sealed class PricesViewModel : OperationalViewModel
{
    private readonly IInvestManageApiClient client;
    private InvestmentItemResponse? selectedInvestment;
    private PriceHistoryResponse? selectedPrice;
    private DateTime? priceDate = DateTime.Today;
    private string priceText = string.Empty;
    private PriceType selectedType = PriceType.NetAssetValue;
    private string csvText = string.Empty;
    private PriceCsvPreviewResponse? csvPreview;
    private string? previewedCsv;
    private Guid? previewedInvestmentId;

    public PricesViewModel(IInvestManageApiClient client)
    {
        this.client = client;
        Types = Enum.GetValues<PriceType>();
        LoadInvestmentsCommand = new AsyncCommand(LoadInvestmentsAsync);
        LoadHistoryCommand = new AsyncCommand(LoadHistoryAsync);
        SaveCommand = new AsyncCommand(SaveAsync);
        CopyPreviousCommand = new RelayCommand(CopyPrevious);
        PreviewCsvCommand = new AsyncCommand(PreviewCsvAsync);
        ImportCsvCommand = new AsyncCommand(ImportCsvAsync);
    }

    public ObservableCollection<InvestmentItemResponse> Investments { get; } = [];
    public ObservableCollection<PriceHistoryResponse> History { get; } = [];
    public IReadOnlyList<PriceType> Types { get; }
    public AsyncCommand LoadInvestmentsCommand { get; }
    public AsyncCommand LoadHistoryCommand { get; }
    public AsyncCommand SaveCommand { get; }
    public RelayCommand CopyPreviousCommand { get; }
    public AsyncCommand PreviewCsvCommand { get; }
    public AsyncCommand ImportCsvCommand { get; }

    public InvestmentItemResponse? SelectedInvestment
    {
        get => selectedInvestment;
        set
        {
            if (SetProperty(ref selectedInvestment, value))
            {
                History.Clear();
                SelectedPrice = null;
                CsvPreview = null;
                if (value is not null) _ = LoadHistoryAsync();
            }
        }
    }

    public PriceHistoryResponse? SelectedPrice
    {
        get => selectedPrice;
        set
        {
            if (SetProperty(ref selectedPrice, value) && value is not null)
            {
                PriceDate = value.PriceDate.ToDateTime(TimeOnly.MinValue);
                PriceText = value.Price.ToString(CultureInfo.CurrentCulture);
                SelectedType = value.Type;
            }
        }
    }

    public DateTime? PriceDate { get => priceDate; set => SetProperty(ref priceDate, value); }
    public string PriceText { get => priceText; set => SetProperty(ref priceText, value); }
    public PriceType SelectedType { get => selectedType; set => SetProperty(ref selectedType, value); }
    public string CsvText
    {
        get => csvText;
        set
        {
            if (SetProperty(ref csvText, value)) CsvPreview = null;
        }
    }

    public PriceCsvPreviewResponse? CsvPreview
    {
        get => csvPreview;
        private set
        {
            if (SetProperty(ref csvPreview, value)) OnPropertyChanged(nameof(CanImportCsv));
        }
    }

    public bool CanImportCsv => CsvPreview?.CanImport == true;

    public Task LoadInvestmentsAsync() => RunAsync(async () =>
    {
        var items = await client.GetInvestmentItemsAsync(new InvestmentItemFilter(null, null, null, null, false));
        Investments.Clear();
        foreach (var item in items) Investments.Add(item);
        StatusMessage = $"Loaded {Investments.Count} investments.";
    }, "Loading investments…");

    public Task LoadHistoryAsync() => RunAsync(async () =>
    {
        History.Clear();
        if (SelectedInvestment is null) return;
        var prices = await client.GetPricesAsync(SelectedInvestment.Id);
        foreach (var price in prices) History.Add(price);
        StatusMessage = $"Loaded {History.Count} prices.";
    }, "Loading price history…");

    public Task SaveAsync() => RunAsync(async () =>
    {
        if (SelectedInvestment is null) throw new InvalidOperationException("Select an investment first.");
        if (PriceDate is null) throw new InvalidOperationException("Select a price date.");
        if (!decimal.TryParse(PriceText, NumberStyles.Number, CultureInfo.CurrentCulture, out var price) || price <= 0)
            throw new InvalidOperationException("Enter a positive price.");

        await client.SaveManualPriceAsync(SelectedInvestment.Id,
            new SaveManualPriceRequest(DateOnly.FromDateTime(PriceDate.Value), price, SelectedType));
        var history = await client.GetPricesAsync(SelectedInvestment.Id);
        History.Clear();
        foreach (var entry in history) History.Add(entry);
        StatusMessage = "Price saved.";
    }, "Saving price…");

    private void CopyPrevious()
    {
        var previous = History.FirstOrDefault(price => price.PriceDate < DateOnly.FromDateTime(PriceDate ?? DateTime.Today)
            && price.Type == SelectedType);
        if (previous is not null) PriceText = previous.Price.ToString(CultureInfo.CurrentCulture);
    }

    public Task PreviewCsvAsync() => RunAsync(async () =>
    {
        if (SelectedInvestment is null) throw new InvalidOperationException("Select an investment first.");
        CsvPreview = await client.PreviewPriceCsvAsync(SelectedInvestment.Id, new PriceCsvRequest(CsvText));
        previewedCsv = CsvText;
        previewedInvestmentId = SelectedInvestment.Id;
        StatusMessage = CsvPreview.CanImport
            ? $"Previewed {CsvPreview.Rows.Count} CSV prices. Ready to import."
            : $"CSV has {CsvPreview.Issues.Count} issue(s). Fix the file before importing.";
    }, "Previewing CSV…");

    public Task ImportCsvAsync() => RunAsync(async () =>
    {
        if (!CanImportCsv || SelectedInvestment is null || previewedCsv != CsvText ||
            previewedInvestmentId != SelectedInvestment.Id)
            throw new InvalidOperationException("Preview this CSV for the selected investment before importing.");

        var result = await client.ImportPriceCsvAsync(SelectedInvestment.Id, new PriceCsvRequest(CsvText));
        CsvPreview = null;
        var history = await client.GetPricesAsync(SelectedInvestment.Id);
        History.Clear();
        foreach (var entry in history) History.Add(entry);
        StatusMessage = $"Imported {result.ImportedCount} prices.";
    }, "Importing CSV…");
}
