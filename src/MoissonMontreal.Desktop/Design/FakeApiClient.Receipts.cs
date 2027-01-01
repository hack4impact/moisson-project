using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Donations, receipts and prices of the demonstration. Everything stays in memory and is lost when the app closes.
/// </summary>
public partial class FakeApiClient
{
    /// <summary>
    /// Employee signed in during the demonstration.
    /// </summary>
    private const string CurrentEmployee = "Marie Lavoie";

    /// <summary>
    /// Employee who prepared the sample donations.
    /// </summary>
    private const string OtherEmployee = "Jean Tremblay";

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    private readonly Dictionary<Guid, List<PriceDto>> _prices = Items.ToDictionary(i => i.Item.Id, i => SamplePrices(i.Item, i.Price));

    private readonly List<CatalogItemDto> _items = [.. Items.Select(i => i.Item)];

    private readonly List<QualityClassDto> _classes =
    [
        new("A", "Grocery quality", 100, 100, 100, true),
        new("B", "Imperfect", 50, 50, 75, false),
        new("C", "Near expiry", 0, 0, 0, true),
    ];

    private readonly List<ReceiptDetailDto> _receipts = CreateReceipts();

    private int _lastNumber = 2;

    /// <summary>
    /// First receipt of the demonstration, for the previews.
    /// </summary>
    public Guid SampleReceiptId => _receipts[0].Summary.Id;

