#!/usr/bin/env bash
# o2n-easy.sh - the Linux half of "Ounce2NX Easy" (the Windows app runs it in WSL).
# It drives Ounce2NX's own engine (tools/engine/o2n_engine.py), the same code
# the official desktop app runs, so the results are identical.
#
# Lines it prints for the Windows app:
#   @@STEP|<n>|<total>|<text>      a new step
#   @@INFO|<text>  @@WARN|<text>   messages
#   @@ERR|<text>|<fix>             the step failed
#   @@KV|<key>|<value>             a fact (setup checks, results)
#   @@DONE|<ok 0/1>                last line
# plus the engine's own JSON lines ({"t": "progress" ...}), passed through.
#
# usage:
#   o2n-easy.sh setup-root                        (as root) apt packages
#   o2n-easy.sh mount <drive letter>              (as root) mount a card reader drive
#   o2n-easy.sh check                             what is installed
#   o2n-easy.sh install [force]                   download + install Ounce2NX
#   o2n-easy.sh games                             the game profiles (engine JSON)
#   o2n-easy.sh convert <folder> <nup> <keys> <via> <via-arg> <movies 0/1> <win-out-dir> [<icon>]
#        <icon>: a picture for the HOME menu; empty or left out: the game's own, from the NUP
#        <via>: card (via-arg = drive letter), folder (via-arg = Windows folder),
#               ftp (via-arg = host[:port])
#   o2n-easy.sh stop <folder>                     stop a shader pack build
#   o2n-easy.sh gui                               open the official Ounce2NX app
set -uo pipefail
export LC_ALL=C.UTF-8

EASY="$HOME/.ounce2nx-easy"
DATA="$HOME/.local/share/ounce2nx"
WORK="$HOME/ounce2nx-easy"
URL="https://github.com/traumzip/Ounce2NX"
APPIMAGE_NAME="Ounce2NX-x86_64.AppImage"

out()  { printf '@@%s\n' "$*"; }
info() { out "INFO|$*"; }
warn() { out "WARN|$*"; }
kv()   { out "KV|$1|$2"; }
fail() { out "ERR|$1|${2:-}"; out "DONE|0"; exit 1; }
done_ok() { out "DONE|1"; exit 0; }

load_env() {
    CHECKOUT=""; PY=""; TAG=""
    # shellcheck disable=SC1091
    [ -f "$EASY/env" ] && . "$EASY/env"
    [ -n "$CHECKOUT" ] && [ -f "$CHECKOUT/tools/engine/o2n_engine.py" ] && [ -x "$PY" ]
}

# The engine, its JSON lines on stdout; a copy of them in $LAST.
LAST="$EASY/last.jsonl"
eng() {
    mkdir -p "$EASY"
    "$PY" -I -X utf8 "$CHECKOUT/tools/engine/o2n_engine.py" "$@" 2>&1 | tee "$LAST"
    grep -q '"t": "end", "ok": true' "$LAST"
}
# A field of the last engine result: res a b 0 c  ->  data["a"]["b"][0]["c"]
res() {
    "$PY" -I - "$LAST" "$@" <<'EOF'
import json, sys
d = None
for line in open(sys.argv[1], encoding="utf-8", errors="replace"):
    try:
        o = json.loads(line)
    except ValueError:
        continue
    if o.get("t") == "result":
        d = o.get("data")
for p in sys.argv[2:]:
    if isinstance(d, list):
        d = d[int(p)] if p.isdigit() and int(p) < len(d) else None
    elif isinstance(d, dict):
        d = d.get(p)
    else:
        d = None
print("" if d is None else (json.dumps(d) if isinstance(d, (dict, list)) else
                            str(d).lower() if isinstance(d, bool) else d))
EOF
}
# The status of one step of `state`: step_status <id>
step_status() {
    "$PY" -I - "$LAST" "$1" <<'EOF'
import json, sys
for line in open(sys.argv[1], encoding="utf-8", errors="replace"):
    try:
        o = json.loads(line)
    except ValueError:
        continue
    if o.get("t") == "result":
        for s in o["data"].get("steps", []):
            if s.get("id") == sys.argv[2]:
                print(s.get("status", ""))
EOF
}
# The error text of the last engine call
eng_error() {
    "$PY" -I - "$LAST" <<'EOF'
import json, sys
for line in open(sys.argv[1], encoding="utf-8", errors="replace"):
    try:
        o = json.loads(line)
    except ValueError:
        continue
    if o.get("t") == "error":
        print((o.get("text") or "") + "|" + (o.get("fix") or ""))
EOF
}
eng_fail() {  # eng_fail <what>
    local e; e="$(eng_error | tail -1)"
    fail "$1: ${e%%|*}" "${e#*|}"
}

