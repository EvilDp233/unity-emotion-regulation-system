# -*- coding: utf-8 -*-
"""Extract text from .docx (OOXML) preserving paragraph/table structure."""
import sys, os, zipfile
from xml.etree import ElementTree as ET

W = '{http://schemas.openxmlformats.org/wordprocessingml/2006/main}'

def para_text(p):
    out = []
    for node in p.iter():
        tag = node.tag
        if tag == W + 't':
            out.append(node.text or '')
        elif tag == W + 'tab':
            out.append('\t')
        elif tag == W + 'br':
            out.append('\n')
    return ''.join(out)

def walk_body(body):
    lines = []
    for child in body:
        if child.tag == W + 'p':
            lines.append(para_text(child))
        elif child.tag == W + 'tbl':
            for tr in child.findall(W + 'tr'):
                cells = []
                for tc in tr.findall(W + 'tc'):
                    ps = [para_text(p) for p in tc.iter(W + 'p')]
                    cells.append(' / '.join(x for x in ps if x.strip()))
                lines.append(' | '.join(cells))
            lines.append('')
        elif child.tag == W + 'sdt':
            content = child.find(W + 'sdtContent')
            if content is not None:
                lines.extend(walk_body(content))
    return lines

def main():
    src, dst = sys.argv[1], sys.argv[2]
    with zipfile.ZipFile(src) as z:
        with z.open('word/document.xml') as f:
            root = ET.fromstring(f.read())
    body = root.find(W + 'body')
    lines = walk_body(body)
    text = '\n'.join(lines)
    with open(dst, 'w', encoding='utf-8', newline='\r\n') as f:
        f.write(text)
    print('OK', dst, len(text), 'chars')

main()
