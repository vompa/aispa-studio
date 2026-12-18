using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Auswahlfeld „Behandlung“: Tippfilter und Wahl.</summary>
public sealed class TreatmentPickerTests
{
    [Fact]
    public void Tippen_filtert_die_Gruppen_und_Enter_waehlt_den_ersten_Treffer_in_Freie_Zeit_suchen()
    {
        var vm = new FreeTimeViewModel(new StubApi().Client(), TestData.Resources, TestData.Monday, TimeZoneInfo.Utc, TestData.At(8),
            _ => Task.CompletedTask, () => { });
        Assert.True(vm.Picker.ShowList);

        vm.Picker.Filter = "gesi";

        var group = Assert.Single(vm.Picker.Groups);
        Assert.True(group.IsOpen);
        Assert.Equal(["Gesicht"], group.Cards.Select(c => c.Name));

        Assert.True(vm.Picker.ChooseFirstMatch());

        Assert.Equal(TestData.Facial.Id, vm.Treatment?.Id);
        Assert.False(vm.Picker.ShowList);
        Assert.Equal(2, vm.Picker.Groups.Count);
    }
}
