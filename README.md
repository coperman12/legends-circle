# The Legends Circle

[![CI](https://github.com/coperman12/legends-circle/actions/workflows/ci.yml/badge.svg)](https://github.com/coperman12/legends-circle/actions/workflows/ci.yml)

A members club where football fans meet the legends: dinners, legends matches and stadium tours, a players directory, a journal, partner benefits and a foundation that takes donations. It is a portfolio project, built end to end in ASP.NET Core with a hand-written data layer over MySQL.

> **Demo project.** Not affiliated with any player, club or league. Payments run in Stripe test mode only. See [CREDITS.md](CREDITS.md).

## Stack

| Layer | Choice |
|---|---|
| Web | ASP.NET Core 10 (LTS), Razor Pages, plain CSS with design tokens, a little JavaScript |
| Data | MySQL 8.4, Dapper with parameterized SQL, stored procedures for multi-step work. No ORM |
| Schema | Numbered SQL scripts applied by DbUp on startup |
| Auth | ASP.NET Core Identity with hand-written Dapper stores, confirmed email, lockout |
| i18n | English and Hebrew, full right-to-left layout through logical CSS properties |
| Ops | Docker Compose, GitHub Actions, Traefik on a VPS *(planned)* |

## Run locally

Requires Docker.

```bash
cp .env.example .env    # then set your own passwords
docker compose up --build
```

The site runs at http://localhost:8080, the health check at `/health` and the style guide at `/styleguide`. Emails are not sent: [Mailpit](https://mailpit.axllent.org/) catches them at http://localhost:8025. MySQL is published on `127.0.0.1:3307` for local tools.

Without Docker, run `dotnet run --project src/LegendsCircle.Web` with `ConnectionStrings__LegendsCircle` set; without it the site runs with no database.

## Tests

```bash
dotnet test
```

Docker must be running: the membership tests start a throwaway MySQL 8.4 with Testcontainers and run the real migrations.

## Player data

`data/selection.json` is the hand-written part: the 100 players, Hebrew names Wikidata lacks, corrections and award winners. The importer adds birth dates, careers and photos from Wikidata and Wikimedia Commons, refuses photos without a free licence, and reports every gap:

```bash
dotnet run --project tools/LegendsCircle.Importer
```

The result is committed, so the site never calls Wikimedia at run time. On startup the app loads the file into MySQL if it changed.

## Layout

```text
src/
  LegendsCircle.Web     pages, layout, localization, /admin (planned)
  LegendsCircle.Core    domain types and interfaces
  LegendsCircle.Data    MySQL access and the migrator
tools/
  LegendsCircle.Importer  builds data/players.json and the photos
data/                   the player selection and the imported snapshot
db/
  migrations/           numbered table scripts, run once
  procedures/           stored procedures, re-created on every deploy
tests/
  LegendsCircle.Tests   unit and HTTP-level tests
```

## Roadmap

1. Infrastructure and design system ✅
2. Public site, registration and sign-in ✅
3. Players directory and import from Wikidata and Wikimedia Commons ✅
4. Member area: experiences with a 3D globe, partners, benefits, journal
5. Bookings, waiting lists and notifications
6. Donations with Stripe test mode
7. Full Hebrew content
8. Live demo

## License

Code under the [MIT License](LICENSE). Media and names: see [CREDITS.md](CREDITS.md).
