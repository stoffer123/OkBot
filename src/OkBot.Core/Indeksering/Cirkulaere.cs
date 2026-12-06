namespace OkBot.Core.Indeksering;

/// <summary>Én version af cirkulæret, som den gemmes i tabellen <c>documents</c>.</summary>
/// <param name="Titel">Cirkulærets titel, fx "CIR1H nr. 9641".</param>
/// <param name="SourceUrl">Link til cirkulæret på Retsinformation. Identificerer versionen ved genindeksering.</param>
/// <param name="GyldigFra">Datoen, cirkulæret gælder fra.</param>
public sealed record Cirkulaere(string Titel, string SourceUrl, DateOnly GyldigFra);
