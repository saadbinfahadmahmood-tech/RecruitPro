-- Apply after the screening/panel and legacy import upgrades.
CREATE TABLE IF NOT EXISTS ceo_account (
    interviewer_id INT NOT NULL PRIMARY KEY
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS interview_ceo (
    interview_id INT NOT NULL PRIMARY KEY,
    interviewer_id INT NOT NULL,
    final_interview_date DATETIME NULL,
    INDEX ix_interview_ceo_account (interviewer_id)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS ceo_evaluation (
    interview_id INT NOT NULL,
    application_id INT NOT NULL,
    interviewer_id INT NOT NULL,
    decision VARCHAR(12) NOT NULL,
    comments VARCHAR(1000) NOT NULL,
    decided_at_utc DATETIME(6) NOT NULL,
    PRIMARY KEY (interview_id, application_id)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS action_audit (
    audit_id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    occurred_at_utc DATETIME(6) NOT NULL,
    actor_role VARCHAR(16) NOT NULL,
    actor_id VARCHAR(64) NULL,
    actor_name VARCHAR(160) NULL,
    action_name VARCHAR(120) NOT NULL,
    outcome VARCHAR(24) NOT NULL,
    target VARCHAR(255) NULL,
    INDEX ix_action_audit_actor (actor_role, audit_id)
) ENGINE=InnoDB;
