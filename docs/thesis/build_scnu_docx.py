# -*- coding: utf-8 -*-
r"""SCNU School of Artificial Intelligence Undergraduate Thesis DOCX Builder (v2.0).

Strictly implements SCNU Annex 3 (撰写基本规范) & Annex 4 (人工智能学院格式模板):
  - Section 1: Official AI College Cover Page (SCNU crest logo, no header/footer)
  - Section 2: Front Matter with odd/even headers & uppercase Roman pagination (I, II, III)
      * Chinese Title (2号黑体) + 摘  要 (小二黑体) + body (小四宋体 1.5x) + 关键词
      * English Title (2号 TNR) + ABSTRACT (小二 TNR) + body (小四 TNR 1.5x) + Key Words
      * 目  录 (小二黑体) + real Word TOC field (\o "1-3" \h \z \u) + 1.25x entries
  - Section 3: Main Body + References + Acknowledgments with odd/even headers & Arabic
    pagination restarting at 1:
      * Native Heading 1 (小二 18pt 黑体居中, page-break-before), Heading 2 (小三 15pt
        黑体左顶格), Heading 3 (四号 14pt 黑体左顶格)
      * Body: 小四 12pt 宋体 + Times New Roman, 2-char first-line indent, justify, 1.5x
      * Real Word SEQ refnum + Bookmark (_Ref_N) in References (五号 10.5pt 1.5x, hanging)
      * Real Word superscript REF cross-reference fields in body prose ([1], [2-4], [6,7])
      * Three-line academic tables (三线表, 五号 single spacing, 3pt before/after, tblHeader)
      * Centered numbered equations with right-aligned tags (6-1)..(6-4)
      * All 21 figures embedded cleanly (3 Chapter 4 300-DPI PNGs + 18 Chapter 5 optimized
        high-quality JPEGs so total .docx stays < 10 MB, well below Gezida 30 MB limit)
  - Also builds companion clean .docx files for the Midterm Self-Evaluation Table and
    Compliance Audit Report.
  - Runs comprehensive post-build XML & integrity assertions before exiting.
"""

import os
import re
import sys
import glob
import zipfile
import subprocess
from pathlib import Path

from docx import Document
from docx.shared import Cm, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_ALIGN_VERTICAL
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import qn, nsdecls

# ==============================================================================
# Configuration (change THESIS_TITLE_CN here if reverting to Gezida registered title)
# ==============================================================================
BASE_DIR = Path(r"E:\Uni-Emo-Reg_Sys\docs\thesis")
FIG_DIR = BASE_DIR / "figures"
CACHE_DIR = BASE_DIR / "_embed_cache"
PY39_EXE = r"C:\Users\hyr\AppData\Local\Programs\Python\Python39\python.exe"

THESIS_MD = BASE_DIR / "中期论文初稿参考_基于Unity的情绪交互调控场景设计与实现.md"
THESIS_DOCX = BASE_DIR / "中期论文初稿参考_基于Unity的情绪交互调控场景设计与实现.docx"

CHECKLIST_MD = BASE_DIR / "中期检查进展自评与核查简表.md"
CHECKLIST_DOCX = BASE_DIR / "中期检查进展自评与核查简表.docx"

AUDIT_MD = BASE_DIR / "中期报告规范性与导师批注逐项核查报告.md"
AUDIT_DOCX = BASE_DIR / "中期报告规范性与导师批注逐项核查报告.docx"

THESIS_TITLE_CN = "基于Unity的情绪交互调控场景设计与实现"
THESIS_TITLE_EN = "DESIGN AND IMPLEMENTATION OF AN INTERACTIVE EMOTION REGULATION SCENE SYSTEM BASED ON UNITY"
ADVISOR_NAME = "黎肯迪"
STUDENT_NAME = "刘湘荣"
STUDENT_ID = "20232005072"
COLLEGE_NAME = "人工智能学院"
MAJOR_NAME = "软件工程"
GRAD_DATE = "2027年6月"
ODD_HEADER_TEXT = "华南师范大学本科毕业论文（设计）"

BLACK = RGBColor(0x00, 0x00, 0x00)


# ==============================================================================
# Image Optimizer (converts heavy 1080p Chapter 5 PNGs to crisp 1440px Q92 JPEGs
# inside _embed_cache/ so .docx stays ~5-8 MB while originals stay untouched)
# ==============================================================================
def prepare_embedded_images():
    CACHE_DIR.mkdir(parents=True, exist_ok=True)
    helper = r"""
import os, glob
from PIL import Image

fig_dir = r'E:\Uni-Emo-Reg_Sys\docs\thesis\figures'
cache_dir = r'E:\Uni-Emo-Reg_Sys\docs\thesis\_embed_cache'
os.makedirs(cache_dir, exist_ok=True)
for src in sorted(glob.glob(os.path.join(fig_dir, 'fig_5_*.png'))):
    base = os.path.splitext(os.path.basename(src))[0] + '.jpg'
    dst = os.path.join(cache_dir, base)
    if os.path.exists(dst) and os.path.getmtime(dst) >= os.path.getmtime(src):
        continue
    im = Image.open(src).convert('RGB')
    if im.width > 1440:
        nh = int(round(im.height * 1440 / im.width))
        im = im.resize((1440, nh), Image.Resampling.LANCZOS)
    im.save(dst, format='JPEG', quality=92, optimize=True, subsampling=0)
print('IMAGE_CACHE_READY')
"""
    res = subprocess.run([PY39_EXE, "-c", helper], capture_output=True, text=True, check=True)
    if "IMAGE_CACHE_READY" not in res.stdout:
        raise RuntimeError(f"Image cache optimization failed: {res.stderr}")


def resolve_embed_path(rel_path: str) -> Path:
    src = (BASE_DIR / rel_path).resolve()
    if not src.exists():
        raise FileNotFoundError(f"Missing thesis figure: {src}")
    if src.name.startswith("fig_5_") and src.suffix.lower() == ".png":
        cached = CACHE_DIR / (src.stem + ".jpg")
        if cached.exists():
            return cached
    return src


# ==============================================================================
# Low-level OOXML & Typography Helpers
# ==============================================================================
def set_run_font(run, cn_font="宋体", en_font="Times New Roman", size_pt=12.0,
                 bold=False, italic=False, superscript=False, subscript=False, color=BLACK):
    run.font.name = en_font
    run.font.size = Pt(size_pt)
    run.bold = bold
    run.italic = italic
    if color is not None:
        run.font.color.rgb = color
    rPr = run._r.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = OxmlElement("w:rFonts")
        rPr.insert(0, rFonts)
    rFonts.set(qn("w:ascii"), en_font)
    rFonts.set(qn("w:hAnsi"), en_font)
    rFonts.set(qn("w:eastAsia"), cn_font)
    rFonts.set(qn("w:cs"), en_font)
    if superscript:
        va = OxmlElement("w:vertAlign")
        va.set(qn("w:val"), "superscript")
        rPr.append(va)
    elif subscript:
        va = OxmlElement("w:vertAlign")
        va.set(qn("w:val"), "subscript")
        rPr.append(va)


