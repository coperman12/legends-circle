DROP PROCEDURE IF EXISTS booking_decide;

DELIMITER $$
-- An admin approves, waitlists or declines a request. Approving when every place is taken puts it on the waiting list.
-- Returns result: approved, waitlisted, declined, full (already waiting and still no place), closed, unchanged or unknown.
-- With p_demo_only a booking of a real member is unknown.
CREATE PROCEDURE booking_decide(
    IN p_booking_id INT UNSIGNED,
    IN p_decision   VARCHAR(12),
    IN p_actor_id   CHAR(36),
    IN p_demo_only  TINYINT(1),
    IN p_now        DATETIME(3))
BEGIN
    DECLARE v_experience_id INT UNSIGNED;
    DECLARE v_user_id CHAR(36);
    DECLARE v_starts DATETIME;
    DECLARE v_capacity INT;
    DECLARE v_approved INT;
    DECLARE v_status VARCHAR(12);
    DECLARE v_new VARCHAR(12) DEFAULT p_decision;
    DECLARE v_result VARCHAR(12);
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- Read before the transaction starts: a plain read inside it would fix the snapshot
    -- before the lock is granted, and the count below would miss the latest approvals.
    SELECT b.experience_id INTO v_experience_id
    FROM bookings b JOIN users u ON u.id = b.user_id
    WHERE b.id = p_booking_id AND (NOT p_demo_only OR u.is_demo = 1);

    START TRANSACTION;

    SELECT starts_at_utc, capacity INTO v_starts, v_capacity
    FROM experiences WHERE id = v_experience_id FOR UPDATE;

    SELECT status, user_id INTO v_status, v_user_id
    FROM bookings WHERE id = p_booking_id AND experience_id = v_experience_id FOR UPDATE;

    SELECT COUNT(*) INTO v_approved
    FROM bookings WHERE experience_id = v_experience_id AND status = 'approved';

    IF v_new = 'approved' AND v_approved >= v_capacity THEN
        SET v_new = 'waitlisted';
    END IF;

    IF v_status IS NULL THEN
        SET v_result = 'unknown';
    ELSEIF v_starts IS NULL OR v_starts <= p_now THEN
        SET v_result = 'closed';
    ELSEIF v_status NOT IN ('requested', 'waitlisted') OR v_new NOT IN ('approved', 'waitlisted', 'declined') THEN
        SET v_result = 'unchanged';
    ELSEIF v_status = v_new THEN
        SET v_result = IF(p_decision = 'approved', 'full', 'unchanged');
    ELSE
        UPDATE bookings SET
            status = v_new,
            waitlisted_at = IF(v_new = 'waitlisted', p_now, waitlisted_at),
            decided_at = p_now
        WHERE id = p_booking_id;
        INSERT INTO notifications (user_id, kind, experience_id, is_important, created_at)
        VALUES (v_user_id, CONCAT('booking_', v_new), v_experience_id, v_new = 'approved', p_now);
        INSERT INTO audit_log (actor_id, action, member_id, experience_id, created_at)
        VALUES (p_actor_id, CONCAT('booking_', v_new), v_user_id, v_experience_id, p_now);
        SET v_result = v_new;
    END IF;

    COMMIT;
    SELECT v_result AS result;
END$$
DELIMITER ;
