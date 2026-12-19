-- Messages sent from the public contact form.
CREATE TABLE contact_requests (
    id          INT UNSIGNED  NOT NULL AUTO_INCREMENT,
    name        VARCHAR(100)  NOT NULL,
    email       VARCHAR(256)  NOT NULL,
    topic       VARCHAR(32)   NOT NULL,
    message     TEXT          NOT NULL,
    culture     VARCHAR(8)    NOT NULL,
    status      VARCHAR(16)   NOT NULL DEFAULT 'new',
    created_at  DATETIME(3)   NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (id),
    KEY ix_contact_requests_status (status, created_at)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;
