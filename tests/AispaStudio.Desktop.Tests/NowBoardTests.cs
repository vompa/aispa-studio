using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Einteilung der Leiste „Jetzt“ (T-526).</summary>
public sealed class NowBoardTests
{
    private static AppointmentDto At(int hour, int minute, AppointmentStatus status, Guid? person = null, DateTimeOffset? started = null, int minutes = 50) =>
        TestData.Appointment(hour, TestData.Anna, status) with
        {
            EmployeeId = person ?? Guid.NewGuid(),
            Start = TestData.At(hour, minute),
            End = TestData.At(hour, minute).AddMinutes(minutes),
            BlockedFrom = TestData.At(hour, minute),
            BlockedUntil = TestData.At(hour, minute).AddMinutes(minutes),
            StartedAt = started,
        };

    private static NowBoard Build(DateTimeOffset now, params AppointmentDto[] appointments) =>
        NowBoard.Build(TestData.Day(appointments), [TestData.Room], [], now);

    [Fact]
    public void Gebuchte_sind_ueberfaellig_erst_nach_der_gemeldeten_Verspaetung_und_nur_bis_zum_Ende()
    {
        var missing = At(14, 0, AppointmentStatus.Booked);
        var announced = At(14, 0, AppointmentStatus.Booked) with { LateMinutes = 10 };
        var gone = At(12, 0, AppointmentStatus.Booked);
        var soon = At(14, 45, AppointmentStatus.Booked);
        var later = At(15, 0, AppointmentStatus.Booked);
        var done = At(14, 0, AppointmentStatus.Completed);

        var board = Build(TestData.At(14, 5), missing, announced, gone, soon, later, done);

        Assert.Equal([(missing.Id, NowDelay.NotArrived, 5)], board.Overdue.Select(o => (o.Appointment.Id, o.Delay, o.Minutes)));
        Assert.Equal([announced.Id, soon.Id], board.Soon.Select(c => c.Appointment.Id));
        Assert.Equal([later.Id], board.Later.Select(c => c.Appointment.Id));
        Assert.Empty(board.InTreatment);

        // Gemeldete Verspätung länger als der Termin: Der Gast bleibt sichtbar und wird danach überfällig.
        var veryLate = At(14, 0, AppointmentStatus.Booked, minutes: 25) with { LateMinutes = 30 };
        Assert.Equal([veryLate.Id], Build(TestData.At(14, 27), veryLate).Soon.Select(c => c.Appointment.Id));
        Assert.Equal([veryLate.Id], Build(TestData.At(14, 30), veryLate).Soon.Select(c => c.Appointment.Id));
        Assert.Equal([(veryLate.Id, NowDelay.NotArrived, 5)], Build(TestData.At(14, 35), veryLate).Overdue.Select(o => (o.Appointment.Id, o.Delay, o.Minutes)));

        // Das Ende schiebt sich immer um die gemeldete Verspätung, ohne Sprung zwischen „kürzer“ und „so lang wie der Termin“.
        var late = At(14, 0, AppointmentStatus.Booked, minutes: 30) with { LateMinutes = 29 };
        Assert.Equal([(late.Id, NowDelay.NotArrived, 6)], Build(TestData.At(14, 35), late).Overdue.Select(o => (o.Appointment.Id, o.Delay, o.Minutes)));

        // Genau zum Ende springt der überfällige Gast nicht zurück auf „Kommt“.
        var end = Build(TestData.At(14, 30), At(14, 0, AppointmentStatus.Booked, minutes: 30));
        Assert.Empty(end.Soon);
        Assert.Empty(end.Overdue);
    }

