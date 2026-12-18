package com.example.manual_amason.manual;

import android.content.Context;
import android.graphics.Typeface;
import android.text.SpannableString;
import android.text.SpannableStringBuilder;
import android.text.Spanned;
import android.text.style.StyleSpan;
import android.text.style.UnderlineSpan;
import android.view.LayoutInflater;
import android.view.View;
import android.view.ViewGroup;
import android.widget.LinearLayout;

import androidx.annotation.ColorRes;
import androidx.annotation.NonNull;
import androidx.annotation.StringRes;
import androidx.core.content.ContextCompat;

import com.example.manual_amason.R;
import com.example.manual_amason.databinding.ItemBulletBinding;
import com.example.manual_amason.databinding.ItemCoverBinding;
import com.example.manual_amason.databinding.ItemFigureBinding;
import com.example.manual_amason.databinding.ItemFootnoteBinding;
import com.example.manual_amason.databinding.ItemHeading2Binding;
import com.example.manual_amason.databinding.ItemHeading3Binding;
import com.example.manual_amason.databinding.ItemIndexLinkBinding;
import com.example.manual_amason.databinding.ItemNoteBinding;
import com.example.manual_amason.databinding.ItemParagraphBinding;
import com.example.manual_amason.databinding.ItemSectionCardBinding;
import com.example.manual_amason.databinding.ItemStepBinding;
import com.example.manual_amason.databinding.ItemTableBinding;
import com.example.manual_amason.databinding.ItemTableDetailBinding;
import com.example.manual_amason.databinding.ItemTableRowBinding;

import java.util.List;

/**
 * Convierte los bloques de un capítulo en vistas. Cada apartado (título 2)
 * va en su propia tarjeta blanca.
 */
public final class ManualRenderer {

    /** Abre un capítulo cuando el usuario pulsa un enlace del contenido. */
    public interface Navigator {
        void openChapter(int index);
    }

    private final Context context;
    private final LayoutInflater inflater;
    private final Navigator navigator;

    public ManualRenderer(@NonNull Context context, @NonNull Navigator navigator) {
        this.context = context;
        this.inflater = LayoutInflater.from(context);
        this.navigator = navigator;
    }

    // ------------------------------------------------------------------ portada

    public void renderCover(@NonNull LinearLayout container, @NonNull List<Chapter> chapters) {
        ItemCoverBinding cover = ItemCoverBinding.inflate(inflater, container, true);
        for (int i = 1; i < chapters.size(); i++) {
            final int index = i;
            ItemIndexLinkBinding link = ItemIndexLinkBinding.inflate(inflater, cover.index, true);
            link.link.setText(underline(context.getText(chapters.get(i).title)));
            link.link.setOnClickListener(v -> navigator.openChapter(index));
        }
    }

    // ---------------------------------------------------------------- capítulos

    public void render(@NonNull LinearLayout container, @NonNull Chapter chapter) {
        LinearLayout section = null;
        for (Block block : chapter.blocks) {
            if (section == null || block.type == Block.Type.HEADING2) {
                section = ItemSectionCardBinding.inflate(inflater, container, true).body;
            }
            View added = addBlock(section, block);
            if (section.getChildCount() == 1) {
                removeTopMargin(added);
            }
        }
    }

    private View addBlock(LinearLayout parent, Block block) {
        switch (block.type) {
            case HEADING2: {
                ItemHeading2Binding b = ItemHeading2Binding.inflate(inflater, parent, true);
                b.text.setText(block.text);
                return b.getRoot();
            }
            case HEADING3: {
                ItemHeading3Binding b = ItemHeading3Binding.inflate(inflater, parent, true);
                b.text.setText(block.text);
                return b.getRoot();
            }
            case PARAGRAPH: {
                ItemParagraphBinding b = ItemParagraphBinding.inflate(inflater, parent, true);
                b.text.setText(context.getText(block.text));
                return b.getRoot();
            }
            case FOOTNOTE: {
                ItemFootnoteBinding b = ItemFootnoteBinding.inflate(inflater, parent, true);
                b.text.setText(context.getText(block.text));
                return b.getRoot();
            }
            case BULLET: {
                ItemBulletBinding b = ItemBulletBinding.inflate(inflater, parent, true);
                b.text.setText(context.getText(block.text));
                return b.getRoot();
            }
            case STEP: {
                ItemStepBinding b = ItemStepBinding.inflate(inflater, parent, true);
                b.number.setText(String.valueOf(block.number));
                b.text.setText(context.getText(block.text));
                return b.getRoot();
            }
            case FIGURE:
                return addFigure(parent, block);
            case NOTE:
                return addNote(parent, block);
            case TABLE:
                return addTable(parent, block);
            default:
                throw new IllegalArgumentException("Tipo de bloque desconocido: " + block.type);
        }
    }

