using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace MoissonMontreal.Desktop.Controls;

/// <summary>
/// Kind of message shown by an <see cref="Alert"/>.
/// </summary>
public enum AlertSeverity
{
    /// <summary>
    /// Neutral information.
    /// </summary>
    Info,

    /// <summary>
    /// An action succeeded.
    /// </summary>
    Success,

    /// <summary>
    /// Something needs attention but nothing failed.
    /// </summary>
    Warning,

    /// <summary>
    /// An action failed.
    /// </summary>
    Error,
}

/// <summary>
/// Message box inside a page: an icon and a color per severity, a message, and optional actions such as a Retry button
/// given as content. Screen readers announce the message when it appears or changes, at once for an error.
/// </summary>
[PseudoClasses(":info", ":success", ":warning", ":error")]
public class Alert : ContentControl
{
    /// <summary>
    /// Defines the <see cref="Severity"/> property.
    /// </summary>
    public static readonly StyledProperty<AlertSeverity> SeverityProperty =
        AvaloniaProperty.Register<Alert, AlertSeverity>(nameof(Severity));

    /// <summary>
    /// Defines the <see cref="Message"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> MessageProperty =
        AvaloniaProperty.Register<Alert, string?>(nameof(Message));

    /// <summary>
    /// Creates an information alert.
    /// </summary>
    public Alert()
    {
        UpdateSeverity();
    }

    /// <summary>
    /// Kind of message, which sets the icon, the colors and how urgently screen readers announce it.
    /// </summary>
    public AlertSeverity Severity
    {
        get => GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    /// <summary>
    /// Text of the message.
    /// </summary>
    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    /// <summary>
    /// Updates the pseudo-classes and what screen readers announce when the severity or the message changes.
    /// </summary>
    /// <param name="change">The property that changed.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == SeverityProperty || change.Property == MessageProperty)
        {
            UpdateSeverity();
        }
    }

    /// <summary>
    /// Name of the severity, read by screen readers before the message.
    /// </summary>
    private string SeverityName => Severity switch
    {
        AlertSeverity.Success => "Succès",
        AlertSeverity.Warning => "Attention",
        AlertSeverity.Error => "Erreur",
        _ => "Information",
    };

    /// <summary>
    /// Sets the pseudo-class of the severity, and the name and the urgency read by screen readers.
    /// </summary>
    private void UpdateSeverity()
    {
        PseudoClasses.Set(":info", Severity == AlertSeverity.Info);
        PseudoClasses.Set(":success", Severity == AlertSeverity.Success);
        PseudoClasses.Set(":warning", Severity == AlertSeverity.Warning);
        PseudoClasses.Set(":error", Severity == AlertSeverity.Error);

        AutomationProperties.SetName(this, $"{SeverityName}: {Message}");
        AutomationProperties.SetLiveSetting(
            this,
            Severity == AlertSeverity.Error ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);
    }
}
