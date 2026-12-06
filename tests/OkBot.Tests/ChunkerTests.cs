using OkBot.Core.Chunking;

namespace OkBot.Tests;

public class ChunkerTests
{
    private static Bestemmelse Paragraf(params string[] stykker) =>
        new(null, "2", "4", "Lønsystemet",
            stykker.Select((tekst, i) => new Stykke((i + 1).ToString(), 7, tekst)).ToList());

    [Fact]
    public void Kort_paragraf_bliver_een_chunk_uden_stk()
    {
        var chunks = Chunker.Chunk([Paragraf("§ 4. Kort.", "Stk. 2. Også kort.")]);

        Chunk chunk = Assert.Single(chunks);
        Assert.Null(chunk.Stk);
        Assert.Equal("§ 4. Kort.\nStk. 2. Også kort.", chunk.Tekst);
        Assert.Equal("§ 4", chunk.Henvisning);
    }

    [Fact]
    public void Lang_paragraf_deles_paa_stykker_og_beholder_overskriften()
    {
        var chunks = Chunker.Chunk([Paragraf("§ 4. " + new string('a', 40), "Stk. 2. " + new string('b', 40))], maxChars: 50);

        Assert.Equal(2, chunks.Count);
        Assert.Equal(["1", "2"], chunks.Select(c => c.Stk));
        Assert.All(chunks, c => Assert.Equal("Lønsystemet", c.Overskrift));
        Assert.Equal("§ 4, stk. 2", chunks[1].Henvisning);
    }

    [Fact]
    public void Blokke_skaeres_uden_hensyn_til_bestemmelserne_og_kender_de_chunks_de_roerer()
    {
        // § 1 er 6 tegn, § 2 er 3 tegn; samlet "aaaaaa\nbbb" = 10 tegn, skåret i blokke på 4.
        Chunk Paragraf(string nr, string tekst) => new(null, "1", nr, null, int.Parse(nr), null, tekst);
        var blokke = Chunker.Blokke([Paragraf("1", "aaaaaa"), Paragraf("2", "bbb")], stoerrelse: 4);

        Assert.Equal(["aaaa", "aa\nb", "bb"], blokke.Select(b => b.Chunk.Tekst));
        Assert.Equal(["§ 1"], blokke[0].Henvisninger);
        Assert.Equal(["§ 1", "§ 2"], blokke[1].Henvisninger); // blokken skærer på tværs af to bestemmelser
        Assert.Equal(["§ 2"], blokke[2].Henvisninger);
        Assert.Equal([1, 1, 2], blokke.Select(b => b.Chunk.Side));
        Assert.All(blokke, b => Assert.Null(b.Chunk.Paragraf)); // en blok har ingen henvisning
    }

    [Fact]
    public void Lang_paragraf_uden_stykker_deles_ikke()
    {
        var chunks = Chunker.Chunk([Paragraf(new string('a', 100))], maxChars: 50);

        Assert.Null(Assert.Single(chunks).Stk);
    }
}
