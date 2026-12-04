using OkBot.Core.Chunking;

namespace OkBot.Tests;

/// <summary>Tester parseren på den rigtige PDF (CIR1H nr. 9641) med stikprøver, der er tjekket i hånden.</summary>
public class CirkulaereParserTests
{
    private static readonly IReadOnlyList<Chunk> Chunks =
        Chunker.Chunk(CirkulaereParser.Parse(PdfLineReader.Read(Path.Combine(AppContext.BaseDirectory, "data", "C20260964109.pdf"))));

    private static Chunk Find(string henvisning) => Assert.Single(Chunks, c => c.Henvisning == henvisning);

    [Fact]
    public void Overenskomstaftalen_har_alle_paragraffer()
    {
        string[] forventet = [.. Enumerable.Range(1, 27).Select(n => n.ToString()), "2 a", "2 b", "2 c", "2 d"];
        var fundet = Chunks.Where(c => c.Bilag is null).Select(c => c.Paragraf).Distinct();

        Assert.Equal(forventet.Order(), fundet.Order());
    }

    [Fact]
    public void Paragraf_faar_overskrift_kapitel_og_side()
    {
        Chunk chunk = Find("§ 7");

        Assert.Equal("Pension af basisløn", chunk.Overskrift);
        Assert.Equal("2", chunk.Kapitel);
        Assert.Equal(8, chunk.Side);
        Assert.StartsWith("§ 7. Der indbetales et pensionsbidrag af basislønnen på 16,0 pct.", chunk.Tekst);
    }

    [Fact]
    public void Lang_paragraf_deles_paa_stykker()
    {
        Assert.Equal("§ 13. Ansatte", Find("§ 13, stk. 1").Tekst[..13]);
        Assert.StartsWith("Stk. 2. Videre gælder", Find("§ 13, stk. 2").Tekst);
    }

    [Fact]
    public void Tillaeg_i_bilag_1_skilles_ad_i_kolonner()
    {
        Chunk chunk = Find("Bilag 1, Militærtillæg (P)");

        Assert.Equal("Kr. 19.800. Ydes til militært ansatte.\nReference: Aftale mellem FPT og HKKF om militærtillæggets dækningsgrad af 1. juli 2007.", chunk.Tekst);
    }

    [Fact]
    public void Tillaeg_der_fortsaetter_paa_naeste_side_er_een_chunk()
    {
        Chunk chunk = Find("Bilag 1, Kvalifikationstillæg til visse faglærte grupper (P)");

        Assert.Equal(16, chunk.Side);
        Assert.Contains("se bilag 5.", chunk.Tekst);
    }

    [Fact]
    public void Overskrift_paa_paragraflinjen_i_bilag_7()
        => Assert.Equal("Afvikling af civiluddannelse", Find("Bilag 7, § 5").Overskrift);

    [Fact]
    public void Sidehoveder_og_underskrifter_er_fjernet()
    {
        Assert.DoesNotContain(Chunks, c => c.Tekst.Contains("CIR1H nr 9641"));
        Assert.DoesNotContain(Chunks, c => c.Tekst.Contains("Ballerup, den"));
        Assert.DoesNotContain(Chunks, c => c.Tekst.Contains("Generelle bemærkninger"));
    }
}
