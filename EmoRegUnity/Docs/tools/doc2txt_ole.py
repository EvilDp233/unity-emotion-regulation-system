# -*- coding: utf-8 -*-
"""Minimal Word 97-2003 (.doc) text extractor using OLE piece table."""
import sys, struct, olefile

def u16(b, o): return struct.unpack_from('<H', b, o)[0]
def u32(b, o): return struct.unpack_from('<I', b, o)[0]

def extract(path):
    ole = olefile.OleFileIO(path)
    wd = ole.openstream('WordDocument').read()
    flags = u16(wd, 0x0A)
    which = (flags >> 9) & 1
    table_name = '1Table' if which else '0Table'
    if not ole.exists(table_name):
        table_name = '1Table' if ole.exists('1Table') else '0Table'
    table = ole.openstream(table_name).read()

    fcClx = u32(wd, 0x01A2)
    lcbClx = u32(wd, 0x01A6)
    clx = table[fcClx:fcClx + lcbClx]

    # skip Prc entries
    pos = 0
    while pos < len(clx) and clx[pos] == 1:
        cb = struct.unpack_from('<H', clx, pos + 1)[0]
        pos += 3 + cb
    if pos >= len(clx) or clx[pos] != 2:
        raise RuntimeError('no Pcdt found (pos=%d, byte=%r)' % (pos, clx[pos:pos+4]))
    lcb = u32(clx, pos + 1)
    plc = clx[pos + 5:pos + 5 + lcb]

    n = (len(plc) - 4) // 12
    cps = [u32(plc, 4 * i) for i in range(n + 1)]
    pieces = []
    for i in range(n):
        pcd_off = 4 * (n + 1) + 8 * i
        fc_raw = u32(plc, pcd_off + 2)
        compressed = bool(fc_raw & 0x40000000)
        fc = (fc_raw & 0x3FFFFFFF) // 2 if compressed else fc_raw
        pieces.append((cps[i], cps[i + 1], fc, compressed))

    ccpText = u32(wd, 0x004C)
    limit = ccpText if ccpText else cps[-1]

    out = []
    for cp_start, cp_end, fc, compressed in pieces:
        if cp_start >= limit:
            break
        count = min(cp_end, limit) - cp_start
        if count <= 0:
            continue
        if compressed:
            raw = wd[fc:fc + count]
            try:
                out.append(raw.decode('gbk'))
            except UnicodeDecodeError:
                out.append(raw.decode('cp1252', 'replace'))
        else:
            raw = wd[fc:fc + count * 2]
            out.append(raw.decode('utf-16-le', 'replace'))

    text = ''.join(out)
    # Word control chars: \r paragraph, \x07 cell/row end, \x0b line break, \x0c page break
    text = text.replace('\x07', '\t').replace('\x0b', '\n').replace('\x0c', '\n')
    text = text.replace('\r', '\n')
    return text

if __name__ == '__main__':
    src, dst = sys.argv[1], sys.argv[2]
    t = extract(src)
    with open(dst, 'w', encoding='utf-8', newline='\r\n') as f:
        f.write(t)
    print('OK', dst, len(t), 'chars')
