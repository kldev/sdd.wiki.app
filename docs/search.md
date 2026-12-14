# Search

The search box (Ctrl+K) and `GET /api/search` find pages by their title, path, summary and text. It is PostgreSQL
full-text search on a `tsvector` column - not `pgvector`, no embeddings, no AI, no extra service.

## How it works

```mermaid
flowchart LR
    typed["typed: helm lim"] --> parse["SearchQuery.Parse<br/>helm:* & lim:*"]
    parse --> match["search_vector @@ to_tsquery<br/>(GIN index)"]
    match --> rank["ts_rank_cd<br/>then newest change"]
    rank --> snippet["ts_headline<br/>without front matter"]
    snippet --> hits["SearchHit list"]
```

1. **The query.** `SearchQuery.Parse` (`src/SddWiki.Domain/Content/SearchQuery.cs`) takes the letters and digits of
   what was typed, lower-case, at most 8 words, at least 2 characters in all. Every word must match, as the start of
   a word: `helm lim` becomes `helm:* & lim:*` and finds "Helm charts" with "limits".
2. **The column.** `wiki.pages.search_vector` is a generated column
   (`src/SddWiki.Persistence/Configurations/ContentConfiguration.cs`). PostgreSQL computes it on every insert and
   update of a page, so the application never keeps it up to date by hand and cannot forget to.
3. **The weights.** The column joins four parts, so a hit in the title ranks above a hit in the text:

   | Part | Weight |
   |---|---|
   | title | A |
   | path (`/ - _ .` turned into spaces, so `kubernetes/helm-charts.md` gives "kubernetes", "helm", "charts") | B |
   | summary from the front matter | B |
   | text, cut to 200 000 characters (a `tsvector` holds at most 1 MB) | C |

4. **The index.** A GIN index on `search_vector` finds the matching pages without reading their text. A `LIKE
   '%word%'` would read the text of every page on every query.
5. **The order.** `ts_rank_cd` (cover density: the closer the words, the higher), then the newest change first.
6. **The snippet.** `ts_headline` on the text without its front matter, at most two fragments of 12-30 words. The
   matched words are marked with control characters `\u0002` and `\u0003`, which never appear in Markdown, and the
   API splits the snippet into parts with a `Match` flag. No HTML comes from the server; the front highlights the
   parts.

## Rules

- **Only what the person may see.** Spaces are filtered by the same rule as everywhere else
  (`SpaceAccess.RoleOf`): members, spaces visible to everyone, instance Owner and Admins. A Members space stays a
  secret. Archived spaces are searched too, because they are readable.
- **Deleted pages are not found** (`deleted_at IS NULL`).
- **Filters:** `space` (its key), `tag` (one tag from the front matter), `limit` (1-50, default 20; the Ctrl+K box
  asks for 8).

```http
GET /api/search?q=requests limits&space=it&limit=10
```

## Dictionary: `simple`

The text is parsed with the `simple` dictionary: words are split and lower-cased, nothing else.

- **No stemming.** The pages are in Polish and English, and one language's stemmer makes odd matches in the other.
  The cost: a word only matches words that start with it - `limit` finds "limits", `limits` does not find "limit".
- **No stop words.** "the", "a", "i", "w" are indexed like any word.
- Polish letters work as they are (`zażółć` finds "zażółć"); there is no folding of `ł` to `l`.

A language-aware dictionary per space (`english`, a Polish one from an extension) would need a language setting on
the space; not planned now.

## What is not searched

- **Specs.** Since specs are records in the database and not pages, their
  requirements, criteria, design and tasks are not in `search_vector`. Planned: a `search_vector` on specs built the
  same way (title A, requirement titles and criteria B, design and tasks C) and its hits merged into
  `/api/search`.
- Old versions of a page - only the current text.

## The EF Core warning at start-up

```
The property 'Page.SearchVector' has collection type 'NpgsqlTsVector' but is mapped as a scalar property.
```

Harmless. `NpgsqlTsVector` is a collection of lexemes, so EF Core suggests mapping it as a list; here it is one
`tsvector` column on purpose, mapped as a shadow property and never written by the application.

## Tests

`tests/SddWiki.Api.Tests/SearchTests.cs` (search through the API, rights, snippet without front matter) and
`DemoSeedTests.Search_finds_the_demo_pages` (typed words → expected demo pages) run on a real PostgreSQL in
Testcontainers.
