# Database

MySQL 8.4. The app applies these scripts on startup with [DbUp](https://dbup.github.io/).

- `migrations/` - tables and data changes. Numbered (`0001_...`), each runs once, never edited after it is merged.
- `procedures/` - stored procedures. Each file drops and re-creates its procedure and runs on every deploy.

Data access uses Dapper: plain parameterized SQL for reads and simple writes, stored procedures for multi-step work that needs a transaction.
