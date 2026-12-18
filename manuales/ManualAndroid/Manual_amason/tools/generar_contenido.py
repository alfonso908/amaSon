# -*- coding: utf-8 -*-
"""
Genera los recursos de la app a partir de los dos manuales en Word.

  python tools/generar_contenido.py <manual-usuario.docx> <user-manual.docx>

Escribe:
  app/src/main/res/values/strings.xml        (castellano, idioma por defecto)
  app/src/main/res/values-en/strings.xml     (inglés)
  app/src/main/res/drawable-nodpi/fig_NN.png (capturas)
  app/src/main/java/.../manual/ManualContent.java

Los dos documentos deben tener la misma estructura bloque a bloque.
"""
import os
import re
import sys
import zipfile
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MAIN = os.path.join(ROOT, "app", "src", "main")
PKG = "com.example.manual_amason"

NS = {
    "w": "http://schemas.openxmlformats.org/wordprocessingml/2006/main",
    "r": "http://schemas.openxmlformats.org/officeDocument/2006/relationships",
    "a": "http://schemas.openxmlformats.org/drawingml/2006/main",
    "wp": "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing",
}
W = "{%s}" % NS["w"]

# ---------------------------------------------------------------------------
# Textos de la interfaz (no vienen del manual)
# ---------------------------------------------------------------------------
UI = {
    "app_name": ("Manual de amaSón", "amaSón manual"),
    "logo_desc": ("amaSón, inicio del manual", "amaSón, manual home"),
    "header_manual": ("Manual de usuario", "User manual"),
    "lang_group_desc": ("Idioma", "Language"),
    "lang_es": ("ES", "ES"),
    "lang_en": ("EN", "EN"),
    "lang_es_desc": ("Castellano", "Spanish"),
    "lang_en_desc": ("Inglés", "English"),
    "menu_title": ("Capítulos", "Chapters"),
    "menu_dropdown_label": ("Capítulo", "Chapter"),
    "menu_current": ("Estás aquí", "You are here"),
    "menu_current_state": ("apartado actual", "current section"),
    "chapter_cover": ("Portada", "Cover"),
    "chapter_progress": ("Capítulo %1$d de %2$d", "Chapter %1$d of %2$d"),
    "btn_start": ("Empezar a leer", "Start reading"),
    "btn_next": ("Capítulo siguiente", "Next chapter"),
    "btn_prev": ("Capítulo anterior", "Previous chapter"),
    "btn_back_cover": ("Volver a la portada", "Back to the cover"),
    "btn_go_chapter": ("Ir al capítulo %1$d", "Go to chapter %1$d"),
    "cover_choose": ("Elige un capítulo en el menú o empieza por el principio.",
                     "Pick a chapter from the menu or start from the beginning."),
    "note_note": ("Nota:", "Note:"),
    "note_tip": ("Consejo:", "Tip:"),
    "note_important": ("Importante:", "Important:"),
    "footer_brand": ("amaSón · Paquetería y tienda", "amaSón · Parcel delivery and shop"),
    "footer_info": ("Manual de usuario · Versión 1.0 · Diciembre de 2026",
                    "User manual · Version 1.0 · December 2026"),
    "footer_top": ("Volver arriba", "Back to top"),
    "footer_cover": ("Portada", "Cover"),
    "footer_chapters": ("Capítulos", "Chapters"),
}

COVER_KEYS = ["cover_brand", "cover_tagline", "cover_title", "cover_subtitle",
              "cover_version", "cover_project"]

NOTE_KINDS = {
    "nota": "NOTE", "note": "NOTE",
    "consejo": "TIP", "tip": "TIP",
    "importante": "IMPORTANT", "important": "IMPORTANT",
}


# ---------------------------------------------------------------------------
# Lectura del .docx
# ---------------------------------------------------------------------------
def load_docx(path):
    z = zipfile.ZipFile(path)
    rels = {r.get("Id"): r.get("Target")
            for r in ET.fromstring(z.read("word/_rels/document.xml.rels"))}
    body = ET.fromstring(z.read("word/document.xml")).find("w:body", NS)
    return z, rels, body


