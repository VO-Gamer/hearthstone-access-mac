#!/usr/bin/env python3
"""Ad-hoc code signing for a macOS .app bundle, done without a Mac.

Produces what `codesign --sign - App.app` would: a sealed-resources file (_CodeSignature/CodeResources)
and, in every architecture of the main executable, an embedded signature whose CodeDirectory binds the
Info.plist, the (empty) internal requirements and the sealed resources.

Usage: cssign.py App.app identifier slice1 [slice2 ...]
  The slices are thin Mach-O executables that already have an LC_CODE_SIGNATURE load command (link with
  -adhoc_codesign). They're re-signed and combined into Contents/MacOS/<CFBundleExecutable>.
"""
import hashlib, os, plistlib, re, struct, sys

PAGE = 4096
CS_ADHOC = 0x2
CS_EXECSEG_MAIN_BINARY = 0x1
LC_CODE_SIGNATURE = 0x1d
LC_SEGMENT_64 = 0x19

RULES = {
    '^Resources/': True,
    '^Resources/.*\\.lproj/': {'optional': True, 'weight': 1000.0},
    '^Resources/.*\\.lproj/locversion.plist$': {'omit': True, 'weight': 1100.0},
    '^Resources/Base\\.lproj/': {'weight': 1010.0},
    '^version.plist$': True,
}
RULES2 = {
    '.*\\.dSYM($|/)': {'weight': 11.0},
    '^(.*/)?\\.DS_Store$': {'omit': True, 'weight': 2000.0},
    '^(Frameworks|SharedFrameworks|PlugIns|Plug-ins|XPCServices|Helpers|MacOS|Library/(Automator|Spotlight|LoginItems))/':
        {'nested': True, 'weight': 10.0},
    '^.*': True,
    '^Info\\.plist$': {'omit': True, 'weight': 20.0},
    '^PkgInfo$': {'omit': True, 'weight': 20.0},
    '^Resources/': {'weight': 20.0},
    '^Resources/.*\\.lproj/': {'optional': True, 'weight': 1000.0},
    '^Resources/.*\\.lproj/locversion.plist$': {'omit': True, 'weight': 1100.0},
    '^Resources/Base\\.lproj/': {'weight': 1010.0},
    '^[^/]+$': {'nested': True, 'weight': 10.0},
    '^embedded\\.provisionprofile$': {'weight': 20.0},
    '^version\\.plist$': {'weight': 20.0},
}


def rule_for(rel, rules):
    """The highest-weight rule matching rel (Apple's resource rule semantics)."""
    best, best_weight = None, -1.0
    for pattern, spec in rules.items():
        weight = spec.get('weight', 1.0) if isinstance(spec, dict) else 1.0
        if re.search(pattern, rel) and weight > best_weight:
            best, best_weight = spec, weight
    return best


def code_resources(contents):
    files, files2 = {}, {}
    for root, dirs, names in os.walk(contents):
        dirs.sort()
        for name in sorted(names):
            path = os.path.join(root, name)
            rel = os.path.relpath(path, contents)
            if rel.startswith('_CodeSignature/') or rel.startswith('MacOS/'):
                continue
            if os.path.islink(path):
                raise SystemExit(f'symlinks are not supported: {rel}')
            data = open(path, 'rb').read()
            sha1, sha256 = hashlib.sha1(data).digest(), hashlib.sha256(data).digest()
            r1 = rule_for(rel, RULES)
            if r1 is not None and not (isinstance(r1, dict) and r1.get('omit')):
                files[rel] = sha1 if not (isinstance(r1, dict) and r1.get('optional')) else {'hash': sha1, 'optional': True}
            r2 = rule_for(rel, RULES2)
            if r2 is None or (isinstance(r2, dict) and (r2.get('omit') or r2.get('nested'))):
                if isinstance(r2, dict) and r2.get('nested'):
                    raise SystemExit(f'nested code location not supported: {rel}')
                continue
            entry = {'hash': sha1, 'hash2': sha256}
            if isinstance(r2, dict) and r2.get('optional'):
                entry['optional'] = True
            files2[rel] = entry
    return plistlib.dumps({'files': files, 'files2': files2, 'rules': RULES, 'rules2': RULES2},
                          fmt=plistlib.FMT_XML)


def load_commands(m):
    magic, cputype, cpusubtype, filetype, ncmds = struct.unpack('<IiiII', m[:20])
    if magic != 0xfeedfacf:
        raise SystemExit('not a 64-bit Mach-O')
    off, out = 32, []
    for _ in range(ncmds):
        cmd, size = struct.unpack('<II', m[off:off + 8])
        out.append((cmd, off, size))
        off += size
    return cputype, cpusubtype, out


