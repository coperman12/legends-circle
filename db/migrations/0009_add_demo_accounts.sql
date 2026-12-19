-- The public demo: accounts anyone can enter with one click, and the examples they see.
-- A demo admin sees and changes demo rows only, never what a real visitor sent.
ALTER TABLE users
    ADD COLUMN is_demo TINYINT(1) NOT NULL DEFAULT 0,
    ADD KEY ix_users_demo (is_demo, created_at);

ALTER TABLE contact_requests ADD COLUMN is_demo TINYINT(1) NOT NULL DEFAULT 0;

ALTER TABLE partner_requests ADD COLUMN is_demo TINYINT(1) NOT NULL DEFAULT 0;
