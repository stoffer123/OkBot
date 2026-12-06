using Npgsql;
using NpgsqlTypes;
using OkBot.Core.Chunking;
using Pgvector;

namespace OkBot.Core.Indeksering;

/// <summary>
/// Læser og skriver cirkulærer og chunks i PostgreSQL (tabellerne <c>documents</c> og <c>chunks</c>).
/// </summary>
/// <param name="dataSource">En datakilde bygget med <c>UseVector()</c>, så embeddings kan gemmes som <c>vector</c>.</param>
public class ChunkRepository(NpgsqlDataSource dataSource)
{
    /// <summary>
    /// Gemmer et cirkulære med dets chunks og deres embeddings i én transaktion.
    /// Findes cirkulæret allerede (samme <see cref="Cirkulaere.SourceUrl"/>), erstattes det,
    /// så en ny kørsel ikke giver dubletter (ai-beslutninger 2.5).
    /// </summary>
    /// <param name="embeddings">Én embedding pr. chunk, i samme rækkefølge som <paramref name="chunks"/>.</param>
    public async Task GemAsync(Cirkulaere cirkulaere, IReadOnlyList<Chunk> chunks, IReadOnlyList<float[]> embeddings)
    {
        await using var conn = await dataSource.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        // Chunks slettes med, fordi chunks.document_id har ON DELETE CASCADE.
        await using var slet = new NpgsqlCommand("DELETE FROM documents WHERE source_url = $1", conn, tx);
        slet.Parameters.Add(new() { Value = cirkulaere.SourceUrl });
        await slet.ExecuteNonQueryAsync();

        // Et nyt cirkulære afløser de ældre: de gælder til dagen før, det nye gælder fra (ai-beslutninger 2.5).
        await using var udløb = new NpgsqlCommand(
            "UPDATE documents SET valid_to = $1::date - 1 WHERE valid_to IS NULL AND valid_from < $1", conn, tx);
        udløb.Parameters.Add(new() { Value = cirkulaere.GyldigFra });
        await udløb.ExecuteNonQueryAsync();

        // Er cirkulæret ældre end et, der allerede er indekseret, gælder det kun til dagen før det næste.
        // Ellers ville en genindeksering af et udløbet cirkulære gøre det gyldigt igen.
        await using var indsætCirkulære = new NpgsqlCommand(
            """
            INSERT INTO documents (title, source_url, valid_from, valid_to)
            VALUES ($1, $2, $3, (SELECT min(valid_from) - 1 FROM documents WHERE valid_from > $3))
            RETURNING id
            """, conn, tx);
        indsætCirkulære.Parameters.Add(new() { Value = cirkulaere.Titel });
        indsætCirkulære.Parameters.Add(new() { Value = cirkulaere.SourceUrl });
        indsætCirkulære.Parameters.Add(new() { Value = cirkulaere.GyldigFra });
        int cirkulaereId = (int)(await indsætCirkulære.ExecuteScalarAsync())!;

        await using var batch = new NpgsqlBatch(conn, tx);
        for (int i = 0; i < chunks.Count; i++)
        {
            Chunk c = chunks[i];
            var cmd = new NpgsqlBatchCommand(
                """
                INSERT INTO chunks (document_id, bilag, kapitel, paragraf, stk, side, overskrift, tekst, embedding)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
                """);
            cmd.Parameters.Add(new() { Value = cirkulaereId });
            cmd.Parameters.Add(new() { Value = (object?)c.Bilag ?? DBNull.Value });
            cmd.Parameters.Add(new() { Value = (object?)c.Kapitel ?? DBNull.Value });
            cmd.Parameters.Add(new() { Value = (object?)c.Paragraf ?? DBNull.Value });
            cmd.Parameters.Add(new() { Value = (object?)c.Stk ?? DBNull.Value });
            cmd.Parameters.Add(new() { Value = c.Side });
            cmd.Parameters.Add(new() { Value = (object?)c.Overskrift ?? DBNull.Value });
            cmd.Parameters.Add(new() { Value = c.Tekst });
            cmd.Parameters.Add(new() { Value = new Vector(embeddings[i]) });
            batch.BatchCommands.Add(cmd);
        }
        await batch.ExecuteNonQueryAsync();

        await tx.CommitAsync();
    }

