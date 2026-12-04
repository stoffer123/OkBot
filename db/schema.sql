-- OkBot: databaseskema.
-- Docker kører filen automatisk første gang databasen startes (tom volume).
-- Ændrer du skemaet senere, så nulstil databasen: docker compose down -v && docker compose up -d

CREATE EXTENSION IF NOT EXISTS vector;

-- Ét dokument = én version af cirkulæret.
CREATE TABLE documents (
    id          serial PRIMARY KEY,
    title       text        NOT NULL,           -- cirkulærets titel
    source_url  text        NOT NULL,           -- link til Retsinformation
    valid_from  date        NOT NULL,           -- gælder fra
    valid_to    date,                           -- gælder til. NULL = gælder stadig
    imported_at timestamptz NOT NULL DEFAULT now()
);

-- Én chunk = én bestemmelse (eller ét stykke af en lang paragraf).
CREATE TABLE chunks (
    id          serial PRIMARY KEY,
    document_id int  NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
    chapter     text,                           -- fx "Kapitel 3"
    paragraph   text NOT NULL,                  -- fx "§ 12"
    stk         text,                           -- fx "stk. 2"
    page        int,                            -- side i cirkulæret
    heading     text,                           -- overskrift over bestemmelsen
    content     text NOT NULL,                  -- den ordrette tekst, som citeres
    embedding   vector(1536),                   -- text-embedding-3-small har 1536 dimensioner
    tsv         tsvector GENERATED ALWAYS AS
                (to_tsvector('danish', coalesce(heading, '') || ' ' || content)) STORED
);

-- Hurtig vektorsøgning med cosinus-afstand
CREATE INDEX chunks_embedding_idx ON chunks USING hnsw (embedding vector_cosine_ops);

-- Hurtig fuldtekstsøgning på dansk
CREATE INDEX chunks_tsv_idx ON chunks USING gin (tsv);

-- Opslag af chunks for ét dokument
CREATE INDEX chunks_document_idx ON chunks (document_id);
