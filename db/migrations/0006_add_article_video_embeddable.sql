-- Some official channels do not let their videos play on other sites. Those are linked instead.
ALTER TABLE articles ADD COLUMN video_embeddable TINYINT(1) NOT NULL DEFAULT 1 AFTER video_channel;
