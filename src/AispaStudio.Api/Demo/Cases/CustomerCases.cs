using AispaStudio.Api.MailIntake;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AispaStudio.Api.Demo.Cases;

/// <summary>
/// Sonderfälle im Kundenstamm: unvollständige Angaben, Dublette, minderjährig, anonymisiert, Kennzeichen und abweichender Rechnungsempfänger.
/// Was es nur über Endpunkte gibt, wird wie dort direkt gespeichert.
/// </summary>
internal static class CustomerCases
{
    private const string Manager = "leitung.wien";
    private const string ExcludedTherapist = "Lena Huber";

    public static IReadOnlyList<DemoCase> All { get; } =
    [
        new("Kunde nur mit Vornamen", (c, ct) => c.NewCustomerAsync("Ronja-Nurvorname", "", "nur der Vorname ist bekannt", ct)),
        new("Kunde nur mit Nachnamen", (c, ct) => c.NewCustomerAsync("", "Nurnachname", "nur der Nachname ist bekannt", ct)),
        new("Kunde ohne Telefon", WithoutPhoneAsync),
        new("Kunde ohne Mail und Telefon", WithoutContactAsync),
        new("Mögliche Dublette", DuplicateAsync),
        new("Minderjähriger Gast", MinorAsync),
        new("Anonymisierter Gast", AnonymizedAsync),
        new("Kennzeichen „Nicht mehr buchen“", (c, ct) => FlagAsync(c, "Boris", "Nichtbuchen", CustomerFlagKind.DoNotBook,
            "Wiederholt ohne Absage nicht erschienen.", ct)),
        new("Kennzeichen „Braucht mehr Zeit“", (c, ct) => FlagAsync(c, "Zita", "Mehrzeit", CustomerFlagKind.MoreTime, null, ct)),
        new("Kennzeichen „Leitung informieren“", (c, ct) => FlagAsync(c, "Ingo", "Leitungsinfo", CustomerFlagKind.InformManagement,
            "Möchte von der Standortleitung begrüßt werden.", ct)),
        new("Kennzeichen „Nicht bei mir“", (c, ct) => FlagAsync(c, "Nils", "Nichtbeimir", CustomerFlagKind.NotWithMe, null, ct)),
        new("Abweichender Rechnungsempfänger", BillingRecipientAsync),
    ];

    private static async Task WithoutPhoneAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Tanja", "Ohnetelefon", "Mailadresse, aber keine Telefonnummer", ct);
        customer.Email = "tanja.ohnetelefon@example.at";
        await context.Db.SaveChangesAsync(ct);
    }

    private static async Task WithoutContactAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Konrad", "Ohnekontakt", "weder Mailadresse noch Telefon, mit künftigem Termin", ct);
        await context.BookAsync(customer.Id, context.AheadDays(1, 2, 3, 4, 5, 6, 7), await PlaceholderGuestCases.TreatmentsAsync(context, ct),
            slot => slot.Start > context.Now, ct);
    }

    /// <summary>Zweimal derselbe Name, einmal mit Mail und einmal mit Telefon: so legt die Rezeption jemanden versehentlich doppelt an.</summary>
    private static async Task DuplicateAsync(DemoCaseContext context, CancellationToken ct)
    {
        var first = await context.NewCustomerAsync("Dora", "Doppelt", "doppelt angelegt, Eintrag mit Mailadresse", ct);
        first.Email = "dora.doppelt@example.at";
        var second = await context.NewCustomerAsync("Dora", "Doppelt", "doppelt angelegt, Eintrag mit Telefonnummer", ct);
        second.Phone = "+43 664 5550102";
        await context.Db.SaveChangesAsync(ct);
    }

    private static async Task MinorAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Mia", "Minderjährig", "15 Jahre alt", ct);
        // Nicht am Geburtstag selbst, den zeigt schon ein anderer Gast.
        customer.BirthDate = context.Today.AddYears(-15).AddDays(-100);
        await context.Db.SaveChangesAsync(ct);
    }

    /// <summary>Ein Besuch, kassiert, danach anonymisiert; Notiz und Name sind dann weg, gefunden wird der Gast nur über den Termin.</summary>
    private static async Task AnonymizedAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Anton", "Anonymisiert", "wird anonymisiert", ct);
        var visit = await context.BookAsync(customer.Id, context.BackDays(-3, -4, -5, -6, -2, -1),
            await PlaceholderGuestCases.TreatmentsAsync(context, ct), slot => slot.End < context.Now, ct);
        await context.CheckoutAsync(customer.Id, [visit.Id], ct);
        if (await new CustomerAnonymizer(context.Db, context.Clock, new UnassignedSenderMailQuery(context.Db), new MailContentEraser(context.Db)).AnonymizeAsync(customer.Id, ct) is var outcome
            and not CustomerAnonymizer.Outcome.Done)
        {
            throw new InvalidOperationException(outcome.ToString());
        }
    }

    private static async Task FlagAsync(DemoCaseContext context, string firstName, string lastName, CustomerFlagKind kind, string? reason,
        CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync(firstName, lastName, "Gast mit Kennzeichen", ct);
        var manager = await context.Db.Users.AsNoTracking().Where(u => u.Email == DemoAccounts.Email(Manager)).Select(u => u.Id).FirstAsync(ct);
        Guid? employee = kind == CustomerFlagKind.NotWithMe
            ? await context.Db.Employees.AsNoTracking().Where(e => e.DisplayName == ExcludedTherapist).Select(e => e.Id).FirstAsync(ct)
            : null;
        context.Db.CustomerFlags.Add(new CustomerFlag
        {
            CustomerId = customer.Id,
            Kind = kind,
            EmployeeId = employee,
            Reason = reason,
            CreatedAt = context.Now,
            CreatedByUserId = manager,
        });
        await context.Db.SaveChangesAsync(ct);
    }

    private static async Task BillingRecipientAsync(DemoCaseContext context, CancellationToken ct)
    {
        var customer = await context.NewCustomerAsync("Rita", "Firmenrechnung", "Rechnungen gehen an eine Firma", ct);
        customer.BillingName = "Muster Consulting GmbH";
        customer.BillingAddress = "Mustergasse 1, 1010 Wien";
        customer.BillingVatId = "ATU00000000";
        await context.Db.SaveChangesAsync(ct);
    }
}