def set_para_spacing(para, line_mult=1.5, before_pt=0, after_pt=0,
                     first_line_chars=0, hanging_cm=0, left_cm=0, align=WD_ALIGN_PARAGRAPH.JUSTIFY):
    pf = para.paragraph_format
    pf.line_spacing = line_mult
    pf.space_before = Pt(before_pt)
    pf.space_after = Pt(after_pt)
    para.alignment = align
    pPr = para._p.get_or_add_pPr()
    ind = pPr.find(qn("w:ind"))
    if ind is not None:
        pPr.remove(ind)
    if hanging_cm > 0:
        pf.left_indent = Cm(hanging_cm)
        pf.first_line_indent = Cm(-hanging_cm)
    elif left_cm > 0:
        pf.left_indent = Cm(left_cm)
    elif first_line_chars > 0:
        ind = OxmlElement("w:ind")
        ind.set(qn("w:firstLineChars"), str(int(first_line_chars * 100)))
        ind.set(qn("w:firstLine"), str(int(first_line_chars * 240)))
        pPr.append(ind)


def set_para_bottom_border(para, sz="6", color="000000"):
    pPr = para._p.get_or_add_pPr()
    pBdr = parse_xml(
        f'<w:pBdr {nsdecls("w")}>'
        f'<w:bottom w:val="single" w:sz="{sz}" w:space="4" w:color="{color}"/>'
        f'</w:pBdr>'
    )
    pPr.append(pBdr)


def enable_even_odd_and_update_fields(doc: Document):
    settings = doc.settings.element
    if settings.find(qn("w:evenAndOddHeaders")) is None:
        settings.append(OxmlElement("w:evenAndOddHeaders"))
    if settings.find(qn("w:updateFields")) is None:
        uf = OxmlElement("w:updateFields")
        uf.set(qn("w:val"), "true")
        settings.append(uf)


def set_section_page_num_format(section, fmt="decimal", start=None):
    sectPr = section._sectPr
    for old in sectPr.findall(qn("w:pgNumType")):
        sectPr.remove(old)
    pg = OxmlElement("w:pgNumType")
    pg.set(qn("w:fmt"), fmt)
    if start is not None:
        pg.set(qn("w:start"), str(start))
    sectPr.append(pg)


def make_rpr_xml(size_pt=12.0, cn_font="宋体", en_font="Times New Roman",
                 bold=False, italic=False, superscript=False):
    sz = int(round(size_pt * 2))
    parts = [
        f'<w:rPr {nsdecls("w")}>',
        f'<w:rFonts w:ascii="{en_font}" w:hAnsi="{en_font}" w:eastAsia="{cn_font}" w:cs="{en_font}"/>',
    ]
    if bold:
        parts.append("<w:b/>")
    if italic:
        parts.append("<w:i/>")
    parts.append('<w:color w:val="000000"/>')
    parts.append(f'<w:sz w:val="{sz}"/><w:szCs w:val="{sz}"/>')
    if superscript:
        parts.append('<w:vertAlign w:val="superscript"/>')
    parts.append("</w:rPr>")
    return "".join(parts)


def append_field(para, instr: str, display: str, size_pt=12.0,
                 cn_font="宋体", en_font="Times New Roman", superscript=False):
    rpr = make_rpr_xml(size_pt=size_pt, cn_font=cn_font, en_font=en_font, superscript=superscript)
    p_el = para._p
    for frag in [
        f'<w:r {nsdecls("w")}>{rpr}<w:fldChar w:fldCharType="begin"/></w:r>',
        f'<w:r {nsdecls("w")}>{rpr}<w:instrText xml:space="preserve">{instr}</w:instrText></w:r>',
        f'<w:r {nsdecls("w")}>{rpr}<w:fldChar w:fldCharType="separate"/></w:r>',
        f'<w:r {nsdecls("w")}>{rpr}<w:t xml:space="preserve">{display}</w:t></w:r>',
        f'<w:r {nsdecls("w")}>{rpr}<w:fldChar w:fldCharType="end"/></w:r>',
    ]:
        p_el.append(parse_xml(frag))


def append_bookmarked_seq(para, bm_id: int, bm_name: str, number: int, size_pt=10.5):
    p_el = para._p
    rpr = make_rpr_xml(size_pt=size_pt)
    p_el.append(parse_xml(f'<w:r {nsdecls("w")}>{rpr}<w:t xml:space="preserve">[</w:t></w:r>'))
    bm_start = OxmlElement("w:bookmarkStart")
    bm_start.set(qn("w:id"), str(bm_id))
    bm_start.set(qn("w:name"), bm_name)
    p_el.append(bm_start)
    append_field(para, r" SEQ refnum \* ARABIC ", str(number), size_pt=size_pt)
    bm_end = OxmlElement("w:bookmarkEnd")
    bm_end.set(qn("w:id"), str(bm_id))
    p_el.append(bm_end)
    p_el.append(parse_xml(f'<w:r {nsdecls("w")}>{rpr}<w:t xml:space="preserve">] </w:t></w:r>'))


def append_citation_group(para, spec: str, size_pt=12.0):
    """Render [1], [2-4], [6,7], [26,32-34] as live superscript Word REF fields."""
    r = para.add_run("[")
    set_run_font(r, size_pt=size_pt, superscript=True)
    tokens = spec.split(",")
    for ti, tok in enumerate(tokens):
        if ti > 0:
            rc = para.add_run(",")
            set_run_font(rc, size_pt=size_pt, superscript=True)
        if "-" in tok:
            a, b = [int(x.strip()) for x in tok.split("-", 1)]
            append_field(para, f" REF _Ref_{a} \\h ", str(a), size_pt=size_pt, superscript=True)
            rd = para.add_run("-")
            set_run_font(rd, size_pt=size_pt, superscript=True)
            append_field(para, f" REF _Ref_{b} \\h ", str(b), size_pt=size_pt, superscript=True)
        else:
            n = int(tok.strip())
            append_field(para, f" REF _Ref_{n} \\h ", str(n), size_pt=size_pt, superscript=True)
    r2 = para.add_run("]")
    set_run_font(r2, size_pt=size_pt, superscript=True)


def add_page_number_footer(footer, size_pt=9.0):
    footer.is_linked_to_previous = False
    p = footer.paragraphs[0]
    p.text = ""
    set_para_spacing(p, line_mult=1.0, align=WD_ALIGN_PARAGRAPH.CENTER)
    append_field(p, " PAGE ", "1", size_pt=size_pt)


def configure_headers_footers(section, show_header=True, show_footer=True, odd_text=ODD_HEADER_TEXT, even_text=THESIS_TITLE_CN):
    section.different_first_page_header_footer = False
    for hf in (section.header, section.even_page_header, section.footer, section.even_page_footer):
        hf.is_linked_to_previous = False
        hf.paragraphs[0].text = ""
    if show_header:
        # Odd header
        ph = section.header.paragraphs[0]
        set_para_spacing(ph, line_mult=1.0, align=WD_ALIGN_PARAGRAPH.CENTER)
        rh = ph.add_run(odd_text)
        set_run_font(rh, cn_font="宋体", size_pt=10.5)
        set_para_bottom_border(ph)
        # Even header
        peh = section.even_page_header.paragraphs[0]
        set_para_spacing(peh, line_mult=1.0, align=WD_ALIGN_PARAGRAPH.CENTER)
        reh = peh.add_run(even_text)
        set_run_font(reh, cn_font="宋体", size_pt=10.5)
        set_para_bottom_border(peh)
    if show_footer:
        add_page_number_footer(section.footer, size_pt=9.0)
        add_page_number_footer(section.even_page_footer, size_pt=9.0)


