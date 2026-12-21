#!/bin/sh
# Builds the macOS (.pkg) or Linux (.deb) package into Output/.
#
#   ./package.sh                        the OS and architecture of the computer running it
#   ./package.sh OS ARCH [VERSION]      OS: linux | darwin, ARCH: amd64 | arm64
#
# VERSION defaults to webui/package.json's. The web UI is built with pnpm unless
# WEBUI_DIST names an already built copy (CI sets it). macOS packages build on any
# OS: without pkgbuild, packaging/macos/flatpkg.py makes the package and needs mkbom
# from bomutils (https://github.com/hogliux/bomutils) on PATH, or MKBOM set to it.
# Windows: see package.ps1.
set -e
cd "$(dirname "$0")"

PKG_NAME=func
PKG_ID=func.app
INSTALL_DIR=/opt/func # the files in packaging/ spell this out too
DESCRIPTION="Algorand Node Manager"
MAINTAINER="Andy Funk <acfunk@gmail.com>"

usage() {
    echo "usage: $0 [OS ARCH [VERSION]]   (OS: linux | darwin, ARCH: amd64 | arm64)" >&2
    exit 1
}

if [ $# -eq 0 ]; then
    case $(uname -s) in Darwin) OS=darwin ;; *) OS=linux ;; esac
    case $(uname -m) in arm64 | aarch64) ARCH=arm64 ;; *) ARCH=amd64 ;; esac
else
    [ $# -ge 2 ] || usage
    OS=$1
    ARCH=$2
fi
VERSION=${3:-$(sed -n 's/^ *"version": *"\([^"]*\)".*/\1/p' webui/package.json | head -n 1)}

case $OS in linux) RID=linux ;; darwin) RID=osx ;; *) usage ;; esac
case $ARCH in amd64) RID=$RID-x64 ;; arm64) RID=$RID-arm64 ;; *) usage ;; esac

publish() {
    rm -rf publish
    dotnet publish FUNC -o publish -r "$RID"
    # The macOS menu-bar helper. The func.tray LaunchAgent points at it; a package
    # without it leaves launchd failing with EX_CONFIG (78) at every login.
    if [ "$OS" = darwin ]; then
        dotnet publish FUNC.Tray -o publish -r "$RID"
    fi

    if [ -n "$WEBUI_DIST" ]; then
        mkdir -p publish/wwwroot
        cp -r "$WEBUI_DIST"/. publish/wwwroot
    else
        (cd webui && pnpm install && pnpm build) # builds into publish/wwwroot
    fi
}

package_deb() {
    PKG="Output/${PKG_NAME}_${VERSION}_linux-$ARCH"
    rm -rf "$PKG" "$PKG.deb"

    install -d "$PKG$INSTALL_DIR" "$PKG/usr/share/func" "$PKG/DEBIAN"
    install -D -m 0644 packaging/deb/func.service "$PKG/lib/systemd/system/func.service"
    install -m 0755 packaging/deb/postinst packaging/deb/prerm packaging/deb/postrm "$PKG/DEBIAN"
    cp -r publish/. "$PKG$INSTALL_DIR"

    cat > "$PKG/DEBIAN/control" <<EOF
Package: $PKG_NAME
Version: $VERSION
Section: base
Priority: optional
Architecture: $ARCH
Maintainer: $MAINTAINER
Description: $DESCRIPTION
EOF

    chmod -R go-w "$PKG"
    dpkg-deb --root-owner-group --build "$PKG"
    rm -rf "$PKG"
}

package_pkg() {
    OUT="Output/${PKG_NAME}_${VERSION}_darwin-$ARCH.pkg"
    mkdir -p Output
    rm -f "$OUT"

    # Bundle the uninstall script into the app (macOS has no native uninstaller).
    install -m 0755 packaging/macos/uninstall.sh publish/uninstall.sh

    if command -v pkgbuild >/dev/null 2>&1; then
        pkgbuild --root publish --install-location "$INSTALL_DIR" \
            --scripts packaging/macos/scripts \
            --identifier "$PKG_ID" --version "$VERSION" "$OUT"
    else
        python3 packaging/macos/flatpkg.py --root publish --install-location "$INSTALL_DIR" \
            --scripts packaging/macos/scripts \
            --identifier "$PKG_ID" --version "$VERSION" \
            --mkbom "${MKBOM:-mkbom}" --output "$OUT"
    fi
}

publish
if [ "$OS" = darwin ]; then package_pkg; else package_deb; fi
