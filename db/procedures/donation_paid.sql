DROP PROCEDURE IF EXISTS donation_paid;

DELIMITER $$
-- Stripe says a checkout was paid. It can say so more than once (webhook retries, and the thank-you page asks too),
-- so only the first call changes anything and only that one answers "paid".
-- Returns result: paid, already_paid, mismatch (another amount, currency or session than the one on record) or unknown.
CREATE PROCEDURE donation_paid(
    IN p_public_id    CHAR(36),
    IN p_session_id   VARCHAR(255),
    IN p_amount_cents BIGINT,
    IN p_currency     VARCHAR(8),
    IN p_payment_id   VARCHAR(255),
    IN p_email        VARCHAR(256),
    IN p_now          DATETIME(3))
BEGIN
    DECLARE v_status VARCHAR(10);
    DECLARE v_amount INT UNSIGNED;
    DECLARE v_currency CHAR(3);
    DECLARE v_session VARCHAR(255);
    DECLARE v_user_id CHAR(36);
    DECLARE v_result VARCHAR(12);
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    START TRANSACTION;

    SELECT status, amount_cents, currency, session_id, user_id
    INTO v_status, v_amount, v_currency, v_session, v_user_id
    FROM donations WHERE public_id = p_public_id FOR UPDATE;

    IF v_status IS NULL THEN
        SET v_result = 'unknown';
    ELSEIF v_amount <> p_amount_cents OR v_currency <> p_currency OR NOT (v_session <=> p_session_id) THEN
        SET v_result = 'mismatch';
    ELSEIF v_status = 'paid' THEN
        SET v_result = 'already_paid';
    ELSE
        UPDATE donations SET status = 'paid', payment_id = p_payment_id, donor_email = p_email, paid_at = p_now
        WHERE public_id = p_public_id;
        IF v_user_id IS NOT NULL THEN
            INSERT INTO notifications (user_id, kind, is_important, created_at)
            VALUES (v_user_id, 'donation_paid', 0, p_now);
        END IF;
        SET v_result = 'paid';
    END IF;

    COMMIT;
    SELECT v_result AS result;
END$$
DELIMITER ;