latest_tag() {
    # /releases/latest redirects to /releases/tag/<tag>
    curl -fsSI --max-time 20 "$URL/releases/latest" 2>/dev/null |
        tr -d '\r' | sed -n 's#^[Ll]ocation: .*/releases/tag/\(.*\)$#\1#p' | tail -1
}

cmd_setup_root() {
    [ "$(id -u)" = 0 ] || fail "setup-root must run as root"
    export DEBIAN_FRONTEND=noninteractive
    out "STEP|1|2|Updating the package list"
    apt-get update -q || fail "apt-get update failed" "Check that Windows has internet, then try again."
    out "STEP|2|2|Installing curl, ffmpeg and the OpenGL drivers"
    apt-get install -y -q curl ca-certificates ffmpeg libgl1-mesa-dri zenity file \
        || fail "apt-get install failed" "Run Setup again. If it keeps failing, run 'sudo apt-get update' in Ubuntu."
    done_ok
}

cmd_mount() {
    [ "$(id -u)" = 0 ] || fail "mount must run as root"
    local L; L="$(printf '%s' "${1:-}" | tr 'A-Z' 'a-z' | tr -cd 'a-z' | cut -c1)"
    [ -n "$L" ] || fail "No drive letter given"
    local M="/mnt/$L"
    # A drive plugged in after WSL started is not mounted; a card taken out and
    # put back leaves a dead mount.
    if mountpoint -q "$M" && ! ls "$M" >/dev/null 2>&1; then
        umount -l "$M" 2>/dev/null
    fi
    if ! mountpoint -q "$M"; then
        mkdir -p "$M"
        mount -t drvfs "${L^^}:" "$M" 2>&1 || fail "Could not reach drive ${L^^}: from WSL" \
            "Check that the SD card is in the reader and shows in Windows Explorer."
    fi
    kv mounted "$M"
    done_ok
}

cmd_check() {
    kv glibc "$(ldd --version 2>/dev/null | head -1 | grep -o '[0-9]\+\.[0-9]\+$')"
    kv distro "$(. /etc/os-release 2>/dev/null; echo "${PRETTY_NAME:-?}")"
    kv mem_gib "$(awk '/MemTotal/ {printf "%.1f", $2/1048576}' /proc/meminfo)"
    kv free_gib "$(df -Pk "$HOME" | awk 'NR==2 {printf "%.0f", $4/1048576}')"
    kv ffmpeg "$(command -v ffprobe >/dev/null && echo yes || echo no)"
    kv curl "$(command -v curl >/dev/null && echo yes || echo no)"
    if load_env; then
        kv installed "$TAG"
        kv checkout "$CHECKOUT"
    else
        kv installed ""
    fi
    done_ok
}

