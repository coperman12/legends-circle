DROP PROCEDURE IF EXISTS page_texts_upsert;

DELIMITER $$
CREATE PROCEDURE page_texts_upsert(
    IN p_page_key VARCHAR(64),
    IN p_text_key VARCHAR(64),
    IN p_culture  VARCHAR(8),
    IN p_value    TEXT)
BEGIN
    INSERT INTO page_texts (page_key, text_key, culture, value)
    VALUES (p_page_key, p_text_key, p_culture, p_value)
    ON DUPLICATE KEY UPDATE value = VALUES(value);
END$$
DELIMITER ;
