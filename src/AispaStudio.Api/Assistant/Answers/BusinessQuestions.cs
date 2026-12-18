namespace AispaStudio.Api.Assistant.Answers;

/// <summary>
/// Die Betriebsfrage aus dem, was die KI geliefert hat: Thema, Name, Zeitraum, Verfeinerung und Tageszeit. Was sie offen lässt, bekommt den Standardwert des Themas
/// (heute, der laufende Monat bei Auswertungen, der nächste Termin oder Feiertag); im Text der Frage wird hier nichts gesucht.
/// </summary>
internal static class BusinessQuestions
{
    private const int ClosureDays = 60;

    public static BusinessQuestion? From(AssistantIntent intent, string question, DateOnly today)
    {
        if (intent.Task != AssistantTask.Business || intent.Topic is not { } topic)
        {
            return null;
        }

        var from = intent.From;
        var until = intent.Until ?? intent.From;
        var subject = intent.Subject;
        var detail = intent.Detail;
        switch (topic)
        {
            case BusinessTopic.Holiday or BusinessTopic.SchoolHolidays:
                detail ??= from is null ? "next" : until == from ? "date" : "range";
                from ??= today;
                break;
            case BusinessTopic.GuestNextVisit:
                detail ??= from is null ? "next" : null;
                from ??= today;
                until ??= from;
                break;
            case BusinessTopic.RoomFreeTimes:
                // Der Antwortgeber sucht den Raum im ganzen Satz; eine Sperre ohne Tag meint die nächsten zwei Monate.
                subject ??= question;
                detail ??= "free";
                from ??= today;
                until ??= detail == "closure" ? today.AddDays(ClosureDays) : from;
                break;
            case BusinessTopic.TopTreatments or BusinessTopic.TopGuests or BusinessTopic.TopTherapist or BusinessTopic.RevenueByTreatment
                or BusinessTopic.NoShows or BusinessTopic.Utilization:
                detail ??= topic == BusinessTopic.Utilization ? "both" : null;
                from ??= new DateOnly(today.Year, today.Month, 1);
                until ??= today;
                break;
            case BusinessTopic.OpeningHours or BusinessTopic.WhoWorks or BusinessTopic.PersonAvailable or BusinessTopic.PersonBreak or BusinessTopic.DayLoad
                or BusinessTopic.RemainingAppointments or BusinessTopic.AreaLoad or BusinessTopic.NextArrivals or BusinessTopic.NotCheckedIn
                or BusinessTopic.CancelledToday or BusinessTopic.DutyHolders or BusinessTopic.Birthdays or BusinessTopic.Promotions:
                from ??= today;
                until ??= from;
                break;
            case BusinessTopic.TreatmentInfo or BusinessTopic.WhoOffers or BusinessTopic.BusinessContacts or BusinessTopic.Directions
                or BusinessTopic.CancellationRule or BusinessTopic.RoomFree or BusinessTopic.StockLevel or BusinessTopic.StockLow or BusinessTopic.OpenOrders:
                // Den Namen der Behandlung, des Materials oder das Gesuchte findet der Antwortgeber auch im ganzen Satz.
                subject ??= question;
                break;
        }

        return new BusinessQuestion(topic, question, subject, from, until, detail, intent.Part);
    }
}