def configure_page_margins(section):
    section.page_width = Cm(21.0)
    section.page_height = Cm(29.7)
    section.top_margin = Cm(2.54)
    section.bottom_margin = Cm(2.54)
    section.left_margin = Cm(3.17)
    section.right_margin = Cm(3.17)
    section.header_distance = Cm(1.5)
    section.footer_distance = Cm(1.75)


def configure_styles(doc: Document):
    normal = doc.styles["Normal"]
    normal.font.name = "Times New Roman"
    normal.font.size = Pt(12)
    normal.font.color.rgb = BLACK
    rPr = normal._element.get_or_add_rPr()
    rFonts = rPr.find(qn("w:rFonts"))
    if rFonts is None:
        rFonts = OxmlElement("w:rFonts")
        rPr.insert(0, rFonts)
    rFonts.set(qn("w:ascii"), "Times New Roman")
    rFonts.set(qn("w:hAnsi"), "Times New Roman")
    rFonts.set(qn("w:eastAsia"), "宋体")

    # Configure native Heading 1 / 2 / 3 per SCNU Annex 4 visual spec
    heading_specs = [
        ("Heading 1", 18.0, WD_ALIGN_PARAGRAPH.CENTER, 18, 12, 0),
        ("Heading 2", 15.0, WD_ALIGN_PARAGRAPH.LEFT, 12, 6, 1),
        ("Heading 3", 14.0, WD_ALIGN_PARAGRAPH.LEFT, 8, 4, 2),
    ]
    for sname, sz, align, sb, sa, olvl in heading_specs:
        st = doc.styles[sname]
        st.font.name = "Times New Roman"
        st.font.size = Pt(sz)
        st.font.bold = True
        st.font.color.rgb = BLACK
        srPr = st._element.get_or_add_rPr()
        srFonts = srPr.find(qn("w:rFonts"))
        if srFonts is None:
            srFonts = OxmlElement("w:rFonts")
            srPr.insert(0, srFonts)
        srFonts.set(qn("w:ascii"), "Times New Roman")
        srFonts.set(qn("w:hAnsi"), "Times New Roman")
        srFonts.set(qn("w:eastAsia"), "黑体")
        st.paragraph_format.alignment = align
        st.paragraph_format.line_spacing = 1.5
        st.paragraph_format.space_before = Pt(sb)
        st.paragraph_format.space_after = Pt(sa)
        st.paragraph_format.keep_with_next = True
        spPr = st._element.get_or_add_pPr()
        for old in spPr.findall(qn("w:outlineLvl")):
            spPr.remove(old)
        ol = OxmlElement("w:outlineLvl")
        ol.set(qn("w:val"), str(olvl))
        spPr.append(ol)


# ==============================================================================
# Text Cleanup & Inline Markdown + Math + Citation Renderer
# ==============================================================================
def tighten_cjk_ascii(text: str) -> str:
    """Remove AI-style spaces between CJK and Latin/digits (Advisor #5)."""
    # Protect markdown image/table/citation spaces outside CJK-ASCII boundaries
    text = re.sub(r'(?<=[\u4e00-\u9fff])[ \t]+(?=[A-Za-z0-9$\(`])', '', text)
    text = re.sub(r'(?<=[A-Za-z0-9$\)`%])[ \t]+(?=[\u4e00-\u9fff])', '', text)
    return text


def render_inline_math(para, math_str: str, size_pt=12.0, bold=False):
    """Render inline/display LaTeX math into crisp Word Unicode + italic + chained sub/sup runs."""
    s = math_str.strip()
    repl = [
        (r"\Delta", "Δ"), (r"\alpha", "α"), (r"\beta", "β"), (r"\sigma", "σ"),
        (r"\pm", "±"), (r"\ge", "≥"), (r"\le", "≤"), (r"\times", "×"),
        (r"\in", "∈"), (r"\sum", "∑"), (r"\bar{D}", "D̄"), (r"\sqrt{N}", "√N"),
        (r"\quad", "   "), (r"\left(", "("), (r"\right)", ")"),
        (r"\{", "{"), (r"\}", "}"), (r"\,", ""),
    ]
    for k, v in repl:
        s = s.replace(k, v)
    s = re.sub(r"\\text\{([^}]*)\}", r"\1", s)

    # Walk character-by-character so chained scripts like PA_{i,c}^{(t)} or {D_i}_{i=1}^{N} parse cleanly
    n = len(s)
    idx = 0
    buf = []

    def flush():
        if buf:
            _emit_math_plain(para, "".join(buf), size_pt=size_pt, bold=bold)
            buf.clear()

    def read_script_arg(pos):
        if pos >= n:
            return "", pos
        if s[pos] == "{":
            depth = 1
            j = pos + 1
            while j < n and depth > 0:
                if s[j] == "{":
                    depth += 1
                elif s[j] == "}":
                    depth -= 1
                j += 1
            return s[pos + 1 : j - 1], j
        # Single char or alphanumeric token
        j = pos
        while j < n and (s[j].isalnum() or s[j] in "Δαβσ"):
            j += 1
            break
        return s[pos:j], j

    while idx < n:
        ch = s[idx]
        if ch in ("_", "^"):
            flush()
            arg, idx = read_script_arg(idx + 1)
            # Clean any nested _ inside subscript like j∈S_PA
            arg = arg.replace("_", "")
            is_sub = (ch == "_")
            rs = para.add_run(arg)
            is_ital = (len(arg) <= 3 and all(c.isalpha() or c in ",=" for c in arg) and not arg.isupper())
            set_run_font(rs, size_pt=size_pt, bold=bold, italic=is_ital,
                         subscript=is_sub, superscript=(not is_sub))
        else:
            buf.append(ch)
            idx += 1
    flush()


def _emit_math_plain(para, text: str, size_pt=12.0, bold=False):
    # Italicize standalone single Latin statistical variables (N, n, p, t, r, g, d, W, Z, M, SD, df, K, D, s, x)
    var_re = re.compile(r"\b(SD|df|IQR|[NnpqrgtdWZMKDsxYcijt])\b")
    pos = 0
    for m in var_re.finditer(text):
        if m.start() > pos:
            r = para.add_run(text[pos:m.start()])
            set_run_font(r, size_pt=size_pt, bold=bold, italic=False)
        r = para.add_run(m.group(0))
        set_run_font(r, size_pt=size_pt, bold=bold, italic=True)
        pos = m.end()
    if pos < len(text):
        r = para.add_run(text[pos:])
        set_run_font(r, size_pt=size_pt, bold=bold, italic=False)


INLINE_TOKEN_RE = re.compile(
    r"(\*\*[^*]+\*\*|"           # bold
    r"\*[^*\s][^*]*\*|"          # italic (e.g., *Cell Reports Medicine*)
    r"`[^`]+`|"                  # inline code -> roman TNR (no backticks)
    r"\$[^$]+\$|"                # inline math
    r"\[(\d+(?:[\-,]\d+)*)\])"   # citation [1], [2-4], [6,7]
)


