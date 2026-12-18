package com.example.manual_amason.manual;

import com.example.manual_amason.R;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;

/**
 * Contenido del manual: capítulos y bloques que apuntan a recursos de strings.xml.
 * Generado por tools/generar_contenido.py. No lo edites a mano.
 */
public final class ManualContent {

    private static List<Chapter> chapters;

    private ManualContent() {
    }

    /** Capítulos en orden. El primero (índice 0) es la portada. */
    public static synchronized List<Chapter> chapters() {
        if (chapters == null) {
            List<Chapter> list = new ArrayList<>();
            list.add(Chapter.cover(R.string.chapter_cover));
            list.add(chapter01());
            list.add(chapter02());
            list.add(chapter03());
            list.add(chapter04());
            list.add(chapter05());
            list.add(chapter06());
            list.add(chapter07());
            list.add(chapter08());
            list.add(chapter09());
            list.add(chapter10());
            list.add(chapter11());
            list.add(chapter12());
            list.add(chapter13());
            chapters = Collections.unmodifiableList(list);
        }
        return chapters;
    }

    private static Chapter chapter01() {
        return new Chapter(1, R.string.c01_title, Arrays.asList(
                Block.paragraph(R.string.c01_p01),
                Block.heading2(R.string.c01_h01),
                Block.paragraph(R.string.c01_p02),
                Block.table(new int[]{R.string.c01_t01_h1, R.string.c01_t01_h2, R.string.c01_t01_h3, R.string.c01_t01_h4},
                new int[][]{{R.string.c01_t01_r1c1, R.string.c01_t01_r1c2, R.string.c01_t01_r1c3, R.string.c01_t01_r1c4},
                        {R.string.c01_t01_r2c1, R.string.c01_t01_r2c2, R.string.c01_t01_r2c3, R.string.c01_t01_r2c4},
                        {R.string.c01_t01_r3c1, R.string.c01_t01_r3c2, R.string.c01_t01_r3c3, R.string.c01_t01_r3c4},
                        {R.string.c01_t01_r4c1, R.string.c01_t01_r4c2, R.string.c01_t01_r4c3, R.string.c01_t01_r4c4},
                        {R.string.c01_t01_r5c1, R.string.c01_t01_r5c2, R.string.c01_t01_r5c3, R.string.c01_t01_r5c4},
                        {R.string.c01_t01_r6c1, R.string.c01_t01_r6c2, R.string.c01_t01_r6c3, R.string.c01_t01_r6c4},
                        {R.string.c01_t01_r7c1, R.string.c01_t01_r7c2, R.string.c01_t01_r7c3, R.string.c01_t01_r7c4}},
                3, new int[]{3, 4, 5, 6, 7, 8, 11}),
                Block.heading2(R.string.c01_h02),
                Block.bullet(R.string.c01_li01),
                Block.bullet(R.string.c01_li02),
                Block.bullet(R.string.c01_li03),
                Block.heading2(R.string.c01_h03),
                Block.bullet(R.string.c01_li04),
                Block.bullet(R.string.c01_li05),
                Block.bullet(R.string.c01_li06),
                Block.note(Block.NoteKind.NOTE, R.string.c01_note01)
        ));
    }

    private static Chapter chapter02() {
        return new Chapter(2, R.string.c02_title, Arrays.asList(
                Block.heading2(R.string.c02_h01),
                Block.paragraph(R.string.c02_p01),
                Block.bullet(R.string.c02_li01),
                Block.bullet(R.string.c02_li02),
                Block.bullet(R.string.c02_li03),
                Block.figure(R.drawable.fig_01, R.string.c02_alt01, R.string.c02_fig01),
                Block.paragraph(R.string.c02_p02),
                Block.note(Block.NoteKind.IMPORTANT, R.string.c02_note01),
                Block.heading2(R.string.c02_h02),
                Block.paragraph(R.string.c02_p03),
                Block.figure(R.drawable.fig_02, R.string.c02_alt02, R.string.c02_fig02),
                Block.bullet(R.string.c02_li04),
                Block.bullet(R.string.c02_li05),
                Block.bullet(R.string.c02_li06),
                Block.heading2(R.string.c02_h03),
                Block.step(1, R.string.c02_li07),
                Block.step(2, R.string.c02_li08),
                Block.step(3, R.string.c02_li09),
                Block.note(Block.NoteKind.NOTE, R.string.c02_note02)
        ));
    }

