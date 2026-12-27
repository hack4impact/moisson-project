using Avalonia.Automation;
using Avalonia.Controls.Primitives;

namespace MoissonMontreal.Desktop.Controls;

/// <summary>
/// Turning circle shown while something loads, alone or inside a button. Its color follows the text color around it.
/// </summary>
public class Spinner : TemplatedControl
{
    /// <summary>
    /// Creates a spinner that screen readers announce as "Loading".
    /// </summary>
    public Spinner()
    {
        AutomationProperties.SetName(this, "Chargement");
    }
}
