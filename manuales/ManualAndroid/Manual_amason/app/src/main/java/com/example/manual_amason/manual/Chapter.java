package com.example.manual_amason.manual;

import androidx.annotation.NonNull;
import androidx.annotation.StringRes;

import java.util.Collections;
import java.util.List;

/** Un capítulo del manual. El capítulo 0 es la portada. */
public final class Chapter {

    public final int number;
    @StringRes public final int title;
    @NonNull public final List<Block> blocks;

    public Chapter(int number, @StringRes int title, @NonNull List<Block> blocks) {
        this.number = number;
        this.title = title;
        this.blocks = blocks;
    }

    public static Chapter cover(@StringRes int title) {
        return new Chapter(0, title, Collections.emptyList());
    }

    public boolean isCover() {
        return number == 0;
    }
}
