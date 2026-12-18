package com.example.manual_amason;

import android.os.Bundle;
import android.view.KeyEvent;
import android.view.View;
import android.widget.ArrayAdapter;

import androidx.activity.EdgeToEdge;
import androidx.annotation.NonNull;
import androidx.annotation.Nullable;
import androidx.appcompat.app.AppCompatActivity;
import androidx.appcompat.app.AppCompatDelegate;
import androidx.core.graphics.Insets;
import androidx.core.os.ConfigurationCompat;
import androidx.core.os.LocaleListCompat;
import androidx.core.view.ViewCompat;
import androidx.core.view.WindowInsetsCompat;

import com.example.manual_amason.databinding.ActivityMainBinding;
import com.example.manual_amason.databinding.ItemChapterMenuBinding;
import com.example.manual_amason.databinding.LayoutChapterBinding;
import com.example.manual_amason.manual.Chapter;
import com.example.manual_amason.manual.ManualContent;
import com.example.manual_amason.manual.ManualRenderer;

import java.util.ArrayList;
import java.util.List;
import java.util.Locale;

/**
 * Manual de usuario de amaSón.
 * En pantallas de 900 dp o más el menú de capítulos es lateral; por debajo, un desplegable
 * (se elige con res/layout-w900dp/activity_main.xml).
 */
public class MainActivity extends AppCompatActivity {

    private static final String STATE_CHAPTER = "chapter";
    private static final String LANG_ES = "es";
    private static final String LANG_EN = "en";

    private ActivityMainBinding binding;
    private ManualRenderer renderer;
    private List<Chapter> chapters;
    private final List<ItemChapterMenuBinding> menuItems = new ArrayList<>();
    private int current;

    @Override
    protected void onCreate(@Nullable Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        EdgeToEdge.enable(this);
        binding = ActivityMainBinding.inflate(getLayoutInflater());
        setContentView(binding.getRoot());
        ViewCompat.setOnApplyWindowInsetsListener(binding.main, (v, insets) -> {
            Insets bars = insets.getInsets(WindowInsetsCompat.Type.systemBars()
                    | WindowInsetsCompat.Type.displayCutout());
            v.setPadding(bars.left, bars.top, bars.right, bars.bottom);
            return insets;
        });

        chapters = ManualContent.chapters();
        renderer = new ManualRenderer(this, index -> showChapter(index, true));
        current = savedInstanceState != null ? savedInstanceState.getInt(STATE_CHAPTER, 0) : 0;
        current = Math.max(0, Math.min(current, chapters.size() - 1));

        setupHeader();
        setupChapterMenu();
        setupNavigation();
        setupFooter();
        showChapter(current, false);
    }

    @Override
    protected void onSaveInstanceState(@NonNull Bundle outState) {
        super.onSaveInstanceState(outState);
        outState.putInt(STATE_CHAPTER, current);
    }

    // ------------------------------------------------------------------ cabecera

    private void setupHeader() {
        binding.header.logo.setOnClickListener(v -> showChapter(0, true));

        String language = currentLanguage();
        binding.header.languageGroup.check(LANG_EN.equals(language)
                ? R.id.buttonEn : R.id.buttonEs);
        binding.header.languageGroup.addOnButtonCheckedListener((group, checkedId, isChecked) -> {
            if (!isChecked) {
                return;
            }
            String selected = checkedId == R.id.buttonEn ? LANG_EN : LANG_ES;
            if (!selected.equals(currentLanguage())) {
                // AppCompat guarda el idioma elegido y recrea la actividad con los nuevos textos
                AppCompatDelegate.setApplicationLocales(LocaleListCompat.forLanguageTags(selected));
            }
        });
    }

    private String currentLanguage() {
        Locale locale = ConfigurationCompat.getLocales(getResources().getConfiguration()).get(0);
        return locale != null && LANG_EN.equals(locale.getLanguage()) ? LANG_EN : LANG_ES;
    }

    // ------------------------------------------------------- menú de capítulos

