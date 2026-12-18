using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Controls;

/// <summary>Tabelle „Arbeitszeit laut Dienstplan“: bekommt nur die Zeilen und den Schalter für die Spalte „Krank“, lädt nichts und kennt weder Maske noch Route.</summary>
public partial class WorkingTimeTable : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<WorkingTimeRow>> RowsProperty = AvaloniaProperty.Register<WorkingTimeTable, IReadOnlyList<WorkingTimeRow>>(nameof(Rows), []);

    public static readonly StyledProperty<bool> ShowsSickDaysProperty = AvaloniaProperty.Register<WorkingTimeTable, bool>(nameof(ShowsSickDays), true);

    public WorkingTimeTable() => InitializeComponent();

    public IReadOnlyList<WorkingTimeRow> Rows
    {
        get => GetValue(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    public bool ShowsSickDays
    {
        get => GetValue(ShowsSickDaysProperty);
        set => SetValue(ShowsSickDaysProperty, value);
    }
}