def emit_rich_runs(para, text: str, size_pt=12.0, cn_font="宋体", base_bold=False,
                   enable_citations=True, tighten=True):
    if tighten:
        text = tighten_cjk_ascii(text)
    pos = 0
    for m in INLINE_TOKEN_RE.finditer(text):
        if m.start() > pos:
            r = para.add_run(text[pos:m.start()])
            set_run_font(r, cn_font=cn_font, size_pt=size_pt, bold=base_bold)
        tok = m.group(0)
        if tok.startswith("**") and tok.endswith("**"):
            inner = tok[2:-2]
            emit_rich_runs(para, inner, size_pt=size_pt, cn_font=cn_font,
                           base_bold=True, enable_citations=enable_citations, tighten=False)
        elif tok.startswith("*") and tok.endswith("*"):
            r = para.add_run(tok[1:-1])
            set_run_font(r, cn_font=cn_font, size_pt=size_pt, bold=base_bold, italic=True)
        elif tok.startswith("`") and tok.endswith("`"):
            r = para.add_run(tok[1:-1])
            set_run_font(r, cn_font=cn_font, en_font="Times New Roman", size_pt=size_pt, bold=base_bold)
        elif tok.startswith("$") and tok.endswith("$"):
            render_inline_math(para, tok[1:-1], size_pt=size_pt, bold=base_bold)
        elif m.group(2) is not None and enable_citations:
            append_citation_group(para, m.group(2), size_pt=size_pt)
        else:
            r = para.add_run(tok)
            set_run_font(r, cn_font=cn_font, size_pt=size_pt, bold=base_bold)
        pos = m.end()
    if pos < len(text):
        r = para.add_run(text[pos:])
        set_run_font(r, cn_font=cn_font, size_pt=size_pt, bold=base_bold)


# ==============================================================================
# Cover Page, Abstracts, Real Word TOC, Tables, Equations & Figures
# ==============================================================================
def build_cover_page(doc: Document):
    sec = doc.sections[0]
    configure_page_margins(sec)
    configure_headers_footers(sec, show_header=False, show_footer=False)

    # Top blank spacer
    p0 = doc.add_paragraph()
    set_para_spacing(p0, line_mult=1.0, before_pt=12, after_pt=6, align=WD_ALIGN_PARAGRAPH.CENTER)

    # Official SCNU Logo extracted from Annex 4
    logo_path = FIG_DIR / "scnu_logo.jpg"
    if logo_path.exists():
        pl = doc.add_paragraph()
        set_para_spacing(pl, line_mult=1.0, before_pt=6, after_pt=24, align=WD_ALIGN_PARAGRAPH.CENTER)
        pl.add_run().add_picture(str(logo_path), width=Cm(12.2))

    # Main cover title: 本科毕业论文（设计）
    pt = doc.add_paragraph()
    set_para_spacing(pt, line_mult=1.2, before_pt=18, after_pt=72, align=WD_ALIGN_PARAGRAPH.CENTER)
    rt = pt.add_run("本科毕业论文（设计）")
    set_run_font(rt, cn_font="黑体", size_pt=34.0, bold=True)

    # 7-row underlined form table matching Annex 4 Page 1 (fixed layout so title stays 1 line)
    rows = [
        ("题    目：", THESIS_TITLE_CN),
        ("指导老师：", ADVISOR_NAME),
        ("学生姓名：", STUDENT_NAME),
        ("学    号：", STUDENT_ID),
        ("院    系：", COLLEGE_NAME),
        ("专    业：", MAJOR_NAME),
        ("毕业时间：", GRAD_DATE),
    ]
    tbl = doc.add_table(rows=len(rows), cols=2)
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = False
    w0_dxa = int(3.6 * 567)
    w1_dxa = int(10.6 * 567)
    tblPr = tbl._tbl.tblPr
    for old in tblPr.findall(qn("w:tblW")) + tblPr.findall(qn("w:tblLayout")):
        tblPr.remove(old)
    tblPr.append(parse_xml(f'<w:tblW {nsdecls("w")} w:w="{w0_dxa + w1_dxa}" w:type="dxa"/>'))
    tblPr.append(parse_xml(f'<w:tblLayout {nsdecls("w")} w:type="fixed"/>'))
    tblPr.append(parse_xml(
        f'<w:tblBorders {nsdecls("w")}>'
        '<w:top w:val="none"/><w:left w:val="none"/><w:bottom w:val="none"/>'
        '<w:right w:val="none"/><w:insideH w:val="none"/><w:insideV w:val="none"/>'
        '</w:tblBorders>'
    ))
    tblGrid = tbl._tbl.tblGrid
    if tblGrid is not None:
        for gc in list(tblGrid):
            tblGrid.remove(gc)
        tblGrid.append(parse_xml(f'<w:gridCol {nsdecls("w")} w:w="{w0_dxa}"/>'))
        tblGrid.append(parse_xml(f'<w:gridCol {nsdecls("w")} w:w="{w1_dxa}"/>'))
    widths_dxa = [w0_dxa, w1_dxa]
    for ri, (label, val) in enumerate(rows):
        row = tbl.rows[ri]
        trPr = row._tr.get_or_add_trPr()
        trPr.append(parse_xml(f'<w:trHeight {nsdecls("w")} w:val="640" w:hRule="atLeast"/>'))
        c0, c1 = row.cells[0], row.cells[1]
        for cell, wdxa in zip((c0, c1), widths_dxa):
            tcPr = cell._tc.get_or_add_tcPr()
            for old in tcPr.findall(qn("w:tcW")):
                tcPr.remove(old)
            tcPr.append(parse_xml(f'<w:tcW {nsdecls("w")} w:w="{wdxa}" w:type="dxa"/>'))
        c0.vertical_alignment = WD_ALIGN_VERTICAL.BOTTOM
        c1.vertical_alignment = WD_ALIGN_VERTICAL.BOTTOM

        p_lbl = c0.paragraphs[0]
        set_para_spacing(p_lbl, line_mult=1.2, before_pt=6, after_pt=3, align=WD_ALIGN_PARAGRAPH.RIGHT)
        r_lbl = p_lbl.add_run(label)
        set_run_font(r_lbl, cn_font="宋体", size_pt=14.5, bold=False)

        p_val = c1.paragraphs[0]
        set_para_spacing(p_val, line_mult=1.2, before_pt=6, after_pt=3, align=WD_ALIGN_PARAGRAPH.CENTER)
        r_val = p_val.add_run(val)
        set_run_font(r_val, cn_font="宋体", size_pt=14.5, bold=(ri == 0))
        c1._tc.get_or_add_tcPr().append(parse_xml(
            f'<w:tcBorders {nsdecls("w")}>'
            '<w:top w:val="none"/><w:left w:val="none"/><w:right w:val="none"/>'
            '<w:bottom w:val="single" w:sz="8" w:space="0" w:color="000000"/>'
            '</w:tcBorders>'
        ))


