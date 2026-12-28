using System.ComponentModel;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;

namespace AispaStudio.Desktop.Views;

/// <summary>Seite „Verwaltung“: Balken mit den Gruppen, Reiter der Masken und die Maske darunter (R05 Slice 125, Brief 6).</summary>
public partial class AdminPageView : UserControl
{
    // Wie die anderen Texte im Code-behind: der Übersetzer der App, derselbe wie für die Bindungen im AXAML.
    private static string MoreTitle => Translations.Current.Translate(TextKeys.Keys.Admin.Overflow.Title);

    private AdminPageViewModel? _page;
    private AdminGroup? _shownGroup;

    public AdminPageView()
    {
        InitializeComponent();
        DressOverflows();
        GroupStrip.LayoutUpdated += (_, _) => MarkOverflow(GroupStrip);
        AreaStrip.LayoutUpdated += (_, _) => MarkOverflow(AreaStrip);
        AreaHost.PropertyChanged += (_, e) =>
        {
            if (e.Property == ContentControl.ContentProperty)
            {
                AreaHost.Classes.Set("toEdge", e.NewValue is ReportsViewModel or RegistersViewModel);
            }
        };
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_page is not null)
        {
            _page.PropertyChanged -= OnPagePropertyChanged;
        }

        _page = DataContext as AdminPageViewModel;
        _shownGroup = null;
        if (_page is null)
        {
            return;
        }

        _page.PropertyChanged += OnPagePropertyChanged;
        FillStrips();
    }

    /// <summary>Legt Balken und Reiter neu an: beim ersten Zeigen und nach einem Sprachwechsel.</summary>
    private void FillStrips()
    {
        _shownGroup = null;
        Refill(GroupStrip, _page!.Groups.Select(GroupEntry));
        ShowSelection();
    }

    private void DressOverflows()
    {
        var barTitle = NavTitle("");
        barTitle.Bind(TextBlock.TextProperty, MoreTitleText());
        DressOverflow(GroupStrip, BarContent(Icons.ChevronDown, barTitle), "adminbaritem");
        DressOverflow(AreaStrip, null, null);
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AdminPageViewModel.SelectedGroup))
        {
            ShowSelection();
        }
        else if (e.PropertyName == nameof(AdminPageViewModel.Groups))
        {
            DressOverflows();
            FillStrips();
        }
    }

    /// <summary>Zeigt die Wahl im Balken und in den Reitern; die Reiter werden nur beim Wechsel der Gruppe neu angelegt, damit der Fokus auf einem Reiter bleibt.</summary>
    private void ShowSelection()
    {
        var group = _page?.SelectedGroup;
        if (group != _shownGroup)
        {
            _shownGroup = group;
            Refill(AreaStrip, group?.Areas.Select(AreaEntry) ?? []);
        }

        foreach (var entry in GroupStrip.Children.OfType<TabButton>())
        {
            entry.IsSelected = ReferenceEquals(entry.CommandParameter, group);
        }

        foreach (var entry in AreaStrip.Children.OfType<TabButton>())
        {
            entry.IsSelected = ReferenceEquals(entry.CommandParameter, _page?.SelectedArea);
        }

        MarkOverflow(GroupStrip);
        MarkOverflow(AreaStrip);
    }

    private TabButton GroupEntry(AdminGroup group)
    {
        var entry = new TabButton { Content = BarContent(group.Icon, NavTitle(group.Title)), Command = _page!.SelectGroupCommand, CommandParameter = group };
        entry.Classes.Add("adminbaritem");
        Describe(entry, group.Title, group.Icon);
        return entry;
    }

    private TabButton AreaEntry(AdminArea area)
    {
        var entry = new TabButton { Content = area.Title, Command = _page!.SelectAreaCommand, CommandParameter = area };
        Describe(entry, area.Title, null);
        return entry;
    }

    private static void Describe(TabButton entry, string title, string? icon)
    {
        AutomationProperties.SetName(entry, title);
        OverflowStrip.SetHeader(entry, title);
        OverflowStrip.SetIcon(entry, icon);
    }

    private static void Refill(OverflowStrip strip, IEnumerable<TabButton> entries)
    {
        strip.Children.RemoveAll([.. strip.Children.OfType<TabButton>()]);
        strip.Children.InsertRange(0, [.. entries]);
    }

    private static StackPanel BarContent(string icon, TextBlock title) => new()
    {
        Spacing = 4,
        HorizontalAlignment = HorizontalAlignment.Center,
        Children =
        {
            new Icon { Data = icon, Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Center },
            title,
            new Border { Classes = { "barmark" }, Width = 20, Height = 3, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center },
        },
    };

    /// <summary>Titel unter dem Symbol in der Stufe „Klein“ (Größe aus der Ressource, damit sie zur Laufzeit umschaltbar bleibt).</summary>
    private static TextBlock NavTitle(string title)
    {
        var block = new TextBlock { Text = title, Classes = { "navtitle" }, HorizontalAlignment = HorizontalAlignment.Center };
        block.Bind(TextBlock.FontSizeProperty, block.GetResourceObservable("FontSizeSmall"));
        return block;
    }

    /// <summary>Das Menü „Mehr“ sieht aus wie ein Eintrag seiner Schiene, nicht wie der Chip der Kalender-Kopfzeile.</summary>
    private static void DressOverflow(OverflowStrip strip, object? content, string? entryClass)
    {
        var more = strip.OverflowButton;
        more.Classes.Remove("headchip");
        if (entryClass is not null)
        {
            more.Classes.Add(entryClass);
        }

        if (content is null)
        {
            more.Bind(ContentControl.ContentProperty, MoreTitleText());
        }
        else
        {
            more.Content = content;
        }

        NameOverflow(more);
    }

    private static BindingBase MoreTitleText() => new TExtension(TextKeys.Keys.Admin.Overflow.Title).ProvideValue();

    /// <summary>Name und Kurzinfo von „Mehr“ ohne Wahl im Überlauf; als Bindung, damit sie dem Sprachwechsel folgen.</summary>
    private static void NameOverflow(Button more)
    {
        more.Bind(ToolTip.TipProperty, new TExtension(TextKeys.Keys.Admin.Overflow.Tip).ProvideValue());
        more.Bind(AutomationProperties.NameProperty, MoreTitleText());
    }

    /// <summary>Steht die Wahl im Überlauf, trägt „Mehr“ ihren Zustand: Sonst hätte die Schiene keinen Tab-Stopp, und niemand sähe, was offen ist (Brief 6).</summary>
    private static void MarkOverflow(OverflowStrip strip)
    {
        var hidden = strip.Overflowed.OfType<TabButton>().FirstOrDefault(e => e.IsSelected);
        var more = strip.OverflowButton;
        var wasChosen = more.Classes.Contains("on");
        more.Classes.Set("on", hidden is not null);
        if (hidden is not null)
        {
            var chosen = Translations.Current.Translate(TextKeys.Keys.Admin.Overflow.Chosen, new { title = MoreTitle, name = AutomationProperties.GetName(hidden) });
            AutomationProperties.SetName(more, chosen);
            ToolTip.SetTip(more, chosen);
        }
        else if (wasChosen)
        {
            NameOverflow(more);
        }
    }
}
