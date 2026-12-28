package com.yamworld.fichiers;

import android.app.Activity;
import android.graphics.Rect;
import android.os.Build;
import android.view.View;
import android.view.WindowInsets;

/** Mesure le clavier choisi par la personne (Gboard, Samsung Keyboard, SwiftKey...). */
public class Clavier {
    public static int hauteur(Activity jeu) {
        View v = jeu.getWindow().getDecorView();
        Rect libre = new Rect();
        v.getWindowVisibleDisplayFrame(libre);
        int total = v.getRootView().getHeight(), h = total - libre.bottom;
        if (Build.VERSION.SDK_INT >= 30) {
            WindowInsets w = v.getRootWindowInsets();
            if (w != null) h = Math.max(h, w.getInsets(WindowInsets.Type.ime()).bottom);
        }
        // En dessous, ce n'est que la barre de navigation.
        return h > total * 0.15f ? h : 0;
    }
}
