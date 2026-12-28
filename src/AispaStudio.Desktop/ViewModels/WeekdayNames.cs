using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Die Wochentage aus dem Katalog, kurz („Mo“) und ausgeschrieben („Montag“).</summary>
internal static class WeekdayNames
{
    public static string Short(DayOfWeek day, ITranslator translator) => translator.Translate(day switch
    {
        DayOfWeek.Sunday => TextKeys.Keys.Common.Weekday.Sunday.Short,
        DayOfWeek.Monday => TextKeys.Keys.Common.Weekday.Monday.Short,
        DayOfWeek.Tuesday => TextKeys.Keys.Common.Weekday.Tuesday.Short,
        DayOfWeek.Wednesday => TextKeys.Keys.Common.Weekday.Wednesday.Short,
        DayOfWeek.Thursday => TextKeys.Keys.Common.Weekday.Thursday.Short,
        DayOfWeek.Friday => TextKeys.Keys.Common.Weekday.Friday.Short,
        _ => TextKeys.Keys.Common.Weekday.Saturday.Short,
    });

    public static string Long(DayOfWeek day, ITranslator translator) => translator.Translate(day switch
    {
        DayOfWeek.Sunday => TextKeys.Keys.Common.Weekday.Sunday.Name,
        DayOfWeek.Monday => TextKeys.Keys.Common.Weekday.Monday.Name,
        DayOfWeek.Tuesday => TextKeys.Keys.Common.Weekday.Tuesday.Name,
        DayOfWeek.Wednesday => TextKeys.Keys.Common.Weekday.Wednesday.Name,
        DayOfWeek.Thursday => TextKeys.Keys.Common.Weekday.Thursday.Name,
        DayOfWeek.Friday => TextKeys.Keys.Common.Weekday.Friday.Name,
        _ => TextKeys.Keys.Common.Weekday.Saturday.Name,
    });
}
