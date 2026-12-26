#!/bin/sh
set -eu

fail() {
    printf '%s\n' "$*" >&2
    exit 1
}

case "${XDG_DATA_HOME:-}" in
    /*) data_home=$XDG_DATA_HOME ;;
    *) data_home=${HOME:?HOME must be set}/.local/share ;;
esac
applications=$data_home/applications
entry=$applications/com.raslk.amphetaminenet.desktop
owner_marker=X-AmphetamineNet-Managed=desktop-installer

is_our_entry() {
    [ ! -L "$entry" ] && [ -f "$entry" ] && grep -Fxq "$owner_marker" "$entry"
}

if [ "$#" -eq 1 ] && [ "$1" = --uninstall ]; then
    if [ -e "$entry" ] || [ -L "$entry" ]; then
        is_our_entry || fail "The desktop entry belongs to another installation: $entry"
        rm -- "$entry"
    fi
    exit 0
fi

[ "$#" -eq 0 ] || fail "Usage: $0 [--uninstall]"
directory=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd -P)
executable=$directory/AmphetamineNet
[ -f "$executable" ] && [ -x "$executable" ] || fail "The AmphetamineNet executable must be next to this script."

# The desktop entry has separate escaping rules for string values and Exec arguments.
newline='
'
carriage_return=$(printf '\r')
case "$executable" in
    *"$newline"*|*"$carriage_return"*|*=*)
        fail "Move AmphetamineNet to a directory without line breaks or '=' before installing the desktop entry."
        ;;
esac
escaped=$(printf '%s\n' "$executable" | sed -e 's/\\/\\\\\\\\/g' -e 's/["$`]/\\\\&/g' -e 's/%/%%/g')

mkdir -p -- "$applications"
temporary=$(mktemp "$applications/.amphetaminenet.XXXXXX")
trap 'rm -f -- "$temporary"' 0
trap 'exit 1' HUP INT TERM
cat > "$temporary" <<EOF
[Desktop Entry]
Type=Application
Name=AmphetamineNet
Exec="$escaped"
Terminal=false
Categories=Utility;
$owner_marker
EOF
chmod 644 "$temporary"

if [ -e "$entry" ] || [ -L "$entry" ]; then
    is_our_entry || fail "The desktop entry belongs to another installation: $entry"
    cmp -s -- "$temporary" "$entry" || fail "Run $0 --uninstall before installing from a different location."
else
    # link installs the completed file atomically and fails if the destination already exists.
    link "$temporary" "$entry"
fi