cmd_install() {
    local force="${1:-}"
    command -v curl >/dev/null || fail "curl is missing" "Press Set up again (it installs the Linux packages first)."
    mkdir -p "$EASY" "$WORK"
    out "STEP|1|4|Looking for the newest Ounce2NX release"
    local tag; tag="$(latest_tag)"
    if load_env && [ "$force" != force ]; then
        if [ -z "$tag" ] || [ "$tag" = "$TAG" ]; then
            info "Ounce2NX ${TAG} is installed and up to date."
            kv installed "$TAG"; kv checkout "$CHECKOUT"
            doctor; done_ok
        fi
        info "Updating Ounce2NX $TAG to $tag."
    fi
    [ -n "$tag" ] || tag="latest"
    info "Release: $tag"

    out "STEP|2|4|Downloading the Ounce2NX app (about 110 MB)"
    local dl="$EASY/download"
    rm -rf "$dl"; mkdir -p "$dl"
    local src="${O2N_EASY_APPIMAGE:-}"          # tests: a local AppImage
    if [ -n "$src" ]; then
        cp "$src" "$dl/$APPIMAGE_NAME"
    else
        local u="$URL/releases/latest/download/$APPIMAGE_NAME"
        [ "$tag" != latest ] && u="$URL/releases/download/$tag/$APPIMAGE_NAME"
        curl -fL --retry 3 --progress-bar -o "$dl/$APPIMAGE_NAME" "$u" 2>&1 |
            tr '\r' '\n' | grep -o '[0-9.]*%' | awk '{ if ($0 != last) { print "@@PCT|" $0; last=$0; fflush() } }'
        [ "${PIPESTATUS[0]}" = 0 ] || fail "Download failed: $u" "Check the internet connection and try again."
    fi
    [ "$(head -c 4 "$dl/$APPIMAGE_NAME" | od -An -c | tr -d ' ')" = '177ELF' ] ||
        fail "The download is not an AppImage" "Try again later; GitHub may be busy."
    chmod +x "$dl/$APPIMAGE_NAME"

    out "STEP|3|4|Unpacking it"
    (cd "$dl" && "./$APPIMAGE_NAME" --appimage-extract >/dev/null 2>&1) ||
        fail "Could not unpack the AppImage" "Your Ubuntu may be too old: Ubuntu 22.04 or newer is needed."
    local root="$dl/squashfs-root"
    local pay="$root/usr/share/ounce2nx/payload"
    local fetch="$root/usr/bin/engine/o2n_fetch.py"
    [ -f "$pay/payload.json" ] && [ -f "$fetch" ] || fail "The AppImage has an unexpected layout" \
        "This helper may need an update for this Ounce2NX version."

    out "STEP|4|4|Installing the tools (Python, shader tools, runtime)"
    mkdir -p "$DATA"
    local log="$EASY/install.jsonl"
    "$pay/python/bin/python3" -I -X utf8 "$fetch" bundled "$pay" "$DATA" 2>&1 | tee "$log"
    grep -q '"t": "end", "ok": true' "$log" || fail "Installing the tools failed" "See the log above."
    local vals
    vals="$("$pay/python/bin/python3" -I - "$log" <<'EOF'
import json, sys
for line in open(sys.argv[1], encoding="utf-8", errors="replace"):
    try:
        o = json.loads(line)
    except ValueError:
        continue
    if o.get("t") == "result":
        d = o["data"]
        print(d.get("dir", ""))
        print(d.get("python", ""))
EOF
)"
    CHECKOUT="$(printf '%s\n' "$vals" | sed -n 1p)"
    PY="$(printf '%s\n' "$vals" | sed -n 2p)"
    [ -f "$CHECKOUT/tools/engine/o2n_engine.py" ] && [ -x "$PY" ] ||
        fail "The installed tools were not found" "Press Set up again with 'Reinstall'."
    if [ "$tag" = latest ]; then
        tag="$("$PY" -I -c 'import json,sys;d=json.load(open(sys.argv[1]));print(d.get("ref") or d.get("commit","")[:12])' "$pay/payload.json")"
    fi
    printf 'CHECKOUT=%q\nPY=%q\nTAG=%q\n' "$CHECKOUT" "$PY" "$tag" > "$EASY/env"
    # Keep the AppImage for the "official app" button; drop the unpacked copy.
    mv -f "$dl/$APPIMAGE_NAME" "$EASY/$APPIMAGE_NAME"
    rm -rf "$dl"
    info "Ounce2NX $tag installed."
    kv installed "$tag"; kv checkout "$CHECKOUT"
    doctor
    done_ok
}

