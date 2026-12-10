# OkBot

Eksamensprojekt i "Programmering af AI": en RAG-chatbot over overenskomsten for konstabelgruppen (CIR1H nr. 9641, `data/`). Den citerer ordret med kildehenvisning, fortolker ikke og afviser, når svaret ikke står i cirkulæret.

**Det er et eksamensprojekt, ikke et produkt.** Byg det mindste, der virker og kan forklares til en mundtlig eksamen. Ingen ekstra lag, abstraktioner, features eller "fremtidssikring". Spørg, før du tilføjer noget, der ikke står i planen.

- Svar og kommentarer på dansk. Push direkte til `main`.
- Christopher skal kunne forsvare al koden. Forklar hvad og hvorfor efter hver ændring, og stil et par tjek-dig-selv-spørgsmål.
- Fokus er AI-valgene (chunking, embeddings, søgning, prompt, parametre), ikke kodestandarder. Opdater `docs/ai-beslutninger.md`, når et sådant valg træffes.
- Faser: 1 chunking ✅, 2 indeksering ✅, 3 hybrid search ✅, 4 generering ✅, 5 UI ✅ (`ChatWindow<TReply>` og `Citation` i `AiToolkit.Blazor` i AiToolkit-repoet), 6 evaluering ✅ (`eval`, resultater i `resultater/`), 7 præsentation ✅ (`docs/slides/`).

## Agent skills

### Issue tracker

Issues live as GitHub issues in stoffer123/OkBot (via `gh`). See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` at the repo root and ADRs in `docs/adr/`. See `docs/agents/domain.md`.
