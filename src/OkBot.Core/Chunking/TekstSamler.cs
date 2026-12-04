namespace OkBot.Core.Chunking;

/// <summary>Sætter linjer sammen til løbende tekst og fjerner orddeling over linjeskift.</summary>
public static class TekstSamler
{
    // "Konstabel- og Korporalforening": her er bindestregen en del af teksten, ikke en orddeling.
    private static readonly HashSet<string> Bindeord = ["og", "eller"];

    /// <summary>
    /// Sætter <paramref name="næste"/> efter <paramref name="tekst"/> med et mellemrum, eller uden,
    /// hvis tekst slutter med en orddeling ("ansættel-" + "sen" bliver til "ansættelsen").
    /// </summary>
    public static string Saml(string tekst, string næste)
    {
        if (tekst.Length == 0) return næste;
        if (næste.Length == 0) return tekst;

        string førsteOrd = næste.Split(' ', 2)[0];
        bool orddeling = tekst.Length > 1
            && tekst[^1] == '-'
            && char.IsLetter(tekst[^2])
            && char.IsLower(næste[0])
            && !Bindeord.Contains(førsteOrd);

        return orddeling ? tekst[..^1] + næste : tekst + " " + næste;
    }
}
