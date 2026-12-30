-- Âge déclaré, à part du profil : il n'est jamais envoyé aux autres joueurs. refus = 1 : moins de 10 ans, aucune date n'est gardée.
CREATE TABLE IF NOT EXISTS ages (compte TEXT PRIMARY KEY, naissance TEXT NOT NULL, genre TEXT NOT NULL, refus INTEGER NOT NULL DEFAULT 0, t INTEGER NOT NULL) WITHOUT ROWID;