def para_text(p, rels):
    """Texto del párrafo con **negrita**, más imagen y texto alternativo si los hay."""
    out, img, alt = [], None, None
    for el in p.iter():
        if el.tag == W + "r":
            t = "".join(x.text or "" for x in el.findall("w:t", NS))
            if not t:
                continue
            bold = el.find("w:rPr/w:b", NS)
            is_bold = bold is not None and bold.get(W + "val") not in ("0", "false")
            out.append("**" + t + "**" if is_bold else t)
        elif el.tag == "{%s}blip" % NS["a"]:
            img = rels.get(el.get("{%s}embed" % NS["r"]))
        elif el.tag == "{%s}docPr" % NS["wp"]:
            alt = el.get("descr") or el.get("title")
    text = "".join(out).replace("****", "")
    return text, img, alt


def para_style(p):
    st = p.find("w:pPr/w:pStyle", NS)
    num = p.find("w:pPr/w:numPr/w:numId", NS)
    return (st.get(W + "val") if st is not None else ""), (num.get(W + "val") if num is not None else None)


def numbering_formats(z):
    try:
        root = ET.fromstring(z.read("word/numbering.xml"))
    except KeyError:
        return {}
    abstract = {}
    for a in root.findall("w:abstractNum", NS):
        lvl = a.find("w:lvl", NS)
        abstract[a.get(W + "abstractNumId")] = lvl.find("w:numFmt", NS).get(W + "val")
    return {n.get(W + "numId"): abstract[n.find("w:abstractNumId", NS).get(W + "val")]
            for n in root.findall("w:num", NS)}


def raw_blocks(path):
    """Lista plana de elementos del documento, en orden."""
    z, rels, body = load_docx(path)
    fmts = numbering_formats(z)
    items = []
    for el in body:
        if el.tag == W + "p":
            text, img, alt = para_text(el, rels)
            style, num_id = para_style(el)
            if img:
                items.append({"t": "img", "src": img, "alt": alt or ""})
            elif text.strip():
                items.append({"t": "p", "style": style, "text": text.strip(),
                              "num": num_id, "fmt": fmts.get(num_id)})
        elif el.tag == W + "tbl":
            rows = []
            for tr in el.findall("w:tr", NS):
                cells = []
                for tc in tr.findall("w:tc", NS):
                    parts = [para_text(p, rels)[0].strip() for p in tc.findall("w:p", NS)]
                    cells.append(" ".join(x for x in parts if x))
                rows.append(cells)
            items.append({"t": "tbl", "rows": rows})
    return z, items


def heading_level(style):
    m = re.search(r"(\d)$", style or "")
    if style and ("tulo" in style or "eading" in style) and m:
        return int(m.group(1))
    return 0


# ---------------------------------------------------------------------------
# Construcción del modelo emparejado ES/EN
# ---------------------------------------------------------------------------
class Model:
    def __init__(self):
        self.strings = []          # (key, es, en)
        self.chapters = []         # [{title: key, blocks: [java expr]}]

    def s(self, key, es, en):
        self.strings.append((key, es, en))
        return "R.string." + key


