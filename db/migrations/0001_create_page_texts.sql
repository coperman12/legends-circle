-- Editable page texts, one row per page, key and language.
CREATE TABLE page_texts (
    id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
    page_key    VARCHAR(64)  NOT NULL,
    text_key    VARCHAR(64)  NOT NULL,
    culture     VARCHAR(8)   NOT NULL,
    value       TEXT         NOT NULL,
    updated_at  DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3) ON UPDATE CURRENT_TIMESTAMP(3),
    PRIMARY KEY (id),
    UNIQUE KEY ux_page_texts_key (page_key, text_key, culture)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;
