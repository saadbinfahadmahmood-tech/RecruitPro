-- Run against the existing Recruit Pro database before importing legacy workbooks.
CREATE TABLE IF NOT EXISTS legacy_import_keys (
    entity VARCHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    legacy_key VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
    record_id INT NOT NULL,
    PRIMARY KEY (entity, legacy_key)
) ENGINE=InnoDB;