    private static Chapter chapter03() {
        return new Chapter(3, R.string.c03_title, Arrays.asList(
                Block.paragraph(R.string.c03_p01),
                Block.heading2(R.string.c03_h01),
                Block.paragraph(R.string.c03_p02),
                Block.figure(R.drawable.fig_03, R.string.c03_alt01, R.string.c03_fig01),
                Block.heading2(R.string.c03_h02),
                Block.step(1, R.string.c03_li01),
                Block.step(2, R.string.c03_li02),
                Block.figure(R.drawable.fig_04, R.string.c03_alt02, R.string.c03_fig02),
                Block.note(Block.NoteKind.NOTE, R.string.c03_note01),
                Block.heading2(R.string.c03_h03),
                Block.paragraph(R.string.c03_p03),
                Block.figure(R.drawable.fig_05, R.string.c03_alt03, R.string.c03_fig03),
                Block.paragraph(R.string.c03_p04),
                Block.figure(R.drawable.fig_06, R.string.c03_alt04, R.string.c03_fig04),
                Block.note(Block.NoteKind.TIP, R.string.c03_note02),
                Block.heading2(R.string.c03_h04),
                Block.paragraph(R.string.c03_p05),
                Block.figure(R.drawable.fig_07, R.string.c03_alt05, R.string.c03_fig05)
        ));
    }

    private static Chapter chapter04() {
        return new Chapter(4, R.string.c04_title, Arrays.asList(
                Block.heading2(R.string.c04_h01),
                Block.paragraph(R.string.c04_p01),
                Block.figure(R.drawable.fig_08, R.string.c04_alt01, R.string.c04_fig01),
                Block.heading2(R.string.c04_h02),
                Block.paragraph(R.string.c04_p02),
                Block.figure(R.drawable.fig_09, R.string.c04_alt02, R.string.c04_fig02),
                Block.heading2(R.string.c04_h03),
                Block.step(1, R.string.c04_li01),
                Block.step(2, R.string.c04_li02),
                Block.step(3, R.string.c04_li03),
                Block.step(4, R.string.c04_li04),
                Block.step(5, R.string.c04_li05),
                Block.figure(R.drawable.fig_10, R.string.c04_alt03, R.string.c04_fig03),
                Block.table(new int[]{R.string.c04_t01_h1, R.string.c04_t01_h2},
                new int[][]{{R.string.c04_t01_r1c1, R.string.c04_t01_r1c2},
                        {R.string.c04_t01_r2c1, R.string.c04_t01_r2c2},
                        {R.string.c04_t01_r3c1, R.string.c04_t01_r3c2},
                        {R.string.c04_t01_r4c1, R.string.c04_t01_r4c2},
                        {R.string.c04_t01_r5c1, R.string.c04_t01_r5c2}},
                -1, null),
                Block.footnote(R.string.c04_p03),
                Block.note(Block.NoteKind.NOTE, R.string.c04_note01),
                Block.heading2(R.string.c04_h04),
                Block.paragraph(R.string.c04_p04),
                Block.figure(R.drawable.fig_11, R.string.c04_alt04, R.string.c04_fig04),
                Block.bullet(R.string.c04_li06),
                Block.bullet(R.string.c04_li07),
                Block.bullet(R.string.c04_li08),
                Block.heading2(R.string.c04_h05),
                Block.paragraph(R.string.c04_p05),
                Block.bullet(R.string.c04_li09),
                Block.bullet(R.string.c04_li10),
                Block.heading2(R.string.c04_h06),
                Block.paragraph(R.string.c04_p06),
                Block.step(1, R.string.c04_li11),
                Block.step(2, R.string.c04_li12),
                Block.step(3, R.string.c04_li13),
                Block.step(4, R.string.c04_li14),
                Block.step(5, R.string.c04_li15),
                Block.figure(R.drawable.fig_12, R.string.c04_alt05, R.string.c04_fig05),
                Block.paragraph(R.string.c04_p07),
                Block.note(Block.NoteKind.IMPORTANT, R.string.c04_note02),
                Block.heading2(R.string.c04_h07),
                Block.paragraph(R.string.c04_p08)
        ));
    }

