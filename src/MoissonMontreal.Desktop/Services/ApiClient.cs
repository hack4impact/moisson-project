using System.Collections.Generic;
using System.Linq;
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Calls the central API over HTTP.
/// </summary>
public class ApiClient : IApiClient
{
    /// <summary>
    /// Message shown when the API cannot be reached at all.
    /// </summary>
    private const string ServerUnavailableMessage = "Le serveur ne répond pas. Vérifiez votre connexion Internet, puis réessayez.";

    /// <summary>
    /// HTTP client configured in <c>App</c> with the API's base address and timeout.
    /// </summary>
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Creates the client.
    /// </summary>
    /// <param name="httpClient">HTTP client provided by the dependency injection container.</param>
    public ApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc/>
    public async Task<bool> IsApiReachableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // The health endpoint returns 200 only when the API and its database both work (503 if the database is down),
            // so "reachable" means the whole server is ready.
            using var response = await _httpClient.GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public Task<ApiResult<CurrentUserDto>> GetCurrentUserAsync(CancellationToken cancellationToken = default) =>
        SendAsync<CurrentUserDto>(HttpMethod.Get, "api/me", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<List<AccountDto>>> GetAccountsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<AccountDto>>(HttpMethod.Get, "api/accounts", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<List<RoleDto>>> GetRolesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<RoleDto>>(HttpMethod.Get, "api/accounts/roles", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> CreateAccountAsync(AccountCreateRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AccountDto>(HttpMethod.Post, "api/accounts", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> UpdateAccountAsync(int id, AccountUpdateRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AccountDto>(HttpMethod.Put, $"api/accounts/{id}", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> ChangeAccountRoleAsync(int id, AccountRoleRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AccountDto>(HttpMethod.Put, $"api/accounts/{id}/role", request, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> DeactivateAccountAsync(int id, uint version, CancellationToken cancellationToken = default) =>
        SendAsync<AccountDto>(HttpMethod.Post, $"api/accounts/{id}/deactivate", new AccountVersionRequest(version), cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<AccountDto>> ReactivateAccountAsync(int id, uint version, CancellationToken cancellationToken = default) =>
        SendAsync<AccountDto>(HttpMethod.Post, $"api/accounts/{id}/reactivate", new AccountVersionRequest(version), cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<List<CatalogItemDto>>> GetCatalogItemsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<CatalogItemDto>>(HttpMethod.Get, "api/catalog-items", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<PriceHistoryDto>> GetPriceHistoryAsync(Guid catalogItemId, CancellationToken cancellationToken = default) =>
        SendAsync<PriceHistoryDto>(HttpMethod.Get, $"api/catalog-items/{catalogItemId}/prices", null, cancellationToken);

    /// <summary>
    /// Sends a request and turns the answer into a value or a message the screen can show.
    /// </summary>
    /// <typeparam name="T">Type of the value the API returns.</typeparam>
    /// <param name="method">HTTP method.</param>
    /// <param name="path">Path of the route, relative to the API's base address.</param>
    /// <param name="body">Object sent as JSON, or null for no body.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The value, or a failure with the HTTP status and a message.</returns>
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null)
            {
                request.Content = JsonContent.Create(body, body.GetType());
            }

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return ApiResult<T>.Fail(response.StatusCode, await ReadErrorAsync(response, cancellationToken));
            }

            var value = await response.Content.ReadFromJsonAsync<T>(cancellationToken);
            return value is null
                ? ApiResult<T>.Fail(response.StatusCode, "Le serveur a envoyé une réponse vide.")
                : ApiResult<T>.Ok(value, response.StatusCode);
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail(null, ServerUnavailableMessage);
        }
        catch (TaskCanceledException)
        {
            return ApiResult<T>.Fail(null, ServerUnavailableMessage);
        }
    }

    /// <summary>
    /// Reads the message of an error answer: the field errors of a validation problem, or the detail of another problem.
    /// Falls back to a message based on the status when the answer has no readable body.
    /// </summary>
    /// <param name="response">Error answer of the API.</param>
    /// <param name="cancellationToken">Lets the caller stop reading early.</param>
    /// <returns>A message the screen can show.</returns>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = document.RootElement;
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var messages = errors.EnumerateObject()
                    .SelectMany(field => field.Value.EnumerateArray().Select(message => message.GetString()))
                    .Where(message => !string.IsNullOrWhiteSpace(message));
                return string.Join(" ", messages);
            }

            if (root.TryGetProperty("detail", out var detail) && detail.GetString() is { Length: > 0 } detailText)
            {
                return detailText;
            }
        }
        catch (JsonException)
        {
            // The answer has no JSON body, for example a 403 sent by the authorization policy.
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Votre session a expiré. Déconnectez-vous, puis reconnectez-vous.",
            HttpStatusCode.Forbidden => "Vous n'avez pas accès à cette action.",
            _ => $"Le serveur a refusé la demande ({(int)response.StatusCode}).",
        };
    }

    /// <inheritdoc/>
    public Task<DonorResult> GetDonorAsync(Guid id, CancellationToken cancellationToken = default) =>
        SendDonorAsync(() => _httpClient.GetAsync($"api/donors/{id}", cancellationToken), cancellationToken);

    /// <inheritdoc/>
    public Task<DonorResult> CreateDonorAsync(DonorRequest request, CancellationToken cancellationToken = default) =>
        SendDonorAsync(() => _httpClient.PostAsJsonAsync("api/donors", request, cancellationToken), cancellationToken);

    /// <inheritdoc/>
    public Task<DonorResult> UpdateDonorAsync(Guid id, DonorRequest request, CancellationToken cancellationToken = default) =>
        SendDonorAsync(() => _httpClient.PutAsJsonAsync($"api/donors/{id}", request, cancellationToken), cancellationToken);

    /// <inheritdoc/>
    public async Task<DonorListResult> GetDonorsAsync(string search, int page, CancellationToken cancellationToken = default)
    {
        var url = $"api/donors?page={page}";
        if (!string.IsNullOrWhiteSpace(search))
        {
            url += $"&q={Uri.EscapeDataString(search.Trim())}";
        }

        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK:
                    var donors = await response.Content.ReadFromJsonAsync<PagedResult<DonorSummaryDto>>(cancellationToken);
                    return donors is null
                        ? DonorListResult.Of(DonorResultStatus.Unavailable)
                        : new DonorListResult(DonorResultStatus.Success, donors);
                case HttpStatusCode.Unauthorized:
                    return DonorListResult.Of(DonorResultStatus.Unauthorized);
                case HttpStatusCode.Forbidden:
                    return DonorListResult.Of(DonorResultStatus.Forbidden);
                default:
                    return DonorListResult.Of(DonorResultStatus.Unavailable);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            return DonorListResult.Of(DonorResultStatus.Unavailable);
        }
    }

    /// <summary>
    /// Sends a donor request and turns the answer into a <see cref="DonorResult"/>. Network errors and unexpected answers give <see cref="DonorResultStatus.Unavailable"/>.
    /// </summary>
    /// <param name="send">Sends the request.</param>
    /// <param name="cancellationToken">Lets the caller stop reading the answer early.</param>
    /// <returns>How the request ended.</returns>
    private static async Task<DonorResult> SendDonorAsync(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await send();
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK or HttpStatusCode.Created:
                    var donor = await response.Content.ReadFromJsonAsync<DonorDto>(cancellationToken);
                    return donor is null
                        ? DonorResult.Of(DonorResultStatus.Unavailable)
                        : new DonorResult(DonorResultStatus.Success, donor, new Dictionary<string, string[]>());
                case HttpStatusCode.BadRequest:
                    var problem = await response.Content.ReadFromJsonAsync<ValidationProblem>(cancellationToken);
                    return new DonorResult(DonorResultStatus.Invalid, null, problem?.Errors ?? new Dictionary<string, string[]>());
                case HttpStatusCode.NotFound:
                    return DonorResult.Of(DonorResultStatus.NotFound);
                case HttpStatusCode.Conflict:
                    return DonorResult.Of(DonorResultStatus.Conflict);
                case HttpStatusCode.Unauthorized:
                    return DonorResult.Of(DonorResultStatus.Unauthorized);
                case HttpStatusCode.Forbidden:
                    return DonorResult.Of(DonorResultStatus.Forbidden);
                default:
                    return DonorResult.Of(DonorResultStatus.Unavailable);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            return DonorResult.Of(DonorResultStatus.Unavailable);
        }
    }

    /// <inheritdoc/>
    public async Task<DonationImportResult> ImportDonationsAsync(
        string filePath,
        string donorCode,
        string documentNumber,
        DateOnly donationDate,
        bool confirmDuplicate,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var file = File.OpenRead(filePath);
            var fileContent = new StreamContent(file);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            using var form = new MultipartFormDataContent
            {
                { fileContent, "file", Path.GetFileName(filePath) },
                { new StringContent(donorCode), "donorCode" },
                { new StringContent(documentNumber), "documentNumber" },
                { new StringContent(donationDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), "donationDate" },
                { new StringContent(confirmDuplicate ? "true" : "false"), "confirmDuplicate" },
            };

            using var response = await _httpClient.PostAsync("api/donation-imports", form, cancellationToken);
            var status = (int)response.StatusCode;
            if (response.StatusCode == HttpStatusCode.Created)
            {
                var report = await response.Content.ReadFromJsonAsync<DonationImportReport>(cancellationToken);
                return report is null
                    ? new DonationImportResult(DonationImportOutcome.Refused, null, null, null, "The server sent an empty answer.", status)
                    : new DonationImportResult(DonationImportOutcome.Imported, report, null, null, null, status);
            }

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await response.Content.ReadFromJsonAsync<DuplicateImportProblem>(cancellationToken);
                if (conflict?.PreviousImportId is not null)
                {
                    return new DonationImportResult(DonationImportOutcome.AlreadyImported, null, conflict.ImportedAt, conflict.ImportedBy, conflict.Detail, status);
                }

                return new DonationImportResult(DonationImportOutcome.Refused, null, null, null, conflict?.Detail, status);
            }

            return new DonationImportResult(DonationImportOutcome.Refused, null, null, null, await ReadErrorAsync(response, cancellationToken), status);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException)
        {
            return new DonationImportResult(DonationImportOutcome.Refused, null, null, null, ServerUnavailableMessage, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new DonationImportResult(DonationImportOutcome.Refused, null, null, null, $"The file cannot be read: {exception.Message}", null);
        }
    }

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<DonationImportErrorDto>>> GetDonationImportErrorsAsync(Guid importId, int page, CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<DonationImportErrorDto>>(HttpMethod.Get, $"api/donation-imports/{importId}/errors?page={page}&pageSize=50", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<DonationImportDto>>> GetDonationImportsAsync(int page, CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<DonationImportDto>>(HttpMethod.Get, $"api/donation-imports?page={page}&pageSize=100", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<UnmatchedBcItemDto>>> GetUnmatchedItemsAsync(int page, CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<UnmatchedBcItemDto>>(HttpMethod.Get, $"api/bc-item-reconciliation/unmatched?page={page}&pageSize=50", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<List<BcItemSuggestionDto>>> GetSuggestionsAsync(
        string code,
        string? description,
        string? unit,
        CancellationToken cancellationToken = default)
    {
        var url = $"api/bc-item-reconciliation/suggestions?code={Uri.EscapeDataString(code)}";
        if (!string.IsNullOrWhiteSpace(description))
        {
            url += $"&description={Uri.EscapeDataString(description)}";
        }

        if (!string.IsNullOrWhiteSpace(unit))
        {
            url += $"&unit={Uri.EscapeDataString(unit)}";
        }

        return SendAsync<List<BcItemSuggestionDto>>(HttpMethod.Get, url, null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ApiResult<BcItemMappingDto>> ConfirmMappingAsync(string code, Guid catalogItemId, CancellationToken cancellationToken = default) =>
        SendAsync<BcItemMappingDto>(HttpMethod.Post, "api/bc-item-mappings", new BcItemMappingCreateRequest(code, catalogItemId), cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<PagedResult<DonationLineDto>>> GetDonationLinesAsync(
        Guid? donorId,
        Guid? importId,
        int page,
        CancellationToken cancellationToken = default) =>
        SendAsync<PagedResult<DonationLineDto>>(HttpMethod.Get, $"api/donation-lines?page={page}&pageSize=50{Filters(donorId, importId)}", null, cancellationToken);

    /// <inheritdoc/>
    public Task<ApiResult<DonationTotalsDto>> GetDonationTotalsAsync(Guid? donorId, Guid? importId, CancellationToken cancellationToken = default) =>
        SendAsync<DonationTotalsDto>(HttpMethod.Get, $"api/donation-lines/totals?{Filters(donorId, importId).TrimStart('&')}", null, cancellationToken);

    /// <summary>
    /// Builds the donor and import filters of a donation lines request, each starting with &amp;.
    /// </summary>
    private static string Filters(Guid? donorId, Guid? importId) =>
        (donorId is { } donor ? $"&donorId={donor}" : string.Empty) + (importId is { } import ? $"&importId={import}" : string.Empty);

    /// <summary>
    /// 409 answer of the API when the same file was already imported.
    /// </summary>
    private sealed record DuplicateImportProblem(string? Detail, Guid? PreviousImportId, DateTimeOffset? ImportedAt, string? ImportedBy);

    /// <summary>
    /// Field errors of a 400 answer from the API.
    /// </summary>
    /// <param name="Errors">One list of messages per refused field.</param>
    private sealed record ValidationProblem(Dictionary<string, string[]>? Errors);
}