def build(es_items, en_items):
    assert len(es_items) == len(en_items), "Los manuales no tienen la misma estructura"
    m = Model()

    # Portada: todo lo que hay antes del primer Título 1
    first_h1 = next(i for i, it in enumerate(es_items)
                    if it["t"] == "p" and heading_level(it["style"]) == 1)
    cover = [(a["text"], b["text"]) for a, b in zip(es_items[:first_h1], en_items[:first_h1])
             if a["t"] == "p"]
    for key, (es, en) in zip(COVER_KEYS, cover):
        m.s(key, es.replace("**", ""), en.replace("**", ""))

    chapter = None
    counters = {}
    step_list, step_no = None, 0
    i = first_h1
    figure = 0

    def key(kind):
        n = counters.get(kind, 0) + 1
        counters[kind] = n
        return "c%02d_%s%02d" % (len(m.chapters), kind, n)

    while i < len(es_items):
        a, b = es_items[i], en_items[i]
        assert a["t"] == b["t"], "Bloque distinto en la posición %d" % i
        add = chapter["blocks"].append if chapter else None

        if a["t"] == "p":
            level = heading_level(a["style"])
            is_list = a["num"] is not None
            if not is_list or a["fmt"] != "decimal" or a["num"] != step_list:
                step_list, step_no = None, 0

            if level == 1:
                chapter = {"title": None, "blocks": []}
                m.chapters.append(chapter)
                counters = {}
                chapter["title"] = m.s("c%02d_title" % len(m.chapters), a["text"], b["text"])
            elif level in (2, 3):
                add("Block.heading%d(%s)" % (level, m.s(key("h"), a["text"], b["text"])))
            elif is_list and a["fmt"] == "decimal":
                if step_list != a["num"]:
                    step_list, step_no = a["num"], 0
                step_no += 1
                add("Block.step(%d, %s)" % (step_no, m.s(key("li"), a["text"], b["text"])))
            elif is_list:
                add("Block.bullet(%s)" % m.s(key("li"), a["text"], b["text"]))
            elif a["text"].startswith("* "):
                add("Block.footnote(%s)" % m.s(key("p"), a["text"], b["text"]))
            else:
                add("Block.paragraph(%s)" % m.s(key("p"), a["text"], b["text"]))

        elif a["t"] == "img":
            step_list, step_no = None, 0
            figure += 1
            num = int(re.search(r"(\d+)", os.path.basename(a["src"])).group(1))
            alt = m.s(key("alt"), a["alt"], b["alt"])
            cap = "0"
            nxt_a, nxt_b = es_items[i + 1], en_items[i + 1]
            if nxt_a["t"] == "p" and re.match(r"^(Figura|Figure)\s+\d+", nxt_a["text"]):
                cap = m.s(key("fig"), nxt_a["text"], nxt_b["text"])
                i += 1
            add("Block.figure(R.drawable.fig_%02d, %s, %s)" % (num, alt, cap))

        elif a["t"] == "tbl":
            step_list, step_no = None, 0
            rows_a, rows_b = a["rows"], b["rows"]
            if len(rows_a) == 1 and len(rows_a[0]) == 1:
                ta, tb = rows_a[0][0], rows_b[0][0]
                ma = re.match(r"^\*\*([^*:]+):\s*\*\*\s*", ta)
                mb = re.match(r"^\*\*([^*:]+):\s*\*\*\s*", tb)
                kind = NOTE_KINDS.get(ma.group(1).strip().lower(), "NOTE")
                add("Block.note(Block.NoteKind.%s, %s)" % (
                    kind, m.s(key("note"), ta[ma.end():], tb[mb.end():])))
            else:
                tkey = key("t")
                header = [m.s("%s_h%d" % (tkey, c + 1), x.replace("**", ""), y.replace("**", ""))
                          for c, (x, y) in enumerate(zip(rows_a[0], rows_b[0]))]
                rows = []
                for r, (ra, rb) in enumerate(zip(rows_a[1:], rows_b[1:])):
                    rows.append([m.s("%s_r%dc%d" % (tkey, r + 1, c + 1), x, y)
                                 for c, (x, y) in enumerate(zip(ra, rb))])
                # La tabla de perfiles enlaza cada fila con su capítulo
                link_col, targets = -1, None
                last_head = rows_a[0][-1].replace("*", "").strip().lower()
                if last_head in ("capítulo", "chapter"):
                    link_col = len(rows_a[0]) - 1
                    targets = [int(re.match(r"\d+", ra[-1]).group(0)) for ra in rows_a[1:]]
                add("Block.table(new int[]{%s},\n                new int[][]{%s},\n                %d, %s)" % (
                    ", ".join(header),
                    ",\n                        ".join("{" + ", ".join(rw) + "}" for rw in rows),
                    link_col,
                    "new int[]{%s}" % ", ".join(map(str, targets)) if targets else "null"))
        i += 1
    return m