    private static Chapter chapter05() {
        return new Chapter(5, R.string.c05_title, Arrays.asList(
                Block.paragraph(R.string.c05_p01),
                Block.figure(R.drawable.fig_13, R.string.c05_alt01, R.string.c05_fig01),
                Block.heading2(R.string.c05_h01),
                Block.paragraph(R.string.c05_p02),
                Block.note(Block.NoteKind.NOTE, R.string.c05_note01),
                Block.heading2(R.string.c05_h02),
                Block.paragraph(R.string.c05_p03),
                Block.heading2(R.string.c05_h03),
                Block.paragraph(R.string.c05_p04),
                Block.heading3(R.string.c05_h04),
                Block.step(1, R.string.c05_li01),
                Block.step(2, R.string.c05_li02),
                Block.step(3, R.string.c05_li03),
                Block.figure(R.drawable.fig_14, R.string.c05_alt02, R.string.c05_fig02),
                Block.heading3(R.string.c05_h05),
                Block.paragraph(R.string.c05_p05),
                Block.bullet(R.string.c05_li04),
                Block.bullet(R.string.c05_li05),
                Block.bullet(R.string.c05_li06),
                Block.bullet(R.string.c05_li07),
                Block.heading3(R.string.c05_h06),
                Block.paragraph(R.string.c05_p06)
        ));
    }

    private static Chapter chapter06() {
        return new Chapter(6, R.string.c06_title, Arrays.asList(
                Block.paragraph(R.string.c06_p01),
                Block.heading2(R.string.c06_h01),
                Block.paragraph(R.string.c06_p02),
                Block.figure(R.drawable.fig_15, R.string.c06_alt01, R.string.c06_fig01),
                Block.heading3(R.string.c06_h02),
                Block.step(1, R.string.c06_li01),
                Block.step(2, R.string.c06_li02),
                Block.step(3, R.string.c06_li03),
                Block.heading3(R.string.c06_h03),
                Block.paragraph(R.string.c06_p03),
                Block.heading3(R.string.c06_h04),
                Block.bullet(R.string.c06_li04),
                Block.bullet(R.string.c06_li05),
                Block.bullet(R.string.c06_li06),
                Block.bullet(R.string.c06_li07),
                Block.heading2(R.string.c06_h05),
                Block.paragraph(R.string.c06_p04),
                Block.bullet(R.string.c06_li08),
                Block.bullet(R.string.c06_li09),
                Block.bullet(R.string.c06_li10)
        ));
    }