    /// <inheritdoc/>
    public Task<ApiResult<DashboardDto>> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var month = _receipts.Where(r => r.Summary.Status != ReceiptStatus.Cancelled
            && r.Summary.DonationDate is { } date && date >= Today.AddDays(-30)).ToList();
        return Ok(new DashboardDto(month.Count, month.Sum(r => r.Summary.TotalAmount), month.Sum(r => r.Summary.WeightKg), true));
    }

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<ReceiptSummaryDto>>> GetReceiptsAsync(
        ReceiptQuery query, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var found = Find(query).ToList();
        return Ok(new PagedResult<ReceiptSummaryDto>(
            [.. found.Skip((page - 1) * pageSize).Take(pageSize)], page, pageSize, found.Count, (found.Count + pageSize - 1) / pageSize));
    }

    /// <inheritdoc/>
    public Task<ApiResult<DownloadedFile>> ExportReceiptsAsync(ReceiptQuery query, CancellationToken cancellationToken = default)
    {
        var lines = Find(query).Select(r => $"\"{r.ReceiptNumber}\";\"{r.DonorName}\";{r.TotalAmount.ToString(DisplayText.Culture)}");
        var text = "\uFEFF\"Numéro de reçu\";\"Donateur\";\"Valeur ($)\"\r\n" + string.Join("\r\n", lines) + "\r\n";
        return Ok(new DownloadedFile("recus-demonstration.csv", System.Text.Encoding.UTF8.GetBytes(text)));
    }

    /// <inheritdoc/>
    public Task<ApiResult<ReceiptDetailDto>> GetReceiptAsync(Guid id, CancellationToken cancellationToken = default) =>
        _receipts.Find(r => r.Summary.Id == id) is { } receipt ? Ok(receipt) : Fail<ReceiptDetailDto>(HttpStatusCode.NotFound, "Ce reçu n'existe pas.");

    /// <inheritdoc/>
    public Task<ApiResult<DownloadedFile>> GetReceiptPdfAsync(Guid id, CancellationToken cancellationToken = default) =>
        Fail<DownloadedFile>(HttpStatusCode.ServiceUnavailable, "Le PDF est créé par le serveur : il n'est pas disponible en démonstration.");

    /// <inheritdoc/>
    public Task<ApiResult<ReceiptPreparedDto>> PrepareReceiptAsync(Guid importId, CancellationToken cancellationToken = default)
    {
        var existing = _receipts.Find(r => r.Documents.Contains(SampleImport.DocumentNumber) && r.Summary.Status == ReceiptStatus.Draft);
        if (existing is not null)
        {
            return Ok(new ReceiptPreparedDto(existing.Summary.Id));
        }

        return Add(SampleImport.DonorName!, Guid.NewGuid(), SampleImport.DocumentNumber,
        [
            NewLine("1000094", "Citron lime", "Fruits frais", SampleImport.DonationDate, 48m, 12.50m, "A", 100),
            NewLine("1000112", "Poivron", "Légumes frais", SampleImport.DonationDate, 100m, 18.75m, "B", 50),
        ]);
    }

    /// <inheritdoc/>
    public Task<ApiResult<ReceiptPreparedDto>> CreateManualDonationAsync(ManualDonationRequest request, CancellationToken cancellationToken = default)
    {
        var donor = _donors.Find(d => d.Id == request.DonorId);
        var date = request.DonationDate ?? Today;
        List<ReceiptLineDto> lines = [];
        foreach (var line in request.Lines ?? [])
        {
            var item = _items.First(i => i.Id == line.CatalogItemId);
            var price = _prices[item.Id].Where(p => p.EffectiveDate <= date).MaxBy(p => p.EffectiveDate);
            if (price is null || donor is null)
            {
                return Fail<ReceiptPreparedDto>(HttpStatusCode.BadRequest, ApiMessages.ToFrench("This item has no price on the donation date."));
            }

            lines.Add(NewLine(item.BusinessCentralCode, item.Name, item.Category, date, line.Quantity ?? 0, price.UnitPrice, line.QualityClass!, line.QualityPercent ?? 0));
        }

        return Add(donor!.Name, donor.Id, null, lines);
    }

    /// <inheritdoc/>
    public Task<ApiResult<ReceiptDetailDto>> UpdateReceiptLineAsync(
        Guid receiptId, Guid foodItemId, ReceiptLineRequest request, CancellationToken cancellationToken = default)
    {
        var receipt = _receipts.First(r => r.Summary.Id == receiptId);
        var line = receipt.Lines.First(l => l.FoodItemId == foodItemId);
        var quality = _classes.First(c => c.Code == request.QualityClass);
        var (quantity, percent) = (request.Quantity ?? 0, request.QualityPercent ?? quality.Percentage);
        if (quantity <= 0)
        {
            return Fail<ReceiptDetailDto>(HttpStatusCode.BadRequest, ApiMessages.ToFrench("Quantity must be greater than 0"));
        }

        if (percent < quality.MinPercentage || percent > quality.MaxPercentage)
        {
            return Fail<ReceiptDetailDto>(
                HttpStatusCode.BadRequest,
                ApiMessages.ToFrench(FormattableString.Invariant($"The percentage of class {quality.Code} must be between {quality.MinPercentage} and {quality.MaxPercentage}, with")));
        }

        var changed = line with
        {
            Quantity = quantity,
            QualityClass = quality.Code,
            QualityPercent = percent,
            Value = DonationValue.CalculateLine(quantity, line.UnitPrice, percent),
        };
        return Ok(Save(receipt with
        {
            Lines = [.. receipt.Lines.Select(l => l == line ? changed : l)],
            History = [.. receipt.History, Entry(ReceiptEventKind.LineChanged, line.Description, Values(line), Values(changed))],
        }));
    }

    /// <inheritdoc/>
    public Task<ApiResult<ReceiptDetailDto>> RemoveReceiptLineAsync(Guid receiptId, Guid foodItemId, CancellationToken cancellationToken = default)
    {
        var receipt = _receipts.First(r => r.Summary.Id == receiptId);
        var line = receipt.Lines.First(l => l.FoodItemId == foodItemId);
        return Ok(Save(receipt with
        {
            Lines = [.. receipt.Lines.Where(l => l != line)],
            History = [.. receipt.History, Entry(ReceiptEventKind.LineRemoved, line.Description, Values(line), null)],
        }));
    }

    /// <inheritdoc/>
    public Task<ApiResult<ReceiptStatusChangeDto>> ApplyReceiptActionAsync(
        Guid receiptId, ReceiptAction action, string? reason, CancellationToken cancellationToken = default)
    {
        var receipt = _receipts.First(r => r.Summary.Id == receiptId);
        if (action == ReceiptAction.Submit && receipt.Lines.Count == 0)
        {
            return Fail<ReceiptStatusChangeDto>(HttpStatusCode.UnprocessableEntity, ApiMessages.ToFrench("The receipt has no food item."));
        }

        var from = receipt.Summary.Status;
        var to = ReceiptStateMachine.GetTransition(from, action).To;
        var now = DateTimeOffset.Now;
        var saved = Save(receipt with
        {
            Summary = receipt.Summary with
            {
                Status = to,
                WasRefused = to == ReceiptStatus.Draft,
                Date = to == ReceiptStatus.Issued ? Today : receipt.Summary.Date,
                ReceiptNumber = to == ReceiptStatus.Issued ? $"DEN_{++_lastNumber:000000}" : receipt.Summary.ReceiptNumber,
            },
            History = [.. receipt.History, new ReceiptHistoryEntryDto(now, CurrentEmployee, null, null, null, null, from, to, reason)],
        });
        return Ok(new ReceiptStatusChangeDto(receiptId, saved.Summary.ReceiptNumber, from, to, CurrentEmployee, now, reason, saved.AllowedActions));
    }

    /// <inheritdoc/>
    public async Task<ApiResult<ReceiptReplacementDto>> ReplaceReceiptAsync(Guid receiptId, string reason, CancellationToken cancellationToken = default)
    {
        await ApplyReceiptActionAsync(receiptId, ReceiptAction.Cancel, reason, cancellationToken);
        var cancelled = _receipts.First(r => r.Summary.Id == receiptId);
        var draft = Receipt(
            cancelled.Summary.DonorName, cancelled.Summary.DonorId, cancelled.Documents.FirstOrDefault(), Today, ReceiptStatus.Draft, null, CurrentEmployee,
            [Entry(ReceiptEventKind.Created, null, null, null)], cancelled.Lines) with
        { ReplacesReceiptNumber = cancelled.Summary.ReceiptNumber };
        _receipts.Insert(0, draft);
        Save(draft);
        Save(cancelled with { ReplacedByReceiptId = draft.Summary.Id });
        return ApiResult<ReceiptReplacementDto>.Ok(
            new ReceiptReplacementDto(receiptId, cancelled.Summary.ReceiptNumber, draft.Summary.Id), HttpStatusCode.Created);
    }

    /// <inheritdoc/>
    public Task<ApiResult<DonorActivityDto>> GetDonorActivityAsync(Guid donorId, CancellationToken cancellationToken = default)
    {
        var receipts = _receipts.Where(r => r.Summary.DonorId == donorId && r.Summary.Status != ReceiptStatus.Cancelled).ToList();
        var issued = receipts.Where(r => r.Summary.Status == ReceiptStatus.Issued).ToList();
        return Ok(new DonorActivityDto(receipts.Count, issued.Count, issued.Sum(r => r.Summary.TotalAmount)));
    }

    /// <inheritdoc/>
    public Task<ApiResult<List<CatalogItemDto>>> GetCatalogItemsAsync(CancellationToken cancellationToken = default) =>
        Ok(_items.OrderBy(i => i.Name, StringComparer.Create(DisplayText.Culture, true)).ToList());

    /// <inheritdoc/>
    public Task<ApiResult<CatalogItemDto>> CreateCatalogItemAsync(CatalogItemRequest request, CancellationToken cancellationToken = default) =>
        SaveItem(Guid.NewGuid(), request);

    /// <inheritdoc/>
    public Task<ApiResult<CatalogItemDto>> UpdateCatalogItemAsync(Guid id, CatalogItemRequest request, CancellationToken cancellationToken = default) =>
        SaveItem(id, request);

    /// <inheritdoc/>
    public Task<ApiResult<bool>> RemoveCatalogItemAsync(Guid id, CancellationToken cancellationToken = default) => Ok(_items.RemoveAll(i => i.Id == id) > 0);

    /// <inheritdoc/>
    public Task<ApiResult<PriceHistoryDto>> GetPriceHistoryAsync(Guid catalogItemId, CancellationToken cancellationToken = default) =>
        Ok(new PriceHistoryDto(catalogItemId, string.Empty, [.. _prices.GetValueOrDefault(catalogItemId, []).OrderBy(p => p.EffectiveDate)]));

    /// <inheritdoc/>
    public Task<ApiResult<PriceDto>> AddPriceAsync(Guid catalogItemId, PriceRequest request, CancellationToken cancellationToken = default)
    {
        var prices = _prices.TryGetValue(catalogItemId, out var known) ? known : _prices[catalogItemId] = [];
        if (prices.Any(p => p.EffectiveDate == request.EffectiveDate))
        {
            return Fail<PriceDto>(HttpStatusCode.Conflict, ApiMessages.ToFrench("This item already has a price that starts on this date."));
        }

        var price = new PriceDto(Guid.NewGuid(), request.UnitPrice ?? 0, request.EffectiveDate ?? Today, DateTimeOffset.Now, request.Source, CurrentEmployee);
        prices.Add(price);
        return Ok(price);
    }

    /// <inheritdoc/>
    public Task<ApiResult<bool>> DeletePriceAsync(Guid catalogItemId, Guid priceId, CancellationToken cancellationToken = default) =>
        Ok(_prices[catalogItemId].RemoveAll(p => p.Id == priceId) > 0);

    /// <inheritdoc/>
    public Task<ApiResult<List<QualityClassDto>>> GetQualityClassesAsync(CancellationToken cancellationToken = default) => Ok(_classes.ToList());

    /// <inheritdoc/>
    public Task<ApiResult<QualityClassDto>> UpdateQualityClassAsync(string code, QualityClassRequest request, CancellationToken cancellationToken = default)
    {
        var index = _classes.FindIndex(c => c.Code == code);
        _classes[index] = _classes[index] with
        {
            Percentage = request.Percentage ?? 0, MinPercentage = request.MinPercentage ?? 0, MaxPercentage = request.MaxPercentage ?? 0,
        };
        return Ok(_classes[index]);
    }

    /// <summary>
    /// Builds a refused answer.
    /// </summary>
    private static Task<ApiResult<T>> Fail<T>(HttpStatusCode status, string message) => Task.FromResult(ApiResult<T>.Fail(status, message));

    /// <summary>
    /// Finds the receipts of a query, most recent first.
    /// </summary>
    private IEnumerable<ReceiptSummaryDto> Find(ReceiptQuery query)
    {
        var search = query.Search?.Trim() ?? string.Empty;
        return _receipts
            .Where(r => DisplayText.Contains(r.Summary.DonorName, search)
                || DisplayText.Contains(r.Summary.ReceiptNumber, search)
                || r.Documents.Any(d => DisplayText.Contains(d, search)))
            .Select(r => r.Summary)
            .Where(r => query.DonorId is null || r.DonorId == query.DonorId)
            .Where(r => (query.From is null || r.Date >= query.From) && (query.To is null || r.Date <= query.To))
            .Where(r => query.Statuses is not { Count: > 0 } statuses || statuses.Contains(r.Status))
            .Where(r => !query.ToApprove || r.Status is ReceiptStatus.PendingSupplyApproval or ReceiptStatus.PendingFinanceApproval or ReceiptStatus.PendingExecutiveApproval)
            .OrderByDescending(r => r.Date);
    }

    /// <summary>
    /// Saves an item of the price grid.
    /// </summary>
    private Task<ApiResult<CatalogItemDto>> SaveItem(Guid id, CatalogItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Category) || string.IsNullOrWhiteSpace(request.BusinessCentralCode))
        {
            return Fail<CatalogItemDto>(HttpStatusCode.BadRequest, "Le nom, la catégorie et le code Business Central sont obligatoires.");
        }

        if (request.QualityClass is null)
        {
            return Fail<CatalogItemDto>(HttpStatusCode.BadRequest, "Choisissez une classe de qualité.");
        }

        var item = new CatalogItemDto(id, request.Name, request.Category, request.BusinessCentralCode, request.Unit ?? "KG", request.QualityClass, DateTimeOffset.Now, null);
        _items.RemoveAll(i => i.Id == id);
        _items.Add(item);
        return Ok(item);
    }

    /// <summary>
    /// Adds a draft prepared by the employee signed in.
    /// </summary>
    private Task<ApiResult<ReceiptPreparedDto>> Add(string donor, Guid donorId, string? document, IReadOnlyList<ReceiptLineDto> lines)
    {
        var receipt = Receipt(
            donor, donorId, document, Today, ReceiptStatus.Draft, null, CurrentEmployee, [Entry(ReceiptEventKind.Created, null, null, null)], lines);
        _receipts.Insert(0, receipt);
        return Ok(new ReceiptPreparedDto(receipt.Summary.Id));
    }

    /// <summary>
    /// Replaces a receipt, with its totals and actions calculated again.
    /// </summary>
    private ReceiptDetailDto Save(ReceiptDetailDto receipt)
    {
        var saved = Complete(receipt);
        _receipts[_receipts.FindIndex(r => r.Summary.Id == receipt.Summary.Id)] = saved;
        return saved;
    }

    /// <summary>
    /// Calculates the totals and the actions of a receipt, for an administrator.
    /// </summary>
    private static ReceiptDetailDto Complete(ReceiptDetailDto receipt) => receipt with
    {
        Summary = receipt.Summary with
        {
            TotalAmount = receipt.Lines.Sum(l => l.Value),
            WeightKg = receipt.Lines.Where(l => l.QualityPercent > 0).Sum(l => l.Quantity),
            LineCount = receipt.Lines.Count,
        },
        AllowedActions = ReceiptStateMachine.AllowedActions(receipt.Summary.Status, receipt.ReplacesReceiptNumber is not null),
        CanEditLines = receipt.Summary.Status == ReceiptStatus.Draft,
        CanViewPdf = receipt.Summary.Status != ReceiptStatus.Cancelled || receipt.Summary.ReceiptNumber is not null,
    };

    /// <summary>
    /// Builds a receipt.
    /// </summary>
    private static ReceiptDetailDto Receipt(
        string donor,
        Guid donorId,
        string? document,
        DateOnly date,
        ReceiptStatus status,
        string? number,
        string preparedBy,
        IReadOnlyList<ReceiptHistoryEntryDto> history,
        IReadOnlyList<ReceiptLineDto> lines) => Complete(new ReceiptDetailDto(
            new ReceiptSummaryDto(
                Guid.NewGuid(), donorId, donor, status, history.Any(h => h.ToStatus == ReceiptStatus.Draft), number, date,
                lines.Count == 0 ? null : lines.Max(l => l.DonationDate), 0, 0, 0, preparedBy),
            new ReceiptDonor(donor, "1234, avenue Exemple", "Montréal", "QC", "H2X 1Y4"),
            new ReceiptIssuerDto(string.Empty, string.Empty, string.Empty, string.Empty),
            lines,
            document is null ? [] : [document],
            null,
            null,
            history,
            [],
            false,
            false));

    /// <summary>
    /// Builds a line and calculates its value.
    /// </summary>
    private static ReceiptLineDto NewLine(
        string? code, string name, string category, DateOnly date, decimal quantity, decimal price, string quality, decimal percent) => new(
            Guid.NewGuid(), code, name, category, date, quantity, "kg", price, Today.AddMonths(-7), quality, percent,
            DonationValue.CalculateLine(quantity, price, percent));

    /// <summary>
    /// Builds an entry of the history about the content of a receipt.
    /// </summary>
    private static ReceiptHistoryEntryDto Entry(ReceiptEventKind kind, string? item, string? before, string? after) =>
        new(DateTimeOffset.Now, CurrentEmployee, kind, item, before, after, null, null, null);

    /// <summary>
    /// Describes a line as the API does.
    /// </summary>
    private static string Values(ReceiptLineDto line) =>
        FormattableString.Invariant($"{line.Quantity:0.##} {line.Unit}, {line.QualityClass}, {line.QualityPercent:0.##} %");

    /// <summary>
    /// Prices of a sample item: two old ones, the current one, and a planned one for the fruits.
    /// </summary>
    private static List<PriceDto> SamplePrices(CatalogItemDto item, decimal price)
    {
        var start = Today.AddMonths(-7);
        List<PriceDto> prices =
        [
            Price(Math.Round(price * 0.87m, 2), start.AddMonths(-12)),
            Price(Math.Round(price * 0.92m, 2), start.AddMonths(-6)),
            Price(price, start),
        ];
        if (item.Category == "Fruits frais")
        {
            prices.Add(Price(price + 0.10m, start.AddMonths(8)));
        }

        return prices;
    }

    /// <summary>
    /// Builds a price.
    /// </summary>
    private static PriceDto Price(decimal price, DateOnly from) => new(Guid.NewGuid(), price, from, DateTimeOffset.UtcNow, "Liste de prix annuelle", OtherEmployee);

    /// <summary>
    /// Sample donations, one per step of the process.
    /// </summary>
    private static List<ReceiptDetailDto> CreateReceipts() =>
    [
        Sample("Compagnie ABC", 2, ReceiptStatus.PendingSupplyApproval, null, 4521,
            ("10234", "Soupe aux tomates 12×540 ml", "Soupes en conserve", 95, 2.10m, "A", 100),
            ("20871", "Spaghetti 20×450 g", "Pâtes sèches", 45, 2.40m, "A", 100),
            ("30412", "Pommes McIntosh, caisse de 15 kg", "Fruits frais", 120, 1.85m, "B", 60),
            ("40556", "Laitue romaine, 24 unités", "Légumes frais", 30, 1.60m, "C", 0)),
        Sample("Épicerie Métro", 3, ReceiptStatus.PendingFinanceApproval, null, 4518,
            ("20871", "Spaghetti 20×450 g", "Pâtes sèches", 310, 2.40m, "A", 100),
            ("40118", "Carottes, sac de 10 kg", "Légumes frais", 300, 1.60m, "A", 100)),
        Sample("Ferme Leblanc", 8, ReceiptStatus.Draft, null, 4502,
            ("30412", "Pommes McIntosh, caisse de 15 kg", "Fruits frais", 100, 1.85m, "A", 100),
            ("40118", "Carottes, sac de 10 kg", "Légumes frais", 80, 1.60m, "A", 100)),
        Sample("Costco Laval", 14, ReceiptStatus.Issued, "DEN_000002", 4487,
            ("10234", "Soupe aux tomates 12×540 ml", "Soupes en conserve", 1000, 2.10m, "A", 100),
            ("40118", "Carottes, sac de 10 kg", "Légumes frais", 450, 1.60m, "A", 100)),
        Sample("Boulangerie Roy", 21, ReceiptStatus.Issued, "DEN_000001", 4460,
            ("50020", "Céréales de blé, boîte de 1 kg", "Céréales", 90, 3.05m, "A", 100)),
    ];

    /// <summary>
    /// Builds a sample donation with its history.
    /// </summary>
    private static ReceiptDetailDto Sample(
        string donor,
        int daysAgo,
        ReceiptStatus status,
        string? number,
        int order,
        params (string Code, string Name, string Category, decimal Quantity, decimal Price, string Quality, decimal Percent)[] items)
    {
        var submitted = new DateTimeOffset(DateTime.Today.AddDays(-daysAgo).AddHours(10));
        var received = DateOnly.FromDateTime(submitted.Date).AddDays(-3);
        List<ReceiptHistoryEntryDto> history =
        [
            new(submitted.AddDays(-2), OtherEmployee, ReceiptEventKind.Created, null, null, null, null, null, null),
            Change(submitted, OtherEmployee, ReceiptStatus.Draft, ReceiptStatus.PendingSupplyApproval),
        ];
        if (status == ReceiptStatus.Draft)
        {
            history.Add(Change(submitted.AddDays(1), "Camille Gagnon", ReceiptStatus.PendingSupplyApproval, ReceiptStatus.Draft, "Le poids des pommes est à vérifier."));
        }

        if (status is ReceiptStatus.PendingFinanceApproval or ReceiptStatus.Issued)
        {
            history.Add(Change(submitted.AddDays(1), "Camille Gagnon", ReceiptStatus.PendingSupplyApproval, ReceiptStatus.PendingFinanceApproval));
        }

        if (status == ReceiptStatus.Issued)
        {
            history.Add(Change(submitted.AddDays(2), "Alex Roy", ReceiptStatus.PendingFinanceApproval, ReceiptStatus.PendingExecutiveApproval));
            history.Add(Change(submitted.AddDays(2).AddHours(3), "Dominique Roy", ReceiptStatus.PendingExecutiveApproval, ReceiptStatus.Approved));
            history.Add(Change(submitted.AddDays(3), OtherEmployee, ReceiptStatus.Approved, ReceiptStatus.Issued));
        }

        return Receipt(
            donor, Guid.NewGuid(), $"COMA-00{order}", DateOnly.FromDateTime(submitted.Date), status, number, OtherEmployee, history,
            [.. items.Select(i => NewLine(i.Code, i.Name, i.Category, received, i.Quantity, i.Price, i.Quality, i.Percent))]);
    }

    /// <summary>
    /// Builds an entry of the history about the status of a receipt.
    /// </summary>
    private static ReceiptHistoryEntryDto Change(DateTimeOffset at, string by, ReceiptStatus from, ReceiptStatus to, string? reason = null) =>
        new(at, by, null, null, null, null, from, to, reason);
}
