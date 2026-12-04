using System.Text;
using System.Text.RegularExpressions;

namespace OkBot.Core.Chunking;

/// <summary>
/// Læser linjerne fra cirkulærets PDF og finder bestemmelserne: paragraffer og stykker i
/// overenskomstaftalen og bilag 2-8, og tillæggene i tabellen i Bilag 1.
///
/// Parseren bruger layoutet, ikke kun teksten:
/// - Et nyt afsnit kendes på et større lodret mellemrum til linjen før (se <see cref="BlockGap"/>).
///   Kun en linje, der starter et afsnit, kan være "§ 3." eller "Stk. 2." Så tager vi ikke fejl
///   af en henvisning som "jf. § 3", der tilfældigvis står først på en linje.
/// - Titler (kapitler, bilag) er centreret, så de står længere inde end brødteksten.
/// - Tabellen i Bilag 1 deles i kolonner efter ordenes x-position.
/// </summary>
public static partial class CirkulaereParser
{
    // Mellemrum (i punkter) mellem to linjer i samme afsnit er ca. 14, mellem afsnit ca. 23-32.
    private const double BlockGap = 20;
    // Brødteksten starter ved x ≈ 43. Centrerede titler og fodnotetegn starter længere inde.
    private const double TitleMinX = 100;
    // Kolonnerne i Bilag 1: Navn | Beskrivelse (x ≈ 188) | Reference (x ≈ 519).
    private const double BeskrivelseX = 180;
    private const double ReferenceX = 515;
    // I tabellen er der ca. 12 mellem linjer i samme række og ca. 17 mellem rækker.
    private const double TableRowGap = 15;

    [GeneratedRegex(@"^CIR1H nr \d+ af \d{2}/\d{2}/\d{4}")]
    private static partial Regex SidefodRegex();

    [GeneratedRegex(@"^Bilag (\d+)$")]
    private static partial Regex BilagStartRegex();

    [GeneratedRegex(@"^Bilag (\d+)\.\s+(.+)$")]
    private static partial Regex BilagListeRegex();

    [GeneratedRegex(@"^Kapitel (\d+)$")]
    private static partial Regex KapitelRegex();

    // "§ 4.", "§ 2 a.", "§ 8." (tom), "§ 1. Optjening af civiluddannelse"
    [GeneratedRegex(@"^§\s*(\d+(?: [a-z])?)\.(?:\s+(.*))?$")]
    private static partial Regex ParagrafRegex();

    // "Stk. 2.", "Stk.5.", "Stk. 6" (uden punktum)
    [GeneratedRegex(@"^Stk\.\s*(\d+)\.?(?:\s|$)")]
    private static partial Regex StkRegex();

    // Starten på underskrifterne: "Ballerup, den / 2026", "København, den 15. juni 2002"
    [GeneratedRegex(@"^\p{Lu}\p{L}+, den\b")]
    private static partial Regex UnderskriftRegex();

