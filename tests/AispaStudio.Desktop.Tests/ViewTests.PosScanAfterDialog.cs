using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-527: Der Scan direkt nach einer Rückfrage der Kassa, am echten Fenster mit dem echten Dialog.</summary>
public sealed partial class ViewTests
{
    private static readonly AppointmentDto NotCheckedIn =
        SpaSample.Paying with { Id = Guid.NewGuid(), Start = SpaSample.At(16), End = SpaSample.At(16, 45), Status = AppointmentStatus.Booked };

    private static StubApi ScanAfterDialogApi()
    {
        var bill = BillWithArticle(SpaSample.Articles[1].Id, SpaSample.Articles[1].Name, 24.90m, 1);
        return Api()
            .On($"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19", new PosDayListDto([], [SpaSample.DayEntry(NotCheckedIn)], []))
            .On($"GET /api/pos/articles/by-barcode?code={ScannedCode}", SpaSample.Articles[1])
            .On($"POST /api/appointments/{NotCheckedIn.Id}/status", NotCheckedIn with { Status = AppointmentStatus.CheckedIn })
            .On("POST /api/pos/bills", bill)
            .On($"POST /api/pos/bills/{SpaSample.BillId}/lines", bill)
            .On($"DELETE /api/pos/bills/{SpaSample.BillId}", null);
    }

