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
2. **Fetch** — downloads the files into `raw/`, skipping unchanged ones:
   - requests carry `If-None-Match`, so an unchanged file costs a bodiless `304`;
   - files are stored once under their SHA-256 (`raw/objects/ab/ab12….xlsx`);
   - `raw/manifest.json` keeps each URL's ETag and the history of its content hashes.
3. **Parse** — one parser per layout; every faculty exports both from the same system:
   - `TimetableSheet` — weekly class schedules: groups and lessons with time, type, teacher and room,
     including part-time and the English-language schedules of the Faculty for Foreign Citizens;
   - `AssessmentSheet` — credit, exam and coursework defense schedules: one cell per entry with
     subject, teachers, room, start time and an optional note; consultations before exams are marked.

## Running

```bash
dotnet test                                   # tests against saved pages, no network
dotnet run --project src/Paraplan.Parsers.Vsu # crawl, fetch into ./raw and parse
```

Exit code `1` means at least one page failed to download or parse, or nothing was found.

## CI

- **CI** (`.github/workflows/ci.yml`) — builds and runs tests on every push to `master`/`dev` and on pull requests.
- **Source check** (`.github/workflows/source-check.yml`) — crawls the live site daily and on demand;
  a failed run means the site is unreachable or its layout has changed.
