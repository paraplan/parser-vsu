# parser-vsu

Schedule parser for [Vitebsk State University named after P. M. Masherov](https://www.vsu.by) (VSU) — part of Paraplan.

## Source

Schedules are published as Excel files on faculty pages:
`https://www.vsu.by/universitet/fakultety/<slug>/raspisanie.html`.
The list of faculties is not hard-coded: it is read from
[`/studentam/raspisanie-zanyatij.html`](https://www.vsu.by/studentam/raspisanie-zanyatij.html),
which links to every faculty schedule page.

## Stages

1. **Discovery** — `Crawler` reads the faculty list, crawls faculty pages and collects links to `.xlsx`/`.xls` files,
   detecting the form of study (by table column) and the document kind (by link text).
2. Fetch — _work in progress_.
3. Parse — _work in progress_.

## Running

```bash
dotnet test                                   # tests against saved pages, no network
dotnet run --project src/Paraplan.Parsers.Vsu # live crawl of the site
```

Exit code `1` means at least one page failed to download or parse, or nothing was found.
