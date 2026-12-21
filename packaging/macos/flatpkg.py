#!/usr/bin/env python3
"""Build a macOS flat component package (.pkg) without macOS.

pkgbuild only exists on macOS. This writes the same thing it does for
`pkgbuild --root ROOT --install-location LOC --scripts SCRIPTS --identifier ID`:
a xar archive holding Bom, PackageInfo, Payload and Scripts. Payload and
Scripts are gzipped odc cpio archives; Bom comes from bomutils' mkbom.

Usage: flatpkg.py --root DIR --scripts DIR --identifier ID --version V
                  --install-location PATH --mkbom PATH --output FILE.pkg
"""

import argparse
import gzip
import hashlib
import io
import os
import stat
import struct
import subprocess
import sys
import tempfile
import time
import zlib
from xml.sax.saxutils import escape

# Files are installed root:wheel, as pkgbuild's default --ownership recommended does.
UID = 0
GID = 0


def walk(root):
    """Yield (relative path, absolute path) for root and everything under it, sorted."""
    yield ".", root
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames.sort()
        rel_dir = os.path.relpath(dirpath, root)
        for name in sorted(dirnames + filenames):
            rel = name if rel_dir == "." else os.path.join(rel_dir, name)
            yield "./" + rel.replace(os.sep, "/"), os.path.join(dirpath, name)


def cpio_odc(root, mtime):
    """An odc (POSIX.1 portable) cpio archive of root, the format Installer reads."""
    out = io.BytesIO()
    count = 0
    total = 0

    def entry(name, mode, nlink, data, ino):
        name_bytes = name.encode() + b"\0"
        out.write(
            b"070707"
            + b"%06o" % 0  # dev
            + b"%06o" % ino
            + b"%06o" % mode
            + b"%06o" % UID
            + b"%06o" % GID
            + b"%06o" % nlink
            + b"%06o" % 0  # rdev
            + b"%011o" % mtime
            + b"%06o" % len(name_bytes)
            + b"%011o" % len(data)
        )
        out.write(name_bytes)
        out.write(data)

    for ino, (rel, path) in enumerate(walk(root), start=1):
        st = os.lstat(path)
        perms = stat.S_IMODE(st.st_mode) & ~0o022  # no group/other write
        if stat.S_ISDIR(st.st_mode):
            entry(rel, stat.S_IFDIR | (perms | 0o755), 2, b"", ino)
        elif stat.S_ISLNK(st.st_mode):
            entry(rel, stat.S_IFLNK | 0o755, 1, os.readlink(path).encode(), ino)
        elif stat.S_ISREG(st.st_mode):
            with open(path, "rb") as f:
                data = f.read()
            entry(rel, stat.S_IFREG | perms, 1, data, ino)
            total += len(data)
        else:
            sys.exit(f"error: unsupported file type: {path}")
        count += 1

    entry("TRAILER!!!", 0, 1, b"", 0)
    return out.getvalue(), count, total


def gzip_bytes(data, mtime):
    return gzip.compress(data, compresslevel=9, mtime=mtime)


def package_info(args, scripts, count, total):
    script_tags = "".join(
        f'\n        <{name} file="./{name}"/>' for name in ("preinstall", "postinstall") if name in scripts
    )
    return f"""<?xml version="1.0" encoding="utf-8"?>
<pkg-info overwrite-permissions="true" relocatable="false" identifier="{escape(args.identifier)}" postinstall-action="none" version="{escape(args.version)}" format-version="2" install-location="{escape(args.install_location)}" auth="root">
    <payload numberOfFiles="{count}" installKBytes="{(total + 1023) // 1024}"/>
    <bundle-version/>
    <upgrade-bundle/>
    <update-bundle/>
    <atomic-update-bundle/>
    <strict-identifier/>
    <relocate/>
    <scripts>{script_tags}
    </scripts>
</pkg-info>
""".encode()


def xar(files, mtime):
    """A xar archive of (name, bytes) pairs, stored uncompressed, with sha1 checksums."""
    heap = io.BytesIO()
    heap.write(b"\0" * 20)  # the TOC checksum goes first
    entries = []
    for file_id, (name, data) in enumerate(files, start=1):
        offset = heap.tell()
        heap.write(data)
        digest = hashlib.sha1(data).hexdigest()
        entries.append(
            f"""  <file id="{file_id}">
   <data>
    <length>{len(data)}</length>
    <offset>{offset}</offset>
    <size>{len(data)}</size>
    <encoding style="application/octet-stream"/>
    <extracted-checksum style="sha1">{digest}</extracted-checksum>
    <archived-checksum style="sha1">{digest}</archived-checksum>
   </data>
   <name>{escape(name)}</name>
   <type>file</type>
   <mode>0644</mode>
   <uid>0</uid>
   <gid>0</gid>
  </file>
"""
        )
    created = time.strftime("%Y-%m-%dT%H:%M:%S", time.gmtime(mtime))
    toc = (
        '<?xml version="1.0" encoding="UTF-8"?>\n<xar>\n <toc>\n'
        '  <checksum style="sha1">\n   <offset>0</offset>\n   <size>20</size>\n  </checksum>\n'
        f"  <creation-time>{created}</creation-time>\n" + "".join(entries) + " </toc>\n</xar>\n"
    ).encode()
    toc_z = zlib.compress(toc, 9)
    heap_bytes = bytearray(heap.getvalue())
    heap_bytes[0:20] = hashlib.sha1(toc_z).digest()
    header = struct.pack(">IHHQQI", 0x78617221, 28, 1, len(toc_z), len(toc), 1)  # 1 = sha1
    return header + toc_z + bytes(heap_bytes)


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--root", required=True)
    parser.add_argument("--scripts", required=True)
    parser.add_argument("--identifier", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--install-location", required=True)
    parser.add_argument("--mkbom", default="mkbom")
    parser.add_argument("--output", required=True)
    args = parser.parse_args()

    mtime = int(os.environ.get("SOURCE_DATE_EPOCH", time.time()))

    payload, count, total = cpio_odc(args.root, mtime)
    scripts_cpio, _, _ = cpio_odc(args.scripts, mtime)
    scripts = set(os.listdir(args.scripts))

    with tempfile.TemporaryDirectory() as tmp:
        bom_path = os.path.join(tmp, "Bom")
        subprocess.run([args.mkbom, "-u", str(UID), "-g", str(GID), args.root, bom_path], check=True)
        with open(bom_path, "rb") as f:
            bom = f.read()

    archive = xar(
        [
            ("Bom", bom),
            ("Payload", gzip_bytes(payload, mtime)),
            ("Scripts", gzip_bytes(scripts_cpio, mtime)),
            ("PackageInfo", package_info(args, scripts, count, total)),
        ],
        mtime,
    )
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    with open(args.output, "wb") as f:
        f.write(archive)


if __name__ == "__main__":
    main()
