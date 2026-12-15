#!/usr/bin/env python3
"""Inspect and verify Mach-O embedded code signatures (thin or fat) against a bundle."""
import struct, hashlib, sys, os

CSMAGIC_EMBEDDED_SIGNATURE = 0xfade0cc0
CSMAGIC_CODEDIRECTORY = 0xfade0c02
CSMAGIC_REQUIREMENTS = 0xfade0c01
CSMAGIC_BLOBWRAPPER = 0xfade0b01
LC_CODE_SIGNATURE = 0x1d
LC_SEGMENT_64 = 0x19

def slices(data):
    magic = struct.unpack('>I', data[:4])[0]
    if magic == 0xcafebabe:
        n = struct.unpack('>I', data[4:8])[0]
        out = []
        for i in range(n):
            cputype, cpusub, off, size, align = struct.unpack('>iiIII', data[8+20*i:28+20*i])
            out.append((cputype, data[off:off+size], off, align))
        return out
    cputype = struct.unpack('<i', data[4:8])[0]
    return [(cputype, data, 0, 0)]

def parse_macho(m):
    magic, cputype, cpusub, filetype, ncmds, sizeofcmds, flags, _ = struct.unpack('<IiiIIIII', m[:32])
    assert magic == 0xfeedfacf, hex(magic)
    off = 32
    cs = None; segs = []
    for i in range(ncmds):
        cmd, cmdsize = struct.unpack('<II', m[off:off+8])
        if cmd == LC_CODE_SIGNATURE:
            dataoff, datasize = struct.unpack('<II', m[off+8:off+16])
            cs = (off, dataoff, datasize)
        elif cmd == LC_SEGMENT_64:
            name = m[off+8:off+24].rstrip(b'\0').decode()
            vmaddr, vmsize, fileoff, filesize = struct.unpack('<QQQQ', m[off+24:off+56])
            segs.append((name, vmaddr, vmsize, fileoff, filesize, off))
        off += cmdsize
    return dict(cputype=cputype, filetype=filetype, ncmds=ncmds, sizeofcmds=sizeofcmds, flags=flags, cs=cs, segs=segs)

def parse_superblob(sig):
    magic, length, count = struct.unpack('>III', sig[:12])
    assert magic == CSMAGIC_EMBEDDED_SIGNATURE, hex(magic)
    blobs = []
    for i in range(count):
        typ, off = struct.unpack('>II', sig[12+8*i:20+8*i])
        bmagic, blen = struct.unpack('>II', sig[off:off+8])
        blobs.append((typ, off, bmagic, blen, sig[off:off+blen]))
    return length, blobs

def parse_cd(cd):
    (magic, length, version, flags, hashOffset, identOffset, nSpecialSlots, nCodeSlots, codeLimit,
     hashSize, hashType, platform, pageSize, spare2) = struct.unpack('>IIIIIIIIIBBBBI', cd[:44])
    r = dict(magic=magic, length=length, version=hex(version), flags=hex(flags), hashOffset=hashOffset,
             identOffset=identOffset, nSpecialSlots=nSpecialSlots, nCodeSlots=nCodeSlots, codeLimit=codeLimit,
             hashSize=hashSize, hashType=hashType, platform=platform, pageSize=pageSize)
    if version >= 0x20100: r['scatterOffset'] = struct.unpack('>I', cd[44:48])[0]
    if version >= 0x20200: r['teamOffset'] = struct.unpack('>I', cd[48:52])[0]
    if version >= 0x20300: r['spare3'], r['codeLimit64'] = struct.unpack('>IQ', cd[52:64])
    if version >= 0x20400: r['execSegBase'], r['execSegLimit'], r['execSegFlags'] = struct.unpack('>QQQ', cd[64:88])
    if version >= 0x20500: r['runtime'], r['preEncryptOffset'] = struct.unpack('>II', cd[88:96])
    r['ident'] = cd[identOffset:cd.index(b'\0', identOffset)].decode()
    if r.get('teamOffset'): r['team'] = cd[r['teamOffset']:cd.index(b'\0', r['teamOffset'])].decode()
    hs = hashSize
    r['special'] = {k: cd[hashOffset - k*hs: hashOffset - (k-1)*hs] for k in range(1, nSpecialSlots+1)}
    r['code'] = [cd[hashOffset + i*hs: hashOffset + (i+1)*hs] for i in range(nCodeSlots)]
    return r

HASHES = {1: hashlib.sha1, 2: hashlib.sha256}

