using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace MoissonMontreal.Desktop.Controls;

/// <summary>
/// Wraps one input (text box, combo box) with its label, an optional help text and its error message.
/// The label and the message are also given to screen readers through the input itself.
/// </summary>
[PseudoClasses(ErrorPseudoClass, RequiredPseudoClass)]
public class FormField : ContentControl
{
    /// <summary>
    /// Pseudo-class set while <see cref="ErrorText"/> is not empty. The input and the message turn to the error color.
    /// </summary>
    public const string ErrorPseudoClass = ":error";

    /// <summary>
    /// Pseudo-class set when <see cref="IsRequired"/> is true.
    /// </summary>
    public const string RequiredPseudoClass = ":required";

    /// <summary>
    /// Defines the <see cref="Label"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<FormField, string?>(nameof(Label));

    /// <summary>
    /// Defines the <see cref="IsRequired"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsRequiredProperty =
        AvaloniaProperty.Register<FormField, bool>(nameof(IsRequired));

    /// <summary>
    /// Defines the <see cref="HelpText"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> HelpTextProperty =
        AvaloniaProperty.Register<FormField, string?>(nameof(HelpText));

    /// <summary>
    /// Defines the <see cref="ErrorText"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> ErrorTextProperty =
        AvaloniaProperty.Register<FormField, string?>(nameof(ErrorText));

    /// <summary>
    /// Text shown above the input, such as "Postal code".
    /// </summary>
    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>
    /// True when the field must be filled. Adds a star after the label and "required" for screen readers.
    /// </summary>
    public bool IsRequired
    {
        get => GetValue(IsRequiredProperty);
        set => SetValue(IsRequiredProperty, value);
    }

    /// <summary>
    /// Hint shown under the input, such as the expected format. Hidden while an error is shown.
    /// </summary>
    public string? HelpText
    {
        get => GetValue(HelpTextProperty);
        set => SetValue(HelpTextProperty, value);
    }

    /// <summary>
    /// Why the value is refused, or null or empty when the value is accepted.
    /// </summary>
    public string? ErrorText
    {
        get => GetValue(ErrorTextProperty);
        set => SetValue(ErrorTextProperty, value);
    }

    /// <summary>
    /// True while <see cref="ErrorText"/> is not empty.
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorText);

    /// <summary>
    /// True while <see cref="HelpText"/> is not empty and no error is shown.
    /// </summary>
    public bool ShowsHelp => !HasError && !string.IsNullOrEmpty(HelpText);

    /// <summary>
    /// Updates the pseudo-classes and what screen readers announce for the input when a property changes.
    /// </summary>
    /// <param name="change">The property that changed.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ErrorTextProperty || change.Property == HelpTextProperty)
        {
            RaisePropertyChanged(HasErrorProperty, !HasError, HasError);
            RaisePropertyChanged(ShowsHelpProperty, !ShowsHelp, ShowsHelp);
        }

        if (change.Property == LabelProperty
            || change.Property == IsRequiredProperty
            || change.Property == HelpTextProperty
            || change.Property == ErrorTextProperty
            || change.Property == ContentProperty)
        {
            PseudoClasses.Set(ErrorPseudoClass, HasError);
            PseudoClasses.Set(RequiredPseudoClass, IsRequired);
            DescribeInput();
        }
    }

    /// <summary>
    /// Defines the read-only <see cref="HasError"/> property, so the template can bind to it.
    /// </summary>
    public static readonly DirectProperty<FormField, bool> HasErrorProperty =
        AvaloniaProperty.RegisterDirect<FormField, bool>(nameof(HasError), f => f.HasError);

    /// <summary>
    /// Defines the read-only <see cref="ShowsHelp"/> property, so the template can bind to it.
    /// </summary>
    public static readonly DirectProperty<FormField, bool> ShowsHelpProperty =
        AvaloniaProperty.RegisterDirect<FormField, bool>(nameof(ShowsHelp), f => f.ShowsHelp);

    /// <summary>
    /// Gives the input the label as its name, and the error or the help text as its description, for screen readers.
    /// </summary>
    private void DescribeInput()
    {
        if (Content is not Control input)
        {
            return;
        }

        var name = IsRequired ? $"{Label} (obligatoire)" : Label;
        AutomationProperties.SetName(input, name ?? string.Empty);
        AutomationProperties.SetHelpText(input, (HasError ? ErrorText : HelpText) ?? string.Empty);
    }
}
