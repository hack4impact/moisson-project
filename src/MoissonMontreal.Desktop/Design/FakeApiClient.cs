using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Fake API client for the IDE previewer and the demonstration mode. Returns sample data, without any network call.
/// Donors added or edited are kept in memory until the app closes.
/// </summary>
public class FakeApiClient : IApiClient
{
    /// <summary>
    /// Sample account shown in the previewer.
    /// </summary>
    private static readonly AccountDto SampleAccount = new(
        2, "jean.tremblay@moissonmontreal.org", "Jean Tremblay", RoleCodes.Supply, "Supply",
        true, true, DateTimeOffset.UtcNow, null, 1);

    /// <inheritdoc/>
    public Task<bool> IsApiReachableAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(true);
    }

    /// <inheritdoc/>
    public Task<ApiResult<CurrentUserDto>> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = new CurrentUserDto(
            ObjectId: "00000000-0000-0000-0000-000000000000",
            Name: "Marie Lavoie",
            Email: "preview@example.org",
            TenantId: null,
            Role: RoleCodes.Admin);
        return Task.FromResult(ApiResult<CurrentUserDto>.Ok(user, HttpStatusCode.OK));
    }

    /// <inheritdoc/>
    public Task<ApiResult<List<AccountDto>>> GetAccountsAsync(CancellationToken cancellationToken = default)
    {
        List<AccountDto> accounts =
        [
            new(1, "preview@example.org", "Marie Lavoie", RoleCodes.Admin, "Admin", true, true, DateTimeOffset.UtcNow, null, 1),
            SampleAccount,
            new(3, "alex.roy@moissonmontreal.org", "Alex Roy", RoleCodes.Finance, "Finance", false, true, DateTimeOffset.UtcNow, null, 1),
        ];
        return Task.FromResult(ApiResult<List<AccountDto>>.Ok(accounts, HttpStatusCode.OK));
    }

    /// <inheritdoc/>
    public Task<ApiResult<List<RoleDto>>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        List<RoleDto> roles =
        [
            new(RoleCodes.Supply, "Supply"),
            new(RoleCodes.SupplyDirector, "Supply Director"),
            new(RoleCodes.Finance, "Finance"),
            new(RoleCodes.Admin, "Admin"),
        ];
        return Task.FromResult(ApiResult<List<RoleDto>>.Ok(roles, HttpStatusCode.OK));
    }

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> CreateAccountAsync(AccountCreateRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<AccountDto>.Ok(SampleAccount, HttpStatusCode.Created));

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> UpdateAccountAsync(int id, AccountUpdateRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<AccountDto>.Ok(SampleAccount, HttpStatusCode.OK));

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> ChangeAccountRoleAsync(int id, AccountRoleRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<AccountDto>.Ok(SampleAccount, HttpStatusCode.OK));

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> DeactivateAccountAsync(int id, uint version, CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<AccountDto>.Ok(SampleAccount, HttpStatusCode.OK));

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> ReactivateAccountAsync(int id, uint version, CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<AccountDto>.Ok(SampleAccount, HttpStatusCode.OK));

    /// <inheritdoc/>
    public Task<DonorResult> GetDonorAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var donor = _donors.Find(d => d.Id == id);
        return Task.FromResult(donor is null ? DonorResult.Of(DonorResultStatus.NotFound) : Success(donor));
    }

    /// <inheritdoc/>
    public Task<DonorListResult> GetDonorsAsync(string search, int page, CancellationToken cancellationToken = default)
    {
        var found = _donors
            .Where(d => DisplayText.Contains(d.Name, search.Trim()))
            .OrderBy(d => d.Name, StringComparer.Create(DisplayText.Culture, true))
            .Select(d => new DonorSummaryDto(
                d.Id, d.Name, d.Type, d.City, d.BusinessCentralCode, true, d.Address, d.Phone, d.ContactPerson, d.Email))
            .ToList();
        return Task.FromResult(new DonorListResult(
            DonorResultStatus.Success, new PagedResult<DonorSummaryDto>(found, 1, 25, found.Count, found.Count == 0 ? 0 : 1)));
    }

    /// <inheritdoc/>
    public Task<DonorResult> CreateDonorAsync(DonorRequest request, CancellationToken cancellationToken = default) =>
        SaveAsync(Guid.NewGuid(), request);

    /// <inheritdoc/>
    public Task<DonorResult> UpdateDonorAsync(Guid id, DonorRequest request, CancellationToken cancellationToken = default) =>
        SaveAsync(id, request);

    /// <inheritdoc/>
    public Task<ApiResult<List<CatalogItemDto>>> GetCatalogItemsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<List<CatalogItemDto>>.Ok([.. Items.Select(i => i.Item)], HttpStatusCode.OK));

    /// <inheritdoc/>
    public Task<ApiResult<PriceHistoryDto>> GetPriceHistoryAsync(Guid catalogItemId, CancellationToken cancellationToken = default)
    {
        var (item, price) = Items.First(i => i.Item.Id == catalogItemId);
        var start = DateOnly.FromDateTime(DateTime.Today).AddMonths(-7);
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

        return Task.FromResult(ApiResult<PriceHistoryDto>.Ok(new PriceHistoryDto(item.Id, item.Name, prices), HttpStatusCode.OK));
    }

    /// <summary>
    /// Sample items of the price grid, with their current price.
    /// </summary>
    private static readonly (CatalogItemDto Item, decimal Price)[] Items =
    [
        Item("50020", "Céréales de blé, boîte de 1 kg", "Céréales", null, 3.05m),
        Item("40118", "Carottes, sac de 10 kg", "Légumes frais", "A", 1.60m),
        Item("40556", "Laitue romaine, 24 unités", "Légumes frais", "C", 1.60m),
        Item("60310", "Lait 2 %, 4 L", "Produits laitiers", "A", 4.20m),
        Item("30412", "Pommes McIntosh, caisse de 15 kg", "Fruits frais", "B", 1.85m),
        Item("70145", "Poulet entier surgelé", "Viandes et substituts", "A", 7.50m),
        Item("10234", "Soupe aux tomates 12×540 ml", "Soupes en conserve", null, 2.10m),
        Item("20871", "Spaghetti 20×450 g", "Pâtes sèches", null, 2.40m),
    ];

    /// <summary>
    /// Sample item with a planned price, for the previewer.
    /// </summary>
    public static CatalogItemDto SampleItem => Items.First(i => i.Item.Category == "Fruits frais").Item;

    /// <summary>
    /// Donors of the sample, changed by the donor form.
    /// </summary>
    private readonly List<DonorDto> _donors =
    [
        Donor("A. Entreprise", DonorTypes.Organization, "1234, avenue Exemple", "Montréal", "514 555-0101", "Camille Tremblay", "camille@example.org", "C-100"),
        Donor("B. Entreprise", DonorTypes.Organization, "456, rue Modèle", "Laval", "450 555-0102", "Alex Gagnon", "alex@example.org", "C-200"),
        Donor("Hélène Roy", DonorTypes.Individual, "7890, boulevard Fictif", "Longueuil", "450 555-0103", null, "helene@example.org", null),
    ];

    /// <summary>
    /// Builds a sample item of the price grid.
    /// </summary>
    private static (CatalogItemDto Item, decimal Price) Item(string code, string name, string category, string? quality, decimal price) =>
        (new CatalogItemDto(Guid.NewGuid(), name, category, code, "kg", quality, DateTimeOffset.UtcNow, null), price);

    /// <summary>
    /// Builds a sample price.
    /// </summary>
    private static PriceDto Price(decimal price, DateOnly from) => new(Guid.NewGuid(), price, from, DateTimeOffset.UtcNow);

    /// <summary>
    /// Builds a sample donor.
    /// </summary>
    private static DonorDto Donor(
        string name, string type, string address, string city, string phone, string? contact, string email, string? code) =>
        new(Guid.NewGuid(), name, type, address, city, "Québec", "H2X 1Y4", contact, email, phone, null, code, DateTimeOffset.UtcNow, null);

    /// <summary>
    /// Keeps a donor in memory, as if the API had saved it. Refuses an empty name, to show an error in the form.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="request">Fields of the donor.</param>
    /// <returns>The saved donor, or the refused field.</returns>
    private Task<DonorResult> SaveAsync(Guid id, DonorRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Task.FromResult(new DonorResult(
                DonorResultStatus.Invalid,
                null,
                new Dictionary<string, string[]> { [nameof(DonorRequest.Name)] = ["Le nom est obligatoire."] }));
        }

        var donor = new DonorDto(
            id,
            request.Name,
            request.Type ?? DonorTypes.Organization,
            request.Address,
            request.City,
            request.Province,
            request.PostalCode,
            request.ContactPerson,
            request.Email,
            request.Phone,
            request.Notes,
            request.BusinessCentralCode,
            DateTimeOffset.UtcNow,
            null);
        _donors.RemoveAll(d => d.Id == id);
        _donors.Add(donor);
        return Task.FromResult(Success(donor));
    }

    /// <summary>
    /// Wraps a donor in a successful result.
    /// </summary>
    private static DonorResult Success(DonorDto donor) =>
        new(DonorResultStatus.Success, donor, new Dictionary<string, string[]>());
}