    /// <summary>A beginnt 13:00 (Angaben in Minuten ab 13:00): Die Person ist frei für B, der im Einwirken von A dran ist, und bleibt es nur, wenn sein Beginn im geplanten Fenster lag.</summary>
    [Theory]
    // Einwirkzeit 13:30 bis 14:15, Parallelgast 13:35: pünktlich, fünf Minuten früher und zehn später begonnen.
    [InlineData(30, 45, 100, null, 35, 70, 45, false)]
    [InlineData(30, 45, 100, null, 35, 70, 90, false)]
    [InlineData(30, 45, 100, -5, 35, 70, 45, false)]
    [InlineData(30, 45, 100, -5, 35, 70, 90, false)]
    [InlineData(30, 45, 100, 10, 35, 70, 45, false)]
    [InlineData(30, 45, 100, 10, 35, 70, 90, false)]
    // Nächster Gast 14:00 nach A (Hände 20, Einwirken 30).
    [InlineData(20, 30, 60, 0, 60, 50, 65, true)]
    [InlineData(20, 30, 60, 15, 60, 50, 62, false)]
    [InlineData(20, 30, 60, 15, 60, 50, 70, true)]
    [InlineData(20, 30, 60, 15, 60, 50, 85, true)]
    // Parallelgast 13:25.
    [InlineData(20, 30, 60, 0, 25, 25, 40, false)]
    [InlineData(20, 30, 60, 0, 25, 25, 52, false)]
    [InlineData(20, 30, 60, -5, 25, 25, 47, false)]
    [InlineData(20, 30, 60, 15, 25, 25, 30, true)]
    [InlineData(20, 30, 60, 15, 25, 25, 45, false)]
    [InlineData(20, 30, 60, 15, 25, 25, 67, false)]
    public void Einwirkzeit_haelt_den_spaeteren_Gast_nicht_zurueck(int handsOn, int processing, int minutes, int? startedAfter, int laterAt, int laterMinutes, int now, bool waits)
    {
        var nina = Guid.NewGuid();
        var soaking = At(13, 0, AppointmentStatus.CheckedIn, nina, startedAfter is { } after ? TestData.At(13).AddMinutes(after) : null, minutes)
            with
        { HandsOnMinutes = handsOn, ProcessingMinutes = processing };
        var later = At(13 + (laterAt / 60), laterAt % 60, AppointmentStatus.CheckedIn, nina, minutes: laterMinutes);

        var board = Build(TestData.At(13).AddMinutes(now), soaking, later);

        Assert.Equal(waits, board.Overdue.Any(o => o.Appointment.Id == later.Id && o.Delay == NowDelay.Waiting));
        // Sonst ist er in Behandlung oder, nach seinem Ende, über der Zeit.
        Assert.Equal(!waits, board.InTreatment.Any(x => x.Appointment.Id == later.Id) || board.Overdue.Any(o => o.Appointment.Id == later.Id && o.Delay == NowDelay.OverTime));
    }

    [Fact]
    public void Eingecheckt_wartet_ueber_den_Termin_solange_die_Person_noch_behandelt_ausser_in_der_Einwirkzeit()
    {
        var nina = Guid.NewGuid();
        var ivana = Guid.NewGuid();
        var running = At(13, 0, AppointmentStatus.CheckedIn, nina, started: TestData.At(13, 20), minutes: 60);
        var blocked = At(14, 0, AppointmentStatus.CheckedIn, nina);
        var soaking = At(13, 30, AppointmentStatus.CheckedIn, ivana, minutes: 90) with { HandsOnMinutes = 20, ProcessingMinutes = 30 };
        var parallel = At(14, 0, AppointmentStatus.CheckedIn, ivana);
        var early = At(14, 30, AppointmentStatus.CheckedIn);

        var board = Build(TestData.At(14, 5), running, blocked, soaking, parallel, early);

        Assert.Equal([(blocked.Id, NowDelay.Waiting, 5)], board.Overdue.Select(o => (o.Appointment.Id, o.Delay, o.Minutes)));
        Assert.Equal([(early.Id, 25)], board.Waiting.Select(w => (w.Appointment.Id, w.MinutesUntil)));
        Assert.Equal(NowRun.Processing, board.InTreatment.Single(t => t.Appointment.Id == soaking.Id).Run);
        Assert.Equal(NowRun.Planned, board.InTreatment.Single(t => t.Appointment.Id == parallel.Id).Run);
    }