# ---------------------------------------------------------------------------
# Escritura
# ---------------------------------------------------------------------------
def android_escape(text):
    s = text.replace("\\", "\\\\").replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    s = s.replace("'", "\\'").replace('"', '\\"')
    s = re.sub(r"\s+", " ", s).strip()
    if s[:1] in ("@", "?"):
        s = "\\" + s
    # **negrita** -> <b>negrita</b>
    s = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", s)
    return s.replace("**", "")


def write_strings(m, lang_index, path):
    lines = ['<?xml version="1.0" encoding="utf-8"?>',
             "<!-- Generado por tools/generar_contenido.py a partir del manual en Word.",
             "     Los textos de la interfaz están al principio. -->",
             "<resources>",
             "    <!-- Interfaz -->"]
    for k, pair in UI.items():
        v = android_escape(pair[lang_index])
        fmt = ' formatted="false"' if "%" in v and "$" not in v else ""
        lines.append('    <string name="%s"%s>%s</string>' % (k, fmt, v))
    lines.append("")
    lines.append("    <!-- Contenido del manual -->")
    last_ch = None
    for k, es, en in m.strings:
        ch = k[:3]
        if ch != last_ch and k.startswith("c"):
            lines.append("")
            last_ch = ch
        v = android_escape((es, en)[lang_index])
        fmt = ' formatted="false"' if "%" in v else ""
        lines.append('    <string name="%s"%s>%s</string>' % (k, fmt, v))
    lines.append("</resources>")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


def write_java(m, path):
    out = ["package %s.manual;" % PKG, "",
           "import %s.R;" % PKG, "",
           "import java.util.ArrayList;",
           "import java.util.Arrays;",
           "import java.util.Collections;",
           "import java.util.List;", "",
           "/**",
           " * Contenido del manual: capítulos y bloques que apuntan a recursos de strings.xml.",
           " * Generado por tools/generar_contenido.py. No lo edites a mano.",
           " */",
           "public final class ManualContent {", "",
           "    private static List<Chapter> chapters;", "",
           "    private ManualContent() {", "    }", "",
           "    /** Capítulos en orden. El primero (índice 0) es la portada. */",
           "    public static synchronized List<Chapter> chapters() {",
           "        if (chapters == null) {",
           "            List<Chapter> list = new ArrayList<>();",
           "            list.add(Chapter.cover(R.string.chapter_cover));"]
    for n in range(1, len(m.chapters) + 1):
        out.append("            list.add(chapter%02d());" % n)
    out += ["            chapters = Collections.unmodifiableList(list);",
            "        }", "        return chapters;", "    }", ""]
    for n, ch in enumerate(m.chapters, 1):
        out.append("    private static Chapter chapter%02d() {" % n)
        out.append("        return new Chapter(%d, %s, Arrays.asList(" % (n, ch["title"]))
        out.append(",\n".join("                " + b for b in ch["blocks"]))
        out.append("        ));")
        out.append("    }")
        out.append("")
    out.append("}")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")


def copy_images(z, path):
    os.makedirs(path, exist_ok=True)
    for name in z.namelist():
        mt = re.match(r"word/media/image(\d+)\.png$", name)
        if mt:
            with open(os.path.join(path, "fig_%02d.png" % int(mt.group(1))), "wb") as f:
                f.write(z.read(name))


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    z_es, es_items = raw_blocks(sys.argv[1])
    _, en_items = raw_blocks(sys.argv[2])
    m = build(es_items, en_items)
    write_strings(m, 0, os.path.join(MAIN, "res", "values", "strings.xml"))
    write_strings(m, 1, os.path.join(MAIN, "res", "values-en", "strings.xml"))
    write_java(m, os.path.join(MAIN, "java", *PKG.split("."), "manual", "ManualContent.java"))
    copy_images(z_es, os.path.join(MAIN, "res", "drawable-nodpi"))
    print("Capítulos: %d · textos: %d" % (len(m.chapters), len(m.strings) + len(UI)))


if __name__ == "__main__":
    main()
