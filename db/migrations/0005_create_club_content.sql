-- Club content: experiences, partners and benefits, memorabilia and the journal.
-- Rows are loaded from data/club.json, see ClubSnapshotLoader.

-- Photos that do not belong to a player. Everything that shows one shows its credit.
CREATE TABLE media (
    file        VARCHAR(160) NOT NULL,
    source_url  VARCHAR(500) NOT NULL,
    author      VARCHAR(500) NOT NULL,
    license     VARCHAR(100) NOT NULL,
    license_url VARCHAR(500) NULL,
    PRIMARY KEY (file)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE cities (
    slug      VARCHAR(60)   NOT NULL,
    name_en   VARCHAR(100)  NOT NULL,
    name_he   VARCHAR(100)  NOT NULL,
    latitude  DECIMAL(8, 5) NOT NULL,
    longitude DECIMAL(8, 5) NOT NULL,
    time_zone VARCHAR(64)   NOT NULL COMMENT 'IANA name',
    PRIMARY KEY (slug)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE experiences (
    id                INT UNSIGNED      NOT NULL AUTO_INCREMENT,
    slug              VARCHAR(100)      NOT NULL,
    kind              VARCHAR(20)       NOT NULL,
    city_slug         VARCHAR(60)       NOT NULL,
    title_en          VARCHAR(160)      NOT NULL,
    title_he          VARCHAR(160)      NOT NULL,
    summary_en        VARCHAR(400)      NOT NULL,
    summary_he        VARCHAR(400)      NOT NULL,
    body_en           TEXT              NOT NULL,
    body_he           TEXT              NOT NULL,
    venue_en          VARCHAR(200)      NULL,
    venue_he          VARCHAR(200)      NULL,
    starts_at_utc     DATETIME          NULL COMMENT 'NULL: announced, no details yet',
    duration_minutes  SMALLINT UNSIGNED NULL,
    capacity          SMALLINT UNSIGNED NULL,
    inner_circle_only TINYINT(1)        NOT NULL DEFAULT 0,
    photo_file        VARCHAR(160)      NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_experiences_slug (slug),
    KEY ix_experiences_starts (starts_at_utc),
    CONSTRAINT fk_experiences_city FOREIGN KEY (city_slug) REFERENCES cities (slug),
    CONSTRAINT fk_experiences_photo FOREIGN KEY (photo_file) REFERENCES media (file),
    CONSTRAINT ck_experiences_kind CHECK (kind IN ('dinner', 'match', 'tour', 'screening')),
    CONSTRAINT ck_experiences_details CHECK (
        starts_at_utc IS NULL OR (venue_en IS NOT NULL AND venue_he IS NOT NULL AND duration_minutes > 0 AND capacity > 0))
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE experience_hosts (
    experience_id INT UNSIGNED      NOT NULL,
    player_id     INT UNSIGNED      NOT NULL,
    sort_order    SMALLINT UNSIGNED NOT NULL,
    PRIMARY KEY (experience_id, player_id),
    KEY ix_experience_hosts_player (player_id),
    CONSTRAINT fk_experience_hosts_experience FOREIGN KEY (experience_id) REFERENCES experiences (id) ON DELETE CASCADE,
    CONSTRAINT fk_experience_hosts_player FOREIGN KEY (player_id) REFERENCES players (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE partners (
    id         INT UNSIGNED NOT NULL AUTO_INCREMENT,
    slug       VARCHAR(100) NOT NULL,
    category   VARCHAR(20)  NOT NULL,
    name_en    VARCHAR(120) NOT NULL,
    name_he    VARCHAR(120) NOT NULL,
    place_en   VARCHAR(120) NOT NULL,
    place_he   VARCHAR(120) NOT NULL,
    summary_en VARCHAR(400) NOT NULL,
    summary_he VARCHAR(400) NOT NULL,
    body_en    TEXT         NOT NULL,
    body_he    TEXT         NOT NULL,
    photo_file VARCHAR(160) NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_partners_slug (slug),
    CONSTRAINT fk_partners_photo FOREIGN KEY (photo_file) REFERENCES media (file),
    CONSTRAINT ck_partners_category CHECK (category IN ('hotels', 'dining', 'travel', 'brands', 'culture'))
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE benefits (
    id                INT UNSIGNED NOT NULL AUTO_INCREMENT,
    slug              VARCHAR(100) NOT NULL,
    partner_id        INT UNSIGNED NOT NULL,
    title_en          VARCHAR(160) NOT NULL,
    title_he          VARCHAR(160) NOT NULL,
    details_en        VARCHAR(600) NOT NULL,
    details_he        VARCHAR(600) NOT NULL,
    code              VARCHAR(40)  NOT NULL,
    valid_until       DATE         NOT NULL,
    inner_circle_only TINYINT(1)   NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    UNIQUE KEY ux_benefits_slug (slug),
    KEY ix_benefits_partner (partner_id),
    CONSTRAINT fk_benefits_partner FOREIGN KEY (partner_id) REFERENCES partners (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE memorabilia (
    id         INT UNSIGNED NOT NULL AUTO_INCREMENT,
    slug       VARCHAR(100) NOT NULL,
    title_en   VARCHAR(160) NOT NULL,
    title_he   VARCHAR(160) NOT NULL,
    body_en    VARCHAR(800) NOT NULL,
    body_he    VARCHAR(800) NOT NULL,
    era        VARCHAR(20)  NOT NULL,
    photo_file VARCHAR(160) NOT NULL,
    sort_order SMALLINT UNSIGNED NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_memorabilia_slug (slug),
    CONSTRAINT fk_memorabilia_photo FOREIGN KEY (photo_file) REFERENCES media (file)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- A member asks about an item. Once per item.
CREATE TABLE memorabilia_requests (
    item_id    INT UNSIGNED NOT NULL,
    user_id    CHAR(36)     NOT NULL,
    created_at DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (item_id, user_id),
    KEY ix_memorabilia_requests_user (user_id),
    CONSTRAINT fk_memorabilia_requests_item FOREIGN KEY (item_id) REFERENCES memorabilia (id) ON DELETE CASCADE,
    CONSTRAINT fk_memorabilia_requests_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- Every article is about a player and uses the player's photo.
CREATE TABLE articles (
    id            INT UNSIGNED NOT NULL AUTO_INCREMENT,
    slug          VARCHAR(100) NOT NULL,
    player_id     INT UNSIGNED NOT NULL,
    title_en      VARCHAR(160) NOT NULL,
    title_he      VARCHAR(160) NOT NULL,
    summary_en    VARCHAR(400) NOT NULL,
    summary_he    VARCHAR(400) NOT NULL,
    body_en       TEXT         NOT NULL,
    body_he       TEXT         NOT NULL,
    source_url    VARCHAR(500) NOT NULL,
    video_id      VARCHAR(20)  NULL COMMENT 'YouTube, official channels only',
    video_channel VARCHAR(100) NULL,
    published_on  DATE         NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_articles_slug (slug),
    KEY ix_articles_published (published_on),
    CONSTRAINT fk_articles_player FOREIGN KEY (player_id) REFERENCES players (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE partner_requests (
    id         INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    company    VARCHAR(120)  NOT NULL,
    name       VARCHAR(100)  NOT NULL,
    email      VARCHAR(256)  NOT NULL,
    category   VARCHAR(20)   NOT NULL,
    message    VARCHAR(4000) NOT NULL,
    culture    VARCHAR(10)   NOT NULL,
    created_at DATETIME(3)   NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (id),
    KEY ix_partner_requests_created (created_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;
