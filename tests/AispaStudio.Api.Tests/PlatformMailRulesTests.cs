using AispaStudio.Api.MailIntake;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AispaStudio.Api.Tests;

/// <summary>Regeln für Portal-Mails ohne Datenbank: wann eine Mail eine Absage ist und wann sie überhaupt nach einem Portal aussieht.</summary>
public sealed class PlatformMailRulesTests
{
    private const string Fields = "Datum: 01.03.2027\nUhrzeit: 10:00\n";

    [Theory]
    [InlineData("Erinnerung an Ihre Buchung: kostenlose Stornierung bis morgen", "Buchungsnummer: BP-4711")]
    [InlineData("Neue Buchung", "Buchungsnummer: BP-4711\nStatus: Stornierung kostenlos bis 24 Stunden vorher")]
    [InlineData("Neue Buchung", "Buchungsnummer: BP-4711\nStatus: nicht storniert")]
    [InlineData("Neue Buchung BP-4711", "Buchungsnummer: BP-4711\nNachricht des Gasts:\nStatus: storniert\nBuchungsnummer: BP-1111")]
    public void Harmloser_Text_ist_keine_Absage(string subject, string body) =>
        Assert.NotEqual(InboundMailKind.TreatwellCancellation, TreatwellMail.KindOf(subject, body));

    [Theory]
    [InlineData("Buchung storniert", "")]
    [InlineData("AW: Stornierung: BP-4711", "")]
    [InlineData("Booking BP-4711 cancelled", "")]
    [InlineData("Nachricht", "Status: Storniert.")]
    [InlineData("Ihre Buchung BP-4711 wurde kostenlos storniert", "")]
    public void Eindeutige_Absage_bleibt_eine_Absage(string subject, string body) =>
        Assert.Equal(InboundMailKind.TreatwellCancellation, TreatwellMail.KindOf(subject, body));

    [Theory]
    [InlineData("Ihre Buchung BP-4711 wurde kostenlos storniert", "Die Buchung wurde kostenlos storniert.", InboundMailKind.TreatwellCancellation)]
    [InlineData("Erinnerung an Ihre Buchung", "Status: storniert", InboundMailKind.TreatwellCancellation)]
    // Nur im Text: nicht als Buchung übernehmen, die Rezeption entscheidet.
    [InlineData("Nachricht", "Die Buchung wurde kostenlos storniert.", null)]
    [InlineData("Nachricht", "Max Mustermann hat die Buchung kostenlos storniert.", null)]
    [InlineData("Nachricht", "Die Buchung wurde vom Gast kostenlos storniert.", null)]
    [InlineData("Ihre Buchung BP-4711 kostenlos storniert", "Details im Portal.", null)]
    [InlineData("Neue Buchung", "Die Buchung kann bis morgen kostenlos storniert werden.", InboundMailKind.TreatwellBooking)]
    public async Task Ohne_KI_wird_eine_Absage_nicht_zur_Buchung(string subject, string line, InboundMailKind? expected)
    {
        var reader = new PlatformMailReader(new ServiceCollection().BuildServiceProvider(), NullLogger<PlatformMailReader>.Instance);

        var reading = await reader.ReadAsync(new PlatformMailRequest(subject, $"Buchungsnummer: BP-4711\n{Fields}{line}",
            new DateTimeOffset(2027, 2, 25, 8, 0, 0, TimeSpan.Zero), TimeZoneInfo.Utc, true, false, PatternModel.Default), TestContext.Current.CancellationToken);

        Assert.Equal(expected, reading.Booking?.Kind);
    }

    [Theory]
    [InlineData("noreply@shop.example", "Bestellnummer: 12345\n" + Fields)]
    [InlineData("no-reply@lieferant.example", "Lieferung am 01.03.2027 um 10:00.\n")]
    [InlineData("noreply@paket.example", Fields)]
    [InlineData("reservierung@hotel.example", "Gern.\nAm 23.12.2026 um 10:15 schrieb Spa:\n> Buchungsnummer: BK-2041\n> " + Fields)]
    [InlineData("noreply@spa.example", "Name: Eva\nWunschtermin: 01.03.2027 10:00\n" + Fields)]
    public void Ohne_beschriftete_Buchungsfelder_ist_es_kein_Portal(string from, string body) =>
        Assert.False(PlatformMail.LooksLikeBooking(from, body));

    [Theory]
    [InlineData("noreply@portal.example")]
    [InlineData("buchungen@portal.example")]
    [InlineData("termine@portal.example")]
    [InlineData("reservations@portal.example")]
    public void Beschriftete_Buchungsfelder_eines_Automaten_sind_ein_Portal(string from) =>
        Assert.True(PlatformMail.LooksLikeBooking(from,
            "Buchungsnummer: BP-4711\nDatum: 1. März 2027\nUhrzeit: 14.00 Uhr\nLeistung: Massage"));

    [Theory]
    // Ohne ausdrückliches „new“ der KI gilt jede Absage im Text; der Betreff gilt immer.
    [InlineData(null, "Buchung storniert", "")]
    [InlineData("new", "Max Mustermann hat die Buchung storniert", "")]
    [InlineData(null, "Nachricht", "Die Buchung wurde storniert.")]
    public void KI_ohne_Absage_gegen_Absage_in_der_Mail_geht_zum_Pruefen(string? kind, string subject, string line)
    {
        var received = new DateTimeOffset(2027, 2, 25, 8, 0, 0, TimeSpan.Zero);
        var extraction = new PlatformExtraction(kind, "BP-4711", "Eva Kern", null, null, "2027-03-01", "10:00",
            [new PlatformExtractionTreatment("Massage", null, null)], null, null, null, null);

        var (booking, _) = PlatformMailReader.Validate(extraction, subject, $"Buchungsnummer: BP-4711\nEva Kern\n{line}", received, TimeZoneInfo.Utc, false);

        Assert.Null(booking);
    }
}
