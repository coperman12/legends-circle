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

Docker must be running: the database tests start a throwaway MySQL 8.4 with Testcontainers and run the real migrations.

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
```

## The public demo

With `Site:DemoAccounts` on, the sign-in page has two buttons: enter as a member, or as an admin. Each click opens a new account without a password, so visitors do not change each other's profile.

- Anyone can become a demo admin, so a demo admin reads and changes demo rows only. The limit is in the SQL of every admin query and in `booking_decide`, not in the pages, and the tests try to get around it.
- Demo addresses end in `@demo.invalid`, a reserved domain, and no email is sent to them.
- Every night at 03:00 UTC demo accounts are deleted and the examples of `data/demo.json` are written again. Registered accounts go after 30 days without a sign-in.
- Experience dates move forward once the first one is over, so the demo always has something coming up.

## Deploy

`deploy/` runs the site on a server that already has Traefik: the web app, MySQL on a private network, and a nightly dump kept for 14 days. Put `docker-compose.yml`, `backup.sh`, `receive.sh` and a filled-in `.env` in `/docker/legends`, then send the committed code:

```bash
./deploy/deploy.sh my-server
```

Registration stays closed until an SMTP server is set, because an address has to be confirmed.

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
