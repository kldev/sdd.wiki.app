# Search

The search box (Ctrl+K) finds pages and specs. `GET /api/search` searches pages by their title, path, summary and
text; `GET /api/search/specs` searches specs by their key, title, summary, requirements with criteria, tasks and
design. Both are PostgreSQL full-text search on a `tsvector` column - not `pgvector`, no embeddings, no AI, no extra
service.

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

## Specs

A spec is spread over several tables (requirements, criteria, tasks), and a generated column sees only its own row.
So the spec keeps its text in two plain columns, written by the domain at every change (`Spec.IndexForSearch`, called
from the same place that raises the revision):

| Column | What is in it |
|---|---|
| `search_requirements` | each requirement as `R3 title`, its story and its criteria as `R3.2 text`, in order |
| `search_details` | each task as `T5 title` with its notes, then the design (Markdown) |

From those PostgreSQL computes `search_vector` on `specs` with a GIN index, like for pages:

| Weight | Source |
|---|---|
| A | `SPEC 07` and the title |
| B | summary and `search_requirements` |
| C | `search_details`, cut to 200 000 characters |

- **The key is written `SPEC 07`, with a space.** The `simple` parser reads `SPEC-07` as the word "spec" and the
  number `-07`, which a search for "SPEC-07" (words `spec`, `07`) never finds.
- **Same rules as pages:** only spaces the person may see, archived ones too; filters `space` and `limit`
  (the Ctrl+K box asks for 4 specs next to 6 pages). The snippet comes from the summary and both text columns.
- **Specs written before the search** were filled by the migration `SpecSearch` with the same text in SQL.
- The MCP tool `search_specs` calls the same endpoint, so an agent finds specs the way the box does.

```http
GET /api/search/specs?q=scorecard&space=prj
```

## What is not searched

- Old versions of a page or of a design - only the current text.
- Approvals, comments on decisions and the history of a spec.

## The EF Core warning at start-up

```
The property 'Page.SearchVector' has collection type 'NpgsqlTsVector' but is mapped as a scalar property.
```

The same comes for `Spec.SearchVector`. Harmless. `NpgsqlTsVector` is a collection of lexemes, so EF Core suggests mapping it as a list; here it is one
`tsvector` column on purpose, mapped as a shadow property and never written by the application.

## Tests

`tests/SddWiki.Api.Tests/SearchTests.cs` (search through the API, rights, snippet without front matter),
`SpecSearchTests.cs` (words in a requirement, criterion, task and design find the spec, the title counts most, the
key, the text follows edits, rights) and `DemoSeedTests.Search_finds_the_demo_pages` (typed words → expected demo
pages) run on a real PostgreSQL in Testcontainers.
