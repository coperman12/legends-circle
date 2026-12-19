-- Donations through Stripe Checkout, test mode only. Card details never reach this site.
CREATE TABLE donations (
    id           INT UNSIGNED NOT NULL AUTO_INCREMENT,
    public_id    CHAR(36)     NOT NULL COMMENT 'Sent to Stripe as client_reference_id',
    user_id      CHAR(36)     NULL COMMENT 'NULL: a guest, or an account that was deleted',
    donor_name   VARCHAR(100) NULL,
    donor_email  VARCHAR(256) NULL COMMENT 'From Stripe, once paid',
    amount_cents INT UNSIGNED NOT NULL,
    currency     CHAR(3)      NOT NULL,
    status       VARCHAR(10)  NOT NULL DEFAULT 'pending',
    culture      VARCHAR(8)   NOT NULL,
    session_id   VARCHAR(255) NULL COMMENT 'Stripe Checkout session',
    payment_id   VARCHAR(255) NULL COMMENT 'Stripe payment intent',
    created_at   DATETIME(3)  NOT NULL,
    paid_at      DATETIME(3)  NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_donations_public_id (public_id),
    UNIQUE KEY ux_donations_session (session_id),
    KEY ix_donations_status (status, created_at),
    KEY ix_donations_user (user_id),
    CONSTRAINT fk_donations_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE SET NULL,
    CONSTRAINT ck_donations_status CHECK (status IN ('pending', 'paid', 'expired', 'failed')),
    CONSTRAINT ck_donations_amount CHECK (amount_cents > 0)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;
