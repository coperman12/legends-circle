DROP PROCEDURE IF EXISTS booking_request;

DELIMITER $$
-- A member asks to join an experience.
-- Returns result: requested, exists, declined, closed, not_allowed or unknown.
CREATE PROCEDURE booking_request(
    IN p_experience_id INT UNSIGNED,
    IN p_user_id       CHAR(36),
    IN p_note          VARCHAR(500),
    IN p_now           DATETIME(3))
BEGIN
    DECLARE v_id INT UNSIGNED;
    DECLARE v_starts DATETIME;
    DECLARE v_inner_only TINYINT;
    DECLARE v_status VARCHAR(12);
    DECLARE v_result VARCHAR(12);
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    START TRANSACTION;

    -- Every booking change locks the experience row first, so they run one at a time per experience.
    SELECT id, starts_at_utc, inner_circle_only INTO v_id, v_starts, v_inner_only
    FROM experiences WHERE id = p_experience_id FOR UPDATE;

    SELECT status INTO v_status
    FROM bookings WHERE experience_id = p_experience_id AND user_id = p_user_id FOR UPDATE;

    IF v_id IS NULL THEN
        SET v_result = 'unknown';
    ELSEIF v_starts IS NULL OR v_starts <= p_now THEN
        SET v_result = 'closed';
    ELSEIF v_inner_only AND NOT EXISTS (
        SELECT 1 FROM user_roles ur JOIN roles r ON r.id = ur.role_id
        WHERE ur.user_id = p_user_id AND r.normalized_name IN ('INNERCIRCLE', 'ADMIN')) THEN
        SET v_result = 'not_allowed';
    ELSEIF v_status = 'declined' THEN
        SET v_result = 'declined';
    ELSEIF v_status IS NOT NULL AND v_status <> 'cancelled' THEN
        SET v_result = 'exists';
    ELSE
        INSERT INTO bookings (experience_id, user_id, status, note, requested_at)
        VALUES (p_experience_id, p_user_id, 'requested', p_note, p_now) AS n
        ON DUPLICATE KEY UPDATE status = n.status, note = n.note, requested_at = n.requested_at,
            waitlisted_at = NULL, decided_at = NULL;
        SET v_result = 'requested';
    END IF;

    COMMIT;
    SELECT v_result AS result;
END$$
DELIMITER ;