    private static async Task AnswerDialog(Window window, string button)
    {
        ClickCenter(window, window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == button && b.IsEffectivelyVisible));
        await Pump(Settling);
        await Pump(Settling);
    }

    private static async Task ScanAnywhere(Window window)
    {
        foreach (var character in ScannedCode)
        {
            window.KeyTextInput(character.ToString());
        }

        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
    }

    private static List<string> Posts(StubApi stub) => [.. stub.Calls.Select(c => c.Route).Where(r => !r.StartsWith("GET ", StringComparison.Ordinal))];

    private static T Body<T>(StubApi stub, string route) => System.Text.Json.JsonSerializer.Deserialize<T>(stub.Calls.Single(c => c.Route == route).Body!, ApiClient.Json)!;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Kassa_Scan_direkt_nach_der_Rueckfrage_zum_Einchecken_kommt_auf_die_Rechnung(bool confirm)
    {
        var stub = ScanAfterDialogApi();
        return Render("hell", $"kassa-scan-nach-rueckfrage-{(confirm ? "ja" : "nein")}", async (window, main) =>
        {
            var (page, shell) = await OpenPos(window, main, 1600);
            var slow = new TaskCompletionSource();
            stub.Hold($"POST /api/appointments/{NotCheckedIn.Id}/status", slow.Task);
            var row = Named<ListBox>(page, "TodayList").GetVisualDescendants().OfType<ListBoxItem>().Single();
            ClickCenter(window, row);
            await Pump(Settling);
            Assert.NotNull(main.DialogHost.Current);

            await AnswerDialog(window, confirm ? "ConfirmButton" : "CancelButton");
            // Der Scan kommt, während das Einchecken noch beim Server ist.
            await ScanAnywhere(window);
            Assert.Null(main.DialogHost.Current);
            slow.SetResult();
            await Pump(Settling);
            await PumpRealTime();

            if (confirm)
            {
                Assert.Equal([$"POST /api/appointments/{NotCheckedIn.Id}/status", "POST /api/pos/bills", $"POST /api/pos/bills/{SpaSample.BillId}/lines"], Posts(stub));
                Assert.Equal([NotCheckedIn.Id], Body<BillInput>(stub, "POST /api/pos/bills").AppointmentIds);
                Assert.Equal(SpaSample.Articles[1].Id, Body<BillLineInput>(stub, $"POST /api/pos/bills/{SpaSample.BillId}/lines").ArticleId);
            }
            else
            {
                Assert.Equal(["POST /api/pos/bills", $"POST /api/pos/bills/{SpaSample.BillId}/lines"], Posts(stub));
                Assert.Empty(Body<BillInput>(stub, "POST /api/pos/bills").AppointmentIds);
                Assert.Equal(SpaSample.Articles[1].Id, Body<BillLineInput>(stub, $"POST /api/pos/bills/{SpaSample.BillId}/lines").ArticleId);
            }

            Assert.Equal("", shell.Pos.ScanText);
            return shell.Pos;
        }, stub);
    }

    /// <summary>
    /// Ein Scan bei offener Rückfrage bestätigt sie nicht: Der Code wartet und kommt nach der Antwort in die Reihe. Ein Enter, vor dem nichts getippt wurde, bestätigt wie bisher.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Kassa_Scan_bei_offener_Rueckfrage_bestaetigt_sie_nicht(bool scan)
    {
        var stub = ScanAfterDialogApi();
        return Render("hell", $"kassa-scan-in-rueckfrage-{(scan ? "scan" : "enter")}", async (window, main) =>
        {
            var (page, shell) = await OpenPos(window, main, 1600);
            ClickCenter(window, Named<ListBox>(page, "TodayList").GetVisualDescendants().OfType<ListBoxItem>().Single());
            await Pump(Settling);
            await Pump(Settling);

            if (scan)
            {
                await ScanAnywhere(window);
                Assert.NotNull(main.DialogHost.Current);
                Assert.Empty(Posts(stub));
                await AnswerDialog(window, "ConfirmButton");
            }
            else
            {
                Press(window, PhysicalKey.Enter);
                await Pump(Settling);
            }

            await PumpRealTime();
            Assert.Null(main.DialogHost.Current);
            List<string> expected = [$"POST /api/appointments/{NotCheckedIn.Id}/status", "POST /api/pos/bills"];
            if (scan)
            {
                expected.Add($"POST /api/pos/bills/{SpaSample.BillId}/lines");
            }

            Assert.Equal(expected, Posts(stub));
            return shell.Pos;
        }, stub);
    }

    /// <summary>Auch eine Rückfrage, die nicht aus der Kassa kommt, beantwortet der Scanner nicht; sein Code kommt danach in die Reihe.</summary>
    [Theory]
    [InlineData(PosMode.Checkout)]
    [InlineData(PosMode.Receipts)]
    public Task Kassa_Scan_bei_fremder_Rueckfrage_bestaetigt_sie_nicht(PosMode mode)
    {
        var stub = ScanAfterDialogApi();
        return Render("hell", $"kassa-scan-in-fremder-rueckfrage-{mode}", async (window, main) =>
        {
            var (_, shell) = await OpenPos(window, main, 1600);
            shell.Pos.Mode = mode;
            await Pump(Settling);
            var foreign = main.DialogHost.AskAsync(new ConfirmRequest("Fremde Frage", "", "Ja"));
            await Pump(Settling);

            await ScanAnywhere(window);
            Assert.False(foreign.IsCompleted);
            await AnswerDialog(window, "CancelButton");
            await PumpRealTime();

            // Gebucht wird nur im Reiter „Kassieren“; anderswo verfällt der Scan.
            Assert.Equal(mode == PosMode.Checkout, Posts(stub).Contains($"POST /api/pos/bills/{SpaSample.BillId}/lines"));
            Assert.Equal("", shell.Pos.ScanText);
            return shell.Pos;
        }, stub);
    }

    /// <summary>„Per Mail senden“ hat eigene Textfelder: Dort kommt an, was getippt wird.</summary>
    [Fact]
    public Task Kassa_Die_Mailadresse_im_Dialog_ueber_der_Kasse_laesst_sich_tippen()
    {
        var stub = Api();
        return Render("hell", "kassa-mail-im-dialog", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump(Settling);
            shell.Pos.Payments.First(p => p.Method == PaymentMethod.Card).Amount = "89,00";
            await shell.Pos.PayCommand.ExecuteAsync(null);
            await Pump(Settling);
            var receipt = shell.Pos.Receipt!;
            stub.On($"GET /api/pos/receipts/{receipt.Receipt.Id}/send", new DocumentMailDraft(null, "Ihre Rechnung", "Guten Tag"));
            var sending = receipt.Document!.SendCommand.ExecuteAsync(null);
            await Pump(Settling);
            await PumpRealTime();
            var dialog = Assert.IsType<SendDocumentDialogViewModel>(main.DialogHost.Current);
            window.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "SendTo").Focus();
            await Pump(Settling);

            foreach (var character in "eva@example.at")
            {
                window.KeyTextInput(character.ToString());
            }

            await Pump(Settling);
            var typed = dialog.To;
            dialog.CancelCommand.Execute(null);
            await sending;
            await Pump(Settling);

            Assert.Equal("eva@example.at", typed);
            Assert.Equal("", shell.Pos.ScanText);
            return shell.Pos;
        }, stub);
    }

    [Fact]
    public Task Kassa_Scan_direkt_nach_Rechnung_verwerfen_beginnt_die_naechste_Rechnung()
    {
        var stub = ScanAfterDialogApi();
        return Render("hell", "kassa-scan-nach-verwerfen", async (window, main) =>
        {
            var (page, shell) = await OpenCheckoutAt1280(window, main, salesOpen: true, width: 1920);
            window.Height = 1080;
            await Pump(Settling);
            var before = Posts(stub).Count;
            var slow = new TaskCompletionSource();
            stub.Hold($"DELETE /api/pos/bills/{SpaSample.BillId}", slow.Task);
            ClickCenter(window, page.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && ReferenceEquals(b.Command, shell.Pos.AskDiscardBillCommand)));
            await Pump(Settling);

            await AnswerDialog(window, "ConfirmButton");
            await ScanAnywhere(window);
            slow.SetResult();
            await Pump(Settling);
            await PumpRealTime();

            Assert.Equal([$"DELETE /api/pos/bills/{SpaSample.BillId}", "POST /api/pos/bills", $"POST /api/pos/bills/{SpaSample.BillId}/lines"], Posts(stub).Skip(before));
            Assert.Equal("", shell.Pos.ScanText);
            return shell.Pos;
        }, stub);
    }
}
