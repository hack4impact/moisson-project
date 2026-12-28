using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Logic of the main window: decides which page is shown and handles navigation.
/// </summary>
public partial class MainViewModel : ViewModelBase, INavigator
{
    /// <summary>
    /// Message shown to an employee who signed in with Microsoft but has no active account in the app.
    /// It is the same for a deactivated account and an account never added, so it does not reveal which accounts exist.
    /// </summary>
    private const string NoAccessMessage = "Vous n'avez pas accès à cette application. Communiquez avec l'administration.";

    /// <summary>
    /// Creates a new API client each time a page needs one.
    /// </summary>
    private readonly Func<IApiClient> _createApiClient;

    /// <summary>
    /// Signs the user in and out, shared by the whole app.
    /// </summary>
    private readonly IAuthService _authService;

    /// <summary>
    /// Opens and saves files.
    /// </summary>
    private readonly IFileService _files;

    /// <summary>
    /// <c>true</c> when the data is made up for a demonstration.
    /// </summary>
    private readonly bool _isDemo;

    /// <summary>
    /// Signed-in employee and their role, or null before sign-in or when the API could not be reached.
    /// </summary>
    private CurrentUserDto? _currentUser;

    /// <summary>
    /// Page currently shown in the main window.
    /// </summary>
    [ObservableProperty]
    public partial ViewModelBase CurrentPage { get; set; }

    /// <summary>
    /// <c>true</c> once the user has signed in, <c>false</c> after sign-out. Shows the tabs and the profile menu.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSignedIn { get; set; }

    /// <summary>
    /// <c>true</c> when the signed-in employee is an administrator. Shows Comptes in the profile menu; the API checks it again on every request.
    /// </summary>
    [ObservableProperty]
    public partial bool IsAdmin { get; set; }

    /// <summary>
    /// Tab of the current page, highlighted in the navigation.
    /// </summary>
    [ObservableProperty]
    public partial AppTab SelectedTab { get; set; }

    /// <summary>
    /// Greeting shown in the header, such as "BONJOUR, FLORENCE".
    /// </summary>
    [ObservableProperty]
    public partial string Greeting { get; set; } = string.Empty;

    /// <summary>
    /// Initials shown in the profile button, such as "FP".
    /// </summary>
    [ObservableProperty]
    public partial string Initials { get; set; } = string.Empty;

    /// <summary>
    /// Full name shown at the top of the profile menu.
    /// </summary>
    [ObservableProperty]
    public partial string UserName { get; set; } = string.Empty;

    /// <summary>
    /// <c>true</c> when the app shows made-up data. The header then says so.
    /// </summary>
    public bool IsDemo => _isDemo;

    /// <summary>
    /// <c>true</c> when the role of the signed-in employee can import donations. Shows the Donations button; the API checks it again on every request.
    /// </summary>
    [ObservableProperty]
    public partial bool CanManageDonations { get; set; }

    /// <summary>
    /// Creates the main ViewModel and shows the login page.
    /// </summary>
    /// <param name="createApiClient">Function that returns a new API client on each call.</param>
    /// <param name="authService">Service that signs the user in and out.</param>
    /// <param name="files">Opens and saves files.</param>
    /// <param name="isDemo"><c>true</c> when the data is made up for a demonstration.</param>
    public MainViewModel(Func<IApiClient> createApiClient, IAuthService authService, IFileService files, bool isDemo = false)
    {
        _files = files;
        _isDemo = isDemo;
        _createApiClient = createApiClient;
        _authService = authService;
        CurrentPage = CreateLoginPage();
    }

    /// <summary>
    /// Creates the login page, which checks the employee's access after sign-in.
    /// </summary>
    /// <returns>A new login page.</returns>
    private LoginViewModel CreateLoginPage() => new LoginViewModel(_authService, OnSignedInAsync);

    /// <summary>
    /// Asks the API who the employee is. Shows the home page, or goes back to the login page with a message when the
    /// employee has no active account. If the API cannot be reached, the home page opens and shows that the server is unavailable.
    /// </summary>
    private async Task OnSignedInAsync()
    {
        var me = await _createApiClient().GetCurrentUserAsync();
        if (me.StatusCode == HttpStatusCode.Forbidden)
        {
            await SignOutWithMessageAsync(NoAccessMessage);
            return;
        }

        // The computer is not connected to the database, or its version does not match: no page would work.
        if (me.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            await SignOutWithMessageAsync(me.ErrorMessage!);
            return;
        }

        _currentUser = me.Value;
        ShowUser(me.Value?.Name ?? me.Value?.Email ?? _authService.UserName);
        Access = new UserAccess(me.Value?.Role);
        IsAdmin = Access.CanManageAccounts;
        CanManageDonations = Access.CanManageDonations;
        IsSignedIn = true;
        ShowHome();
    }

    /// <summary>
    /// Fills the greeting, the initials and the name of the header.
    /// </summary>
    /// <param name="name">Name or email of the employee, or null when it is not known.</param>
    private void ShowUser(string? name)
    {
        var words = (name ?? string.Empty).Split('@')[0].Split([' ', '.'], StringSplitOptions.RemoveEmptyEntries);
        UserName = name ?? string.Empty;
        Greeting = words.Length == 0 ? "BONJOUR" : $"BONJOUR, {words[0].ToUpper(DisplayText.Culture)}";
        Initials = words.Length switch
        {
            0 => "?",
            1 => words[0][..1].ToUpper(DisplayText.Culture),
            _ => $"{words[0][0]}{words[^1][0]}".ToUpper(DisplayText.Culture),
        };
    }

