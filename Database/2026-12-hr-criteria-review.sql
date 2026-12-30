-- Run once on the existing RecruitPro database after making a backup.
-- This is a human-entered assessment, not an AI outcome.
ALTER TABLE application ADD COLUMN hr_criteria_review VARCHAR(100) NULL;