    /// <summary>Henter alle indekserede cirkulærer med deres gyldighed. <c>GyldigTil</c> er null, når cirkulæret stadig gælder.</summary>
    public async Task<IReadOnlyList<(Cirkulaere Cirkulaere, DateOnly? GyldigTil)>> HentCirkulaererAsync()
    {
        await using var cmd = dataSource.CreateCommand(
            "SELECT title, source_url, valid_from, valid_to FROM documents ORDER BY valid_from");
        await using var reader = await cmd.ExecuteReaderAsync();

        var cirkulærer = new List<(Cirkulaere, DateOnly?)>();
        while (await reader.ReadAsync())
        {
            cirkulærer.Add((
                new Cirkulaere(reader.GetString(0), reader.GetString(1), reader.GetFieldValue<DateOnly>(2)),
                reader.IsDBNull(3) ? null : reader.GetFieldValue<DateOnly>(3)));
        }
        return cirkulærer;
    }

    /// <summary>
    /// SQL-betingelsen for, at en chunk står i et cirkulære, der gælder i dag. Et udløbet cirkulære må aldrig
    /// citeres (ai-beslutninger 2.4), så filteret ligger her og bruges af alle forespørgsler, der finder chunks.
    /// </summary>
    private const string GyldigtCirkulaere =
        "d.valid_from <= current_date AND (d.valid_to IS NULL OR d.valid_to >= current_date)";

    /// <summary>Henter alle chunks fra cirkulærer, der gælder i dag.</summary>
    public async Task<IReadOnlyList<Chunk>> HentGyldigeChunksAsync() =>
        (await HentGyldigeChunksMedTermerAsync()).Select(c => c.Chunk).ToList();

    /// <summary>
    /// Henter alle gyldige chunks med deres id og ordstammer, så BM25 kan regnes i C# (ADR 0002).
    /// Ordstammerne kommer fra kolonnen <c>tsv</c>: ordstamme → antal forekomster i chunken.
    /// </summary>
    public async Task<IReadOnlyList<(int Id, Chunk Chunk, IReadOnlyDictionary<string, int> Termer)>> HentGyldigeChunksMedTermerAsync()
    {
        await using var cmd = dataSource.CreateCommand(
            $"""
            SELECT c.id, c.bilag, c.kapitel, c.paragraf, c.stk, c.side, c.overskrift, c.tekst, c.tsv
            FROM chunks c
            JOIN documents d ON d.id = c.document_id
            WHERE {GyldigtCirkulaere}
            ORDER BY c.id
            """);
        await using var reader = await cmd.ExecuteReaderAsync();

        var chunks = new List<(int, Chunk, IReadOnlyDictionary<string, int>)>();
        while (await reader.ReadAsync())
        {
            var chunk = new Chunk(
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetString(7));

            // Hver ordstamme i en tsvector har en liste af positioner; antallet er ordets frekvens i chunken.
            var termer = reader.GetFieldValue<NpgsqlTsVector>(8).ToDictionary(l => l.Text, l => l.Count);

            chunks.Add((reader.GetInt32(0), chunk, termer));
        }
        return chunks;
    }

    /// <summary>
    /// Semantisk søgning: rangerer alle gyldige chunks efter cosinus-lighed med <paramref name="vektor"/>, bedste først.
    /// </summary>
    /// <remarks>
    /// <c>&lt;=&gt;</c> er pgvectors cosinus-afstand (0 = samme retning, 2 = modsat). Lighed = 1 - afstand.
    /// Alle chunks rangeres, så RRF får hele rangeringen; med 139 chunks er det billigt og præcist.
    /// </remarks>
    public async Task<IReadOnlyList<(int Id, double Lighed)>> RangerSemantiskAsync(float[] vektor)
    {
        await using var cmd = dataSource.CreateCommand(
            $"""
            SELECT c.id, 1 - (c.embedding <=> $1)
            FROM chunks c
            JOIN documents d ON d.id = c.document_id
            WHERE {GyldigtCirkulaere}
            ORDER BY c.embedding <=> $1
            """);
        cmd.Parameters.Add(new() { Value = new Vector(vektor) });
        await using var reader = await cmd.ExecuteReaderAsync();

        var rangering = new List<(int, double)>();
        while (await reader.ReadAsync())
            rangering.Add((reader.GetInt32(0), reader.GetDouble(1)));
        return rangering;
    }

    /// <summary>
    /// Laver ordstammer af en tekst med samme danske stemming som kolonnen <c>tsv</c>,
    /// så spørgsmål og chunks bruger præcis de samme stammer (ADR 0002).
    /// </summary>
    public async Task<IReadOnlyList<string>> StemAsync(string tekst)
    {
        await using var cmd = dataSource.CreateCommand("SELECT to_tsvector('danish', $1)");
        cmd.Parameters.Add(new() { Value = tekst });
        var tsv = (NpgsqlTsVector)(await cmd.ExecuteScalarAsync())!;
        return tsv.Select(l => l.Text).ToList();
    }
}
