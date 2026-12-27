using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Talks to the central Moisson Montréal API.
/// </summary>
public interface IApiClient
{
    /// <summary>
    /// Checks whether the API and its database are ready, by calling the API's <c>/health</c> endpoint.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the check early (for example when leaving the page). If cancelled, the method returns <c>false</c>.</param>
    /// <returns><c>true</c> if <c>/health</c> answered 200 (API and database both work); <c>false</c> if the API is unreachable, the database is down (503), or any other error occurs.</returns>
    Task<bool> IsApiReachableAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the signed-in employee and their role from the API's <c>api/me</c> endpoint.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The employee, or a failure: 403 when they have no active account, no status when the API could not be reached.</returns>
    Task<ApiResult<CurrentUserDto>> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists every account, active ones first. Administrators only.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The accounts, or a failure with a message.</returns>
    Task<ApiResult<List<AccountDto>>> GetAccountsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the roles an account can be given. Administrators only.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The roles, or a failure with a message.</returns>
    Task<ApiResult<List<RoleDto>>> GetRolesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds an employee. Administrators only.
    /// </summary>
    /// <param name="request">Email, name and role of the employee.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The new account, or a failure with a message.</returns>
    Task<ApiResult<AccountDto>> CreateAccountAsync(AccountCreateRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Edits the name and the email of an account. Administrators only.
    /// </summary>
    /// <param name="id">Identifier of the account.</param>
    /// <param name="request">New email, new name and the version of the account shown on screen.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The edited account, or a failure with a message.</returns>
    Task<ApiResult<AccountDto>> UpdateAccountAsync(int id, AccountUpdateRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives an account another role. Administrators only.
    /// </summary>
    /// <param name="id">Identifier of the account.</param>
    /// <param name="request">Code of the new role and the version of the account shown on screen.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The account with its new role, or a failure with a message.</returns>
    Task<ApiResult<AccountDto>> ChangeAccountRoleAsync(int id, AccountRoleRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an employee's access. Administrators only.
    /// </summary>
    /// <param name="id">Identifier of the account.</param>
    /// <param name="version">Version of the account shown on screen.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The deactivated account, or a failure with a message.</returns>
    Task<ApiResult<AccountDto>> DeactivateAccountAsync(int id, uint version, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives an employee their access back. Administrators only.
    /// </summary>
    /// <param name="id">Identifier of the account.</param>
    /// <param name="version">Version of the account shown on screen.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The reactivated account, or a failure with a message.</returns>
    Task<ApiResult<AccountDto>> ReactivateAccountAsync(int id, uint version, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one donor.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The donor, or the reason it could not be read.</returns>
    Task<DonorResult> GetDonorAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a donor.
    /// </summary>
    /// <param name="request">Fields of the new donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The saved donor, or the reason it was refused.</returns>
    Task<DonorResult> CreateDonorAsync(DonorRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the fields of a donor.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="request">New fields of the donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The saved donor, or the reason it was refused.</returns>
    Task<DonorResult> UpdateDonorAsync(Guid id, DonorRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the active donors, sorted by name.
    /// </summary>
    /// <param name="search">Words to find in the name, or an empty text for every donor.</param>
    /// <param name="page">Number of the page, starting at 1.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The page of donors, or the reason it could not be read.</returns>
    Task<DonorListResult> GetDonorsAsync(string search, int page, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads every item of the price grid, ordered by name.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The items, or why they could not be read.</returns>
    Task<ApiResult<List<CatalogItemDto>>> GetCatalogItemsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads every price an item of the price grid has had, oldest first.
    /// </summary>
    /// <param name="catalogItemId">Identifier of the item.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The prices, or why they could not be read.</returns>
    Task<ApiResult<PriceHistoryDto>> GetPriceHistoryAsync(Guid catalogItemId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a Business Central export to be imported.
    /// </summary>
    /// <param name="filePath">Path of the .xlsx file on this computer.</param>
    /// <param name="donorCode">Business Central code of the donor.</param>
    /// <param name="documentNumber">Business Central document number, such as COMA-000295.</param>
    /// <param name="donationDate">Day the food was received.</param>
    /// <param name="confirmDuplicate">True to import a file that was already imported. Lines already imported are still skipped.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The report, the previous import of the same file, or the reason it was refused.</returns>
    Task<DonationImportResult> ImportDonationsAsync(
        string filePath,
        string donorCode,
        string documentNumber,
        DateOnly donationDate,
        bool confirmDuplicate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the rows rejected by an import, by row number.
    /// </summary>
    Task<ApiResult<PagedResult<DonationImportErrorDto>>> GetDonationImportErrorsAsync(Guid importId, int page, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the imports, newest first.
    /// </summary>
    Task<ApiResult<PagedResult<DonationImportDto>>> GetDonationImportsAsync(int page, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the Business Central items that imports could not value because they have no mapping.
    /// </summary>
    Task<ApiResult<PagedResult<UnmatchedBcItemDto>>> GetUnmatchedItemsAsync(int page, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets at most 5 catalog items proposed for a Business Central item. Nothing is saved.
    /// </summary>
    Task<ApiResult<List<BcItemSuggestionDto>>> GetSuggestionsAsync(
        string code,
        string? description,
        string? unit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the mapping of a Business Central code to a catalog item, confirmed by the signed-in employee.
    /// </summary>
    Task<ApiResult<BcItemMappingDto>> ConfirmMappingAsync(string code, Guid catalogItemId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the imported donation lines, with every number used to value them.
    /// </summary>
    /// <param name="donorId">Only the lines of this donor, or null for every donor.</param>
    /// <param name="importId">Only the lines of this import, or null for every import.</param>
    /// <param name="page">Number of the page, starting at 1.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    Task<ApiResult<PagedResult<DonationLineDto>>> GetDonationLinesAsync(
        Guid? donorId,
        Guid? importId,
        int page,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the totals of the imported donation lines per donor and in all, with the same filters as the lines.
    /// </summary>
    Task<ApiResult<DonationTotalsDto>> GetDonationTotalsAsync(Guid? donorId, Guid? importId, CancellationToken cancellationToken = default);
}