    private View addFigure(LinearLayout parent, Block block) {
        ItemFigureBinding b = ItemFigureBinding.inflate(inflater, parent, true);
        b.image.setImageResource(block.image);
        // Texto alternativo de la captura
        b.image.setContentDescription(context.getString(block.text));
        if (block.caption != 0) {
            b.caption.setText(block.caption);
        } else {
            b.caption.setVisibility(View.GONE);
        }
        return b.getRoot();
    }

    private View addNote(LinearLayout parent, Block block) {
        ItemNoteBinding b = ItemNoteBinding.inflate(inflater, parent, true);
        @StringRes int label;
        @ColorRes int background;
        @ColorRes int stripe;
        Block.NoteKind kind = block.noteKind == null ? Block.NoteKind.NOTE : block.noteKind;
        switch (kind) {
            case IMPORTANT:
                // Avisos: fondo melocotón
                label = R.string.note_important;
                background = R.color.peach;
                stripe = R.color.error;
                break;
            case TIP:
                label = R.string.note_tip;
                background = R.color.green_very_light;
                stripe = R.color.green_dark;
                break;
            case NOTE:
            default:
                label = R.string.note_note;
                background = R.color.green_very_light;
                stripe = R.color.green_medium;
                break;
        }
        b.card.setCardBackgroundColor(ContextCompat.getColor(context, background));
        b.stripe.setBackgroundColor(ContextCompat.getColor(context, stripe));

        // La etiqueta ("Nota:", "Importante:"...) va siempre escrita, no solo con el color
        SpannableStringBuilder text = new SpannableStringBuilder();
        text.append(context.getText(label), new StyleSpan(Typeface.BOLD), Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        text.append(' ');
        text.append(context.getText(block.text));
        b.text.setText(text);
        return b.getRoot();
    }

    private View addTable(LinearLayout parent, Block block) {
        ItemTableBinding table = ItemTableBinding.inflate(inflater, parent, true);
        int[] header = block.tableHeader;
        int[][] rows = block.tableRows;
        if (header == null || rows == null) {
            return table.getRoot();
        }
        for (int r = 0; r < rows.length; r++) {
            int[] row = rows[r];
            ItemTableRowBinding rowBinding = ItemTableRowBinding.inflate(inflater, table.rows, true);
            rowBinding.title.setText(context.getText(row[0]));
            for (int c = 1; c < row.length; c++) {
                ItemTableDetailBinding detail =
                        ItemTableDetailBinding.inflate(inflater, rowBinding.details, true);
                detail.label.setText(header[c]);
                if (c == block.linkColumn && block.linkTargets != null) {
                    final int target = block.linkTargets[r];
                    detail.value.setVisibility(View.GONE);
                    detail.link.setVisibility(View.VISIBLE);
                    detail.link.setText(underline(context.getText(row[c])));
                    detail.link.setContentDescription(
                            context.getString(R.string.btn_go_chapter, target));
                    detail.link.setOnClickListener(v -> navigator.openChapter(target));
                } else {
                    detail.value.setText(context.getText(row[c]));
                }
            }
        }
        return table.getRoot();
    }

    // ------------------------------------------------------------------ ayudas

    /** Los enlaces van subrayados. */
    public static CharSequence underline(CharSequence text) {
        SpannableString s = new SpannableString(text);
        s.setSpan(new UnderlineSpan(), 0, s.length(), Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        return s;
    }

    private static void removeTopMargin(View view) {
        ViewGroup.LayoutParams lp = view.getLayoutParams();
        if (lp instanceof ViewGroup.MarginLayoutParams) {
            ((ViewGroup.MarginLayoutParams) lp).topMargin = 0;
            view.setLayoutParams(lp);
        }
    }
}
