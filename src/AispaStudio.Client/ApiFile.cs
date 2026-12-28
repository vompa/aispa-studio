namespace AispaStudio.Client;

/// <summary>
/// Eine Datei vom Server (Export): die Bytes und der Dateiname aus <c>Content-Disposition</c>, wenn er mitkam.
/// <c>ExportReceipt</c> ist der Beleg eines Exports, der erst nach dem Speichern im Protokoll stehen soll (<see cref="IAispaApi.ConfirmExportAsync"/>).
/// </summary>
public sealed record ApiFile(byte[] Content, string? FileName, string? ExportReceipt = null);
