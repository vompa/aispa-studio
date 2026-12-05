using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Kennzeichen, das die angemeldete Person setzen darf.</summary>
public sealed record FlagChoice(CustomerFlagKind Kind, string Label, bool NeedsReason)
{
    public override string ToString() => Label;
}

/// <summary>Gesetztes Kennzeichen in der Kundenkarte, z. B. „Nicht bei Lena Huber · seit 3.10.2026“.</summary>
public sealed record FlagRow(CustomerFlagDto Flag, string Title, string Effect, string? Reason, bool MayRemove, ITranslator? Translator = null)
{
    private ITranslator Texts => Translator ?? Translations.German;

    /// <summary>Wirkung und Grund für den Tooltip am Chip; ohne Kreuz steht dort, wer es aufheben darf.</summary>
    public string Tip => (string.IsNullOrWhiteSpace(Reason) ? Effect : Texts.Translate(TextKeys.Keys.Customers.Flag.TipReason, new { effect = Effect, reason = Reason })) + (MayRemove ? "" : $"\n{RemoveHint}");

    /// <summary>Warum der Chip kein Kreuz hat: „Nicht bei mir“ hebt die Person selbst oder die Leitung auf, die anderen Kennzeichen das Recht, sie zu setzen.</summary>
    public string RemoveHint => Flag.Kind switch
    {
        CustomerFlagKind.NotWithMe => Flag.EmployeeName is { } name
            ? Texts.Translate(TextKeys.Keys.Customers.Flag.RemoveByPerson, new { name })
            : Texts.Translate(TextKeys.Keys.Customers.Flag.RemoveByUnnamed),
        CustomerFlagKind.MoreTime => Texts.Translate(TextKeys.Keys.Customers.Flag.RemoveByBooker),
        _ => Texts.Translate(TextKeys.Keys.Customers.Flag.RemoveByManagement),
    };
}

/// <summary>Vorschlag des Servers für ein Kennzeichen, z. B. „Vorschlag: Leitung informieren“ mit Begründung aus dem Verlauf.</summary>
public sealed record FlagSuggestionRow(CustomerFlagSuggestion Suggestion, string Title, string Evidence)
{
    public string Heading => (Texts ?? Translations.German).Translate(TextKeys.Keys.Customers.Flag.SuggestionHeading, new { title = Title });

    public ITranslator? Texts { get; init; }
}

// ---------- Kennzeichen mit Wirkung: mehr Zeit, Leitung informieren, Nicht bei mir, Nicht mehr buchen ----------
public partial class CustomersViewModel
{
    /// <summary>Angemeldete Person; bestimmt, welche Kennzeichen angeboten werden. Der Server prüft dasselbe.</summary>
    public CurrentUser? User { get; init; }

    public ObservableCollection<FlagRow> Flags { get; } = [];

    public ObservableCollection<FlagChoice> FlagChoices { get; } = [];

    /// <summary>Vorschläge aus dem Verlauf (nur Kennzeichen, die die Person setzen darf); gesetzt wird erst mit „Übernehmen“.</summary>
    public ObservableCollection<FlagSuggestionRow> FlagSuggestions { get; } = [];

