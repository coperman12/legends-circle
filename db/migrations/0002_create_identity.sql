-- Members and roles for ASP.NET Core Identity (Dapper stores).
CREATE TABLE users (
    id                    CHAR(36)     NOT NULL,
    email                 VARCHAR(256) NOT NULL,
    normalized_email      VARCHAR(256) NOT NULL,
    email_confirmed       TINYINT(1)   NOT NULL DEFAULT 0,
    password_hash         VARCHAR(512) NULL,
    security_stamp        VARCHAR(64)  NOT NULL,
    concurrency_stamp     VARCHAR(64)  NOT NULL,
    display_name          VARCHAR(100) NOT NULL,
    preferred_culture     VARCHAR(8)   NOT NULL DEFAULT 'en',
    lockout_enabled       TINYINT(1)   NOT NULL DEFAULT 1,
    lockout_end           DATETIME(3)  NULL,
    access_failed_count   INT          NOT NULL DEFAULT 0,
    created_at            DATETIME(3)  NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    last_login_at         DATETIME(3)  NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_users_normalized_email (normalized_email)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE roles (
    id                CHAR(36)    NOT NULL,
    name              VARCHAR(64) NOT NULL,
    normalized_name   VARCHAR(64) NOT NULL,
    concurrency_stamp VARCHAR(64) NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_roles_normalized_name (normalized_name)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

CREATE TABLE user_roles (
    user_id CHAR(36) NOT NULL,
    role_id CHAR(36) NOT NULL,
    PRIMARY KEY (user_id, role_id),
    CONSTRAINT fk_user_roles_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
    CONSTRAINT fk_user_roles_role FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_0900_ai_ci;

INSERT INTO roles (id, name, normalized_name, concurrency_stamp) VALUES
    ('7d0a3c52-6a51-4f7e-9a51-0d6c5b8e1a01', 'Member',      'MEMBER',      UUID()),
    ('7d0a3c52-6a51-4f7e-9a51-0d6c5b8e1a02', 'InnerCircle', 'INNERCIRCLE', UUID()),
    ('7d0a3c52-6a51-4f7e-9a51-0d6c5b8e1a03', 'Admin',       'ADMIN',       UUID());
