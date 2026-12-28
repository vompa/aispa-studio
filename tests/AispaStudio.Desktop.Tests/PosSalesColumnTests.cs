using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Panel „Artikel und Gutscheine“ an der Kassa: gemerkter Zustand je Arbeitsplatz (Slice 129, Ä310), zu Beginn aufgeklappt (T-506).</summary>
public sealed class PosSalesColumnTests
{
    private static PosViewModel Pos(ISettingsStore store) => new(new StubApi().Client(), TimeProvider.System, store);

    [Fact]
    public void Neue_Kassa_ist_aufgeklappt_ohne_gespeicherten_Zustand()
    {
        var pos = Pos(new MemorySettingsStore());

        Assert.True(pos.IsSalesColumnOpen);
    }

    [Fact]
    public void Zuklappen_und_Aufklappen_werden_je_Arbeitsplatz_gespeichert_und_beim_naechsten_Start_gelesen()
    {
        var store = new MemorySettingsStore();
        var pos = Pos(store);

        // Zuerst der Zustand, der von der Vorgabe (aufgeklappt) abweicht.
        pos.IsSalesColumnOpen = false;

        Assert.False(store.Load().PosSalesPanelOpen);
        Assert.False(Pos(store).IsSalesColumnOpen);

        pos.IsSalesColumnOpen = true;

        Assert.True(store.Load().PosSalesPanelOpen);
        Assert.True(Pos(store).IsSalesColumnOpen);
    }

    [Fact]
    public void Der_gemerkte_Zustand_ueberschreibt_keine_anderen_Einstellungen()
    {
        var store = new MemorySettingsStore();
        store.Save(new DesktopSettings(PrinterAddress: "192.168.1.60", CalendarAllStaff: true));

        // Zugeklappt weicht von der Vorgabe ab und löst deshalb ein Speichern aus.
        Pos(store).IsSalesColumnOpen = false;

        var saved = store.Load();
        Assert.Equal("192.168.1.60", saved.PrinterAddress);
        Assert.True(saved.CalendarAllStaff);
        Assert.False(saved.PosSalesPanelOpen);
    }
}
