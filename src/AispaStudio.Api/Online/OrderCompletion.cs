using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Wolverine;
using Wolverine.RDBMS;
using Wolverine.Runtime;

namespace AispaStudio.Api.Online;

/// <summary>Schließt einen bezahlten Online-Auftrag ab: Stand und Nachrichten an die Queue werden gemeinsam gespeichert oder gar nicht.</summary>
internal interface IOrderCompletion
{
    /// <summary>
    /// <paramref name="close"/> ist ein bedingtes Schreiben auf dem <see cref="OnlineDbContext"/>; nur wenn es die Zeile trifft, gehen die Nachrichten aus
    /// <paramref name="publish"/> hinaus, und das Ergebnis ist <c>true</c>. <paramref name="saved"/> erkennt den eigenen Abschluss wieder, wenn nur die
    /// Bestätigung der Datenbank verloren ging.
    /// </summary>
    Task<bool> CompleteAsync(Func<Task<int>> close, Func<Task<bool>> saved, Func<IMessageBus, Task> publish, CancellationToken ct);
}

internal sealed class OrderCompletion(OnlineDbContext online, IWolverineRuntime runtime) : IOrderCompletion
{
    public Task<bool> CompleteAsync(Func<Task<int>> close, Func<Task<bool>> saved, Func<IMessageBus, Task> publish, CancellationToken ct)
    {
        MessageContext? committing = null;
        return online.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            if (committing is not null && await saved())
            {
                await committing.FlushOutgoingMessagesAsync();
                return true;
            }

            var context = new MessageContext(runtime);
            await using var transaction = await online.Database.BeginTransactionAsync(ct);
            await context.EnlistInOutboxAsync(new DatabaseEnvelopeTransaction((IMessageDatabase)runtime.Storage, transaction.GetDbTransaction()));
            if (await close() == 0)
            {
                return false;
            }

            await publish(context);
            committing = context;
            // Ohne Abbruchmarke: Ab hier entscheidet die Datenbank, ein Zeitlimit darf Speichern und Versand nicht trennen.
            await transaction.CommitAsync(CancellationToken.None);
            await context.FlushOutgoingMessagesAsync();
            return true;
        });
    }

    /// <summary>Zeitstempel des Abschlusses in ganzen Millisekunden: PostgreSQL speichert gröber als .NET, <c>saved</c> vergleicht den Wert.</summary>
    public static DateTimeOffset Stamp(TimeProvider time)
    {
        var now = time.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }
}
