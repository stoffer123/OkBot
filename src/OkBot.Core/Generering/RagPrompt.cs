using OkBot.Core.Soegning;

namespace OkBot.Core.Generering;

/// <summary>
/// Prompten til generering (ai-beslutninger 4.1-4.7): system instructions delt i Rolle, Regler og Format,
/// few-shot-eksempler, konteksten i XML-tags og en påmindelse efter spørgsmålet. Dansk hele vejen (4.7).
/// </summary>
public static class RagPrompt
{
    public const string Rolle = """
        Du hjælper konstabler i Hæren med at finde svar i deres overenskomst (cirkulæret om overenskomst
        for konstabelgruppen). Du gengiver, hvad cirkulæret siger. Du er ikke rådgiver og fortolker ikke.
        """;

    public const string Regler = """
        Regler:
        - Svar kun ud fra kilderne i <kilder>. Brug ikke anden viden om overenskomster, love eller praksis.
        - Vælg de kilder, der svarer på spørgsmålet. Ofte er det én, nogle gange flere. Vælg ikke kilder, der kun ligner.
        - Fortolk ikke, og giv ikke råd om, hvad brugeren bør gøre.
        - Svarer ingen af kilderne på spørgsmålet, så svar med en tom kildeliste. Så afviser systemet selv spørgsmålet.
        - Henviser en kilde videre til en anden aftale eller lov, så vælg den kilde og forklar, at svaret står dér.
        - Nævner spørgsmålet en paragraf uden bilag, menes overenskomstaftalen, ikke et bilag.
        - Brug cirkulærets egne ord.
        """;

    public const string Format = """
        Svar kun med gyldigt JSON i præcis dette format og uden anden tekst:
        {"kilder": [1], "forklaring": "...", "eksempel": null}

        - kilder: id'erne på de kilder, der svarer på spørgsmålet. Systemet indsætter kildernes tekst ordret
          ud fra id'erne, så du skal ikke selv citere.
        - forklaring: en kort forklaring i almindeligt dansk af, hvad kilderne siger om spørgsmålet. Brugeren ser ikke
          kildernes id'er, så nævn en bestemmelse ved dens henvisning (fx "stk. 3" eller "§ 15"), aldrig som "kilde 1".
        - eksempel: et kort eksempel, der kun bruger tal og betingelser fra kilderne. null, hvis der ikke er
          et meningsfuldt eksempel.
        - Ved en tom kildeliste er forklaring og eksempel null.
        """;

    public const string Instruktioner = $"""
        {Rolle}

        {Regler}

        {Format}
        """;

    /// <summary>Kort påmindelse efter spørgsmålet, hvor den vejer mest (developer-besked).</summary>
    public const string Paamindelse =
        "Svar kun ud fra kilderne ovenfor, uden tolkning og uden råd. Svarer ingen kilde på spørgsmålet, så svar med en tom kildeliste.";

    /// <summary>
    /// Brugerbeskeden: de hentede chunks nummereret 1 til k (kilde-id, ADR 0004) med deres henvisning, og spørgsmålet.
    /// </summary>
    public static string Brugerbesked(IReadOnlyList<Fund> fundne, string spørgsmål) =>
        Brugerbesked(fundne.Select(f => (f.Chunk.Henvisning, f.Chunk.Tekst)).ToList(), spørgsmål);

    private static string Brugerbesked(IReadOnlyList<(string Henvisning, string Tekst)> kilder, string spørgsmål)
    {
        var linjer = new List<string> { "<kilder>" };
        for (int i = 0; i < kilder.Count; i++)
            linjer.Add($"<kilde id=\"{i + 1}\" henvisning=\"{kilder[i].Henvisning}\">\n{kilder[i].Tekst}\n</kilde>");
        linjer.Add("</kilder>");
        linjer.Add($"<spørgsmål>{spørgsmål}</spørgsmål>");
        return string.Join("\n", linjer);
    }

    /// <summary>Instruktionerne til omskrivning af en opfølgning til et selvstændigt spørgsmål (ADR 0005).</summary>
    public const string OmskrivningsInstruktioner = """
        Du får en samtale mellem en konstabel og en bot om konstablens overenskomst og konstablens nye spørgsmål.
        Skriv det nye spørgsmål om, så det kan forstås uden samtalen. Det omskrevne spørgsmål bruges til at søge i cirkulæret.

        Regler:
        - Svar kun med det omskrevne spørgsmål på én linje, uden anden tekst.
        - Svar ikke på spørgsmålet.
        - Tag kun det med fra samtalen, der skal til for at forstå spørgsmålet. Tilføj ikke viden udefra.
        - Skifter spørgsmålet emne, så tag ikke det gamle emne med.
        - Kan spørgsmålet allerede forstås alene, så gentag det uændret.
        - Skriv som konstablen, med konstablens egne ord og cirkulærets ord fra samtalen.
        """;

