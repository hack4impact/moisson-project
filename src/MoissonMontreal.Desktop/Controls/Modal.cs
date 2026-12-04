using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace MoissonMontreal.Desktop.Controls;

/// <summary>
/// Dialog shown over the page, with a title, a content and its buttons. Place it last in a grid that covers the page.
/// While it is open, the page behind it cannot be clicked, Tab stays inside the dialog and Escape runs <see cref="CloseCommand"/>.
/// It moves the keyboard focus into the dialog when it opens, and back to where it was when it closes.
/// </summary>
public class Modal : ContentControl
{
    /// <summary>
    /// Defines the <see cref="IsOpen"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<Modal, bool>(nameof(IsOpen));

    /// <summary>
    /// Defines the <see cref="Title"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<Modal, string?>(nameof(Title));

    /// <summary>
    /// Defines the <see cref="CloseCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<Modal, ICommand?>(nameof(CloseCommand));

    /// <summary>
    /// Element that had the focus before the dialog opened, focused again when it closes.
    /// </summary>
    private IInputElement? _focusBeforeOpening;

    /// <summary>
    /// Creates a closed dialog.
    /// </summary>
    public Modal()
    {
        IsVisible = false;
    }

    /// <summary>
    /// True while the dialog is shown.
    /// </summary>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>
    /// Title of the dialog, also its name for screen readers.
    /// </summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Closes the dialog without doing anything, run by Escape. Usually the same command as the Cancel button.
    /// </summary>
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    /// <summary>
    /// Shows or hides the dialog and moves the focus when <see cref="IsOpen"/> changes.
    /// </summary>
    /// <param name="change">The property that changed.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TitleProperty)
        {
            AutomationProperties.SetName(this, Title ?? string.Empty);
        }

        if (change.Property != IsOpenProperty)
        {
            return;
        }

        var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
        if (IsOpen)
        {
            _focusBeforeOpening = focusManager?.GetFocusedElement();
            IsVisible = true;
            Dispatcher.UIThread.Post(FocusFirstElement, DispatcherPriority.Loaded);
        }
        else
        {
            IsVisible = false;
            if (_focusBeforeOpening is InputElement previous && previous.IsEffectivelyVisible)
            {
                previous.Focus(NavigationMethod.Tab);
            }

            _focusBeforeOpening = null;
        }
    }

    /// <summary>
    /// Runs <see cref="CloseCommand"/> when Escape is pressed inside the open dialog.
    /// </summary>
    /// <param name="e">The key that was pressed.</param>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (IsOpen && e.Key == Key.Escape && CloseCommand?.CanExecute(null) == true)
        {
            CloseCommand.Execute(null);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    /// <summary>
    /// Focuses the first element of the dialog that accepts the keyboard, usually its first button or field.
    /// </summary>
    private void FocusFirstElement()
    {
        if (!IsOpen)
        {
            return;
        }

        var first = this.GetVisualDescendants()
            .OfType<InputElement>()
            .FirstOrDefault(e => e.Focusable && e.IsEffectivelyEnabled && e.IsEffectivelyVisible);
        first?.Focus(NavigationMethod.Tab);
    }
}