def build_front_matter(doc: Document, cn_abs: str, cn_kw: str, en_abs: str, en_kw: str, toc_entries: list):
    sec = doc.add_section(WD_SECTION.NEW_PAGE)
    configure_page_margins(sec)
    configure_headers_footers(sec, show_header=True, show_footer=True)
    set_section_page_num_format(sec, fmt="upperRoman", start=1)

    # --- Page I: Chinese Abstract ---
    p_t = doc.add_paragraph()
    set_para_spacing(p_t, line_mult=1.5, before_pt=18, after_pt=24, align=WD_ALIGN_PARAGRAPH.CENTER)
    r_t = p_t.add_run(THESIS_TITLE_CN)
    set_run_font(r_t, cn_font="黑体", size_pt=22.0, bold=True)

    p_h = doc.add_paragraph()
    set_para_spacing(p_h, line_mult=1.5, before_pt=0, after_pt=18, align=WD_ALIGN_PARAGRAPH.CENTER)
    r_h = p_h.add_run("摘  要")
    set_run_font(r_h, cn_font="黑体", size_pt=18.0, bold=True)

    p_b = doc.add_paragraph()
    set_para_spacing(p_b, line_mult=1.5, before_pt=0, after_pt=12, first_line_chars=2, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
    emit_rich_runs(p_b, cn_abs, size_pt=12.0, enable_citations=False)

    p_k = doc.add_paragraph()
    set_para_spacing(p_k, line_mult=1.5, before_pt=12, after_pt=0, first_line_chars=0, align=WD_ALIGN_PARAGRAPH.LEFT)
    rk1 = p_k.add_run("关键词：")
    set_run_font(rk1, cn_font="黑体", size_pt=12.0, bold=True)
    rk2 = p_k.add_run(cn_kw)
    set_run_font(rk2, cn_font="宋体", size_pt=12.0, bold=False)

    # --- Page II: English Abstract (use page_break_before to prevent accidental blank page) ---
    p_et = doc.add_paragraph()
    p_et.paragraph_format.page_break_before = True
    set_para_spacing(p_et, line_mult=1.25, before_pt=6, after_pt=14, align=WD_ALIGN_PARAGRAPH.CENTER)
    r_et = p_et.add_run(THESIS_TITLE_EN)
    set_run_font(r_et, cn_font="Times New Roman", en_font="Times New Roman", size_pt=20.0, bold=True)

    p_eh = doc.add_paragraph()
    set_para_spacing(p_eh, line_mult=1.4, before_pt=0, after_pt=12, align=WD_ALIGN_PARAGRAPH.CENTER)
    r_eh = p_eh.add_run("ABSTRACT")
    set_run_font(r_eh, cn_font="Times New Roman", en_font="Times New Roman", size_pt=18.0, bold=True)

    p_eb = doc.add_paragraph()
    set_para_spacing(p_eb, line_mult=1.5, before_pt=0, after_pt=10, first_line_chars=2, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
    r_eb = p_eb.add_run(en_abs)
    set_run_font(r_eb, cn_font="Times New Roman", en_font="Times New Roman", size_pt=12.0, bold=False)

    p_ek = doc.add_paragraph()
    set_para_spacing(p_ek, line_mult=1.5, before_pt=10, after_pt=0, first_line_chars=0, align=WD_ALIGN_PARAGRAPH.LEFT)
    rek1 = p_ek.add_run("Key Words: ")
    set_run_font(rek1, cn_font="Times New Roman", en_font="Times New Roman", size_pt=12.0, bold=True)
    rek2 = p_ek.add_run(en_kw)
    set_run_font(rek2, cn_font="Times New Roman", en_font="Times New Roman", size_pt=12.0, bold=False)

    # --- Page III: Real Word TOC Field (1.25x line spacing per Annex 4 p.5) ---
    p_toc_h = doc.add_paragraph()
    p_toc_h.paragraph_format.page_break_before = True
    set_para_spacing(p_toc_h, line_mult=1.5, before_pt=0, after_pt=18, align=WD_ALIGN_PARAGRAPH.CENTER)
    r_toc_h = p_toc_h.add_run("目  录")
    set_run_font(r_toc_h, cn_font="黑体", size_pt=18.0, bold=True)

    # Insert genuine Word TOC field with pre-populated dotted entries inside separate..end
    p_begin = doc.add_paragraph()
    set_para_spacing(p_begin, line_mult=1.25, align=WD_ALIGN_PARAGRAPH.LEFT)
    rpr12 = make_rpr_xml(size_pt=12.0)
    p_begin._p.append(parse_xml(f'<w:r {nsdecls("w")}>{rpr12}<w:fldChar w:fldCharType="begin" w:dirty="true"/></w:r>'))
    p_begin._p.append(parse_xml(f'<w:r {nsdecls("w")}>{rpr12}<w:instrText xml:space="preserve"> TOC \\o "1-3" \\h \\z \\u </w:instrText></w:r>'))
    p_begin._p.append(parse_xml(f'<w:r {nsdecls("w")}>{rpr12}<w:fldChar w:fldCharType="separate"/></w:r>'))

    # Pre-populated clean preview entries (1.25x line spacing, dotted right tab at 14.66cm)
    tab_pos_dxa = str(int(14.66 * 567))
    static_front = [(1, "摘  要", "I"), (1, "ABSTRACT", "II")]
    all_entries = static_front + [(lvl, title, "—") for lvl, title in toc_entries]
    for idx, (lvl, title, pg_hint) in enumerate(all_entries):
        ptoc = p_begin if idx == 0 else doc.add_paragraph()
        left_ind = 0.0 if lvl == 1 else (0.74 if lvl == 2 else 1.48)
        set_para_spacing(ptoc, line_mult=1.25, before_pt=0, after_pt=0, left_cm=left_ind, align=WD_ALIGN_PARAGRAPH.LEFT)
        ptoc._p.get_or_add_pPr().append(parse_xml(
            f'<w:tabs {nsdecls("w")}><w:tab w:val="right" w:leader="dot" w:pos="{tab_pos_dxa}"/></w:tabs>'
        ))
        rt1 = ptoc.add_run(title)
        set_run_font(rt1, cn_font="宋体", size_pt=12.0, bold=(lvl == 1 and title == "ABSTRACT"))
        rt_tab = ptoc.add_run("\t")
        set_run_font(rt_tab, cn_font="宋体", size_pt=12.0)
        rt2 = ptoc.add_run(pg_hint)
        set_run_font(rt2, cn_font="宋体", size_pt=12.0)

    # Close TOC field cleanly
    ptoc._p.append(parse_xml(f'<w:r {nsdecls("w")}>{rpr12}<w:fldChar w:fldCharType="end"/></w:r>'))


def add_three_line_table(doc: Document, headers: list, rows: list):
    tbl = doc.add_table(rows=len(rows) + 1, cols=len(headers))
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = True

    # Three-line table borders: top=1.5pt(12), bottom=1.5pt(12), no vertical/insideH
    tbl._tbl.tblPr.append(parse_xml(
        f'<w:tblBorders {nsdecls("w")}>'
        '<w:top w:val="single" w:sz="12" w:space="0" w:color="000000"/>'
        '<w:bottom w:val="single" w:sz="12" w:space="0" w:color="000000"/>'
        '<w:left w:val="none"/><w:right w:val="none"/>'
        '<w:insideH w:val="none"/><w:insideV w:val="none"/>'
        '</w:tblBorders>'
    ))
    tbl._tbl.tblPr.append(parse_xml(
        f'<w:tblCellMar {nsdecls("w")}>'
        '<w:top w:w="50" w:type="dxa"/><w:bottom w:w="50" w:type="dxa"/>'
        '<w:left w:w="90" w:type="dxa"/><w:right w:w="90" w:type="dxa"/>'
        '</w:tblCellMar>'
    ))

    # Adaptive font size & column widths for wide 8-9 column statistical tables
    ncols = len(headers)
    cell_font_pt = 9.0 if ncols >= 8 else 10.5
    col_widths_cm = None
    if ncols == 9:
        col_widths_cm = [3.15, 1.05, 1.45, 1.45, 1.10, 1.45, 1.45, 1.10, 2.46]

    # Header row with 0.75pt (sz=6) bottom rule + repeat header on page split
    hdr_row = tbl.rows[0]
    hdr_row._tr.get_or_add_trPr().append(OxmlElement("w:tblHeader"))
    hdr_row._tr.get_or_add_trPr().append(OxmlElement("w:cantSplit"))
    for ci, htxt in enumerate(headers):
        cell = hdr_row.cells[ci]
        if col_widths_cm:
            cell.width = Cm(col_widths_cm[ci])
        cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
        cell._tc.get_or_add_tcPr().append(parse_xml(
            f'<w:tcBorders {nsdecls("w")}>'
            '<w:bottom w:val="single" w:sz="6" w:space="0" w:color="000000"/>'
            '</w:tcBorders>'
        ))
        p = cell.paragraphs[0]
        set_para_spacing(p, line_mult=1.0, before_pt=3, after_pt=3, align=WD_ALIGN_PARAGRAPH.CENTER)
        emit_rich_runs(p, htxt, size_pt=cell_font_pt, base_bold=True, enable_citations=True)

    # Data rows
    for ri, rdata in enumerate(rows):
        row = tbl.rows[ri + 1]
        row._tr.get_or_add_trPr().append(OxmlElement("w:cantSplit"))
        for ci, val in enumerate(rdata):
            if ci >= len(headers):
                continue
            cell = row.cells[ci]
            if col_widths_cm:
                cell.width = Cm(col_widths_cm[ci])
            cell.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
            p = cell.paragraphs[0]
            al = WD_ALIGN_PARAGRAPH.CENTER if (ci == 0 and len(val) <= 14) or len(val) <= 10 else WD_ALIGN_PARAGRAPH.LEFT
            set_para_spacing(p, line_mult=1.0, before_pt=3, after_pt=3, align=al)
            emit_rich_runs(p, val, size_pt=cell_font_pt, base_bold=False, enable_citations=True)

    # Small trailing breathing room after table
    sp = doc.add_paragraph()
    set_para_spacing(sp, line_mult=1.0, before_pt=0, after_pt=6)


def add_numbered_equation(doc: Document, eq_line: str):
    """Render $$... \\tag{6-1}$$ as centered formula + right-aligned tag per Annex 4 p.9."""
    body = eq_line.strip()[2:-2].strip()
    tag = ""
    m = re.search(r"\\tag\{([^}]+)\}", body)
    if m:
        tag = f"（{m.group(1)}）"
        body = body[:m.start()].strip()

    # Convert common LaTeX fraction/sum/subscripts cleanly into academic display typography
    display = body
    display = display.replace(r"\frac{K}{K-1}", "[K/(K−1)]")
    display = display.replace(r"\frac{\sum_{k=1}^{K}\sigma_{k}^{2}}{\sigma_{\text{total}}^{2}}", "(∑σ_{k}^{2} / σ_{total}^{2})")
    display = display.replace(r"\frac{\bar{D}}{s_{D}/\sqrt{N}}", "D̄ / (s_{D} / √N)")
    display = display.replace(r"\frac{\bar{D}}{s_{D}}", "D̄ / s_{D}")
    display = display.replace(r"\frac{|Z|}{\sqrt{N}}", "|Z| / √N")
    display = display.replace(r"\sum_{j\in S_{\text{PA}}}", "∑_{j∈S_PA} ")
    display = display.replace(r"\sum_{j\in S_{\text{NA}}}", "∑_{j∈S_NA} ")
    display = display.replace(r"\left(", "(").replace(r"\right)", ")")

    # Split multi-clause equation (6-1) neatly across 2 centered lines so it stays compact & readable
    eq_lines = [display]
    if r",\quad \Delta\text{PA}" in display:
        a, b = display.split(r",\quad \Delta\text{PA}", 1)
        eq_lines = [a + ",", r"\Delta\text{PA}" + b]

    tbl = doc.add_table(rows=1, cols=2)
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER
    tbl.autofit = False
    tbl.rows[0]._tr.get_or_add_trPr().append(OxmlElement("w:cantSplit"))
    tbl._tbl.tblPr.append(parse_xml(
        f'<w:tblBorders {nsdecls("w")}>'
        '<w:top w:val="none"/><w:left w:val="none"/><w:bottom w:val="none"/>'
        '<w:right w:val="none"/><w:insideH w:val="none"/><w:insideV w:val="none"/>'
        '</w:tblBorders>'
    ))
    c0, c1 = tbl.rows[0].cells[0], tbl.rows[0].cells[1]
    c0.width, c1.width = Cm(12.6), Cm(2.06)
    c0.vertical_alignment = WD_ALIGN_VERTICAL.CENTER
    c1.vertical_alignment = WD_ALIGN_VERTICAL.CENTER

    for li, eql in enumerate(eq_lines):
        p0 = c0.paragraphs[0] if li == 0 else c0.add_paragraph()
        set_para_spacing(p0, line_mult=1.25, before_pt=(6 if li == 0 else 2), after_pt=(6 if li == len(eq_lines) - 1 else 2), align=WD_ALIGN_PARAGRAPH.CENTER)
        render_inline_math(p0, eql, size_pt=11.0)

    p1 = c1.paragraphs[0]
    set_para_spacing(p1, line_mult=1.25, before_pt=6, after_pt=6, align=WD_ALIGN_PARAGRAPH.RIGHT)
    rt = p1.add_run(tag)
    set_run_font(rt, cn_font="宋体", size_pt=11.5)


def add_figure_block(doc: Document, caption: str, rel_path: str):
    img_path = resolve_embed_path(rel_path)
    p_img = doc.add_paragraph()
    set_para_spacing(p_img, line_mult=1.0, before_pt=10, after_pt=4, align=WD_ALIGN_PARAGRAPH.CENTER)
    p_img.paragraph_format.keep_with_next = True
    p_img.add_run().add_picture(str(img_path), width=Cm(14.2))

    p_cap = doc.add_paragraph()
    set_para_spacing(p_cap, line_mult=1.25, before_pt=2, after_pt=10, align=WD_ALIGN_PARAGRAPH.CENTER)
    rc = p_cap.add_run(caption.strip())
    set_run_font(rc, cn_font="宋体", size_pt=10.5, bold=False)


# ==============================================================================
# Main Thesis Markdown -> SCNU DOCX Compiler
# ==============================================================================
def build_main_thesis():
    prepare_embedded_images()
    raw = THESIS_MD.read_text(encoding="utf-8")

    # Extract abstracts & keywords
    cn_abs = re.search(r"## 摘  要\s+(.*?)\s+\*\*关键词\*\*", raw, re.S).group(1).strip()
    cn_kw = re.search(r"\*\*关键词\*\*：([^\n]+)", raw).group(1).strip()
    en_abs = re.search(r"## ABSTRACT\s+(.*?)\s+\*\*Key Words\*\*", raw, re.S).group(1).strip()
    en_kw = re.search(r"\*\*Key Words\*\*:\s*([^\n]+)", raw).group(1).strip()

    # Slice main body starting at 第一章
    start_idx = raw.index("## 第一章")
    body_md = raw[start_idx:]

    # Collect TOC entries from ## / ### / #### headings
    toc_entries = []
    for ln in body_md.splitlines():
        s = ln.strip()
        if s.startswith("## "):
            toc_entries.append((1, s[3:].strip()))
        elif s.startswith("### "):
            toc_entries.append((2, s[4:].strip()))
        elif s.startswith("#### "):
            toc_entries.append((3, s[5:].strip()))

    doc = Document()
    configure_styles(doc)
    enable_even_odd_and_update_fields(doc)

    # Section 1: Cover Page
    build_cover_page(doc)

    # Section 2: Front Matter (Roman I, II, III)
    build_front_matter(doc, cn_abs, cn_kw, en_abs, en_kw, toc_entries)

    # Section 3: Main Body + References + Acknowledgments (Arabic 1..)
    sec3 = doc.add_section(WD_SECTION.NEW_PAGE)
    configure_page_margins(sec3)
    configure_headers_footers(sec3, show_header=True, show_footer=True)
    set_section_page_num_format(sec3, fmt="decimal", start=1)

    lines = body_md.splitlines()
    i = 0
    in_refs = False
    first_h1 = True
    bm_counter = 100

    while i < len(lines):
        ln = lines[i].strip()
        if not ln or ln == "---":
            i += 1
            continue

        # Level 1 Heading (Chapter / References / Acknowledgments)
        if ln.startswith("## "):
            title = ln[3:].strip()
            in_refs = ("参  考  文  献" in title or "参考文献" in title)
            if "致" in title and "谢" in title:
                # Start Acknowledgments on a clean new page via explicit page break paragraph
                p_brk = doc.add_paragraph()
                set_para_spacing(p_brk, line_mult=1.0, before_pt=0, after_pt=0)
                p_brk.add_run().add_break()
                from docx.enum.text import WD_BREAK
                p_brk.runs[0].clear()
                p_brk.runs[0].add_break(WD_BREAK.PAGE)
                p = doc.add_paragraph(style="Heading 1")
                p.paragraph_format.keep_with_next = False
            else:
                p = doc.add_paragraph(style="Heading 1")
                if not first_h1:
                    p.paragraph_format.page_break_before = True
            first_h1 = False
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            r = p.add_run(title)
            set_run_font(r, cn_font="黑体", size_pt=18.0, bold=True)
            i += 1
            continue

        # Level 2 Heading
        if ln.startswith("### "):
            p = doc.add_paragraph(style="Heading 2")
            r = p.add_run(ln[4:].strip())
            set_run_font(r, cn_font="黑体", size_pt=15.0, bold=True)
            i += 1
            continue

        # Level 3 Heading
        if ln.startswith("#### "):
            p = doc.add_paragraph(style="Heading 3")
            r = p.add_run(ln[5:].strip())
            set_run_font(r, cn_font="黑体", size_pt=14.0, bold=True)
            i += 1
            continue

        # References section: live Word SEQ + Bookmark entries (五号 10.5pt, 1.5x, hanging)
        if in_refs:
            m_ref = re.match(r"^\[(\d+)\]\s+(.*)$", ln)
            if m_ref:
                num = int(m_ref.group(1))
                ref_body = m_ref.group(2).strip()
                p = doc.add_paragraph()
                set_para_spacing(p, line_mult=1.5, before_pt=0, after_pt=0,
                                 hanging_cm=0.78, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
                bm_counter += 1
                append_bookmarked_seq(p, bm_counter, f"_Ref_{num}", num, size_pt=10.5)
                r = p.add_run(ref_body)
                set_run_font(r, cn_font="宋体", en_font="Times New Roman", size_pt=10.5)
                i += 1
                continue

        # Embedded Figure: ![caption](rel_path)
        m_fig = re.match(r"^!\[([^\]]+)\]\(([^)]+)\)$", ln)
        if m_fig:
            add_figure_block(doc, m_fig.group(1), m_fig.group(2))
            i += 1
            continue

        # Display Equation: $$...$$
        if ln.startswith("$$") and ln.endswith("$$"):
            add_numbered_equation(doc, ln)
            i += 1
            continue

        # Table Caption (**表X-Y ...**)
        m_tcap = re.match(r"^\*\*(表\d+-\d+.*)\*\*$", ln)
        if m_tcap:
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.25, before_pt=10, after_pt=4, align=WD_ALIGN_PARAGRAPH.CENTER)
            p.paragraph_format.keep_with_next = True
            emit_rich_runs(p, m_tcap.group(1), size_pt=10.5, cn_font="黑体", base_bold=True, enable_citations=False)
            i += 1
            continue

        # Markdown Table
        if ln.startswith("|") and ln.endswith("|"):
            tbl_lines = []
            while i < len(lines) and lines[i].strip().startswith("|"):
                tbl_lines.append(lines[i].strip())
                i += 1
            if len(tbl_lines) >= 3:
                headers = [c.strip() for c in tbl_lines[0].strip("|").split("|")]
                rows = []
                for rl in tbl_lines[2:]:
                    rows.append([c.strip() for c in rl.strip("|").split("|")])
                add_three_line_table(doc, headers, rows)
            continue

        # Bullet / Numbered List Items (formatted cleanly as 2-char indented academic body paragraphs)
        m_bul = re.match(r"^-\s+(.*)$", ln)
        if m_bul:
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.5, before_pt=0, after_pt=0,
                             first_line_chars=2, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
            emit_rich_runs(p, m_bul.group(1), size_pt=12.0, enable_citations=True)
            i += 1
            continue

        m_num = re.match(r"^(\d+\.)\s+(.*)$", ln)
        if m_num:
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.5, before_pt=0, after_pt=0,
                             first_line_chars=2, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
            emit_rich_runs(p, f"（{m_num.group(1)[:-1]}）{m_num.group(2)}", size_pt=12.0, enable_citations=True)
            i += 1
            continue

        # Normal body paragraph
        p = doc.add_paragraph()
        set_para_spacing(p, line_mult=1.5, before_pt=0, after_pt=0,
                         first_line_chars=2, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
        emit_rich_runs(p, ln, size_pt=12.0, enable_citations=True)
        i += 1

    save_safely(doc, THESIS_DOCX)
    audit_generated_docx(THESIS_DOCX, cn_abs, en_abs)


# ==============================================================================
# Companion Document Builder (Checklist & Compliance Audit Report -> clean DOCX)
# ==============================================================================
def build_companion_docx(md_path: Path, docx_path: Path):
    raw = md_path.read_text(encoding="utf-8")
    doc = Document()
    configure_styles(doc)
    sec = doc.sections[0]
    configure_page_margins(sec)
    configure_headers_footers(sec, show_header=False, show_footer=True)
    set_section_page_num_format(sec, fmt="decimal", start=1)

    lines = raw.splitlines()
    i = 0
    while i < len(lines):
        ln = lines[i].strip()
        if not ln or ln == "---":
            i += 1
            continue
        if ln.startswith("# "):
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.35, before_pt=6, after_pt=12, align=WD_ALIGN_PARAGRAPH.CENTER)
            r = p.add_run(ln[2:].strip())
            set_run_font(r, cn_font="黑体", size_pt=14.5, bold=True)
            i += 1
            continue
        if ln.startswith("## "):
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.35, before_pt=12, after_pt=6, align=WD_ALIGN_PARAGRAPH.LEFT)
            r = p.add_run(ln[3:].strip())
            set_run_font(r, cn_font="黑体", size_pt=13.5, bold=True)
            i += 1
            continue
        if ln.startswith("> "):
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.35, before_pt=2, after_pt=4, left_cm=0.5, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
            emit_rich_runs(p, ln[2:].strip(), size_pt=10.5, enable_citations=False, tighten=False)
            i += 1
            continue
        if ln.startswith("|") and ln.endswith("|"):
            tbl_lines = []
            while i < len(lines) and lines[i].strip().startswith("|"):
                tbl_lines.append(lines[i].strip())
                i += 1
            if len(tbl_lines) >= 3:
                headers = [c.strip() for c in tbl_lines[0].strip("|").split("|")]
                rows = [[c.strip() for c in rl.strip("|").split("|")] for rl in tbl_lines[2:]]
                add_three_line_table(doc, headers, rows)
            continue
        if ln.startswith("- [ ] "):
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.4, before_pt=2, after_pt=2, left_cm=0.5, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
            emit_rich_runs(p, "□ " + ln[6:].strip(), size_pt=11.0, enable_citations=False, tighten=False)
            i += 1
            continue
        if ln.startswith("- "):
            p = doc.add_paragraph()
            set_para_spacing(p, line_mult=1.4, before_pt=2, after_pt=2, left_cm=0.6, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
            emit_rich_runs(p, "• " + ln[2:].strip(), size_pt=11.0, enable_citations=False, tighten=False)
            i += 1
            continue
        p = doc.add_paragraph()
        set_para_spacing(p, line_mult=1.4, before_pt=2, after_pt=4, first_line_chars=2, align=WD_ALIGN_PARAGRAPH.JUSTIFY)
        emit_rich_runs(p, ln, size_pt=11.0, enable_citations=False, tighten=False)
        i += 1

    save_safely(doc, docx_path)


def save_safely(doc: Document, target: Path):
    try:
        doc.save(str(target))
        print(f"SAVED: {target} ({target.stat().st_size / (1024*1024):.2f} MB)")
    except PermissionError:
        alt = target.with_name(target.stem + "_最新版" + target.suffix)
        doc.save(str(alt))
        print(f"WARNING: {target.name} is open in Word/WPS; saved to {alt} instead!")


# ==============================================================================
# Strict Post-Build OOXML Audit
# ==============================================================================
def audit_generated_docx(docx_path: Path, cn_abs: str, en_abs: str):
    size_mb = docx_path.stat().st_size / (1024 * 1024)
    with zipfile.ZipFile(docx_path, "r") as z:
        doc_xml = z.read("word/document.xml").decode("utf-8")
        settings_xml = z.read("word/settings.xml").decode("utf-8")
        media = [n for n in z.namelist() if n.startswith("word/media/")]

    cn_chars = len(re.sub(r"\s+", "", cn_abs))
    en_words = len(en_abs.split())
    seq_fields = re.findall(r"SEQ refnum", doc_xml)
    bookmarks = re.findall(r'w:name="(_Ref_\d+)"', doc_xml)
    ref_fields = re.findall(r"REF (_Ref_\d+)", doc_xml)
    toc_fields = re.findall(r"TOC \\o", doc_xml)
    has_odd_even = "evenAndOddHeaders" in settings_xml
    has_roman = 'w:fmt="upperRoman"' in doc_xml
    has_arabic = 'w:fmt="decimal"' in doc_xml

    # Strip XML tags to inspect visible text for leaked raw markup/jargon
    visible = re.sub(r"<[^>]+>", "", doc_xml)
    leaks = []
    for bad in ["$", "**", "^{", "_{", "pstack", "Wave Q", "Wave 3", "q3_pstack", "verify-emoreg", "PRD v2.1", "不是重点", "排版插入提示"]:
        if bad.lower() in visible.lower():
            leaks.append(bad)

    bm_set = set(bookmarks)
    ref_set = set(ref_fields)
    uncited_bm = sorted(bm_set - ref_set)
    dangling_ref = sorted(ref_set - bm_set)

    print("\n================ SCNU DOCX POST-BUILD AUDIT ================")
    print(f"  File size          : {size_mb:.2f} MB (Limit < 30.00 MB)")
    print(f"  CN Abstract chars  : {cn_chars} (Spec 200-400)")
    print(f"  EN Abstract words  : {en_words} (Spec <= 250)")
    print(f"  Embedded images    : {len(media)} (Expected 22 = 1 logo + 3 Ch4 + 18 Ch5)")
    print(f"  SEQ refnum fields  : {len(seq_fields)} (Expected 45)")
    print(f"  _Ref_N bookmarks   : {len(bookmarks)} (Expected 45)")
    print(f"  Live REF citations : {len(ref_fields)} (Unique targets: {len(ref_set)}/45)")
    print(f"  Uncited / Dangling : {uncited_bm} / {dangling_ref}")
    print(f"  Word TOC field     : {len(toc_fields)} | Odd/Even Headers: {has_odd_even}")
    print(f"  Pagination         : Roman={has_roman}, Arabic={has_arabic}")
    print(f"  Leaked raw/jargon  : {leaks}")
    print("============================================================\n")

    assert size_mb < 30.0, f"File exceeds 30 MB Gezida cap: {size_mb:.2f} MB"
    assert 200 <= cn_chars <= 400, f"CN Abstract out of range: {cn_chars}"
    assert en_words <= 250, f"EN Abstract too long: {en_words}"
    assert len(media) == 22, f"Expected 22 media files, got {len(media)}"
    assert len(seq_fields) == 45 and len(bookmarks) == 45, "SEQ/Bookmark count mismatch"
    assert not uncited_bm and not dangling_ref, f"Citation mismatch: {uncited_bm} / {dangling_ref}"
    assert len(toc_fields) >= 1 and has_odd_even and has_roman and has_arabic, "Missing SCNU layout features"
    assert not leaks, f"Found leaked raw markup or dev jargon: {leaks}"
    print("ALL SCNU DOCX AUDIT ASSERTIONS PASSED (100%).")


if __name__ == "__main__":
    build_main_thesis()
    build_companion_docx(CHECKLIST_MD, CHECKLIST_DOCX)
    build_companion_docx(AUDIT_MD, AUDIT_DOCX)
