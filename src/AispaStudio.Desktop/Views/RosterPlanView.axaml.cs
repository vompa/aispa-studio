using System.Globalization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Dienstplan einer Woche (R05 Slice 99, T-346): Wochenplan für alle im Bereich Team und die Woche einer Person auf ihrer Karte; das Verhalten steht im Modell.
/// Die Ansicht legt den offenen Tag als Popover direkt unter seine Zelle (Ä370, T-017), setzt unter 1500 px Fensterbreite die Klasse <c>narrow</c> (Brief 6 Punkt 8, 5.32),
/// in schmalen Tagesspalten die Klasse <c>slim</c> am Kopf (nur „Heute“) und rückt die Jetzt-Linie zur vollen Minute weiter, solange sie angezeigt wird.
/// </summary>
public partial class RosterPlanView : UserControl
{
    /// <summary>Höchstbreite des Tages als Popover; schmaler, wenn die Ansicht schmaler ist (Karte).</summary>
    private const double DayWidth = 560;

    /// <summary>Abstand zwischen Zelle und Popover.</summary>
    private const double DayGap = 4;

    /// <summary>Unter dieser Fensterbreite gilt die kompakte Form (Brief 6 Punkt 8).</summary>
    public const double NarrowBelow = 1500;

    /// <summary>Unter dieser Breite einer Tagesspalte steht im Kopf von heute nur „Heute“ (Brief 5.32).</summary>
    public const double SlimDayBelow = 160;

    /// <summary>Innenabstand je Tag links und rechts (Brief 5.32: 0/6).</summary>
    private const double DayPadding = 6;

    private readonly DispatcherTimer _clock = new();
    private Button? _anchor;
    private TopLevel? _topLevel;

    /// <summary>
    /// Lage eines Elements auf der Achse eines Tages: <c>MultiBinding</c> aus der Breite der Achse und dem Anteil (0 bis 1); der Parameter ist die Breite des Elements,
    /// das mittig über der Stelle steht und am Rand der Achse bleibt.
    /// </summary>
    public static readonly IMultiValueConverter AxisPlace = new AxisPlaceConverter();

    /// <summary>
    /// Ob eine Stundenmarke frei neben der Uhrzeit der Jetzt-Linie steht: <c>MultiBinding</c> aus Breite der Achse, Lage der Marke, Tag der Marke, Tag der Jetzt-Linie und deren Lage.
    /// Eine verdeckte Marke fehlt ganz, statt angeschnitten hervorzuschauen.
    /// </summary>
    public static readonly IMultiValueConverter MarkIsClear = new FuncMultiValueConverter<object?, bool>(values =>
        values.ToList() is not [double width, double offset, int day, int nowDay, double nowOffset] || day != nowDay || IsClearOfNow(width, offset, nowOffset));

    /// <summary>Ein Abschnitt der Achse (gewählte Stunde): <c>MultiBinding</c> aus Breite, Anfang und Ende als Anteil.</summary>
    public static readonly IMultiValueConverter AxisSpan = new FuncMultiValueConverter<object?, Thickness>(values =>
    {
        var list = values.ToList();
        return list is [double width, double start, double end] ? new Thickness(Math.Round(start * width), 0, Math.Round((1 - end) * width), 0) : default;
    });

    public RosterPlanView()
    {
        InitializeComponent();
        PlanRoot.LayoutUpdated += (_, _) => OnLayout();
        AddHandler(KeyDownEvent, OnKeyDown);
        _clock.Tick += (_, _) => OnMinute();
        WindowBinding.Follow(this, window =>
        {
            if (DataContext is RosterPlanViewModel plan)
            {
                StorageFileSaver.BindWindow(plan.Files, plan, window, saver => plan.Files = saver);
            }
        });
    }

    /// <summary>Links eines Elements der Breite <paramref name="size"/> mittig über <paramref name="offset"/>, innerhalb der Achse.</summary>
    internal static double AxisLeft(double width, double offset, double size) => Math.Round(Math.Clamp(offset * width - size / 2, 0, Math.Max(0, width - size)));

    /// <summary>Ob die Zahl einer Stundenmarke (höchstens 18 breit, am Rand der Achse bündig, sonst mittig) neben der Uhrzeit der Jetzt-Linie (44 breit) frei steht.</summary>
    internal static bool IsClearOfNow(double width, double offset, double nowOffset)
    {
        const double Digits = 18;
        const double Label = 44;
        var mark = AxisLeft(width, offset, Digits);
        var left = AxisLeft(width, nowOffset, Label);
        return mark + Digits <= left || mark >= left + Label;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged += OnTopLevelChanged;
            SetNarrow(_topLevel.ClientSize.Width);
        }