    private void setupChapterMenu() {
        // Pantalla ancha: menú lateral
        if (binding.chapterMenu != null) {
            for (int i = 0; i < chapters.size(); i++) {
                final int index = i;
                ItemChapterMenuBinding item =
                        ItemChapterMenuBinding.inflate(getLayoutInflater(), binding.chapterMenu, true);
                item.title.setText(chapters.get(i).title);
                item.root.setOnClickListener(v -> showChapter(index, true));
                menuItems.add(item);
            }
        }

        // Pantalla estrecha: desplegable
        if (binding.chapterDropdown != null) {
            List<CharSequence> titles = new ArrayList<>();
            for (Chapter chapter : chapters) {
                titles.add(getText(chapter.title));
            }
            ArrayAdapter<CharSequence> adapter =
                    new ArrayAdapter<>(this, R.layout.item_dropdown, R.id.text, titles);
            binding.chapterDropdown.setAdapter(adapter);
            binding.chapterDropdown.setOnItemClickListener(
                    (parent, view, position, id) -> showChapter(position, true));
            // Con teclado: Intro o espacio abren la lista
            binding.chapterDropdown.setOnKeyListener((v, keyCode, event) -> {
                boolean open = keyCode == KeyEvent.KEYCODE_ENTER
                        || keyCode == KeyEvent.KEYCODE_DPAD_CENTER
                        || keyCode == KeyEvent.KEYCODE_SPACE
                        || keyCode == KeyEvent.KEYCODE_NUMPAD_ENTER;
                if (open && event.getAction() == KeyEvent.ACTION_UP) {
                    binding.chapterDropdown.showDropDown();
                    return true;
                }
                return open;
            });
        }
    }

    // ------------------------------------------------------- anterior/siguiente

    private void setupNavigation() {
        LayoutChapterBinding chapter = binding.chapter;
        chapter.buttonPrev.setOnClickListener(v -> {
            if (current > 0) {
                showChapter(current - 1, true);
            }
        });
        chapter.buttonNext.setOnClickListener(v ->
                showChapter(current < chapters.size() - 1 ? current + 1 : 0, true));
    }

    // ------------------------------------------------------------------- pie

    private void setupFooter() {
        binding.footer.footerTop.setText(ManualRenderer.underline(getText(R.string.footer_top)));
        binding.footer.footerCover.setText(ManualRenderer.underline(getText(R.string.footer_cover)));
        binding.footer.footerChapters.setText(
                ManualRenderer.underline(getText(R.string.footer_chapters)));

        binding.footer.footerTop.setOnClickListener(v -> binding.scroll.smoothScrollTo(0, 0));
        binding.footer.footerCover.setOnClickListener(v -> showChapter(0, true));
        binding.footer.footerChapters.setOnClickListener(v -> {
            if (!menuItems.isEmpty()) {
                menuItems.get(current).root.requestFocus();
            } else if (binding.chapterDropdown != null) {
                binding.scroll.smoothScrollTo(0, 0);
                binding.chapterDropdown.requestFocus();
                binding.chapterDropdown.showDropDown();
            }
        });
    }

    // -------------------------------------------------------------- capítulos

    private void showChapter(int index, boolean fromUser) {
        current = index;
        Chapter chapter = chapters.get(index);
        LayoutChapterBinding view = binding.chapter;
        int last = chapters.size() - 1;

        // Título y posición
        if (chapter.isCover()) {
            view.chapterLabel.setVisibility(View.GONE);
            view.chapterTitle.setText(R.string.cover_title);
        } else {
            view.chapterLabel.setVisibility(View.VISIBLE);
            view.chapterLabel.setText(getString(R.string.chapter_progress, index, last));
            view.chapterTitle.setText(chapter.title);
        }
        setTitle(chapter.isCover() ? getText(R.string.app_name) : getText(chapter.title));

        // Contenido
        view.content.removeAllViews();
        if (chapter.isCover()) {
            renderer.renderCover(view.content, chapters);
        } else {
            renderer.render(view.content, chapter);
        }

        // Botones: el principal (lima) siempre lleva hacia delante
        view.buttonPrev.setEnabled(index > 0);
        if (chapter.isCover()) {
            view.buttonNext.setText(R.string.btn_start);
        } else if (index == last) {
            view.buttonNext.setText(R.string.btn_back_cover);
        } else {
            view.buttonNext.setText(R.string.btn_next);
        }

        // Menú: apartado actual en verde oscuro y con el texto "Estás aquí"
        for (int i = 0; i < menuItems.size(); i++) {
            ItemChapterMenuBinding item = menuItems.get(i);
            boolean selected = i == index;
            item.root.setSelected(selected);
            item.current.setVisibility(selected ? View.VISIBLE : View.GONE);
            ViewCompat.setStateDescription(item.root,
                    selected ? getString(R.string.menu_current_state) : null);
        }
        if (binding.chapterDropdown != null) {
            binding.chapterDropdown.setText(getText(chapter.title), false);
        }

        if (fromUser) {
            binding.scroll.scrollTo(0, 0);
            view.chapterTitle.sendAccessibilityEvent(
                    android.view.accessibility.AccessibilityEvent.TYPE_VIEW_FOCUSED);
        }
    }
}
