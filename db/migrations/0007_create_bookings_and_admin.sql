-- Participation requests, notifications, member profiles and the admin audit log.

-- One row per member and experience. A cancelled request can be sent again and reuses the row.
CREATE TABLE bookings (
    id            INT UNSIGNED NOT NULL AUTO_INCREMENT,
    experience_id INT UNSIGNED NOT NULL,
    user_id       CHAR(36)     NOT NULL,
    status        VARCHAR(12)  NOT NULL,
    note          VARCHAR(500) NULL COMMENT 'From the member to the team',
    requested_at  DATETIME(3)  NOT NULL,
    waitlisted_at DATETIME(3)  NULL COMMENT 'The place in the queue',
    decided_at    DATETIME(3)  NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_bookings_experience_user (experience_id, user_id),
    KEY ix_bookings_queue (experience_id, status, waitlisted_at),
    KEY ix_bookings_status (status, requested_at),
    KEY ix_bookings_user (user_id),
    CONSTRAINT fk_bookings_experience FOREIGN KEY (experience_id) REFERENCES experiences (id) ON DELETE CASCADE,
    CONSTRAINT fk_bookings_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
    CONSTRAINT ck_bookings_status CHECK (status IN ('requested', 'approved', 'waitlisted', 'declined', 'cancelled'))
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- Only the kind is stored. The text is written in the reader's language when the page is shown.
CREATE TABLE notifications (
    id            INT UNSIGNED NOT NULL AUTO_INCREMENT,
    user_id       CHAR(36)     NOT NULL,
    kind          VARCHAR(32)  NOT NULL,
    experience_id INT UNSIGNED NULL,
    is_important  TINYINT(1)   NOT NULL DEFAULT 0,
    created_at    DATETIME(3)  NOT NULL,
    read_at       DATETIME(3)  NULL,
    PRIMARY KEY (id),
    KEY ix_notifications_user (user_id, read_at, created_at),
    CONSTRAINT fk_notifications_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
    CONSTRAINT fk_notifications_experience FOREIGN KEY (experience_id) REFERENCES experiences (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- Optional details. No row means the defaults below.
CREATE TABLE user_profiles (
    user_id             CHAR(36)     NOT NULL,
    city                VARCHAR(100) NULL,
    favourite_team_id   VARCHAR(16)  NULL,
    favourite_player_id INT UNSIGNED NULL,
    email_updates       TINYINT(1)   NOT NULL DEFAULT 1 COMMENT '0: notifications on the site only',
    show_to_members     TINYINT(1)   NOT NULL DEFAULT 0 COMMENT '1: name on the guest list of an experience',
    PRIMARY KEY (user_id),
    CONSTRAINT fk_user_profiles_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
    CONSTRAINT fk_user_profiles_team FOREIGN KEY (favourite_team_id) REFERENCES teams (id) ON DELETE SET NULL,
    CONSTRAINT fk_user_profiles_player FOREIGN KEY (favourite_player_id) REFERENCES players (id) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE user_interests (
    user_id CHAR(36)    NOT NULL,
    kind    VARCHAR(20) NOT NULL COMMENT 'An experience kind',
    PRIMARY KEY (user_id, kind),
    CONSTRAINT fk_user_interests_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- Who changed what. Names come from the users table, so a deleted account leaves no name behind.
CREATE TABLE audit_log (
    id            INT UNSIGNED NOT NULL AUTO_INCREMENT,
    actor_id      CHAR(36)     NULL COMMENT 'NULL: the system, or an account that was deleted',
    action        VARCHAR(40)  NOT NULL,
    member_id     CHAR(36)     NULL,
    experience_id INT UNSIGNED NULL,
    details       VARCHAR(200) NULL,
    created_at    DATETIME(3)  NOT NULL,
    PRIMARY KEY (id),
    KEY ix_audit_log_created (created_at),
    CONSTRAINT fk_audit_log_actor FOREIGN KEY (actor_id) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT fk_audit_log_member FOREIGN KEY (member_id) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT fk_audit_log_experience FOREIGN KEY (experience_id) REFERENCES experiences (id) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

-- The admin inbox marks every kind of message as handled, the way contact_requests already can.
ALTER TABLE partner_requests
    ADD COLUMN status VARCHAR(16) NOT NULL DEFAULT 'new',
    ADD KEY ix_partner_requests_status (status, created_at);

ALTER TABLE memorabilia_requests
    ADD COLUMN id INT UNSIGNED NOT NULL AUTO_INCREMENT,
    ADD COLUMN status VARCHAR(16) NOT NULL DEFAULT 'new',
    ADD UNIQUE KEY ux_memorabilia_requests_id (id),
    ADD KEY ix_memorabilia_requests_status (status, created_at);