    public static IReadOnlyList<Bestemmelse> Parse(IReadOnlyList<PdfLine> alleLinjer)
    {
        // 1) Fjern sidefødder og find bilagenes titler i listen forrest.
        List<PdfLine> linjer = alleLinjer.Where(l => !SidefodRegex().IsMatch(l.Text)).ToList();
        Dictionary<string, string> bilagTitler = LæsBilagsliste(linjer);

        var builder = new Builder();
        bool iTekst = false;          // false før Kapitel 1 og efter underskrifter
        bool iBilagTitel = false;     // linjerne lige efter "Bilag N"
        bool tabelStartet = false;    // Bilag 1: efter kolonneoverskrifterne
        PdfLine? forrige = null;

        for (int i = 0; i < linjer.Count; i++)
        {
            PdfLine linje = linjer[i];
            string tekst = linje.Text;
            bool nytAfsnit = ErNytAfsnit(forrige, linje);
            double afstand = forrige is null || forrige.Side != linje.Side ? double.MaxValue : forrige.Y - linje.Y;
            forrige = linje;

            // --- Sektioner: bilag, forord, underskrifter ---
            Match bilagStart = BilagStartRegex().Match(tekst);
            if (bilagStart.Success && linje.X > 400)
            {
                builder.Flush();
                string nr = bilagStart.Groups[1].Value;
                builder.Bilag = nr;
                builder.Kapitel = null;
                builder.BilagTitel = bilagTitler.GetValueOrDefault(nr);
                iTekst = true;
                iBilagTitel = true;
                tabelStartet = false;
                continue;
            }

            if (!iTekst)
            {
                // Alt før "Kapitel 1" er generelle bemærkninger, ikrafttræden og bilagslisten.
                if (KapitelRegex().IsMatch(tekst)) iTekst = true;
                else continue;
            }

            if (iBilagTitel)
            {
                // Titlen står lige under "Bilag N": første linje, centrerede linjer og tætte linjer.
                bool førsteLinje = BilagStartRegex().IsMatch(linjer[i - 1].Text);
                if (førsteLinje || linje.X > TitleMinX || afstand < 18) continue;
                iBilagTitel = false;
            }

            if (UnderskriftRegex().IsMatch(tekst))
            {
                builder.Flush();
                iTekst = false;
                continue;
            }

            Match kapitel = KapitelRegex().Match(tekst);
            if (kapitel.Success)
            {
                builder.Flush();
                builder.Kapitel = kapitel.Groups[1].Value;
                continue;
            }

            // --- Bilag 1: tabellen med centrale tillæg ---
            if (builder.Bilag == "1")
            {
                if (tekst.StartsWith("Navn Beskrivelse"))
                {
                    builder.Flush();
                    tabelStartet = true;
                    continue;
                }
                if (tabelStartet)
                {
                    builder.TilføjTabellinje(linje, nyRække: afstand > TableRowGap && HarNavn(linje));
                    continue;
                }
            }

            // Centrerede titler (kapiteltitler) og løse fodnotetegn springes over.
            if (linje.X > TitleMinX) continue;

            // --- Paragraf ---
            Match paragraf = ParagrafRegex().Match(tekst);
            if (nytAfsnit && paragraf.Success)
            {
                // Bilag 7 har overskriften på paragraflinjen: "§ 1. Optjening af civiluddannelse".
                // Den kendes på, at ordene efter "§ 1." står med fed skrift.
                string nummer = paragraf.Groups[1].Value;
                int prefixOrd = nummer.Contains(' ') ? 3 : 2;   // "§ 2 a." er tre ord, "§ 4." er to
                var resten = linje.Words.Skip(prefixOrd).ToList();
                string? overskrift = builder.VentendeOverskrift;
                if (overskrift is null && resten.Count > 0 && resten.All(w => w.Fed))
                    overskrift = string.Join(' ', resten.Select(w => w.Text));

                builder.StartParagraf(nummer, overskrift, linje);
                continue;
            }

            // --- Overskrift: en linje med fed skrift. Den bruges af den næste paragraf. ---
            // Bilag 6 har en underoverskrift i almindelig skrift lige under den fede, før paragraffen.
            bool næsteErParagraf = i + 1 < linjer.Count && ParagrafRegex().IsMatch(linjer[i + 1].Text);
            bool underoverskrift = builder.VentendeOverskrift is not null && næsteErParagraf;
            if (nytAfsnit && (linje.ErFed || underoverskrift) && !StkRegex().IsMatch(tekst))
            {
                builder.VentendeOverskrift = builder.VentendeOverskrift is null
                    ? tekst
                    : $"{builder.VentendeOverskrift} – {tekst}";
                continue;
            }

            // --- Stykke ---
            Match stk = StkRegex().Match(tekst);
            if (nytAfsnit && stk.Success && builder.HarParagraf)
            {
                builder.StartStykke(stk.Groups[1].Value, linje);
                continue;
            }

            // --- Almindelig tekstlinje ---
            builder.TilføjTekst(linje, nytAfsnit);
        }

        builder.Flush();
        return builder.Resultat;
    }

    /// <summary>
    /// En linje starter et nyt afsnit, hvis der er et stort mellemrum til linjen før,
    /// eller hvis den står øverst på en ny side og ikke fortsætter en sætning (lille bogstav).
    /// </summary>
    private static bool ErNytAfsnit(PdfLine? forrige, PdfLine linje)
    {
        if (forrige is null) return true;
        if (forrige.Side != linje.Side) return !char.IsLower(linje.Text[0]);
        return forrige.Y - linje.Y > BlockGap;
    }

    private static bool HarNavn(PdfLine linje) => linje.Words.Any(w => w.X < BeskrivelseX);

    /// <summary>Listen "Bilag 1. Centrale tillæg" osv. forrest i overenskomstaftalen.</summary>
    private static Dictionary<string, string> LæsBilagsliste(List<PdfLine> linjer)
    {
        var titler = new Dictionary<string, string>();
        int start = linjer.FindIndex(l => l.Text.Contains("følgende bilag:"));
        if (start < 0) return titler;

        string? nr = null;
        for (int i = start + 1; i < linjer.Count && !KapitelRegex().IsMatch(linjer[i].Text); i++)
        {
            Match m = BilagListeRegex().Match(linjer[i].Text);
            if (m.Success)
            {
                nr = m.Groups[1].Value;
                titler[nr] = m.Groups[2].Value;
            }
            else if (nr is not null)
            {
                titler[nr] = TekstSamler.Saml(titler[nr], linjer[i].Text);
            }
        }
        return titler;
    }

    /// <summary>Samler linjer til bestemmelser, mens parseren går gennem dokumentet.</summary>
    private sealed class Builder
    {
        public List<Bestemmelse> Resultat { get; } = [];