def verify_slice(m, info_plist=None, code_resources=None, verbose=True):
    mh = parse_macho(m)
    assert mh['cs'], 'no LC_CODE_SIGNATURE'
    lcoff, dataoff, datasize = mh['cs']
    sig = m[dataoff:dataoff+datasize]
    length, blobs = parse_superblob(sig)
    ok = True
    if verbose:
        print(f"  cputype={mh['cputype']:#x} filetype={mh['filetype']} filesize={len(m)} sig@{dataoff} size={datasize} superblob len={length}")
        for name, vmaddr, vmsize, fileoff, filesize, _ in mh['segs']:
            print(f"    seg {name:12} vm={vmaddr:#x}+{vmsize:#x} file={fileoff:#x}+{filesize:#x}")
        print('   blobs:', [(hex(t), o, hex(bm), bl) for t, o, bm, bl, _ in blobs])
    linkedit = [s for s in mh['segs'] if s[0] == '__LINKEDIT'][0]
    if linkedit[3] + linkedit[4] != dataoff + datasize:
        print('   !! __LINKEDIT does not end at signature end', linkedit[3] + linkedit[4], dataoff + datasize); ok = False
    if dataoff + datasize != len(m):
        print('   !! signature not at end of file', dataoff + datasize, len(m))
    reqs = None
    for typ, off, bmagic, blen, blob in blobs:
        if typ == 2: reqs = blob
    for typ, off, bmagic, blen, blob in blobs:
        if bmagic != CSMAGIC_CODEDIRECTORY: continue
        cd = parse_cd(blob)
        h = HASHES[cd['hashType']]
        if verbose:
            print(f"   CD slot {typ:#x}: " + ', '.join(f'{k}={v}' for k, v in cd.items() if k not in ('special', 'code')))
            print(f"     cdhash={h(blob).hexdigest()}")
        # code pages
        ps = 1 << cd['pageSize']
        limit = cd['codeLimit']
        if limit != dataoff:
            print('   !! codeLimit != signature offset', limit, dataoff); ok = False
        n = (limit + ps - 1) // ps
        if n != cd['nCodeSlots']:
            print('   !! nCodeSlots', cd['nCodeSlots'], 'expected', n); ok = False
        bad = [i for i in range(n) if h(m[i*ps:min((i+1)*ps, limit)]).digest() != cd['code'][i]]
        print(f"     code pages: {n}, mismatches: {len(bad)}"); ok &= not bad
        sp = cd['special']
        def chk(slot, content, label):
            nonlocal ok
            if slot > cd['nSpecialSlots']:
                print(f'     slot -{slot} ({label}): absent'); return
            want = sp[slot]
            if content is None:
                print(f'     slot -{slot} ({label}): {want.hex()[:16]}... (no file to compare)'); return
            got = h(content).digest()
            res = 'OK' if got == want else ('ZERO' if want == bytes(len(want)) else 'MISMATCH')
            if res == 'MISMATCH': ok = False
            print(f'     slot -{slot} ({label}): {res}')
        chk(1, info_plist, 'Info.plist')
        chk(2, reqs, 'requirements')
        chk(3, code_resources, 'CodeResources')
        for k in range(4, cd['nSpecialSlots'] + 1):
            print(f'     slot -{k}: {"zero" if sp[k] == bytes(len(sp[k])) else sp[k].hex()[:16]}')
        if cd.get('execSegLimit') is not None:
            text = [s for s in mh['segs'] if s[0] == '__TEXT'][0]
            if (cd['execSegBase'], cd['execSegLimit']) != (text[3], text[4]):
                print('   !! execSeg mismatch', cd['execSegBase'], cd['execSegLimit'], text[3], text[4]); ok = False
    return ok

def verify_resources(contents_dir, cr_bytes):
    import plistlib, re
    d = plistlib.loads(cr_bytes)
    ok = True
    present = set()
    for root, dirs, files in os.walk(contents_dir):
        for f in files:
            rel = os.path.relpath(os.path.join(root, f), contents_dir)
            present.add(rel)
    listed = d['files2']
    for rel, entry in listed.items():
        p = os.path.join(contents_dir, rel)
        if not os.path.exists(p):
            print('   !! listed but missing:', rel); ok = False; continue
        data = open(p, 'rb').read()
        if 'hash2' in entry and hashlib.sha256(data).digest() != entry['hash2']:
            print('   !! hash2 mismatch:', rel); ok = False
        if 'hash' in entry and hashlib.sha1(data).digest() != entry['hash']:
            print('   !! hash mismatch:', rel); ok = False
    for rel, h in d['files'].items():
        p = os.path.join(contents_dir, rel)
        if os.path.exists(p) and hashlib.sha1(open(p, 'rb').read()).digest() != (h if isinstance(h, bytes) else h['hash']):
            print('   !! files (v1) mismatch:', rel); ok = False
    # unlisted files that rules2 would seal
    rules = sorted(d['rules2'].items(), key=lambda kv: -(kv[1]['weight'] if isinstance(kv[1], dict) and 'weight' in kv[1] else 1))
    for rel in sorted(present):
        if rel.startswith('_CodeSignature/') or rel in listed: continue
        rule = None
        for pat, spec in rules:
            if re.search(pat, rel):
                rule = spec; break
        if isinstance(rule, dict) and (rule.get('omit') or rule.get('nested')):
            continue
        print('   !! unsealed file:', rel); ok = False
    print(f'   resources: {len(listed)} sealed, ok={ok}')
    return ok

if __name__ == '__main__':
    app = sys.argv[1]
    contents = os.path.join(app, 'Contents')
    import plistlib
    info = open(os.path.join(contents, 'Info.plist'), 'rb').read()
    exe = plistlib.loads(info)['CFBundleExecutable']
    crp = os.path.join(contents, '_CodeSignature', 'CodeResources')
    cr = open(crp, 'rb').read() if os.path.exists(crp) else None
    data = open(os.path.join(contents, 'MacOS', exe), 'rb').read()
    allok = True
    for cputype, m, off, align in slices(data):
        print(f'slice cputype={cputype:#x} offset={off} align=2^{align}')
        allok &= verify_slice(m, info, cr)
    if cr is not None:
        allok &= verify_resources(contents, cr)
    print('ALL OK' if allok else 'PROBLEMS FOUND')
