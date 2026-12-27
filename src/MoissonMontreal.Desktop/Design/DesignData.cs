using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Sample view models for the XAML previewer and the demonstration mode.
/// </summary>
public static class DesignData
{
    private static readonly FakeApiClient Api = new();

    /// <summary>Main window.</summary>
    public static MainViewModel Main { get; } = CreateMain();

    /// <summary>Sign-in page.</summary>
    public static LoginViewModel Login { get; } = new(new FakeAuthService(), () => System.Threading.Tasks.Task.CompletedTask);

    /// <summary>Home page.</summary>
    public static HomeViewModel Home { get; } = new(Api, Main);

    /// <summary>Accounts.</summary>
    public static AccountsViewModel Accounts { get; } = new(Api, "preview@example.org");

    /// <summary>Profile of a donor.</summary>
    public static DonorsViewModel Donors { get; } = new(Api, null, Main, () => { });

    /// <summary>List of donors.</summary>
    public static DonorListViewModel DonorList { get; } = new(Api, _ => { }, true);

    /// <summary>History.</summary>
    public static HistoryViewModel History { get; } = new(Api, Main, new FileService(() => null));

    /// <summary>Requests in progress.</summary>
    public static RequestsViewModel Requests { get; } = new(Api, Main);

    /// <summary>Detail of a donation.</summary>
    public static CalculationViewModel Calculation { get; } = new(Api, new FileService(() => null), Api.SampleReceiptId, () => { }, _ => { });

    /// <summary>Preview of a receipt.</summary>
    public static ReceiptViewModel Receipt { get; } = new(Calculation, () => { });

    /// <summary>New donation.</summary>
    public static NewDonationViewModel NewDonation { get; } = new(Api, new FileService(() => null), _ => { });

    /// <summary>Price grid.</summary>
    public static PriceGridViewModel PriceGrid { get; } = new(Api, Main.Access, _ => { });

    /// <summary>Prices of an item.</summary>
    public static PriceHistoryViewModel PriceHistory { get; } = new(Api, Main.Access, FakeApiClient.SampleItem, () => { });

    /// <summary>
    /// Creates the main window of the demonstration. Its data stays in memory.
    /// </summary>
    /// <param name="files">Opens and saves files, or null for a preview without a window.</param>
    public static MainViewModel CreateMain(IFileService? files = null)
    {
        var apiClient = new FakeApiClient();
        return new MainViewModel(() => apiClient, new FakeAuthService(), files ?? new FileService(() => null), isDemo: true);
    }
}