    private static Chapter chapter07() {
        return new Chapter(7, R.string.c07_title, Arrays.asList(
                Block.paragraph(R.string.c07_p01),
                Block.heading2(R.string.c07_h01),
                Block.paragraph(R.string.c07_p02),
                Block.figure(R.drawable.fig_16, R.string.c07_alt01, R.string.c07_fig01),
                Block.heading2(R.string.c07_h02),
                Block.bullet(R.string.c07_li01),
                Block.bullet(R.string.c07_li02),
                Block.bullet(R.string.c07_li03),
                Block.bullet(R.string.c07_li04),
                Block.heading2(R.string.c07_h03),
                Block.paragraph(R.string.c07_p03),
                Block.bullet(R.string.c07_li05),
                Block.bullet(R.string.c07_li06),
                Block.bullet(R.string.c07_li07),
                Block.bullet(R.string.c07_li08),
                Block.note(Block.NoteKind.IMPORTANT, R.string.c07_note01),
                Block.heading2(R.string.c07_h04),
                Block.step(1, R.string.c07_li09),
                Block.step(2, R.string.c07_li10),
                Block.step(3, R.string.c07_li11),
                Block.paragraph(R.string.c07_p04),
                Block.heading2(R.string.c07_h05),
                Block.paragraph(R.string.c07_p05),
                Block.heading2(R.string.c07_h06),
                Block.paragraph(R.string.c07_p06),
                Block.bullet(R.string.c07_li12),
                Block.bullet(R.string.c07_li13),
                Block.heading2(R.string.c07_h07),
                Block.paragraph(R.string.c07_p07),
                Block.figure(R.drawable.fig_17, R.string.c07_alt02, R.string.c07_fig02),
                Block.note(Block.NoteKind.NOTE, R.string.c07_note02)
        ));
    }

    private static Chapter chapter08() {
        return new Chapter(8, R.string.c08_title, Arrays.asList(
                Block.paragraph(R.string.c08_p01),
                Block.heading2(R.string.c08_h01),
                Block.bullet(R.string.c08_li01),
                Block.bullet(R.string.c08_li02),
                Block.bullet(R.string.c08_li03),
                Block.heading2(R.string.c08_h02),
                Block.paragraph(R.string.c08_p02),
                Block.figure(R.drawable.fig_18, R.string.c08_alt01, R.string.c08_fig01),
                Block.paragraph(R.string.c08_p03),
                Block.heading2(R.string.c08_h03),
                Block.paragraph(R.string.c08_p04),
                Block.figure(R.drawable.fig_19, R.string.c08_alt02, R.string.c08_fig02)
        ));
    }

    private static Chapter chapter09() {
        return new Chapter(9, R.string.c09_title, Arrays.asList(
                Block.heading2(R.string.c09_h01),
                Block.paragraph(R.string.c09_p01),
                Block.figure(R.drawable.fig_20, R.string.c09_alt01, R.string.c09_fig01),
                Block.heading3(R.string.c09_h02),
                Block.bullet(R.string.c09_li01),
                Block.bullet(R.string.c09_li02),
                Block.bullet(R.string.c09_li03),
                Block.bullet(R.string.c09_li04),
                Block.bullet(R.string.c09_li05),
                Block.bullet(R.string.c09_li06),
                Block.figure(R.drawable.fig_21, R.string.c09_alt02, R.string.c09_fig02),
                Block.heading3(R.string.c09_h03),
                Block.step(1, R.string.c09_li07),
                Block.step(2, R.string.c09_li08),
                Block.step(3, R.string.c09_li09),
                Block.step(4, R.string.c09_li10),
                Block.figure(R.drawable.fig_22, R.string.c09_alt03, R.string.c09_fig03),
                Block.heading2(R.string.c09_h04),
                Block.paragraph(R.string.c09_p02),
                Block.figure(R.drawable.fig_23, R.string.c09_alt04, R.string.c09_fig04),
                Block.heading2(R.string.c09_h05),
                Block.paragraph(R.string.c09_p03),
                Block.figure(R.drawable.fig_24, R.string.c09_alt05, R.string.c09_fig05),
                Block.note(Block.NoteKind.IMPORTANT, R.string.c09_note01),
                Block.heading2(R.string.c09_h06),
                Block.step(1, R.string.c09_li11),
                Block.step(2, R.string.c09_li12),
                Block.step(3, R.string.c09_li13),
                Block.step(4, R.string.c09_li14),
                Block.figure(R.drawable.fig_25, R.string.c09_alt06, R.string.c09_fig06),
                Block.paragraph(R.string.c09_p04),
                Block.heading2(R.string.c09_h07),
                Block.paragraph(R.string.c09_p05),
                Block.figure(R.drawable.fig_26, R.string.c09_alt07, R.string.c09_fig07),
                Block.heading2(R.string.c09_h08),
                Block.step(1, R.string.c09_li15),
                Block.step(2, R.string.c09_li16),
                Block.step(3, R.string.c09_li17),
                Block.figure(R.drawable.fig_27, R.string.c09_alt08, R.string.c09_fig08),
                Block.heading2(R.string.c09_h09),
                Block.paragraph(R.string.c09_p06),
                Block.figure(R.drawable.fig_28, R.string.c09_alt09, R.string.c09_fig09),
                Block.bullet(R.string.c09_li18),
                Block.bullet(R.string.c09_li19),
                Block.bullet(R.string.c09_li20),
                Block.bullet(R.string.c09_li21),
                Block.figure(R.drawable.fig_29, R.string.c09_alt10, R.string.c09_fig10),
                Block.heading2(R.string.c09_h10),
                Block.paragraph(R.string.c09_p07),
                Block.figure(R.drawable.fig_30, R.string.c09_alt11, R.string.c09_fig11),
                Block.heading2(R.string.c09_h11),
                Block.step(1, R.string.c09_li22),
                Block.step(2, R.string.c09_li23),
                Block.step(3, R.string.c09_li24),
                Block.figure(R.drawable.fig_31, R.string.c09_alt12, R.string.c09_fig12)
        ));
    }