    /// <summary>
    /// Signs the user back in without any window if a session was saved, and shows the home page.
    /// Stays on the login page if there is no saved session or Microsoft cannot be reached.
    /// </summary>
    [RelayCommand]
    private async Task RestoreSessionAsync()
    {
        try
        {
            if (await _authService.TrySignInSilentlyAsync())
            {
                await OnSignedInAsync();
            }
        }
        catch (Exception)
        {
            if (CurrentPage is LoginViewModel loginPage)
            {
                loginPage.ErrorMessage = "Impossible de rétablir votre session. Vérifiez votre connexion Internet, puis reconnectez-vous.";
            }
        }
    }

    /// <summary>
    /// Shows the home page with a new API client.
    /// </summary>
    [RelayCommand]
    private void ShowHome()
    {
        CurrentPage = new HomeViewModel(_createApiClient(), this);
        SelectedTab = AppTab.Home;
    }

    /// <summary>
    /// Shows the donations area: import, items to match and calculation. Only offered to roles that manage donations.
    /// </summary>
    [RelayCommand]
    private void ShowDonations()
    {
        if (CanManageDonations)
        {
            CurrentPage = new NewDonationViewModel(_createApiClient(), _files, OpenReceipt);
            SelectedTab = AppTab.None;
        }
    }

    /// <summary>
    /// Shows the donor list with a new API client. A donor opened from the list comes back to the same list,
    /// with its search and its page.
    /// </summary>
    [RelayCommand]
    private void ShowDonors()
    {
        CurrentPage = new DonorListViewModel(_createApiClient(), OpenDonor, Access.CanManageDonors);
        SelectedTab = AppTab.Donors;
    }

    /// <summary>
    /// Shows the history of the donations.
    /// </summary>
    [RelayCommand]
    private void ShowHistory()
    {
        CurrentPage = new HistoryViewModel(_createApiClient(), this, _files);
        SelectedTab = AppTab.History;
    }

    /// <summary>
    /// Shows the requests in progress.
    /// </summary>
    [RelayCommand]
    private void ShowRequests()
    {
        CurrentPage = new RequestsViewModel(_createApiClient(), this);
        SelectedTab = AppTab.Requests;
    }

    /// <summary>
    /// Shows the price grid. The history of an item comes back to the same grid, with its search and its page.
    /// </summary>
    [RelayCommand]
    private void ShowPrices()
    {
        PriceGridViewModel? grid = null;
        grid = new PriceGridViewModel(
            _createApiClient(),
            Access,
            item => CurrentPage = new PriceHistoryViewModel(_createApiClient(), Access, item, () => CurrentPage = grid!));
        CurrentPage = grid;
        SelectedTab = AppTab.Prices;
    }

    /// <inheritdoc/>
    public void Open(AppTab tab)
    {
        switch (tab)
        {
            case AppTab.Donors: ShowDonors(); break;
            case AppTab.History: ShowHistory(); break;
            case AppTab.Requests: ShowRequests(); break;
            case AppTab.Prices: ShowPrices(); break;
            default: ShowHome(); break;
        }
    }

    /// <inheritdoc/>
    public UserAccess Access { get; private set; } = new(null);

    /// <inheritdoc/>
    public void OpenReceipt(Guid receiptId)
    {
        var (page, tab) = (CurrentPage, SelectedTab);
        CalculationViewModel? detail = null;
        detail = new CalculationViewModel(
            _createApiClient(),
            _files,
            receiptId,
            () => GoBack(page, tab),
            donation => CurrentPage = new ReceiptViewModel(donation, () => CurrentPage = detail!));
        CurrentPage = detail;
    }

    /// <inheritdoc/>
    public void OpenDonor(Guid? donorId)
    {
        var (page, tab) = (CurrentPage, SelectedTab);
        CurrentPage = new DonorsViewModel(_createApiClient(), donorId, this, () => GoBack(page, tab));
    }

    /// <summary>
    /// Shows again the page another one was opened from, as it was.
    /// </summary>
    /// <param name="page">Page to show.</param>
    /// <param name="tab">Tab of this page.</param>
    private void GoBack(ViewModelBase page, AppTab tab)
    {
        CurrentPage = page;
        SelectedTab = tab;
    }

    /// <summary>
    /// Shows the account page. Only offered to administrators.
    /// </summary>
    [RelayCommand]
    private void ShowAccounts()
    {
        if (IsAdmin)
        {
            CurrentPage = new AccountsViewModel(_createApiClient(), _currentUser?.Email);
            SelectedTab = AppTab.None;
        }
    }

    /// <summary>
    /// Signs the user out (removes the saved session) and goes back to the login page.
    /// If the saved session cannot be removed, the login page shows an error message.
    /// </summary>
    [RelayCommand]
    private Task SignOutAsync() => SignOutWithMessageAsync(string.Empty);

    /// <summary>
    /// Signs the user out and shows the login page with a message.
    /// </summary>
    /// <param name="message">Message shown on the login page, or empty.</param>
    private async Task SignOutWithMessageAsync(string message)
    {
        var loginPage = CreateLoginPage();
        loginPage.ErrorMessage = message;
        try
        {
            await _authService.SignOutAsync();
        }
        catch (Exception)
        {
            loginPage.ErrorMessage = "La déconnexion a échoué : votre session est peut-être encore enregistrée sur cet ordinateur. Redémarrez l'application, puis déconnectez-vous de nouveau.";
        }

        _currentUser = null;
        IsAdmin = false;
        CanManageDonations = false;
        Access = new UserAccess(null);
        IsSignedIn = false;
        CurrentPage = loginPage;
    }
}
