package com.yamworld.fichiers;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.OpenableColumns;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** Ouvre le choix de fichiers d'Android, puis copie le fichier choisi pour le jeu. Aucune permission n'est demandée. */
public class ChoixFichier extends Activity {
    private static volatile String resultat = "";

    public static void ouvrir(Activity jeu, String dossier) {
        resultat = "";
        jeu.startActivity(new Intent(jeu, ChoixFichier.class).putExtra("dossier", dossier));
    }

    /** Vide tant que rien n'est choisi ; ensuite le chemin, « annule » ou « erreur ». */
    public static String resultat() { return resultat; }

    @Override
    protected void onCreate(Bundle etat) {
        super.onCreate(etat);
        if (etat != null) return;
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*");
        try { startActivityForResult(i, 1); }
        catch (ActivityNotFoundException e) { finir("erreur"); }
    }

    @Override
    protected void onActivityResult(int demande, int code, Intent data) {
        super.onActivityResult(demande, code, data);
        final Uri uri = code == RESULT_OK && data != null ? data.getData() : null;
        if (uri == null) { finir("annule"); return; }
        final String dossier = getIntent().getStringExtra("dossier");
        new Thread(() -> {
            String fin = "erreur";
            try {
                File vers = new File(dossier, nom(uri));
                try (InputStream de = getContentResolver().openInputStream(uri); OutputStream a = new FileOutputStream(vers)) {
                    byte[] b = new byte[1 << 16];
                    long total = 0;
                    int n;
                    // Même limite que le jeu : un fichier démesuré ne remplit pas le téléphone.
                    while ((n = de.read(b)) > 0 && (total += n) <= 160L << 20) a.write(b, 0, n);
                    fin = vers.getAbsolutePath();
                }
            } catch (Exception e) { fin = "erreur"; }
            finir(fin);
        }).start();
    }

    private String nom(Uri uri) {
        String n = "fichier";
        try (Cursor c = getContentResolver().query(uri, new String[] { OpenableColumns.DISPLAY_NAME }, null, null, null)) {
            if (c != null && c.moveToFirst() && c.getString(0) != null) n = c.getString(0);
        }
        // Le nom vient d'une autre application : on n'en garde que des caractères sans danger.
        n = new File(n).getName().replaceAll("[^\\p{L}\\p{N} ._-]", "_");
        return n.startsWith(".") ? "_" + n : n;
    }

    private void finir(String r) {
        resultat = r;
        runOnUiThread(this::finish);
    }
}
