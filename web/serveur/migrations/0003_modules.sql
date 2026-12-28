-- YVIP dans YAMIN, YAM Links et YAM Explorer. Une ligne par lieu, écrite avec les profils, au plus une fois toutes les trente secondes.
ALTER TABLE yamin ADD COLUMN vip INTEGER NOT NULL DEFAULT 0;
ALTER TABLE yamin ADD COLUMN carte TEXT NOT NULL DEFAULT '';
ALTER TABLE yamin ADD COLUMN liens TEXT NOT NULL DEFAULT 'amis';
CREATE TABLE IF NOT EXISTS yamin_liens (compte TEXT NOT NULL, autre TEXT NOT NULL, genre TEXT NOT NULL, t INTEGER NOT NULL, PRIMARY KEY (compte, autre)) WITHOUT ROWID;
CREATE TABLE IF NOT EXISTS yamin_lien_demandes (de TEXT NOT NULL, vers TEXT NOT NULL, genre TEXT NOT NULL, t INTEGER NOT NULL, PRIMARY KEY (vers, de)) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS yamin_lien_demandes_de ON yamin_lien_demandes (de);
CREATE TABLE IF NOT EXISTS lieux (id TEXT PRIMARY KEY, compte TEXT NOT NULL, donnees TEXT NOT NULL, visites INTEGER NOT NULL DEFAULT 0, maj INTEGER NOT NULL) WITHOUT ROWID;
CREATE INDEX IF NOT EXISTS lieux_compte ON lieux (compte);
CREATE INDEX IF NOT EXISTS lieux_maj ON lieux (maj);