        (DataContext as RosterPlanViewModel)?.Tick();
        StartClock();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _clock.Stop();
        if (_topLevel is not null)
        {
            _topLevel.PropertyChanged -= OnTopLevelChanged;
            _topLevel = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void OnTopLevelChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty && e.NewValue is Size size)
        {
            SetNarrow(size.Width);
        }
    }

    private void SetNarrow(double windowWidth) => PlanRoot.Classes.Set("narrow", windowWidth > 0 && windowWidth < NarrowBelow);

    /// <summary>Die Jetzt-Linie springt zur vollen Minute, ohne Animation (Brief 5.32); der Zeitgeber läuft bis zur nächsten vollen Minute, dann jede Minute.</summary>
    private void StartClock()
    {
        var now = DateTime.Now;
        _clock.Interval = TimeSpan.FromSeconds(60 - now.Second) - TimeSpan.FromMilliseconds(now.Millisecond);
        _clock.Start();
    }

    private void OnMinute()
    {
        (DataContext as RosterPlanViewModel)?.Tick();
        _clock.Stop();
        StartClock();
    }

    /// <summary>Esc schließt den offenen Tag (wie „Schließen“, mit der Rückfrage bei Änderungen) und setzt den Fokus auf seine Zelle zurück; ein offenes Feld oder eine Liste hat Esc vorher verbraucht.</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled || !DayHost.IsVisible || DataContext is not RosterPlanViewModel { Day: { } day })
        {
            return;
        }

        var cell = _anchor;
        day.CloseCommand.Execute(null);
        cell?.Focus(NavigationMethod.Tab);
        e.Handled = true;
    }

    private void OnLayout()
    {
        SetSlimHeads();
        PlaceDay();
    }

    /// <summary>Ist die Spalte von heute (auch geschlossen, auch auf der Personenkarte) ohne Innenabstand schmaler als 160, steht in ihrer Pille nur „Heute“.</summary>
    private void SetSlimHeads()
    {
        var columns = HeadDays.GetVisualDescendants().OfType<Controls.RosterDayColumns>().FirstOrDefault();
        if (columns is null || columns.Bounds.Width <= 0 || DataContext is not RosterPlanViewModel plan)
        {
            return;
        }

        var today = plan.Heads.ToList().FindIndex(head => head.IsToday);
        var edges = Controls.RosterDayColumns.Edges(columns.Bounds.Width, columns.NameWidth, columns.ClosedDays);
        HeadDays.Classes.Set("slim", today >= 0 && today + 1 < edges.Count && edges[today + 1] - edges[today] - 2 * DayPadding < SlimDayBelow);
    }

    /// <summary>
    /// Setzt Lage und Breite des offenen Tages nach jeder Layoutrunde (Öffnen, anderer Tag, Neuladen nach dem Speichern, waagrechtes Scrollen, Größe);
    /// nur bei Änderung, damit keine Schleife entsteht. Bei einer neuen Zelle holt sie den Tag danach ins Bild: das Ins-Bild-Holen beim Fokus läuft womöglich noch auf der alten Lage.
    /// </summary>
    private void PlaceDay()
    {
        if (!DayHost.IsVisible)
        {
            _anchor = null;
            return;
        }

        var cell = PlanRoot.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Classes.Contains("rcell") && b.Classes.Contains("open") && b.IsEffectivelyVisible);
        if (cell?.TranslatePoint(default, PlanRoot) is not { } at)
        {
            return;
        }

        var width = Math.Min(DayWidth, PlanRoot.Bounds.Width);
        var left = Math.Clamp(at.X, 0, Math.Max(0, PlanRoot.Bounds.Width - width));
        var margin = new Thickness(left, at.Y + cell.Bounds.Height + DayGap, 0, 0);
        if (!DayHost.Width.Equals(width))
        {
            DayHost.Width = width;
        }

        if (DayHost.Margin != margin)
        {
            DayHost.Margin = margin;
        }

        if (!ReferenceEquals(cell, _anchor))
        {
            _anchor = cell;
            Dispatcher.UIThread.Post(() => DayHost.BringIntoView(), DispatcherPriority.Background);
        }
    }

    private sealed class AxisPlaceConverter : IMultiValueConverter
    {
        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            var size = double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
            return values is [double width, double offset] ? new Thickness(AxisLeft(width, offset, size), 0, 0, 0) : default(Thickness);
        }
    }
}