    [Fact]
    public void In_Behandlung_wer_zuerst_frei_wird_oben_und_spaeter_Beginn_schiebt_das_Ende()
    {
        var late = At(13, 40, AppointmentStatus.CheckedIn, started: TestData.At(13, 48), minutes: 45);
        var early = At(14, 0, AppointmentStatus.CheckedIn, started: TestData.At(13, 55), minutes: 45);
        var planned = At(13, 15, AppointmentStatus.CheckedIn, minutes: 60);

        var board = Build(TestData.At(14, 5), late, early, planned);

        Assert.Equal(
            [(planned.Id, NowRun.Planned, TestData.At(14, 15), false, 10), (late.Id, NowRun.Running, TestData.At(14, 33), true, 28),
                (early.Id, NowRun.Running, TestData.At(14, 45), false, 40)],
            board.InTreatment.Select(t => (t.Appointment.Id, t.Run, t.Until, t.IsApproximate, t.MinutesLeft)));
    }

    [Fact]
    public void Ueber_der_Zeit_rechnet_gegen_das_erwartete_Ende()
    {
        var over = At(13, 0, AppointmentStatus.CheckedIn, started: TestData.At(13, 0), minutes: 60);
        var startedLate = At(13, 0, AppointmentStatus.CheckedIn, started: TestData.At(13, 10), minutes: 60);

        var board = Build(TestData.At(14, 5), over, startedLate);

        Assert.Equal([(over.Id, NowDelay.OverTime, 5)], board.Overdue.Select(o => (o.Appointment.Id, o.Delay, o.Minutes)));
        Assert.Equal([startedLate.Id], board.InTreatment.Select(t => t.Appointment.Id));
    }

    [Fact]
    public void Raeume_zeigen_belegt_frei_und_faellige_Raumpflege_zuerst()
    {
        var suite = TestData.Room with { Id = Guid.NewGuid(), Name = "Paarsuite", Places = 2 };
        var sauna = TestData.Room with { Id = Guid.NewGuid(), Name = "Sauna", Places = 12, IsArea = true };
        var dirty = TestData.Room with { Id = Guid.NewGuid(), Name = "Raum Jasmin" };
        var guest = At(14, 0, AppointmentStatus.CheckedIn) with { RoomId = suite.Id };
        var care = new RoomCareTaskDto(Guid.NewGuid(), [], dirty.Id, dirty.Name, "Raum Jasmin pflegen", TestData.At(13, 50), TestData.At(14, 0),
            Guid.NewGuid(), RoomCareState.Open, null, null);
        var day = TestData.Day(guest) with { RoomCare = new([care], []) };
        var visit = new AreaVisitDto(Guid.NewGuid(), TestData.LocationId, sauna.Id, Guid.NewGuid(), "Gast", 4, TestData.At(13), TestData.At(16), false, null);

        var board = NowBoard.Build(day, [suite, sauna, dirty], [visit], TestData.At(14, 5));

        Assert.Equal("Raum Jasmin", board.Rooms[0].Room.Name);
        Assert.True(board.Rooms[0].IsCareOverdue);
        var couple = board.Rooms.Single(r => r.Room.Id == suite.Id);
        Assert.Equal((1, TestData.At(14, 50), false), (couple.Occupied, couple.BusyUntil, couple.IsFree));

        var blocked = day with { Blocks = [new BlockDto(Guid.NewGuid(), ResourceKind.Room, suite.Id, TestData.At(14), TestData.At(15), "Reparatur")] };
        var closed = NowBoard.Build(blocked, [suite], [], TestData.At(14, 5)).Rooms[0];
        Assert.Equal((true, false), (closed.IsClosed, closed.IsFree));
        Assert.Equal(4, board.Rooms.Single(r => r.Room.Id == sauna.Id).Occupied);
    }
}
