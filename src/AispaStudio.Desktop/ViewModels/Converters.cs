using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels.Pos;
using Avalonia;
using Avalonia.Data.Converters;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Kleine Umrechnungen für Bindungen in XAML.</summary>
public static class Converters
{
    /// <summary>„Brigitte Müller“ → „BM“ für den Kreis in Listen.</summary>
    public static readonly IValueConverter CustomerInitials =
        new FuncValueConverter<CustomerDto?, string>(c => c is null ? "" : DayLayout.Initials(c.InHouseName));

    /// <summary>Name einer Zeile der Kundenliste, wie sie angezeigt wird: „Müller, Brigitte“ (Nachname, Rufname); das Komma nur, wenn beides da ist.</summary>
    public static readonly IValueConverter CustomerListName =
        new FuncValueConverter<CustomerDto?, string>(c => c is null ? "" : ListName(c));

    /// <summary>„Müller, Brigitte“; fehlt ein Teil, steht nur der andere, ohne Komma.</summary>
    public static string ListName(CustomerDto c) =>
        string.Join(", ", new[] { c.LastName, c.InHouseFirstName }.Where(part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>Zweite Zeile eines Treffers der Kundenliste: „+43 664 1234567 · zuletzt 12.11.2026“; statt der Nummer der Ort, wenn es keine gibt.</summary>
    public static readonly IValueConverter CustomerDetailLine =
        new FuncValueConverter<CustomerDto?, string>(c => c is null ? "" : DetailLine(c));

    public static string DetailLine(CustomerDto c)
    {
        var contact = !string.IsNullOrWhiteSpace(c.Phone) ? c.Phone : c.Address?.City;
        var visit = c.LastVisit is { } at
            ? Translations.Current.Translate(TextKeys.Keys.Customers.View.HitLastVisit, new { date = DisplayFormats.Current.Date(at.ToLocalTime().DateTime) })
            : null;
        return string.Join(" · ", new[] { contact, visit }.Where(part => !string.IsNullOrWhiteSpace(part)));
    }

    /// <summary>„Rezeption · Wien Innere Stadt“ unter dem Namen eines Testkontos.</summary>
    public static readonly IValueConverter TestAccountDetail =
        new FuncValueConverter<DevAccount?, string>(a => a is null ? "" : $"{ShellViewModel.RoleText(a.Role)} · {string.Join(", ", a.Locations)}");

    /// <summary>Breite eines Elements in seiner Bahn: <c>MultiBinding</c> aus Terminbreite der Spalte und <see cref="LanePlace"/>.</summary>
    public static readonly IMultiValueConverter LaneWidth =
        new FuncMultiValueConverter<object?, double>(values =>
        {
            var list = values.ToList();
            return list is [double width, LanePlace place] ? DayLayout.LaneWidth(width, place) : double.NaN;
        });

    /// <summary>Außenabstand eines Elements mit Versatz seiner Bahn: <c>MultiBinding</c> aus Terminbreite und <see cref="LanePlace"/>.</summary>
    public static readonly IMultiValueConverter LaneMargin =
        new FuncMultiValueConverter<object?, Thickness>(values =>
        {
            var list = values.ToList();
            return list is [double width, LanePlace place]
                ? new Thickness(3 + DayLayout.LaneLeft(width, place), 1, 3, 0)
                : new Thickness(3, 1, 3, 0);
        });

    /// <summary>Freier Rand rechts neben den Karten einer Spalte (<see cref="LaneMargin"/>).</summary>
    private const double LaneEnd = 3;

    /// <summary>Breite der Jetzt-Linie über alle Spalten: sie endet an der Kartenkante der letzten Spalte.</summary>
    public static readonly FuncValueConverter<double, double> NowLineWidth = new(width => Math.Max(0, width - LaneEnd));

    /// <summary>Breite der Jetzt-Linie in einer Spalte: <c>MultiBinding</c> aus Spalte, Spalten und Spaltenbreite; nur die letzte endet an der Kartenkante.</summary>
    public static readonly IMultiValueConverter ColumnNowLineWidth =
        new FuncMultiValueConverter<object?, double>(values =>
        {
            var list = values.ToList();
            return list is [CalendarColumn column, IReadOnlyList<CalendarColumn> { Count: > 0 } columns, double width]
                ? width - (ReferenceEquals(column, columns[^1]) ? LaneEnd : 0)
                : 0;
        });

    /// <summary>Betrag und Währung, z. B. Preise in Listen: <c>MultiBinding</c> aus Betrag und Währungscode.</summary>
    public static readonly IMultiValueConverter MoneyText =
        new FuncMultiValueConverter<object?, string>(values =>
        {
            var list = values.ToList();
            return list.Count > 0 && list[0] is decimal amount ? Money.Format(amount, list.Count > 1 ? list[1] as string : null) : "";
        });

    /// <summary>Name eines Artikeltreffers mit dem passenden Teil: <c>MultiBinding</c> aus dem Artikel und der Kassa.</summary>
    public static readonly IMultiValueConverter HitSegments =
        new FuncMultiValueConverter<object?, IReadOnlyList<TextSegment>>(values =>
        {
            var list = values.ToList();
            return list is [ArticleDto article, PosViewModel pos] ? pos.HitSegments(article) : [];
        });
}
