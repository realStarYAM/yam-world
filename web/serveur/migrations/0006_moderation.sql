-- Modération : la suite donnée à chaque signalement (sans suite, averti, banni), et une lecture rapide de ceux à lire.
ALTER TABLE signalements ADD COLUMN suite TEXT NOT NULL DEFAULT '';
CREATE INDEX IF NOT EXISTS signalements_a_lire ON signalements (id) WHERE vu = 0;
CREATE INDEX IF NOT EXISTS signalements_compte ON signalements (compte);
CREATE INDEX IF NOT EXISTS appels_compte ON appels (compte);
