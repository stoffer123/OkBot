using OkBot.Core.Chunking;

namespace OkBot.Tests;

public class TekstSamlerTests
{
    [Fact]
    public void Linjer_saettes_sammen_med_mellemrum()
        => Assert.Equal("Der ydes et tillæg", TekstSamler.Saml("Der ydes", "et tillæg"));

    [Fact]
    public void Orddeling_over_linjeskift_fjernes()
        => Assert.Equal("tjenestemandspensionsloven.", TekstSamler.Saml("tjeneste-", "mandspensionsloven."));

    [Fact]
    public void Bindestreg_foer_og_bliver_staaende()
        => Assert.Equal("Hærens Konstabel- og Korporalforening", TekstSamler.Saml("Hærens Konstabel-", "og Korporalforening"));

    [Fact]
    public void Bindestreg_foer_stort_bogstav_bliver_staaende()
        => Assert.Equal("FN- EU-", TekstSamler.Saml("FN-", "EU-"));
}