    public bool CanAddFlag => FlagChoices.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool IsAddingFlag { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FlagHint), nameof(IsReasonRequired))]
    public partial FlagChoice? NewFlag { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FlagReasonWarning))]
    public partial string NewFlagReason { get; set; } = "";

    /// <summary>Namen der Felder für <see cref="FocusTarget"/>: das erste ungültige Feld bekommt nach „Kennzeichen setzen“ den Fokus.</summary>
    public const string FlagField = "FlagBox";

    public const string FlagReasonField = "FlagReasonBox";

    /// <summary>Fehler an den Feldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? FlagError { get; private set; }

    [ObservableProperty]
    public partial string? FlagReasonError { get; private set; }

    partial void OnNewFlagChanged(FlagChoice? value) => FlagError = FlagReasonError = null;

    partial void OnNewFlagReasonChanged(string value) => FlagReasonError = null;

    public string? FlagReasonWarning => HealthWords.Warning(NewFlagReason, Translator);

    /// <summary>„Nicht mehr buchen“ verlangt einen Grund; das Feld trägt dann den Pflichtstern (masken.md R8).</summary>
    public bool IsReasonRequired => NewFlag?.NeedsReason == true;

    public string FlagHint => NewFlag is { } choice ? Effect(choice.Kind, User?.DisplayName, Translator) : "";

    public static string Title(CustomerFlagDto f, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return f.Kind switch
        {
            CustomerFlagKind.MoreTime => texts.Translate(TextKeys.Keys.Customers.Flag.MoreTime),
            CustomerFlagKind.InformManagement => texts.Translate(TextKeys.Keys.Customers.Flag.InformManagement),
            CustomerFlagKind.NotWithMe => f.EmployeeName is { } name
                ? texts.Translate(TextKeys.Keys.Customers.Flag.NotWith, new { name })
                : texts.Translate(TextKeys.Keys.Customers.Flag.NotWithUnnamed),
            _ => texts.Translate(TextKeys.Keys.Customers.Flag.NoBooking),
        };
    }

    public static string Effect(CustomerFlagKind kind, string? employee, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return kind switch
        {
            CustomerFlagKind.MoreTime => texts.Translate(TextKeys.Keys.Customers.FlagEffect.MoreTime),
            CustomerFlagKind.InformManagement => texts.Translate(TextKeys.Keys.Customers.FlagEffect.InformManagement),
            CustomerFlagKind.NotWithMe => employee is null
                ? texts.Translate(TextKeys.Keys.Customers.FlagEffect.NotWithUnnamed)
                : texts.Translate(TextKeys.Keys.Customers.FlagEffect.NotWith, new { name = employee }),
            _ => texts.Translate(TextKeys.Keys.Customers.FlagEffect.NoBooking),
        };
    }

    private void FillFlagChoices()
    {
        FlagChoices.Clear();
        var rights = User?.Rights ?? [];
        if (rights.Contains(AccessRight.Book))
        {
            FlagChoices.Add(new FlagChoice(CustomerFlagKind.MoreTime, T(TextKeys.Keys.Customers.View.FlagChoiceLabel), false));
        }

        if (User?.EmployeeId is not null)
        {
            FlagChoices.Add(new FlagChoice(CustomerFlagKind.NotWithMe, T(TextKeys.Keys.Customers.View.FlagChoiceLabel2), false));
        }

        if (rights.Contains(AccessRight.ManageLocation))
        {
            FlagChoices.Add(new FlagChoice(CustomerFlagKind.InformManagement, T(TextKeys.Keys.Customers.View.FlagChoiceLabel3), false));
            FlagChoices.Add(new FlagChoice(CustomerFlagKind.DoNotBook, T(TextKeys.Keys.Customers.View.FlagChoiceLabel4), true));
        }

        OnPropertyChanged(nameof(CanAddFlag));
    }

    private async Task LoadFlagsAsync(CustomerDto customer, int version)
    {
        var flagsTask = api.GetAsync<List<CustomerFlagDto>>($"api/customers/{customer.Id}/flags");
        var suggestionsTask = api.GetAsync<List<CustomerFlagSuggestion>>($"api/customers/{customer.Id}/flags/suggestions");
        var flags = (await flagsTask.ConfigureAwait(true)).Value;
        var suggestions = (await suggestionsTask.ConfigureAwait(true)).Value;
        if (version == _detailVersion)
        {
            ShowSuggestions(suggestions ?? []);
            ShowFlags(flags ?? []);
        }
    }

    private void ShowSuggestions(IEnumerable<CustomerFlagSuggestion> suggestions)
    {
        FlagSuggestions.Clear();
        foreach (var s in suggestions)
        {
            FlagSuggestions.Add(new FlagSuggestionRow(s, Title(new CustomerFlagDto(Guid.Empty, s.Kind, null, null, null, default, false)), s.Evidence) { Texts = Translator });
        }
    }

    /// <summary>Übernimmt den Vorschlag: setzt das Kennzeichen mit der Begründung des Servers als Grund.</summary>
    [RelayCommand]
    private async Task AcceptFlagSuggestionAsync(FlagSuggestionRow? row)
    {
        if (Selected is not { } customer || row is null)
        {
            return;
        }

        var result = await api.PostAsync<List<CustomerFlagDto>>($"api/customers/{customer.Id}/flags",
            new CustomerFlagInput(row.Suggestion.Kind, null, row.Evidence)).ConfigureAwait(true);
        if (result.Value is not { } flags)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        FlagSuggestions.Remove(row);
        ShowFlags(flags);
    }

    /// <summary>Verwirft den Vorschlag; der Server zeigt ihn für diesen Gast ein halbes Jahr nicht mehr.</summary>
    [RelayCommand]
    private async Task DismissFlagSuggestionAsync(FlagSuggestionRow? row)
    {
        if (Selected is not { } customer || row is null)
        {
            return;
        }

        var result = await api.PostAsync<object>($"api/customers/{customer.Id}/flags/suggestions/{row.Suggestion.Kind}/dismiss", null).ConfigureAwait(true);
        if (result.Error is { } error)
        {
            Error = error;
            return;
        }

        Error = null;
        FlagSuggestions.Remove(row);
        RaiseSections();
    }

    private void ShowFlags(IEnumerable<CustomerFlagDto> flags)
    {
        Flags.Clear();
        foreach (var f in flags)
        {
            var since = f.Since.ToString("d.M.yyyy", CultureInfo.InvariantCulture);
            Flags.Add(new FlagRow(f, Title(f, Translator), Effect(f.Kind, f.EmployeeName, Translator),
                f.Reason is { } reason ? T(TextKeys.Keys.Customers.Flag.ReasonSince, new { reason, date = since })
                    : T(TextKeys.Keys.Customers.Flag.Since, new { date = since }),
                f.MayRemove, Translator));
        }

        RaiseSections();
    }

    [RelayCommand]
    private void AddFlag()
    {
        CloseEditors();
        FillFlagChoices();
        // Vorbelegt mit dem ersten Kennzeichen, das noch nicht gesetzt ist; sind alle gesetzt, mit dem ersten.
        NewFlag = FlagChoices.FirstOrDefault(c => Flags.All(f => f.Flag.Kind != c.Kind)) ?? FlagChoices.FirstOrDefault();
        NewFlagReason = "";
        FlagError = FlagReasonError = null;
        IsAddingFlag = true;
    }

    [RelayCommand]
    private void CancelFlag() => IsAddingFlag = false;

    [RelayCommand]
    private async Task SaveFlagAsync()
    {
        FlagError = NewFlag is null ? T(TextKeys.Keys.Customers.View.FlagError) : null;
        FlagReasonError = NewFlag is { NeedsReason: true } && NewFlagReason.Trim().Length == 0 ? T(TextKeys.Keys.Customers.View.FlagReasonError) : null;
        if (FlagError is not null || FlagReasonError is not null)
        {
            FocusTarget = FlagError is not null ? FlagField : FlagReasonField;
            return;
        }

        if (Selected is not { } customer || NewFlag is not { } choice)
        {
            return;
        }

        var reason = NewFlagReason.Trim();
        var result = await api.PostAsync<List<CustomerFlagDto>>($"api/customers/{customer.Id}/flags",
            new CustomerFlagInput(choice.Kind, null, reason.Length == 0 ? null : reason)).ConfigureAwait(true);
        if (result.Value is not { } flags)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        IsAddingFlag = false;
        ShowFlags(flags);
    }

    [RelayCommand]
    private async Task RemoveFlagAsync(FlagRow? row)
    {
        if (Selected is not { } customer || row is null)
        {
            return;
        }

        var result = await api.DeleteAsync<List<CustomerFlagDto>>($"api/customers/{customer.Id}/flags/{row.Flag.Id}").ConfigureAwait(true);
        if (result.Value is not { } flags)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        ShowFlags(flags);
    }
}
