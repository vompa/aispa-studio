using System.ComponentModel;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace AispaStudio.Desktop.Views;

/// <summary>
/// Die Zeiten eines Tages (R05 Slice 99): Abschnitte, Verlauf, Nachtragen, Ändern und Entfernen; das Verhalten steht im Modell. Die Ansicht setzt den Fokus: beim Öffnen der Eingabe in den
/// Beginn (masken.md, R13), nach abgelehntem Speichern ins erste Feld mit Meldung (R8). Ohne Eingabe gibt es kein Feld, den Fokus setzt dann die Seitenleiste.
/// Beim Öffnen rollt sie außerdem die ganze Eingabe samt Pflichtfeld „Grund“ ins Bild (T-212).
/// </summary>
public partial class TimeDayEditorView : UserControl
{
    private TimeDayEditorViewModel? _model;

    public TimeDayEditorView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            Listen(DataContext as TimeDayEditorViewModel);
            if (_model is not null)
            {
                Dispatcher.UIThread.Post(FocusStartIfEditing, DispatcherPriority.Loaded);
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Listen(DataContext as TimeDayEditorViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Listen(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Listen(TimeDayEditorViewModel? model)
    {
        if (_model is not null)
        {
            _model.InvalidField -= OnInvalidField;
            _model.PropertyChanged -= OnModelChanged;
        }

        _model = model;
        if (_model is not null)
        {
            _model.InvalidField += OnInvalidField;
            _model.PropertyChanged += OnModelChanged;
        }
    }

    private void FocusStartIfEditing()
    {
        if (_model?.IsEditing == true)
        {
            StartField.Focus();
            ShowEditor();
            return;
        }

        // Nach „Verwerfen“ oder „Speichern“ verschwindet die Eingabe mit dem Fokus; er bleibt in der Leiste auf „Zeit nachtragen“, damit Esc sie schließt (Handtest T-212)
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if ((focused is null or TopLevel || focused is Visual { IsEffectivelyVisible: false }) && AddTimeButton.IsEffectivelyVisible)
        {
            AddTimeButton.Focus(NavigationMethod.Tab);
        }
    }

    /// <summary>
    /// Steht die Eingabe nicht ganz im Bild, rückt ihr Anfang so weit nach oben, wie die Rollfläche reicht; BringIntoView am Beginn ließe den „Grund“ darunter verschwinden.
    /// </summary>
    private void ShowEditor()
    {
        UpdateLayout();
        if (TimeDayScroll.Content is not Visual content || TimeEditor.TranslatePoint(default, content) is not { } top)
        {
            return;
        }

        var offset = TimeDayScroll.Offset;
        if (top.Y < offset.Y || top.Y + TimeEditor.Bounds.Height > offset.Y + TimeDayScroll.Viewport.Height)
        {
            TimeDayScroll.Offset = offset.WithY(top.Y);
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TimeDayEditorViewModel.IsEditing))
        {
            Dispatcher.UIThread.Post(FocusStartIfEditing, DispatcherPriority.Loaded);
        }
    }

    private void OnInvalidField() => Dispatcher.UIThread.Post(() =>
    {
        Control field = _model?.StartError is not null ? StartField : TimeReason;
        field.BringIntoView();
        field.Focus();
    }, DispatcherPriority.Loaded);
}
