using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Catalog;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Fake API client for the IDE previewer. Always reports the API as online and returns sample data, without any network call.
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
            Name: "Preview User",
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
            new(1, "preview@example.org", "Preview User", RoleCodes.Admin, "Admin", true, true, DateTimeOffset.UtcNow, null, 1),
            SampleAccount,
            new(3, "former.employee@moissonmontreal.org", "Former Employee", RoleCodes.Finance, "Finance", false, true, DateTimeOffset.UtcNow, null, 1),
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
    public Task<DonorResult> GetDonorAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(DonorResult.Of(DonorResultStatus.NotFound));
    }

    /// <inheritdoc/>
    public Task<DonorListResult> GetDonorsAsync(string search, int page, CancellationToken cancellationToken = default)
    {
        DonorSummaryDto[] donors =
        [
            new(Guid.NewGuid(), "Boulangerie Saint-Laurent", "organization", "Montréal", "C-100", true),
            new(Guid.NewGuid(), "Hélène Roy", "individual", "Laval", null, true),
            new(Guid.NewGuid(), "Marché Jean-Talon", "organization", "Montréal", "C-200", true),
        ];
        return Task.FromResult(new DonorListResult(DonorResultStatus.Success, new PagedResult<DonorSummaryDto>(donors, page, 25, 53, 3)));
    }

    /// <inheritdoc/>
    public Task<DonorResult> CreateDonorAsync(DonorRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Saved(Guid.NewGuid(), request, null));
    }

    /// <inheritdoc/>
    public Task<DonorResult> UpdateDonorAsync(Guid id, DonorRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Saved(id, request, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Sample donor of the import, the lines and the totals.
    /// </summary>
    private static readonly Guid SampleDonorId = Guid.Parse("11111111-0000-0000-0000-000000000001");

    /// <summary>
    /// Sample import shown in the previewer.
    /// </summary>
    private static readonly DonationImportDto SampleImport = new(
        Guid.Parse("22222222-0000-0000-0000-000000000001"), "COMA-000295.xlsx", "COMA-000295", "F-0042", "Ferme Bio",
        new DateOnly(2026, 11, 15), DonationImportStatus.ImportedWithErrors, 3, 2, 1, 0, 1537.50m, "Preview User", DateTimeOffset.UtcNow);

    /// <inheritdoc/>
    public Task<DonationImportResult> ImportDonationsAsync(
        string filePath,
        string donorCode,
        string documentNumber,
        DateOnly donationDate,
        bool confirmDuplicate,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new DonationImportResult(
            DonationImportOutcome.Imported, new DonationImportReport(SampleImport, ["1000999"], []), null, null, null, 201));

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<DonationImportErrorDto>>> GetDonationImportErrorsAsync(Guid importId, int page, CancellationToken cancellationToken = default) =>
        Ok(Page<DonationImportErrorDto>([new(4, DonationImportErrorCode.UnmappedItem, "Not matched.", "1000999", "Poivron rouge", "KG")]));

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<DonationImportDto>>> GetDonationImportsAsync(int page, CancellationToken cancellationToken = default) =>
        Ok(Page([SampleImport]));

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<UnmatchedBcItemDto>>> GetUnmatchedItemsAsync(int page, CancellationToken cancellationToken = default) =>
        Ok(Page<UnmatchedBcItemDto>([new("1000999", "Poivron rouge", "KG", 2, DateTimeOffset.UtcNow), new("1000600", "Lait 1 L", "KG", 1, DateTimeOffset.UtcNow)]));

    /// <inheritdoc/>
    public Task<ApiResult<List<BcItemSuggestionDto>>> GetSuggestionsAsync(
        string code,
        string? description,
        string? unit,
        CancellationToken cancellationToken = default) =>
        Ok(new List<BcItemSuggestionDto>
        {
            new(Guid.NewGuid(), "Poivron rouge", "1000998", "KG", "Fruits et légumes", "A", BcItemSuggestionLevel.SameName, 100, false, false),
            new(Guid.NewGuid(), "Poivrons rouges 4 kg", "1000997", "CA", "Fruits et légumes", "A", BcItemSuggestionLevel.SimilarName, 62, true, true),
        });

    /// <inheritdoc/>
    public Task<ApiResult<BcItemMappingDto>> ConfirmMappingAsync(string code, Guid catalogItemId, CancellationToken cancellationToken = default) =>
        Ok(new BcItemMappingDto(Guid.NewGuid(), code, catalogItemId, "Poivron rouge", "KG", "Fruits et légumes", "A", false, 1, "Preview User", DateTimeOffset.UtcNow));

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<DonationLineDto>>> GetDonationLinesAsync(
        Guid? donorId,
        Guid? importId,
        int page,
        CancellationToken cancellationToken = default) =>
        Ok(Page<DonationLineDto>(
        [
            new(Guid.NewGuid(), SampleImport.Id, "COMA-000295", new DateOnly(2026, 11, 15), SampleDonorId, "Ferme Bio", "1000094", "Citron lime", "Citron lime",
                48m, "KG", 12.50m, new DateOnly(2026, 11, 1), "A", 100m, 600.00m),
            new(Guid.NewGuid(), SampleImport.Id, "COMA-000295", new DateOnly(2026, 11, 15), SampleDonorId, "Ferme Bio", "1000112", "Poivron", "Poivron",
                100m, "KG", 18.75m, new DateOnly(2026, 11, 1), "B", 50m, 937.50m),
        ]));

    /// <inheritdoc/>
    public Task<ApiResult<DonationTotalsDto>> GetDonationTotalsAsync(Guid? donorId, Guid? importId, CancellationToken cancellationToken = default) =>
        Ok(new DonationTotalsDto([new DonorTotalDto(SampleDonorId, "Ferme Bio", 2, 1537.50m)], 2, 1537.50m));

    /// <summary>
    /// Wraps a value in a successful result.
    /// </summary>
    private static Task<ApiResult<T>> Ok<T>(T value) => Task.FromResult(ApiResult<T>.Ok(value, HttpStatusCode.OK));

    /// <summary>
    /// Builds a single page holding every item.
    /// </summary>
    private static PagedResult<T> Page<T>(IReadOnlyList<T> items) => new(items, 1, 50, items.Count, 1);

    /// <summary>
    /// Returns the request as if the API had saved it.
    /// </summary>
    /// <param name="id">Identifier given to the donor.</param>
    /// <param name="request">Fields of the donor.</param>
    /// <param name="updatedAt">Date and time of the change, or null for a new donor.</param>
    /// <returns>A successful result.</returns>
    private static DonorResult Saved(Guid id, DonorRequest request, DateTimeOffset? updatedAt)
    {
        var donor = new DonorDto(
            id,
            request.Name ?? string.Empty,
            request.Type ?? string.Empty,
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
            updatedAt);
        return new DonorResult(DonorResultStatus.Success, donor, new Dictionary<string, string[]>());
    }
}