def sign_slice(m, ident, info_hash, resources_hash):
    m = bytearray(m)
    cputype, cpusubtype, cmds = load_commands(m)
    segment_page = 0x4000 if cputype == 0x0100000c else 0x1000
    cs = [c for c in cmds if c[0] == LC_CODE_SIGNATURE]
    if not cs:
        raise SystemExit('no LC_CODE_SIGNATURE: link with -adhoc_codesign')
    cs_off = cs[0][1]
    dataoff = struct.unpack('<I', m[cs_off + 8:cs_off + 12])[0]

    segments = {}
    for cmd, off, size in cmds:
        if cmd == LC_SEGMENT_64:
            segments[m[off + 8:off + 24].rstrip(b'\0').decode()] = off
    text_fileoff, text_filesize = struct.unpack('<QQ', m[segments['__TEXT'] + 40:segments['__TEXT'] + 56])
    le = segments['__LINKEDIT']
    le_fileoff = struct.unpack('<Q', m[le + 40:le + 48])[0]

    ident_bytes = ident.encode() + b'\0'
    n_special = 3
    n_code = (dataoff + PAGE - 1) // PAGE
    hash_offset = 88 + len(ident_bytes) + n_special * 32
    cd_length = hash_offset + n_code * 32
    requirements = struct.pack('>III', 0xfade0c01, 12, 0)   # empty internal requirements, as codesign -s - writes
    cms = struct.pack('>II', 0xfade0b01, 8)                 # empty signature wrapper (ad hoc: no CMS)
    sb_length = 12 + 3 * 8 + cd_length + len(requirements) + len(cms)
    datasize = (sb_length + 15) // 16 * 16

    # Point the load commands at the new signature size before hashing (the header is in the first page)
    struct.pack_into('<I', m, cs_off + 12, datasize)
    le_filesize = dataoff + datasize - le_fileoff
    struct.pack_into('<QQ', m, le + 32, (le_filesize + segment_page - 1) // segment_page * segment_page, le_fileoff)
    struct.pack_into('<Q', m, le + 48, le_filesize)
    del m[dataoff:]

    code_hashes = b''.join(hashlib.sha256(bytes(m[i:min(i + PAGE, dataoff)])).digest()
                           for i in range(0, dataoff, PAGE))
    special = (resources_hash, hashlib.sha256(requirements).digest(), info_hash)   # slots -3, -2, -1
    cd = struct.pack('>IIIIIIIIIBBBBI', 0xfade0c02, cd_length, 0x20400, CS_ADHOC, hash_offset, 88, n_special,
                     n_code, dataoff, 32, 2, 0, 12, 0)
    cd += struct.pack('>III', 0, 0, 0) + struct.pack('>Q', 0)                # scatter, team, spare3, codeLimit64
    cd += struct.pack('>QQQ', text_fileoff, text_filesize, CS_EXECSEG_MAIN_BINARY)
    assert len(cd) == 88
    cd += ident_bytes + b''.join(special) + code_hashes
    assert len(cd) == cd_length

    sb = struct.pack('>III', 0xfade0cc0, sb_length, 3)
    sb += struct.pack('>II', 0, 36) + struct.pack('>II', 2, 36 + cd_length)
    sb += struct.pack('>II', 0x10000, 36 + cd_length + len(requirements))
    sb += cd + requirements + cms
    assert len(sb) == sb_length
    m += sb + bytes(datasize - sb_length)
    return bytes(m), cputype, cpusubtype


def fat(slices):
    align = 14
    out = bytearray(struct.pack('>II', 0xcafebabe, len(slices)))
    offset = 1 << align
    table, body = [], []
    for data, cputype, cpusubtype in slices:
        table.append(struct.pack('>iiIII', cputype, cpusubtype, offset, len(data), align))
        body.append((offset, data))
        offset = (offset + len(data) + (1 << align) - 1) // (1 << align) * (1 << align)
    out += b''.join(table)
    for off, data in body:
        out += bytes(off - len(out)) + data
    return bytes(out)


def main():
    app, ident, slice_paths = sys.argv[1], sys.argv[2], sys.argv[3:]
    contents = os.path.join(app, 'Contents')
    info_bytes = open(os.path.join(contents, 'Info.plist'), 'rb').read()
    info = plistlib.loads(info_bytes)
    if info.get('CFBundleIdentifier') != ident:
        raise SystemExit('identifier must match CFBundleIdentifier')
    exe = os.path.join(contents, 'MacOS', info['CFBundleExecutable'])
    os.makedirs(os.path.join(contents, '_CodeSignature'), exist_ok=True)
    resources = code_resources(contents)
    with open(os.path.join(contents, '_CodeSignature', 'CodeResources'), 'wb') as f:
        f.write(resources)
    info_hash = hashlib.sha256(info_bytes).digest()
    resources_hash = hashlib.sha256(resources).digest()
    slices = [sign_slice(open(p, 'rb').read(), ident, info_hash, resources_hash) for p in slice_paths]
    os.makedirs(os.path.dirname(exe), exist_ok=True)
    with open(exe, 'wb') as f:
        f.write(fat(slices) if len(slices) > 1 else slices[0][0])
    os.chmod(exe, 0o755)


if __name__ == '__main__':
    main()
