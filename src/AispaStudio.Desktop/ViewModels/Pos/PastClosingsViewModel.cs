using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels.Pos;

/// <summary>Zeile der Liste, fertig zum Anzeigen.</summary>
public sealed record PastClosingRow(DayClosingDto Closing, string Day, string Revenue, string Difference, string AccessibleName);

/// <summary>
/// Seitenleiste „Frühere Abschlüsse“ (T-351): die gespeicherten Tagesabschlüsse einer Kassa, neueste zuerst, seitenweise. Den gewählten zeigt die Kassa links;
/// sein PDF steht in der Leiste. Für jede Kassa und jedes Öffnen entsteht ein neues ViewModel, eine verspätete Antwort trifft deshalb nie die falsche Liste.
/// </summary>
/// <param name="toRow">Baut die Zeile mit Währung und Zeitzone der Kassa.</param>
/// <param name="toDocument">Baut den Knopfblock „Drucken · PDF speichern“ zum gewählten Abschluss.</param>
/// <param name="selectionChanged">Läuft nach jeder neuen Auswahl.</param>
public sealed partial class PastClosingsViewModel(IWorkstationApi api, Guid registerId, Func<DayClosingDto, PastClosingRow> toRow,
    Func<DayClosingDto, DocumentActionsViewModel> toDocument, Action selectionChanged, ITranslator? translator = null) : LocalizedViewModel(translator)
{
    private Guid? _nextBefore;

    public ObservableCollection<PastClosingRow> Rows { get; } = [];

    [ObservableProperty]
    public partial PastClosingRow? Selected { get; set; }

    [ObservableProperty]
    public partial DocumentActionsViewModel? Document { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMore), nameof(IsEmpty))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(HasMore), nameof(IsEmpty))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Es gibt ältere Abschlüsse; bei einem Fehler steht stattdessen „Erneut versuchen“.</summary>
    public bool HasMore => _nextBefore is not null && !IsLoading && !HasError;

    public bool IsEmpty => Rows.Count == 0 && !IsLoading && !HasError;

    /// <summary>Lädt die erste Seite, danach je Aufruf die nächste; nach einem Fehler dieselbe noch einmal.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        Error = null;
        IsLoading = true;
        var result = await api.GetAsync<DayClosingPage>($"api/pos/registers/{registerId}/day-closings" + (_nextBefore is { } before ? $"?before={before}" : "")).ConfigureAwait(true);
        if (result.Value is { } page)
        {
            _nextBefore = page.NextBefore;
            foreach (var closing in page.Items)
            {
                Rows.Add(toRow(closing));
            }
        }
        else
        {
            Error = result.Error ?? T(TextKeys.Keys.Pos.PastClosings.LoadFailed);
        }

        IsLoading = false;
    }

    partial void OnSelectedChanged(PastClosingRow? value)
    {
        Document = value is null ? null : toDocument(value.Closing);
        selectionChanged();
    }
}
