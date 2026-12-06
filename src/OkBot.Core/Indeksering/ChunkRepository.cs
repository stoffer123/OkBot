using Npgsql;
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
    /// Henter alle chunks fra cirkulærer, der gælder i dag. Et udløbet cirkulære må aldrig citeres
    /// (ai-beslutninger 2.4), så filteret ligger her og ikke hos den, der kalder.
    /// </summary>
    public async Task<IReadOnlyList<Chunk>> HentGyldigeChunksAsync()
    {
        await using var cmd = dataSource.CreateCommand(
            """
            SELECT c.bilag, c.kapitel, c.paragraf, c.stk, c.side, c.overskrift, c.tekst
            FROM chunks c
            JOIN documents d ON d.id = c.document_id
            WHERE d.valid_from <= current_date
              AND (d.valid_to IS NULL OR d.valid_to >= current_date)
            ORDER BY c.id
            """);
        await using var reader = await cmd.ExecuteReaderAsync();

        var chunks = new List<Chunk>();
        while (await reader.ReadAsync())
        {
            chunks.Add(new Chunk(
                reader.IsDBNull(0) ? null : reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetString(6)));
        }
        return chunks;
    }
}
