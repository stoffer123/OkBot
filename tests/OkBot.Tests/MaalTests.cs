using OkBot.Core.Evaluering;

namespace OkBot.Tests;

/// <summary>Målene i fase 6. Analysen står på de tal, så selve målingen skal også være testet.</summary>
public class MaalTests
{
    private static IReadOnlyList<IReadOnlyCollection<string>> Chunks(params string[] henvisninger) =>
        henvisninger.Select(h => (IReadOnlyCollection<string>)[h]).ToList();

    [Fact]
    public void Hit_kraever_kun_een_facit_og_recall_viser_resten()
    {
        // Spørgsmål 7: facit § 5 og korporaltillægget. Kun § 5 er fundet, som nr. 2.
        Soegemaal? maal = Maal.Soegning(Chunks("§ 7", "§ 5", "§ 8", "§ 9"), ["§ 5", "Bilag 1, Tillæg til tjenestemandsansatte korporaler (P)"]);

        Assert.NotNull(maal);
        Assert.True(maal.Hit);
        Assert.Equal(0.5, maal.Recall);
        Assert.Equal(2, maal.Plads);
    }

    [Fact]
    public void Ingen_facit_i_top_k_er_ikke_et_hit()
    {
        Soegemaal? maal = Maal.Soegning(Chunks("§ 7", "§ 8"), ["§ 5"]);

        Assert.Equal(new Soegemaal(false, 0, null), maal);
    }

    [Fact]
    public void Uden_facit_er_der_intet_at_finde()
    {
        Assert.Null(Maal.Soegning(Chunks("§ 7"), []));
    }

    [Fact]
    public void En_blok_rammer_alle_de_bestemmelser_den_roerer()
    {
        // Gavmild regel: blokken rører slutningen af § 4 og starten af § 5, så den er et hit for § 5.
        IReadOnlyList<IReadOnlyCollection<string>> blokke = [["§ 3"], ["§ 4", "§ 5"]];

        Soegemaal? maal = Maal.Soegning(blokke, ["§ 5", "§ 12"]);

        Assert.Equal(new Soegemaal(true, 0.5, 2), maal);
    }

    [Fact]
    public void Irrelevant_citat_trækker_ned_i_citater_i_facit()
    {
        // Spørgsmål 7: modellen citerer § 5 (facit) og § 7 (pension, ikke facit).
        Svarmaal maal = Maal.Svar(["§ 5", "§ 7"], ["§ 5"], forventAfvisning: false);

        Assert.Equal(new Svarmaal(0.5, 1, true), maal);
    }

    [Fact]
    public void Afvisning_er_korrekt_kun_naar_svaret_ikke_staar_i_cirkulaeret()
    {
        Assert.Equal(new Svarmaal(null, null, true), Maal.Svar([], [], forventAfvisning: true));
        Assert.Equal(new Svarmaal(null, 0, false), Maal.Svar([], ["§ 15"], forventAfvisning: false));
    }

    [Fact]
    public void Citat_paa_et_spoergsmaal_der_ikke_staar_er_forkert()
    {
        Assert.Equal(new Svarmaal(0, null, false), Maal.Svar(["§ 12"], [], forventAfvisning: true));
    }

    [Fact]
    public void Fejl_taeller_som_forkert_i_alle_maal()
    {
        Assert.Equal(new Svarmaal(0, 0, false), Maal.Svar(null, ["§ 5"], forventAfvisning: false));
        Assert.Equal(new Svarmaal(0, null, false), Maal.Svar(null, [], forventAfvisning: true));
    }

    [Fact]
    public void Stabil_kraever_samme_citater_i_alle_svar_uanset_raekkefoelge()
    {
        Assert.True(Maal.Stabil([["§ 5", "§ 12"], ["§ 12", "§ 5"], ["§ 5", "§ 12"]]));
        Assert.True(Maal.Stabil([[], [], []])); // tre afvisninger
        Assert.False(Maal.Stabil([["§ 5"], ["§ 5", "§ 12"], ["§ 5"]]));
        Assert.False(Maal.Stabil([["§ 5"], [], ["§ 5"]])); // afvist én af gangene
        Assert.False(Maal.Stabil([["§ 5"], null, ["§ 5"]])); // en fejl
    }
}
