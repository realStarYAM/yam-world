package com.yamworld.fichiers;

import android.app.Activity;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.net.Uri;
import android.os.Environment;
import android.provider.MediaStore;
import java.io.OutputStream;

/** Range une photo de YAM Camera dans la galerie. Aucune autorisation n'est demandée : le jeu n'ajoute que ses propres images. */
public class Galerie {
    public static boolean garder(Activity jeu, String nom, byte[] png) {
        ContentResolver r = jeu.getContentResolver();
        ContentValues v = new ContentValues();
        v.put(MediaStore.Images.Media.DISPLAY_NAME, nom);
        v.put(MediaStore.Images.Media.MIME_TYPE, "image/png");
        v.put(MediaStore.Images.Media.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/YAM World");
        v.put(MediaStore.Images.Media.IS_PENDING, 1);
        Uri u = null;
        try {
            u = r.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v);
            if (u == null) return false;
            try (OutputStream o = r.openOutputStream(u)) { o.write(png); }
            v.clear();
            v.put(MediaStore.Images.Media.IS_PENDING, 0);
            r.update(u, v, null, null);
            return true;
        } catch (Exception e) {
            if (u != null) r.delete(u, null, null);
            return false;
        }
    }
}
