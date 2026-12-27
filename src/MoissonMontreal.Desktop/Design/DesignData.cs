using System;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Ready-made ViewModels for the IDE previewer and the demonstration mode.
/// </summary>
public static class DesignData
{
    /// <summary>
    /// Main window ViewModel backed by a <see cref="FakeApiClient"/> and a <see cref="FakeAuthService"/>.
    /// </summary>
    public static MainViewModel Main { get; } = CreateMain();

    /// <summary>
    /// Home page ViewModel backed by a <see cref="FakeApiClient"/>.
    /// </summary>
    public static HomeViewModel Home { get; } = new(new FakeApiClient(), new SampleDonationData(), CreateMain());

    /// <summary>
    /// Login page ViewModel whose sign-in does nothing.
    /// </summary>
    public static LoginViewModel Login { get; } = new(new FakeAuthService(), () => System.Threading.Tasks.Task.CompletedTask);

    /// <summary>
    /// Account page ViewModel backed by a <see cref="FakeApiClient"/>, signed in as the preview administrator.
    /// </summary>
    public static AccountsViewModel Accounts { get; } = new(new FakeApiClient(), "preview@example.org");

    /// <summary>
    /// Donor profile page ViewModel backed by a <see cref="FakeApiClient"/>, with an empty form.
    /// </summary>
    public static DonorsViewModel Donors { get; } = new(new FakeApiClient(), null, () => { });

    /// <summary>
    /// Donor list page ViewModel backed by a <see cref="FakeApiClient"/>.
    /// </summary>
    public static DonorListViewModel DonorList { get; } = new(new FakeApiClient(), _ => { });

    /// <summary>
    /// History page ViewModel with sample donations.
    /// </summary>
    public static HistoryViewModel History { get; } = new(new SampleDonationData(), CreateMain());

    /// <summary>
    /// Requests page ViewModel with sample donations.
    /// </summary>
    public static RequestsViewModel Requests { get; } = new(new SampleDonationData(), CreateMain());

    /// <summary>
    /// Calculation page ViewModel of the first sample donation.
    /// </summary>
    public static CalculationViewModel Calculation { get; } = new(SampleDonation, () => { }, () => { });

    /// <summary>
    /// Receipt page ViewModel of the first sample donation.
    /// </summary>
    public static ReceiptViewModel Receipt { get; } = new(SampleDonation, () => { });

    /// <summary>
    /// Price grid page ViewModel backed by a <see cref="FakeApiClient"/>.
    /// </summary>
    public static PriceGridViewModel PriceGrid { get; } = new(new FakeApiClient(), new SampleDonationData(), _ => { });

    /// <summary>
    /// Price history page ViewModel backed by a <see cref="FakeApiClient"/>.
    /// </summary>
    public static PriceHistoryViewModel PriceHistory { get; } = new(
        new FakeApiClient(),
        new SampleDonationData(),
        FakeApiClient.SampleItem,
        () => { });

    /// <summary>
    /// First sample donation.
    /// </summary>
    private static DonationRecord SampleDonation => SampleDonationData.Create(DateOnly.FromDateTime(DateTime.Today)).Donations[0];

    /// <summary>
    /// Creates a main window that uses sample data only. Every page shares one fake client, so an added donor stays in the list.
    /// </summary>
    /// <returns>The ViewModel, on the login page. Its sign-in asks for no password.</returns>
    public static MainViewModel CreateMain()
    {
        var apiClient = new FakeApiClient();
        return new MainViewModel(() => apiClient, new FakeAuthService(), new SampleDonationData());
    }

    /// <summary>
    /// Temporary donations area backed by a <see cref="FakeApiClient"/>.
    /// </summary>
    public static ViewModels.Temporary.TemporaryDonationsViewModel TemporaryDonations { get; } = new(new FakeApiClient());
}