doctor() {
    load_env || return 0
    export O2N_OUTPUT="$WORK/output" O2N_WORK="$WORK/work"
    [ -f "$HOME/.switch/prod.keys" ] && export O2N_KEYS="$HOME/.switch/prod.keys"
    mkdir -p "$O2N_OUTPUT" "$O2N_WORK"
    eng doctor >/dev/null
    "$PY" -I - "$LAST" <<'EOF'
import json, sys
for line in open(sys.argv[1], encoding="utf-8", errors="replace"):
    try:
        o = json.loads(line)
    except ValueError:
        continue
    if o.get("t") == "result":
        for c in o["data"].get("checks", []):
            # Ignored: building from source, USB and FTP (this app has its own ways).
            if c.get("id") in ("devkitpro", "make", "cmake", "ninja", "usb", "console"):
                continue
            print("@@CHECK|%s|%s|%s|%s" % (c.get("id"), c.get("status"), c.get("title"),
                  (c.get("detail") or "").replace("\n", " ").replace("|", "/")))
EOF
}

cmd_games() {
    load_env || fail "Ounce2NX is not installed yet" "Press Set up first."
    eng games
    done_ok
}

cmd_stop() {
    load_env || fail "Ounce2NX is not installed yet"
    export O2N_OUTPUT="$WORK/output" O2N_WORK="$WORK/work"
    eng job-stop "$1" >/dev/null
    info "Stopped. Pressing Convert again continues where it stopped."
    done_ok
}

cmd_gui() {
    [ -x "$EASY/$APPIMAGE_NAME" ] || fail "The app is not downloaded yet" "Press Set up first."
    cd "$HOME" && exec "$EASY/$APPIMAGE_NAME" --appimage-extract-and-run
}

# The game's own icon out of the NUP (the update's, else the base game's):
# nup_icon <nup> <out file>. Fails when the NUP has none.
nup_icon() {
    "$PY" -I - "$CHECKOUT/tools/host" "$1" "$2" <<'EOF'
import os, sys
sys.path.insert(0, sys.argv[1])
import o2n_nup as n
best = None
with n.Nup(sys.argv[2]) as nup:
    for k in nup.packages:
        if k.kind not in (n.BASE, n.UPDATE):
            continue
        try:
            v = k.meta().get(n.T_ICON)
        except n.Error:
            continue
        if n.is_image(v) and (best is None or k.version >= best[0]):
            best = (k.version, v)
if best is None:
    sys.exit(1)
with open(sys.argv[3], "wb") as f:
    f.write(best[1])
EOF
}

# Any picture -> the icon the HOME menu shows: 256x256 baseline JPEG of at
# most 128 KiB, transparency on white. to_icon <in> <out>
to_icon() {
    local q
    for q in 2 3 4 5 6 8 10 13 16 20; do
        ffmpeg -nostdin -v error -y -i "$1" -filter_complex \
            "color=c=white:s=256x256[bg];[0:v]scale=256:256:force_original_aspect_ratio=increase:flags=lanczos,crop=256:256[fg];[bg][fg]overlay=shortest=1:format=auto,format=yuvj420p" \
            -frames:v 1 -q:v "$q" -f mjpeg "$2" || return 1
        [ -s "$2" ] || return 1
        [ "$(stat -c %s "$2")" -le 131072 ] && return 0
    done
    return 1
}

# set_icon <folder> <nup path> <Windows picture path, or empty: the NUP's>
set_icon() {
    local folder="$1" nup="$2" pic_win="$3" dir="$WORK/icons" src
    command -v ffmpeg >/dev/null || { warn "ffmpeg is missing, so no icon: press Set up, then Convert again."; return 0; }
    mkdir -p "$dir"
    if [ -n "$pic_win" ]; then
        src="$(wslpath -a "$pic_win" 2>/dev/null)"
        [ -f "$src" ] || { warn "The icon picture was not found: $pic_win. No new icon this time."; return 0; }
        info "Icon: your picture $(basename "$src")."
    else
        src="$dir/$folder-nup.img"
        if ! nup_icon "$nup" "$src" 2>/dev/null; then
            warn "This NUP holds no icon. Choose a picture under Icon, then press Convert again."
            return 0
        fi
        info "Icon: the game's own, taken from the NUP."
    fi
    local tmp="$dir/$folder.new.jpg" icon="$dir/$folder.jpg"
    to_icon "$src" "$tmp" || { warn "Could not convert the icon picture. Try a PNG or JPEG."; return 0; }
    # Same bytes as before: leave it, so the built title is not rebuilt.
    cmp -s "$tmp" "$icon" 2>/dev/null || cp -f "$tmp" "$icon"
    eng set-local "$folder" "icon=$icon" >/dev/null || eng_fail "Setting the icon failed"
    info "Icon ready (256x256 JPEG, $(( $(stat -c %s "$icon") / 1024 )) KB)."
}