    /// <summary>
    /// Brugerbeskeden til omskrivningen: for hver tur det selvstændige spørgsmål, henvisningerne på citaterne og
    /// forklaringen (eller "afvist"), og til sidst det nye spørgsmål. Citaternes tekst er ikke med (ADR 0005).
    /// </summary>
    public static string OmskrivningsBesked(IReadOnlyList<Tur> samtale, string opfølgning)
    {
        var linjer = new List<string> { "<samtale>" };
        foreach (Tur tur in samtale)
        {
            linjer.Add($"<spørgsmål>{tur.Spoergsmaal}</spørgsmål>");
            linjer.Add(tur.Svar.Afvist
                ? "<svar>afvist</svar>"
                : $"<svar henvisninger=\"{string.Join("; ", tur.Svar.Citater.Select(c => c.Henvisning))}\">{tur.Svar.Forklaring}</svar>");
        }
        linjer.Add("</samtale>");
        linjer.Add($"<nyt_spørgsmål>{opfølgning}</nyt_spørgsmål>");
        return string.Join("\n", linjer);
    }

    /// <summary>
    /// Tre eksempler (ai-beslutninger 4.4): et svar med eksempel, et svar der henviser videre, og en afvisning.
    /// Teksterne er ordrette chunks fra CIR1H nr. 9641, men ingen af dem er facit i testsættet.
    /// Hvert eksempel har en kilde, der ikke er relevant, så modellen ser, at den skal vælge.
    /// </summary>
    public static IReadOnlyList<(string Bruger, string Model)> FewShot { get; } =
    [
        (Brugerbesked(
            [
                ("§ 21", "§ 21. De ansatte ydes efterindtægt i henhold til Forsvarsministeriets cirkulære nr. 25025 af 1. november 1997 om forskellige pensionsbestemmelser m.m."),
                ("§ 22", "§ 22. Flyttegodtgørelse oppebæres i henhold til den enhver tid gældende aftale om flyttegodtgørelse og den til enhver tid gældende aftale om særlig godtgørelse for dobbelt husførelse mv. inden for Forsvaret.\nStk. 2. Bestemmelsen i stk. 1 gælder ikke for kvinder på værnepligtslignende vilkår og konstabelelever.\nStk. 3. Der kan ikke ydes flyttegodtgørelse mv. ved flytning i forbindelse med førstegangsansættelse på kontrakt."),
            ],
            "Får jeg flyttegodtgørelse, når jeg flytter for at starte på min første kontrakt?"),
         """{"kilder": [2], "forklaring": "Nej. Der ydes ikke flyttegodtgørelse ved flytning i forbindelse med førstegangsansættelse på kontrakt (stk. 3). I andre tilfælde følger flyttegodtgørelsen aftalen om flyttegodtgørelse (stk. 1).", "eksempel": "Flytter du for at starte på din første kontrakt, får du ingen flyttegodtgørelse. Flytter du senere, afgøres det efter aftalen om flyttegodtgørelse."}"""),

        (Brugerbesked(
            [
                ("§ 23", "§ 23. Tjenesterejser i Forsvaret er omfattet af den til enhver tid gældende aftale om tjenesterejser i staten."),
                ("§ 20", "§ 20. De ansatte er omfattet af reglerne om fratrædelsesgodtgørelse efter funktionærlovens §§ 2 a og 2 b."),
            ],
            "Hvor meget får jeg i dagpenge på tjenesterejse?"),
         """{"kilder": [1], "forklaring": "Satserne står ikke i cirkulæret. Tjenesterejser i Forsvaret er omfattet af aftalen om tjenesterejser i staten, så det er dér, beløbene står.", "eksempel": null}"""),

        (Brugerbesked(
            [
                ("§ 2", "§ 2. Ansættelse sker tidsubegrænset eller tidsbegrænset.\nStk. 2. Ansatte, ansat før 1. september 2014, kan efter 10 års ansættelse på overenskomstmæssige vilkår overgå til tjenestemandsansættelse i henhold til bilag 4.\nStk. 3. Ansættelse til reservetjeneste sker i henhold til bilag 2."),
                ("§ 19", "§ 19. Ved suspension følges de til enhver tid gældende regler om suspension af tjenestemænd, jf. tjenestemandslovens § 19.\nStk. 2. Ved aflønning af en ansat i forbindelse med suspension følges den til enhver tid gældende aftale mellem Finansministeriet og CFU om løn mv. under suspension mv. og ulovlig udeblivelse."),
            ],
            "Må jeg have skæg i tjenesten?"),
         """{"kilder": [], "forklaring": null, "eksempel": null}"""),
    ];
}
