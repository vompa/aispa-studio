using Avalonia.Controls;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>Der graue Hinweis eines Abschnitts, den der Server für diese Person nicht freigibt (403, anderer Standort). Muster: Übersicht der Personenkarte (T-158).</summary>
public sealed class NoAccessHint : TextBlock
{
    public NoAccessHint()
    {
        Text = "Dieser Abschnitt ist bei dieser Person für dich nicht freigegeben.";
        TextWrapping = TextWrapping.Wrap;
        Classes.Add("muted");
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);
}
