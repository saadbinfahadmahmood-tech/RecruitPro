-- Run once against the existing Recruit Pro database.
ALTER TABLE application ADD COLUMN screening_review_json MEDIUMTEXT NULL;
ALTER TABLE interviewer ADD COLUMN panel_password_hash VARCHAR(255) NULL;
