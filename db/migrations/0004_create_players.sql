-- Players directory. Rows are loaded from data/players.json, see PlayerSnapshotLoader.
CREATE TABLE countries (
    code    VARCHAR(8)   NOT NULL,
    name_en VARCHAR(100) NOT NULL,
    name_he VARCHAR(100) NOT NULL,
    PRIMARY KEY (code)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE teams (
    id          VARCHAR(16)  NOT NULL COMMENT 'Wikidata id',
    name_en     VARCHAR(160) NOT NULL,
    name_he     VARCHAR(160) NOT NULL,
    is_national TINYINT(1)   NOT NULL,
    PRIMARY KEY (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE awards (
    id      VARCHAR(16)  NOT NULL COMMENT 'Wikidata id',
    name_en VARCHAR(160) NOT NULL,
    name_he VARCHAR(160) NOT NULL,
    PRIMARY KEY (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE players (
    id                INT UNSIGNED NOT NULL AUTO_INCREMENT,
    wikidata_id       VARCHAR(16)  NOT NULL,
    slug              VARCHAR(100) NOT NULL,
    name_en           VARCHAR(120) NOT NULL,
    name_he           VARCHAR(120) NOT NULL,
    position          CHAR(2)      NOT NULL,
    country_code      VARCHAR(8)   NOT NULL,
    born              DATE         NOT NULL,
    died              DATE         NULL,
    article_en        VARCHAR(500) NOT NULL,
    article_he        VARCHAR(500) NULL,
    photo_file        VARCHAR(160) NULL,
    photo_source_url  VARCHAR(500) NULL,
    photo_author      VARCHAR(500) NULL,
    photo_license     VARCHAR(100) NULL,
    photo_license_url VARCHAR(500) NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_players_wikidata_id (wikidata_id),
    UNIQUE KEY ux_players_slug (slug),
    KEY ix_players_born (born),
    CONSTRAINT fk_players_country FOREIGN KEY (country_code) REFERENCES countries (code),
    CONSTRAINT ck_players_position CHECK (position IN ('GK', 'DF', 'MF', 'FW'))
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE player_teams (
    player_id  INT UNSIGNED      NOT NULL,
    sort_order SMALLINT UNSIGNED NOT NULL,
    team_id    VARCHAR(16)       NOT NULL,
    from_year  SMALLINT          NULL,
    to_year    SMALLINT          NULL,
    PRIMARY KEY (player_id, sort_order),
    KEY ix_player_teams_team (team_id),
    CONSTRAINT fk_player_teams_player FOREIGN KEY (player_id) REFERENCES players (id) ON DELETE CASCADE,
    CONSTRAINT fk_player_teams_team FOREIGN KEY (team_id) REFERENCES teams (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE player_awards (
    player_id INT UNSIGNED NOT NULL,
    award_id  VARCHAR(16)  NOT NULL,
    year      SMALLINT     NOT NULL,
    PRIMARY KEY (player_id, award_id, year),
    CONSTRAINT fk_player_awards_player FOREIGN KEY (player_id) REFERENCES players (id) ON DELETE CASCADE,
    CONSTRAINT fk_player_awards_award FOREIGN KEY (award_id) REFERENCES awards (id)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- Which version of each data file is loaded, so an unchanged file is skipped on startup.
CREATE TABLE data_snapshots (
    name         VARCHAR(64) NOT NULL,
    content_hash CHAR(64)    NOT NULL,
    loaded_at    DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
    PRIMARY KEY (name)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;
