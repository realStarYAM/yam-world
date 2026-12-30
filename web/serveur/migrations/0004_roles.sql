-- Journal des actions d'administration : le programme y ajoute des lignes, il n'en change ni n'en efface aucune.
CREATE TABLE IF NOT EXISTS journal_admin (id INTEGER PRIMARY KEY AUTOINCREMENT, par TEXT NOT NULL, action TEXT NOT NULL, cible TEXT NOT NULL, detail TEXT NOT NULL, t INTEGER NOT NULL);
CREATE INDEX IF NOT EXISTS journal_admin_cible ON journal_admin (cible);
-- Événement lancé par l'administrateur, retrouvé quand le serveur se réveille.
CREATE TABLE IF NOT EXISTS etat (cle TEXT PRIMARY KEY, valeur TEXT NOT NULL) WITHOUT ROWID;