cmd_convert() {
    local folder="$1" nup_win="$2" keys_win="$3" via="$4" via_arg="$5" movies="$6" winout="$7" icon_win="${8:-}"
    load_env || fail "Ounce2NX is not installed yet" "Press Set up first."
    local N=8
    export O2N_OUTPUT="$WORK/output" O2N_WORK="$WORK/work"
    mkdir -p "$O2N_OUTPUT" "$O2N_WORK" "$WORK/dumps"

    # 1 ---------------------------------------------------------------------
    out "STEP|1|$N|Checking your files"
    local nup keys
    nup="$(wslpath -a "$nup_win" 2>/dev/null)" || fail "Cannot read the path $nup_win"
    [ -f "$nup" ] || fail "The NUP file was not found: $nup_win"
    keys="$(wslpath -a "$keys_win" 2>/dev/null)" || fail "Cannot read the path $keys_win"
    [ -f "$keys" ] || fail "The keys file was not found: $keys_win"
    mkdir -p "$HOME/.switch"; chmod 700 "$HOME/.switch"
    install -m 600 "$keys" "$HOME/.switch/prod.keys" || fail "Could not copy the keys file"
    export O2N_KEYS="$HOME/.switch/prod.keys"
    info "Keys copied into Ubuntu (they stay on this PC)."

    local nup_gib nup_size free_gib
    nup_size="$(stat -c %s "$nup")"
    nup_gib=$(( (nup_size + (1<<30) - 1) >> 30 ))
    free_gib=$(df -Pk "$WORK" | awk 'NR==2 {print int($4/1048576)}')
    info "NUP: $(basename "$nup") ($(awk -v b="$nup_size" 'BEGIN {printf "%.1f", b/1073741824}') GiB). Free in Ubuntu: ${free_gib} GiB."
    if [ "$free_gib" -lt $(( nup_gib * 2 + 10 )) ]; then
        warn "Space is tight: the extracted game, shader work files and packs need roughly $(( nup_gib * 2 + 10 )) GiB in Ubuntu (on your C: drive)."
    fi
    case "$via" in
        card|folder)
            local dest
            if [ "$via" = card ]; then
                local L; L="$(printf '%s' "$via_arg" | tr 'A-Z' 'a-z' | cut -c1)"
                dest="/mnt/$L"
            else
                dest="$(wslpath -a "$via_arg" 2>/dev/null)"
                mkdir -p "$dest" 2>/dev/null
            fi
            [ -d "$dest" ] && [ -w "$dest" ] || fail "Cannot write to $via_arg" \
                "Check the SD card / folder is there and not write-protected."
            VIA="$dest" ;;
        ftp)
            export O2N_FTP_HOST="${via_arg%%:*}"
            if [ "$via_arg" != "${via_arg#*:}" ]; then export O2N_FTP_PORT="${via_arg#*:}"; else export O2N_FTP_PORT=5000; fi
            export O2N_FTP_USER="${O2N_FTP_USER:-anonymous}" O2N_FTP_PASS="${O2N_FTP_PASS:-}"
            VIA="ftp" ;;
        *) fail "Unknown destination $via" ;;
    esac

    # 2 ---------------------------------------------------------------------
    out "STEP|2|$N|Reading the NUP"
    eng nup-info "$nup" || eng_fail "Could not read the NUP"

    # 3 ---------------------------------------------------------------------
    out "STEP|3|$N|Extracting the game dump (one time per NUP)"
    local base; base="$(basename "$nup")"; base="${base%.*}"
    local stamp="$WORK/dumps/$base.from"
    local sig; sig="$(stat -c '%s %Y' "$nup") $nup"
    eng state "$folder" >/dev/null || eng_fail "Could not read the game's state"
    if [ -f "$stamp" ] && [ "$(cat "$stamp")" = "$sig" ] && [ "$(step_status dump)" = done ]; then
        info "Already extracted: $WORK/dumps/$base"
    else
        rm -f "$stamp"
        eng nup "$folder" "$nup" "$WORK/dumps" || eng_fail "Extracting the NUP failed"
        printf '%s' "$sig" > "$stamp"
    fi

    # 4 ---------------------------------------------------------------------
    out "STEP|4|$N|Setting the HOME menu icon"
    set_icon "$folder" "$nup" "$icon_win"

    out "STEP|5|$N|Building the title (NSP)"
    eng state "$folder" >/dev/null || eng_fail "Could not read the game's state"
    if [ "$(step_status nsp)" = done ]; then
        info "The title is built already."
    else
        eng build-nsp "$folder" || eng_fail "Building the NSP failed"
    fi

    # 5 ---------------------------------------------------------------------
    out "STEP|6|$N|Building the shader pack (the long part: an hour or more)"
    eng state "$folder" >/dev/null || eng_fail "Could not read the game's state"
    if [ "$(step_status shaders)" = done ]; then
        info "The shader pack is built already."
    else
        if [ "$(res job state)" != running ]; then
            eng shaders "$folder" >/dev/null || eng_fail "The shader pack build did not start"
        else
            info "A build is running already: following it."
        fi
        eng job-watch "$folder" || eng_fail "The shader pack build stopped"
    fi

    # 6 ---------------------------------------------------------------------
    out "STEP|7|$N|Movie pack"
    if [ "$movies" = 1 ]; then
        if ! command -v ffprobe >/dev/null; then
            warn "ffmpeg is missing: skipping movies. Press Set up to install it."
        else
            eng movies-check "$folder" || eng_fail "Checking the movies failed"
            case "$(res status)" in
                missing|incomplete|no_file)
                    eng movies "$folder" || eng_fail "Re-encoding the movies failed" ;;
                *) info "Movies: $(res text)" ;;
            esac
        fi
    else
        info "Skipped (turned off)."
    fi

    # 7 ---------------------------------------------------------------------
    out "STEP|8|$N|Copying to the Switch's SD card"
    eng --via "$VIA" push "$folder" changed || eng_fail "Copying failed"
    sync 2>/dev/null

    # The NSP on Windows too
    eng state "$folder" >/dev/null
    local nsp; nsp="$(res nsp)"
    if [ -n "$winout" ] && [ -f "$nsp" ]; then
        local wo; wo="$(wslpath -a "$winout" 2>/dev/null)"
        if [ -n "$wo" ] && mkdir -p "$wo" && cp -f "$nsp" "$wo/"; then
            kv nsp_windows "$(wslpath -w "$wo/$(basename "$nsp")")"
        fi
    fi
    kv nsp_name "$(basename "$nsp")"
    for w in $(res warnings | "$PY" -I -c 'import json,sys;[print(x["id"]) for x in json.load(sys.stdin)]' 2>/dev/null); do
        warn "Still missing: $w pack"
    done
    done_ok
}

cmd="${1:-}"; shift || true
case "$cmd" in
    setup-root) cmd_setup_root "$@" ;;
    mount)      cmd_mount "$@" ;;
    check)      cmd_check "$@" ;;
    install)    cmd_install "$@" ;;
    games)      cmd_games "$@" ;;
    convert)    [ $# -ge 7 ] || fail "convert needs 7 or 8 arguments"; cmd_convert "$@" ;;
    stop)       cmd_stop "$@" ;;
    gui)        cmd_gui "$@" ;;
    *) fail "unknown command: $cmd" ;;
esac
