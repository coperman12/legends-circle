DROP PROCEDURE IF EXISTS booking_cancel;

DELIMITER $$
-- A member cancels. An approved place can be given up until p_notice_hours before the start,
-- and then goes to the first member on the waiting list.
-- Returns result: cancelled, too_late or unchanged; and promoted_id, the booking that got the place.
CREATE PROCEDURE booking_cancel(
    IN p_experience_id INT UNSIGNED,
    IN p_user_id       CHAR(36),
    IN p_notice_hours  INT,
    IN p_now           DATETIME(3))
BEGIN
    DECLARE v_starts DATETIME;
    DECLARE v_capacity INT;
    DECLARE v_approved INT;
    DECLARE v_status VARCHAR(12);
    DECLARE v_promoted_id INT UNSIGNED;
    DECLARE v_promoted_user CHAR(36);
    DECLARE v_result VARCHAR(12);
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    START TRANSACTION;

    SELECT starts_at_utc, capacity INTO v_starts, v_capacity
    FROM experiences WHERE id = p_experience_id FOR UPDATE;

    SELECT status INTO v_status
    FROM bookings WHERE experience_id = p_experience_id AND user_id = p_user_id FOR UPDATE;

    IF v_status IS NULL OR v_status NOT IN ('requested', 'approved', 'waitlisted') OR v_starts <= p_now THEN
        SET v_result = 'unchanged';
    ELSEIF v_status = 'approved' AND v_starts < p_now + INTERVAL p_notice_hours HOUR THEN
        SET v_result = 'too_late';
    ELSE
        UPDATE bookings SET status = 'cancelled', waitlisted_at = NULL, decided_at = p_now
        WHERE experience_id = p_experience_id AND user_id = p_user_id;
        SET v_result = 'cancelled';

        SELECT COUNT(*) INTO v_approved
        FROM bookings WHERE experience_id = p_experience_id AND status = 'approved';

        IF v_status = 'approved' AND v_approved < v_capacity THEN
            SELECT id, user_id INTO v_promoted_id, v_promoted_user
            FROM bookings WHERE experience_id = p_experience_id AND status = 'waitlisted'
            ORDER BY waitlisted_at, id LIMIT 1 FOR UPDATE;

            IF v_promoted_id IS NOT NULL THEN
                UPDATE bookings SET status = 'approved', decided_at = p_now WHERE id = v_promoted_id;
                INSERT INTO notifications (user_id, kind, experience_id, is_important, created_at)
                VALUES (v_promoted_user, 'booking_promoted', p_experience_id, 1, p_now);
                INSERT INTO audit_log (actor_id, action, member_id, experience_id, created_at)
                VALUES (NULL, 'booking_promoted', v_promoted_user, p_experience_id, p_now);
            END IF;
        END IF;
    END IF;

    COMMIT;
    SELECT v_result AS result, v_promoted_id AS promoted_id;
END$$
DELIMITER ;
