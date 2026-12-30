-- Liaison avec VRoid Hub. Les jetons de pixiv sont chiffrés par le programme ; la clé n'est pas dans la base.
-- choix : numéro de l'avatar porté, retrouvé sur les autres appareils. Le modèle 3D n'est jamais ici.
CREATE TABLE IF NOT EXISTS vroid (compte TEXT PRIMARY KEY, hub TEXT NOT NULL, nom TEXT NOT NULL, jetons TEXT NOT NULL, choix TEXT NOT NULL DEFAULT '', maj INTEGER NOT NULL) WITHOUT ROWID;
-- Connexions commencées : une seule par compte, dix minutes, une seule réponse.
CREATE TABLE IF NOT EXISTS vroid_attentes (compte TEXT PRIMARY KEY, etat TEXT NOT NULL, verif TEXT NOT NULL, fin INTEGER NOT NULL) WITHOUT ROWID;
