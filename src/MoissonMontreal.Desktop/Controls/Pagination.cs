using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.Primitives;

namespace MoissonMontreal.Desktop.Controls;

/// <summary>
/// Previous and Next buttons with the current position, such as "Page 2 of 7", and an optional summary such as "152 donors".
/// The buttons are disabled at each end through the commands' CanExecute.
/// </summary>
public class Pagination : TemplatedControl
{
    /// <summary>
    /// Defines the <see cref="Page"/> property.
    /// </summary>
    public static readonly StyledProperty<int> PageProperty =
        AvaloniaProperty.Register<Pagination, int>(nameof(Page), 1);

    /// <summary>
    /// Defines the <see cref="TotalPages"/> property.
    /// </summary>
    public static readonly StyledProperty<int> TotalPagesProperty =
        AvaloniaProperty.Register<Pagination, int>(nameof(TotalPages));

    /// <summary>
    /// Defines the <see cref="Summary"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> SummaryProperty =
        AvaloniaProperty.Register<Pagination, string?>(nameof(Summary));

    /// <summary>
    /// Defines the <see cref="PreviousCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> PreviousCommandProperty =
        AvaloniaProperty.Register<Pagination, ICommand?>(nameof(PreviousCommand));

    /// <summary>
    /// Defines the <see cref="NextCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> NextCommandProperty =
        AvaloniaProperty.Register<Pagination, ICommand?>(nameof(NextCommand));

    /// <summary>
    /// Defines the read-only <see cref="PositionText"/> property, so the template can bind to it.
    /// </summary>
    public static readonly DirectProperty<Pagination, string> PositionTextProperty =
        AvaloniaProperty.RegisterDirect<Pagination, string>(nameof(PositionText), p => p.PositionText);

    /// <summary>
    /// Number of the current page, starting at 1.
    /// </summary>
    public int Page
    {
        get => GetValue(PageProperty);
        set => SetValue(PageProperty, value);
    }

    /// <summary>
    /// Number of pages.
    /// </summary>
    public int TotalPages
    {
        get => GetValue(TotalPagesProperty);
        set => SetValue(TotalPagesProperty, value);
    }

    /// <summary>
    /// Text shown after the position, such as "152 donors", or null.
    /// </summary>
    public string? Summary
    {
        get => GetValue(SummaryProperty);
        set => SetValue(SummaryProperty, value);
    }

    /// <summary>
    /// Loads the previous page.
    /// </summary>
    public ICommand? PreviousCommand
    {
        get => GetValue(PreviousCommandProperty);
        set => SetValue(PreviousCommandProperty, value);
    }

    /// <summary>
    /// Loads the next page.
    /// </summary>
    public ICommand? NextCommand
    {
        get => GetValue(NextCommandProperty);
        set => SetValue(NextCommandProperty, value);
    }

    /// <summary>
    /// Position in the list, such as "Page 2 of 7".
    /// </summary>
    public string PositionText => $"Page {Page} sur {TotalPages}";

    /// <summary>
    /// Updates <see cref="PositionText"/> when the page or the number of pages changes.
    /// </summary>
    /// <param name="change">The property that changed.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == PageProperty || change.Property == TotalPagesProperty)
        {
            RaisePropertyChanged(PositionTextProperty, string.Empty, PositionText);
        }
    }
}