        public string? Bilag { get; set; }
        public string? BilagTitel { get; set; }
        public string? Kapitel { get; set; }
        public string? VentendeOverskrift { get; set; }

        private string? _paragraf;
        private string? _overskrift;
        private readonly List<Stykke> _stykker = [];
        private string _stykkeNr = "1";
        private int _stykkeSide;
        private StringBuilder? _tekst;
        private bool _efterOverskrift;   // paragraflinjen bestod kun af "§ N." og en overskrift

        // Bilag 1
        private readonly StringBuilder _navn = new();
        private readonly StringBuilder _beskrivelse = new();
        private readonly StringBuilder _reference = new();

        public bool HarParagraf => _paragraf is not null;

        public void StartParagraf(string nummer, string? overskrift, PdfLine linje)
        {
            Flush();
            _paragraf = nummer;
            _overskrift = overskrift;
            VentendeOverskrift = null;
            BeginStykke("1", linje);
            _efterOverskrift = linje.Words[^1].Fed;
        }

        public void StartStykke(string nummer, PdfLine linje)
        {
            AfslutStykke();
            BeginStykke(nummer, linje);
        }

        public void TilføjTekst(PdfLine linje, bool nytAfsnit)
        {
            if (VentendeOverskrift is not null)
            {
                // Det lignede en overskrift, men der kom ingen paragraf. Så er det tekst.
                string ventende = VentendeOverskrift;
                VentendeOverskrift = null;
                TilføjTekstLinje(ventende, linje.Side, nytAfsnit: true);
            }
            TilføjTekstLinje(linje.Text, linje.Side, nytAfsnit);
        }

        public void TilføjTabellinje(PdfLine linje, bool nyRække)
        {
            if (nyRække) Flush();

            Tilføj(_navn, linje.Words.Where(w => w.X < BeskrivelseX));
            Tilføj(_beskrivelse, linje.Words.Where(w => w.X >= BeskrivelseX && w.X < ReferenceX));
            Tilføj(_reference, linje.Words.Where(w => w.X >= ReferenceX));
            if (_stykkeSide == 0) _stykkeSide = linje.Side;

            static void Tilføj(StringBuilder sb, IEnumerable<PdfWord> ord)
            {
                string tekst = string.Join(' ', ord.Select(w => w.Text));
                if (tekst.Length == 0) return;
                string samlet = TekstSamler.Saml(sb.ToString(), tekst);
                sb.Clear().Append(samlet);
            }
        }

        public void Flush()
        {
            if (_navn.Length > 0 || _beskrivelse.Length > 0)
            {
                // Ét tillæg fra Bilag 1: navnet er overskrift, beskrivelse og reference er teksten.
                string tekst = _beskrivelse.ToString();
                if (_reference.Length > 0) tekst += $"\nReference: {_reference}";
                Resultat.Add(new Bestemmelse(Bilag, null, null, _navn.ToString(),
                    [new Stykke("1", _stykkeSide, tekst)]));
                _navn.Clear();
                _beskrivelse.Clear();
                _reference.Clear();
                _stykkeSide = 0;
                return;
            }

            AfslutStykke();
            if (_stykker.Count > 0)
            {
                // Uden paragraf er det et bilags indledning; så er bilagets titel overskriften.
                string? overskrift = _paragraf is null ? BilagTitel : _overskrift;
                Resultat.Add(new Bestemmelse(Bilag, Kapitel, _paragraf, overskrift, _stykker.ToList()));
            }
            _stykker.Clear();
            _paragraf = null;
            _overskrift = null;
        }

        private void BeginStykke(string nummer, PdfLine linje)
        {
            _stykkeNr = nummer;
            _stykkeSide = linje.Side;
            _tekst = new StringBuilder(linje.Text);
        }

        private void TilføjTekstLinje(string tekst, int side, bool nytAfsnit)
        {
            if (_tekst is null)
            {
                // Tekst uden paragraf foran, fx indledningen i et bilag.
                _stykkeNr = "1";
                _stykkeSide = side;
                _tekst = new StringBuilder(tekst);
                return;
            }
            // Nyt afsnit giver linjeskift, men ikke midt i en sætning ("Elektromekaniker," + nyt afsnit).
            // Efter en overskrift på paragraflinjen ("§ 2. Generel civiluddannelse") er der altid linjeskift.
            char sidste = _tekst[^1];
            bool midtISætning = char.IsLetter(sidste) || sidste is ',' or '-';
            bool linjeskift = nytAfsnit && (!midtISætning || _efterOverskrift);
            _efterOverskrift = false;
            string samlet = linjeskift ? $"{_tekst}\n{tekst}" : TekstSamler.Saml(_tekst.ToString(), tekst);
            _tekst.Clear().Append(samlet);
        }

        private void AfslutStykke()
        {
            if (_tekst is null) return;
            _stykker.Add(new Stykke(_stykkeNr, _stykkeSide, _tekst.ToString()));
            _tekst = null;
        }
    }
}
