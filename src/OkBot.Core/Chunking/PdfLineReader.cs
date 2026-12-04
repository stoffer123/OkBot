using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace OkBot.Core.Chunking;

/// <summary>Et ord fra PDF'en med dets vandrette position (punkter fra venstre kant) og om det er fed skrift.</summary>
public sealed record PdfWord(string Text, double X, bool Fed);

/// <summary>En tekstlinje: alle ord på samme side med (næsten) samme lodrette position.</summary>
public sealed record PdfLine(int Side, double Y, IReadOnlyList<PdfWord> Words)
{
    public string Text => string.Join(' ', Words.Select(w => w.Text));
    public double X => Words[0].X;

    /// <summary>Overskrifter i cirkulæret står med fed skrift.</summary>
    public bool ErFed => Words.All(w => w.Fed);
}

/// <summary>
/// Læser en PDF og samler ordene til linjer, side for side og oppefra og ned.
/// PdfPig giver ord med koordinater; selve PDF'en kender ikke "linjer".
/// </summary>
public static class PdfLineReader
{
    // Ord hvis grundlinje ligger tættere end dette (i punkter) regnes for samme linje.
    private const double LineTolerance = 2.0;

    public static IReadOnlyList<PdfLine> Read(string path)
    {
        var lines = new List<PdfLine>();
        using PdfDocument document = PdfDocument.Open(path);

        foreach (Page page in document.GetPages())
        {
            // Y vokser opad i PDF, så højeste Y er øverst på siden.
            var words = page.GetWords()
                .Where(w => !string.IsNullOrWhiteSpace(w.Text))
                .OrderByDescending(w => w.BoundingBox.Bottom)
                .ThenBy(w => w.BoundingBox.Left);

            var current = new List<Word>();
            double currentY = double.NaN;

            foreach (Word word in words)
            {
                double y = word.BoundingBox.Bottom;
                if (current.Count > 0 && Math.Abs(y - currentY) > LineTolerance)
                {
                    lines.Add(ToLine(page.Number, currentY, current));
                    current.Clear();
                }
                if (current.Count == 0) currentY = y;
                current.Add(word);
            }
            if (current.Count > 0) lines.Add(ToLine(page.Number, currentY, current));
        }
        return lines;
    }

    // Fonten hedder fx "BHIZOO+TimesNewRomanPS-BoldMT".
    private static bool ErFed(Word word) => word.FontName?.Contains("Bold", StringComparison.OrdinalIgnoreCase) == true;

    private static PdfLine ToLine(int side, double y, List<Word> words) =>
        new(side, y, words
            .OrderBy(w => w.BoundingBox.Left)
            .Select(w => new PdfWord(w.Text, Math.Round(w.BoundingBox.Left, 1), ErFed(w)))
            .ToList());
}