    private static Chapter chapter10() {
        return new Chapter(10, R.string.c10_title, Arrays.asList(
                Block.heading2(R.string.c10_h01),
                Block.paragraph(R.string.c10_p01),
                Block.figure(R.drawable.fig_32, R.string.c10_alt01, R.string.c10_fig01),
                Block.heading2(R.string.c10_h02),
                Block.paragraph(R.string.c10_p02),
                Block.step(1, R.string.c10_li01),
                Block.step(2, R.string.c10_li02),
                Block.step(3, R.string.c10_li03),
                Block.figure(R.drawable.fig_33, R.string.c10_alt02, R.string.c10_fig02),
                Block.bullet(R.string.c10_li04),
                Block.bullet(R.string.c10_li05),
                Block.heading2(R.string.c10_h03),
                Block.paragraph(R.string.c10_p03),
                Block.figure(R.drawable.fig_34, R.string.c10_alt03, R.string.c10_fig03),
                Block.heading2(R.string.c10_h04),
                Block.step(1, R.string.c10_li06),
                Block.step(2, R.string.c10_li07),
                Block.step(3, R.string.c10_li08),
                Block.figure(R.drawable.fig_35, R.string.c10_alt04, R.string.c10_fig04),
                Block.paragraph(R.string.c10_p04),
                Block.heading2(R.string.c10_h05),
                Block.paragraph(R.string.c10_p05),
                Block.figure(R.drawable.fig_36, R.string.c10_alt05, R.string.c10_fig05),
                Block.heading2(R.string.c10_h06),
                Block.paragraph(R.string.c10_p06),
                Block.figure(R.drawable.fig_37, R.string.c10_alt06, R.string.c10_fig06),
                Block.heading2(R.string.c10_h07),
                Block.bullet(R.string.c10_li09),
                Block.bullet(R.string.c10_li10),
                Block.figure(R.drawable.fig_38, R.string.c10_alt07, R.string.c10_fig07),
                Block.heading2(R.string.c10_h08),
                Block.paragraph(R.string.c10_p07),
                Block.bullet(R.string.c10_li11),
                Block.bullet(R.string.c10_li12),
                Block.bullet(R.string.c10_li13),
                Block.figure(R.drawable.fig_39, R.string.c10_alt08, R.string.c10_fig08),
                Block.heading2(R.string.c10_h09),
                Block.paragraph(R.string.c10_p08),
                Block.figure(R.drawable.fig_40, R.string.c10_alt09, R.string.c10_fig09),
                Block.bullet(R.string.c10_li14),
                Block.bullet(R.string.c10_li15),
                Block.bullet(R.string.c10_li16),
                Block.figure(R.drawable.fig_41, R.string.c10_alt10, R.string.c10_fig10)
        ));
    }

