package com.example.manual_amason.manual;

import androidx.annotation.DrawableRes;
import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.annotation.StringRes;

/**
 * Un bloque de contenido del manual (título, párrafo, lista, captura, nota o tabla).
 * Solo guarda identificadores de recursos: los textos viven en strings.xml.
 */
public final class Block {

    public enum Type { HEADING2, HEADING3, PARAGRAPH, FOOTNOTE, BULLET, STEP, FIGURE, NOTE, TABLE }

    /** Tipo de recuadro: cada uno lleva su etiqueta de texto, no solo un color. */
    public enum NoteKind { NOTE, TIP, IMPORTANT }

    @NonNull public final Type type;
    @StringRes public final int text;
    public final int number;
    @DrawableRes public final int image;
    @StringRes public final int caption;
    @Nullable public final NoteKind noteKind;
    @Nullable public final int[] tableHeader;
    @Nullable public final int[][] tableRows;
    /** Columna de la tabla cuyas celdas enlazan con un capítulo, o -1. */
    public final int linkColumn;
    @Nullable public final int[] linkTargets;

    private Block(@NonNull Type type, int text, int number, int image, int caption,
                  @Nullable NoteKind noteKind, @Nullable int[] tableHeader,
                  @Nullable int[][] tableRows, int linkColumn, @Nullable int[] linkTargets) {
        this.type = type;
        this.text = text;
        this.number = number;
        this.image = image;
        this.caption = caption;
        this.noteKind = noteKind;
        this.tableHeader = tableHeader;
        this.tableRows = tableRows;
        this.linkColumn = linkColumn;
        this.linkTargets = linkTargets;
    }

    private static Block simple(Type type, @StringRes int text) {
        return new Block(type, text, 0, 0, 0, null, null, null, -1, null);
    }

    public static Block heading2(@StringRes int text) {
        return simple(Type.HEADING2, text);
    }

    public static Block heading3(@StringRes int text) {
        return simple(Type.HEADING3, text);
    }

    public static Block paragraph(@StringRes int text) {
        return simple(Type.PARAGRAPH, text);
    }

    public static Block footnote(@StringRes int text) {
        return simple(Type.FOOTNOTE, text);
    }

    public static Block bullet(@StringRes int text) {
        return simple(Type.BULLET, text);
    }

    public static Block step(int number, @StringRes int text) {
        return new Block(Type.STEP, text, number, 0, 0, null, null, null, -1, null);
    }

    /** Captura con su texto alternativo y su pie de foto (0 si no tiene). */
    public static Block figure(@DrawableRes int image, @StringRes int alt, @StringRes int caption) {
        return new Block(Type.FIGURE, alt, 0, image, caption, null, null, null, -1, null);
    }

    public static Block note(@NonNull NoteKind kind, @StringRes int text) {
        return new Block(Type.NOTE, text, 0, 0, 0, kind, null, null, -1, null);
    }

    public static Block table(@NonNull int[] header, @NonNull int[][] rows,
                              int linkColumn, @Nullable int[] linkTargets) {
        return new Block(Type.TABLE, 0, 0, 0, 0, null, header, rows, linkColumn, linkTargets);
    }
}
