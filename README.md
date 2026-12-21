# The Legends Circle

[![CI](https://github.com/coperman12/legends-circle/actions/workflows/ci.yml/badge.svg)](https://github.com/coperman12/legends-circle/actions/workflows/ci.yml)

A members club where football fans meet the legends: dinners, legends matches and stadium tours, a players directory, a journal, partner benefits and a foundation that takes donations. It is a portfolio project, built end to end in ASP.NET Core with a hand-written data layer over MySQL.

**Live demo: https://legends.copermans.tech** The sign-in page lets you in as a member or as an admin, no registration needed.

> **Demo project.** Not affiliated with any player, club or league. Payments run in Stripe test mode only. See [CREDITS.md](CREDITS.md).

## Stack

| Layer | Choice |
|---|---|
| Web | ASP.NET Core 10 (LTS), Razor Pages, plain CSS with design tokens, a little JavaScript |
| Data | MySQL 8.4, Dapper with parameterized SQL, stored procedures for multi-step work. No ORM |
| Schema | Numbered SQL scripts applied by DbUp on startup |
| Auth | ASP.NET Core Identity with hand-written Dapper stores, confirmed email, lockout |
| i18n | English and Hebrew, full right-to-left layout through logical CSS properties |
| Ops | Docker Compose, GitHub Actions, Traefik on a VPS |
| Logs | Serilog with levels, ECS JSON lines, shipped by Filebeat to Elasticsearch and read in Kibana |

## Run locally

Requires Docker.

```bash
cp .env.example .env    # then set your own passwords
docker compose up --build
```

The site runs at http://localhost:8080, the health check at `/health` and the style guide at `/styleguide`. Emails are not sent: [Mailpit](https://mailpit.axllent.org/) catches them at http://localhost:8025. MySQL is published on `127.0.0.1:3307` for local tools.

Without Docker, run `dotnet run --project src/LegendsCircle.Web` with `ConnectionStrings__LegendsCircle` set; without it the site runs with no database.

## Tests

Three layers, each with its own job.

| Layer | What it covers | Where it runs |
|---|---|---|
| Unit and HTTP tests (`tests/LegendsCircle.Tests`) | Rules, SQL and procedures against a real MySQL, every page and form over HTTP | Every push, in CI |
| Browser tests (`tests/LegendsCircle.E2E`, Playwright) | Every public page in both languages on a phone and a computer, a whole account from sign-up to deletion, the demo buttons | Every push against the stack in Docker, and after every deploy against the live site |
| Load tests (`tests/load`, k6) | Visitors browsing the way people do | On demand, and a one-minute smoke test in CI |

### Unit and HTTP tests

```bash
dotnet test tests/LegendsCircle.Tests
```

Docker must be running: the database tests start a throwaway MySQL 8.4 with Testcontainers and run the real migrations.

### Browser tests (regression)

They drive the Chrome installed on the machine, so nothing is downloaded. Start the stack with the demo buttons on, then run them:

```bash
DEMO_ACCOUNTS=true docker compose up -d --build
dotnet test tests/LegendsCircle.E2E --filter Category=Regression
```

A page fails when it answers with an error, logs a script error, or is wider than the screen. The account test registers, confirms the address, asks to join an experience, cancels and deletes the account. A second one reads the real confirmation email from Mailpit. `E2E_HEADED=1` shows the browser.

### The check after each deploy

`./deploy/deploy.sh` runs `./deploy/check.sh` when the new version is up: the browser tests marked `Deploy`, against the live site, in two levels.

| Level | Tests | When one fails |
|---|---|---|
| Critical (`Severity=Critical`) | `/health`, every public page opens in both languages, an account signs up, confirms, signs in and is deleted | The previous version is put back by `rollback.sh` on the server |
| Quality | Layout and script errors on a phone and a computer, detail pages, asking to join an experience, the demo buttons | The new version stays live and the failures are reported |

Each deploy keeps the version it replaces (image `legends-circle:previous` and `src.previous`). A rollback brings back the code only: migrations only add, so the previous code runs on the newer schema, and it re-creates its own stored procedures when it starts. `rollback.sh` also works by hand.

After a rollback, `alert.sh` on the server posts the details (versions, reason, failed tests) to a webhook, which emails me, so a rollback is noticed even when nobody watches the deploy. Mine is an n8n workflow that sends through Gmail. The webhook address is a secret and lives only in the server's `.env` (`ALERT_WEBHOOK_URL`); without it the rollback still happens, with no email.

The accounts the check opens have addresses on `deploy-check.invalid`, a reserved domain that never receives mail, and the confirmation link comes from the server through SSH (`check-link`, which refuses any other address). Whatever happens, `remove-check-accounts` runs at the end, so no check account stays behind. The demo accounts it opens delete themselves too.

### Load tests

k6 runs in Docker, so there is nothing to install:

```bash
tests/load/run.sh smoke    # one visitor for a minute
tests/load/run.sh load     # 50 visitors for 5 minutes
tests/load/run.sh stress   # up to 300, to see where it bends
tests/load/run.sh spike    # 5 to 300 at once
tests/load/run.sh live https://legends.copermans.tech   # 20 visitors for 2 minutes
```

Each run writes an HTML report to `tests/load/results/`. The build fails if more than 1% of requests fail or the 95th percentile is over 800 ms. The script refuses anything heavier than `live` against a server other than localhost: the production server is shared with other sites.

## Player data

`data/selection.json` is the hand-written part: the 100 players, Hebrew names Wikidata lacks, corrections and award winners. The importer adds birth dates, careers and photos from Wikidata and Wikimedia Commons, refuses photos without a free licence, and reports every gap:

```bash
dotnet run --project tools/LegendsCircle.Importer
```

The result is committed, so the site never calls Wikimedia at run time. On startup the app loads the file into MySQL if it changed.

## Club content

Experiences, partners, benefits, memorabilia and articles are hand-written in `data/club.json`, in both languages, and loaded the same way. Dates in the file are days from the day of loading, so a fresh database always has something coming up. After adding a photo to the `media` section, fetch it with its credit:

```bash
dotnet run --project tools/LegendsCircle.Importer -- club
```

Who sees what:

| | Guest | Member | Inner Circle |
|---|---|---|---|
| Experiences | what, where, which day, hosts | + time, venue, programme | + Inner Circle evenings |
| Benefits | titles | + codes | + Inner Circle codes |
| Journal | opening | full stories and videos | |
| Memorabilia | | view and ask | |

Benefit codes a viewer may not use are cut off in the SQL query, not in the page.

## Bookings

A member asks to join, an admin answers at `/admin`. Every change runs in a stored procedure (`db/procedures/booking_*.sql`) that locks the experience row first, so two admins approving the last place at the same moment cannot overbook it. There is a test that approves ten requests in parallel.

- Approving when every place is taken puts the request on the waiting list.
- When an approved member cancels, the first in line gets the place automatically, in the same transaction.
- An approved place can be cancelled until 48 hours before the start.
- Members get a notification on the site and, unless they turned it off, an email in their own language with an `.ics` calendar file.

The first admin is made from the command line, after registering and confirming the email on the site:

```bash
docker compose exec web dotnet LegendsCircle.Web.dll grant-admin you@example.com
```

## Donations

`/donate` opens Stripe Checkout, so card details never touch the site. **Test mode only:** the app refuses to start with a live key.

1. Put a test key in `.env` as `STRIPE_SECRET_KEY`. Without one the form is closed and everything else works.
2. Pay with the test card `4242 4242 4242 4242`, any future date and any CVC.

A donation counts as paid only when Stripe says so, never because the browser came back. That can arrive twice, from the signed webhook (`/webhooks/stripe`) and from the thank-you page, which asks Stripe itself. The `donation_paid` procedure locks the row, compares the amount, currency and session with the record, and lets only the first one through, so there is one receipt.

The webhook is optional on a developer machine. To try it with the [Stripe CLI](https://docs.stripe.com/stripe-cli), put the `whsec_` secret it prints in `.env` as `STRIPE_WEBHOOK_SECRET`:

```bash
stripe listen --events checkout.session.completed,checkout.session.expired --forward-to localhost:8080/webhooks/stripe
```

## Layout

```text
src/
  LegendsCircle.Web     pages, layout, localization, /admin
  LegendsCircle.Core    domain types and interfaces
  LegendsCircle.Data    MySQL access and the migrator
tools/
  LegendsCircle.Importer  builds data/players.json, data/media.json and the photos
data/                   players, club content and photo credits
db/
  migrations/           numbered table scripts, run once
  procedures/           stored procedures, re-created on every deploy
tests/
  LegendsCircle.Tests   unit and HTTP-level tests
  LegendsCircle.E2E     browser tests with Playwright
  load/                 k6 load tests
```

## The public demo

With `Site:DemoAccounts` on, the sign-in page has two buttons: enter as a member, or as an admin. Each click opens a new account without a password, so visitors do not change each other's profile.

- Anyone can become a demo admin, so a demo admin reads and changes demo rows only. The limit is in the SQL of every admin query and in `booking_decide`, not in the pages, and the tests try to get around it.
- Demo addresses end in `@demo.invalid`, a reserved domain, and no email is sent to them.
- Every night at 03:00 UTC demo accounts are deleted and the examples of `data/demo.json` are written again. Registered accounts go after 30 days without a sign-in.
- Experience dates move forward once the first one is over, so the demo always has something coming up.

## Deploy

`deploy/` runs the site on a server that already has Traefik: the web app, MySQL on a private network, and a nightly dump kept for 14 days. Put `docker-compose.yml`, `backup.sh`, `receive.sh`, `rollback.sh`, `alert.sh` and a filled-in `.env` in `/docker/legends`, then send the committed code:

```bash
./deploy/deploy.sh my-server
```

It then runs the check against the live site (see [Tests](#tests)). `SKIP_CHECK=1` skips it.

Registration stays closed until an SMTP server is set, because an address has to be confirmed.

## Logs

The site logs through Serilog. Levels come from the `Serilog` section of `appsettings.json`; on the server, `LOG_LEVEL` in `.env` (Verbose, Debug, Information, Warning, Error, Fatal) sets the default without a rebuild, only a restart.

- **Production** writes one [ECS](https://www.elastic.co/guide/en/ecs/current/index.html) JSON object per line to the console. Development writes readable lines.
- **Requests:** one line each, with method, path, status, time, culture and the member id when signed in. 5xx is Error; `/health` and files (css, js, images) stay below Information.
- **Events** have fixed ids (`event.code`), defined in one place, `Infrastructure/LogEvents.cs`: 1xxx accounts, 2xxx experiences, 3xxx admin, 4xxx contact, 9xxx protection. For example 1013 is a failed sign-in with its reason, 2003 a waiting request that moved up.
- **Privacy:** members appear by id only. No email address, name, note or password goes into a log, and tests check it on a real sign-up and sign-in.
- **Version:** each line carries `service.version`, the commit that `receive.sh` writes into the image.

On my server Filebeat reads the output of every container (this site, my other sites, n8n and Traefik's access log), Elasticsearch keeps it for 14 days, and Kibana shows it behind a sign-in. That stack lives outside this repository.

## Roadmap

1. Infrastructure and design system ✅
2. Public site, registration and sign-in ✅
3. Players directory and import from Wikidata and Wikimedia Commons ✅
4. Member area: experiences with a 3D globe, partners, benefits, memorabilia, journal ✅
5. Bookings, waiting lists, notifications, profile and the admin area ✅
6. Donations with Stripe test mode ✅
7. Full Hebrew content ✅
8. [Live demo](https://legends.copermans.tech) ✅

## License

Code under the [MIT License](LICENSE). Media and names: see [CREDITS.md](CREDITS.md).