    private static Chapter chapter11() {
        return new Chapter(11, R.string.c11_title, Arrays.asList(
                Block.paragraph(R.string.c11_p01),
                Block.table(new int[]{R.string.c11_t01_h1, R.string.c11_t01_h2},
                new int[][]{{R.string.c11_t01_r1c1, R.string.c11_t01_r1c2},
                        {R.string.c11_t01_r2c1, R.string.c11_t01_r2c2},
                        {R.string.c11_t01_r3c1, R.string.c11_t01_r3c2},
                        {R.string.c11_t01_r4c1, R.string.c11_t01_r4c2},
                        {R.string.c11_t01_r5c1, R.string.c11_t01_r5c2}},
                -1, null)
        ));
    }

    private static Chapter chapter12() {
        return new Chapter(12, R.string.c12_title, Arrays.asList(
                Block.heading3(R.string.c12_h01),
                Block.paragraph(R.string.c12_p01),
                Block.heading3(R.string.c12_h02),
                Block.paragraph(R.string.c12_p02),
                Block.heading3(R.string.c12_h03),
                Block.paragraph(R.string.c12_p03),
                Block.heading3(R.string.c12_h04),
                Block.paragraph(R.string.c12_p04),
                Block.heading3(R.string.c12_h05),
                Block.paragraph(R.string.c12_p05),
                Block.heading3(R.string.c12_h06),
                Block.paragraph(R.string.c12_p06),
                Block.heading3(R.string.c12_h07),
                Block.paragraph(R.string.c12_p07)
        ));
    }

    private static Chapter chapter13() {
        return new Chapter(13, R.string.c13_title, Arrays.asList(
                Block.heading2(R.string.c13_h01),
                Block.table(new int[]{R.string.c13_t01_h1, R.string.c13_t01_h2},
                new int[][]{{R.string.c13_t01_r1c1, R.string.c13_t01_r1c2},
                        {R.string.c13_t01_r2c1, R.string.c13_t01_r2c2},
                        {R.string.c13_t01_r3c1, R.string.c13_t01_r3c2},
                        {R.string.c13_t01_r4c1, R.string.c13_t01_r4c2},
                        {R.string.c13_t01_r5c1, R.string.c13_t01_r5c2},
                        {R.string.c13_t01_r6c1, R.string.c13_t01_r6c2},
                        {R.string.c13_t01_r7c1, R.string.c13_t01_r7c2}},
                -1, null),
                Block.heading2(R.string.c13_h02),
                Block.table(new int[]{R.string.c13_t02_h1, R.string.c13_t02_h2},
                new int[][]{{R.string.c13_t02_r1c1, R.string.c13_t02_r1c2},
                        {R.string.c13_t02_r2c1, R.string.c13_t02_r2c2},
                        {R.string.c13_t02_r3c1, R.string.c13_t02_r3c2},
                        {R.string.c13_t02_r4c1, R.string.c13_t02_r4c2}},
                -1, null),
                Block.heading2(R.string.c13_h03),
                Block.table(new int[]{R.string.c13_t03_h1, R.string.c13_t03_h2},
                new int[][]{{R.string.c13_t03_r1c1, R.string.c13_t03_r1c2},
                        {R.string.c13_t03_r2c1, R.string.c13_t03_r2c2},
                        {R.string.c13_t03_r3c1, R.string.c13_t03_r3c2},
                        {R.string.c13_t03_r4c1, R.string.c13_t03_r4c2},
                        {R.string.c13_t03_r5c1, R.string.c13_t03_r5c2},
                        {R.string.c13_t03_r6c1, R.string.c13_t03_r6c2},
                        {R.string.c13_t03_r7c1, R.string.c13_t03_r7c2},
                        {R.string.c13_t03_r8c1, R.string.c13_t03_r8c2}},
                -1, null)
        ));
    }

}
