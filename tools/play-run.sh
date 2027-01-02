#!/bin/sh
# Runs a play script under Movie Maker, from the repository root, and reuses the stored result when its inputs
# are unchanged (docs/agents/verification.md states the rest):
#   sh tools/play-run.sh <stem> --content <folder> [--game-view] [--layout <file>] [--seed <s>] [--size <n>] [--opponents <list|seed>] [--load <slot>] [--saves <folder>] --fps <n> [--fresh] [--repro] [--timeout <s>]
# A Godot run that has not ended after --timeout seconds (default 1800) is stopped, and the call exits 6.
# The input hash does not cover the files of a content folder outside src/, scenes/ and content/, such as an install:
# after an edit to one, pass --fresh. PLAY_RUN_MISE, PLAY_RUN_GODOT, and PLAY_RUN_DOTNET replace the mise, Godot, and
# dotnet binaries.
set -u

usage() {
  echo "play-run.sh: $1" >&2
  echo "usage: sh tools/play-run.sh <stem> --content <folder> [--game-view] [--layout <file>] [--seed <s>] [--size <n>] [--opponents <list|seed>] [--load <slot>] [--saves <folder>] --fps <n> [--fresh] [--repro] [--timeout <s>]" >&2
  exit 2
}

[ $# -ge 1 ] || usage "missing stem"
stem=$1
shift
case "$stem" in
  "" | */* | *..* | -* | .*) usage "bad stem: $stem" ;;
esac

seed=
size=
opponents=
load=
saves=
fps=
fresh=
repro=
mode=map
layout=
content=
limit=1800
while [ $# -gt 0 ]; do
  case "$1" in
    --seed | --size | --opponents | --load | --saves | --fps | --layout | --content | --timeout)
      [ $# -ge 2 ] || usage "$1 needs a value"
      case "$1" in
        --seed) [ -n "$2" ] || usage "--seed needs a value"; seed=$2 ;;
        --size) [ -n "$2" ] || usage "--size needs a value"; size=$2 ;;
        --opponents) [ -n "$2" ] || usage "--opponents needs a value"; opponents=$2 ;;
        --load) [ -n "$2" ] || usage "--load needs a value"; load=$2 ;;
        --saves) [ -n "$2" ] || usage "--saves needs a folder"; saves=$2 ;;
        --fps) fps=$2 ;;
        --timeout) limit=$2 ;;
        --layout) [ -n "$2" ] || usage "--layout needs a file"; layout=$2 ;;
        --content)
          [ -z "$content" ] || usage "repeated --content"
          [ -n "$2" ] || usage "--content needs a folder"
          content=$2
          ;;
      esac
      shift 2
      ;;
    --game-view)
      mode=game-view
      shift
      ;;
    --fresh)
      fresh=1
      shift
      ;;
    --repro)
      [ -z "$repro" ] || usage "repeated --repro"
      repro=1
      shift
      ;;
    *) usage "unknown argument: $1" ;;
  esac
done

case "$fps" in
  "" | 0* | *[!0-9]*) usage "--fps needs a positive whole number" ;;
esac
case "$size" in
  0* | *[!0-9]*) usage "--size needs a positive whole number" ;;
esac
case "$limit" in
  "" | 0* | *[!0-9]*) usage "--timeout needs a positive whole number of seconds" ;;
esac
if [ -n "$layout" ]; then
  mode=game-view
  [ -z "$seed" ] && [ -z "$size" ] || usage "--layout holds its own seed and size: pass no --seed or --size"
  [ -f "$layout" ] || usage "no layout file $layout"
fi
case "$load" in
  0* | *[!0-9]*) usage "--load needs a positive whole number" ;;
esac
if [ -n "$load" ]; then
  mode=game-view
  [ -z "$seed$size$layout$opponents" ] || usage "--load goes on with a saved game: pass no --seed, --size, --layout, or --opponents"
  [ -n "$saves" ] || usage "--load needs --saves: the run's own save slots are empty"
fi
if [ -n "$saves" ]; then
  case "$(CDPATH= cd -- "$saves" 2>/dev/null && pwd -P)/" in
    "$(pwd -P)/play-out/$stem/"*) usage "--saves lies in play-out/$stem, which this run empties" ;;
  esac
fi
script=play/$stem.play
[ -f "$script" ] || usage "no play script $script"
[ -n "$content" ] || usage "--content <folder> is missing: it names the content folder, such as content/basic"
# The physical absolute path, so every spelling of one folder (relative, ./, a trailing /, a symlink) is one key.
folder=$(CDPATH= cd -- "$content" 2>/dev/null && pwd -P) || usage "no content folder $content"
mise=${PLAY_RUN_MISE:-mise}
dotnet=${PLAY_RUN_DOTNET:-dotnet}

# Runs Godot under mise, so that $GODOT and the pinned tools are on hand.
godot() {
  "$mise" exec -- sh -c 'exec "${PLAY_RUN_GODOT:-$GODOT}" "$@"' sh "$@"
}

version=$(godot --version 2>/dev/null) || usage "cannot read the Godot version"

# One call per stem at a time, locked before the hash so a waiting call hashes the inputs it runs on. The lock
# holds the owner's pid; a lock whose pid is dead is taken over, and so is a lock with no pid after a grace of
# 5 seconds (its owner was killed between creating it and writing the pid). `ps -p` finds a live process of
# another user, which kill -0 reports as gone (EPERM), and needs no locale. A pid counts as dead only when
# `ps -p <pid> -o pid=` exits 1 with no output and the same `ps` lists this call's own pid; a missing ps, a ps
# without -p, and any other result read as live. The takeover mutex holds its holder's pid and is stale when that
# pid is dead, or, with no pid in it, after the same 5 seconds grace. A lock is never moved off its path: it is
# removed only by a call that holds the mutex (its own pid is in it), judged the lock stale there, and finds the
# pid it judged still in the lock. A stale mutex is never moved: one reaper per holder, serialized by the directory
# $mutex.reap.<holder> (which holds the reaper's pid), judges it again in place with the same holder in it and
# removes it. The EXIT trap removes only a lock that holds its pid.
lock=play-out/.lock-$stem
mutex=$lock.takeover
older() {
  m=$(stat -c %Y "$1" 2>/dev/null || stat -f %m "$1" 2>/dev/null) || return 1
  [ $(($(date +%s) - m)) -gt 5 ]
}
# Is the process of pid $1 dead?
gone() {
  listed=$(ps -p "$1" -o pid= 2>/dev/null)
  [ $? -eq 1 ] && [ -z "$listed" ] && [ -n "$(ps -p $$ -o pid= 2>/dev/null)" ]
}
# Judges the lock, and leaves the pid it judged in $judged.
stale() {
  judged=$(cat "$lock/pid" 2>/dev/null)
  if [ -n "$judged" ]; then gone "$judged"; else older "$lock"; fi
}
# Judges the mutex at path $1.
mutex_stale() {
  holder=$(cat "$1/pid" 2>/dev/null)
  if [ -n "$holder" ]; then gone "$holder"; else older "$1"; fi
}
# Does the mutex at its path hold this call's pid?
holds_mutex() { [ "$(cat "$mutex/pid" 2>/dev/null)" = "$$" ]; }
waited=
mkdir -p play-out 2>/dev/null
until mkdir "$lock" 2>/dev/null; do
  if [ ! -d play-out ] || [ ! -w play-out ]; then
    echo "play-run.sh: cannot write play-out/" >&2
    exit 2
  fi
  if stale; then
    # Only the holder of the takeover mutex removes a lock, after judging it stale again while holding it, and
    # only a lock that still holds the pid it judged. No other call can create the lock path while the stale
    # lock still stands there. The holder acts only while its pid is in the mutex, and removes the mutex then.
    if mkdir "$mutex" 2>/dev/null; then
      echo $$ >"$mutex/pid"
      if holds_mutex && stale && [ "$(cat "$lock/pid" 2>/dev/null)" = "$judged" ] && holds_mutex; then rm -rf "$lock"; fi
      if holds_mutex; then rm -rf "$mutex"; fi
      continue
    fi
    # A call never waits on a mutex that holds its own pid outside the section above (pid reuse: a dead earlier
    # call with this call's pid left it there).
    if holds_mutex; then
      rm -rf "$mutex"
      continue
    fi
    # A stale mutex is cleared in place, never moved: while it stands no call can create the mutex path. One
    # reaper per holder (the pid in the mutex, or "nopid") holds the directory $mutex.reap.<holder>, which holds
    # the reaper's pid, judges the mutex stale again with the same holder in it, and removes it. A reap directory
    # is stale by the mutex's rule and removed by the next call that judges a mutex of that holder, which retries;
    # one whose mutex is gone stays until removed by hand and blocks nothing.
    if [ -d "$mutex" ] && mutex_stale "$mutex"; then
      key=${holder:-nopid}
      reap=$mutex.reap.$key
      if mkdir "$reap" 2>/dev/null; then
        echo $$ >"$reap/pid"
        if mutex_stale "$mutex" && [ "${holder:-nopid}" = "$key" ]; then rm -rf "$mutex"; fi
        if [ "$(cat "$reap/pid" 2>/dev/null)" = "$$" ]; then rm -rf "$reap"; fi
        continue
      fi
      if mutex_stale "$reap"; then
        rm -rf "$reap"
        continue
      fi
    fi
  fi
  if [ -z "$waited" ]; then
    echo "play-run.sh: waiting on $lock or $mutex (remove them if no run is live)" >&2
    waited=1
  fi
  sleep 1
done
trap 'if [ "$(cat "$lock/pid" 2>/dev/null)" = "$$" ]; then rm -rf "$lock"; fi' EXIT
# Puts the visible run's output, parked during repro mode's hidden run, back in $out over the hidden run's.
unpark() {
  if [ -n "${parked:-}" ] && [ -d "$parked" ]; then
    rm -rf "$out"
    mv "$parked" "$out"
  fi
}
# Stops the process of pid $1 and every process below it, children first. Without pgrep it stops $1 alone.
killtree() {
  for child in $(pgrep -P "$1" 2>/dev/null); do killtree "$child"; done
  kill -TERM "$1" 2>/dev/null
}
# Stops a Godot run and its watchdog that are still live. Godot runs in the background, where a non-interactive shell
# ignores SIGINT for it, so a signal to this call reaches it only through here.
stop() {
  [ -n "${watch:-}" ] && kill -TERM "$watch" 2>/dev/null
  [ -n "${run:-}" ] && killtree "$run"
}
trap 'stop; unpark; exit 130' INT TERM HUP
echo $$ >"$lock/pid"

export LC_ALL=C
hash=$(
  {
    list=$(mktemp)
    # The pathspecs leave out the test projects (*.Tests), the helper projects (*.Testing), and src/Testing: no run
    # executes them, so a change to one keeps the stored result.
    git ls-files --cached --others --exclude-standard -- src scenes content \
      ':(exclude,glob)**/*.Tests/**' ':(exclude,glob)**/*.Testing/**' ':(exclude)src/Testing' | sort -u | while IFS= read -r f; do
      [ -f "$f" ] && printf '%s\n' "$f"
    done >"$list"
    [ -s "$list" ] && git hash-object --stdin-paths <"$list" | paste -d ' ' "$list" -
    rm -f "$list"
    for f in project.godot OpenSettlers.csproj global.json Directory.Build.props; do
      if [ -f "$f" ]; then echo "$f $(git hash-object -- "$f")"; else echo "$f missing"; fi
    done
    echo "script $(git hash-object -- "$script")"
    echo "mode $mode"
    echo "layout $layout"
    [ -n "$layout" ] && echo "layout-content $(git hash-object -- "$layout")"
    echo "seed $seed"
    echo "size $size"
    echo "opponents $opponents"
    echo "load $load"
    echo "saves $saves"
    if [ -n "$load" ]; then
      save=$saves/$(printf 'slot-%02d.save' "$load")
      [ -f "$save" ] && echo "save-content $(git hash-object -- "$save")"
    fi
    echo "content $folder"
    echo "fps $fps"
    echo "godot $version"
  } | git hash-object --stdin
)

out=play-out/$stem
cache=play-out/.cache
entry=$cache/$hash

# Runs the play script under Godot with the arguments in $extra after it, writing into $out and the log into $log;
# sets $status. A watchdog stops a run that has not ended after $limit seconds: the status is then 6 and $timedout
# is set, and the log ends with a line that says so.
play() {
  set -- --path . --write-movie "$out/frame.png" --fixed-fps "$fps" -- --content "$folder"
  if [ "$mode" = game-view ]; then set -- "$@" --game-view; else set -- "$@" --map; fi
  [ -n "$layout" ] && set -- "$@" --layout "$layout"
  [ -n "$seed" ] && set -- "$@" --seed "$seed"
  [ -n "$size" ] && set -- "$@" --size "$size"
  [ -n "$opponents" ] && set -- "$@" --opponents "$opponents"
  [ -n "$load" ] && set -- "$@" --load "$load"
  [ -n "$saves" ] && set -- "$@" --saves "$saves"
  marker=play-out/.timeout-$stem.$$
  rm -f "$marker"
  godot "$@" --play "$script" $extra >"$log" 2>&1 &
  run=$!
  (
    trap 'kill "$nap" 2>/dev/null; exit 0' TERM
    sleep "$limit" &
    nap=$!
    wait "$nap"
    : >"$marker"
    killtree "$run"
  ) &
  watch=$!
  wait "$run"
  status=$?
  kill -TERM "$watch" 2>/dev/null
  wait "$watch" 2>/dev/null
  run=
  watch=
  if [ -e "$marker" ]; then
    rm -f "$marker"
    status=6
    timedout=1
    echo "play-run.sh: the run did not end within $limit s and was stopped (--timeout)" >>"$log"
  fi
}

# Lists the files under folder $1, one relative path per line, in byte order.
files() {
  (cd "$1" && find . -type f | sed 's|^\./||' | sort)
}

# Compares the visible run's folder $1 with the hidden run's folder $2: prints the first difference and fails, or
# succeeds when the folders hold the same files with the same bytes.
same() {
  { files "$1"; files "$2"; } | sort -u | while IFS= read -r f; do
    if [ ! -f "$1/$f" ]; then
      echo "play-run.sh: repro: $f: the visible run lacks it"
    elif [ ! -f "$2/$f" ]; then
      echo "play-run.sh: repro: $f: the hidden run lacks it"
    elif ! cmp -s "$1/$f" "$2/$f"; then
      echo "play-run.sh: repro: $f: the bytes differ"
    else
      continue
    fi
    exit 1
  done
}

rm -rf "$out"
mkdir -p "$out"
if [ -n "$repro" ]; then
  # Both runs write into $out, where Godot puts a play run's shots and dumps. The visible run's output waits in
  # $parked during the hidden run and goes back to $out after it, or on a signal (unpark).
  stash=play-out/.repro/$stem
  parked=$stash/visible
  hidden=$stash/hidden
  rm -rf "$stash"
  mkdir -p "$stash"
  log=$(mktemp)
  if ! "$mise" exec -- "$dotnet" build OpenSettlers.csproj >"$log" 2>&1; then
    how=repro-build
    status=3
    cat "$log"
  else
    extra=
    play
    cat "$log"
    how=repro-run
    if [ "$status" -le 1 ]; then
      visible=$status
      mv "$out" "$parked"
      mkdir -p "$out"
      extra=--minimized
      play
      cat "$log"
      mv "$out" "$hidden"
      mv "$parked" "$out"
      if [ "$status" -le 1 ]; then
        if [ "$status" -ne "$visible" ]; then
          echo "play-run.sh: repro: the runs exit differently: visible $visible, hidden $status"
          how=repro-differ
        # The whole line PlayDriver.NeverHiddenLine (src/Viewer/PlayDriver.cs) holds; keep the two alike.
        elif grep -qxF 'WARN play run: the window was never hidden' "$log"; then
          echo "play-run.sh: repro: the window was never hidden, so the runs compare nothing; on macOS, unlock the screen and run again"
          how=repro-never-hidden
        elif same "$out" "$hidden"; then
          echo "play-run.sh: repro: match"
          how=repro-match
        else
          how=repro-differ
        fi
        if [ "$how" = repro-match ]; then status=0; else status=5; fi
      fi
    fi
  fi
  rm -f "$log"
elif [ -z "$fresh" ] && [ -f "$entry/status" ]; then
  how=reused
  cp -R "$entry/out/." "$out/"
  status=$(cat "$entry/status")
  echo "play-run.sh: reused $hash exit $status"
  cat "$entry/summary"
else
  how=run
  log=$(mktemp)
  # Godot does not build C# itself: on a missing or stale build it runs old code, or none and waits on an open
  # window, and closing that window exits 0.
  if ! "$mise" exec -- "$dotnet" build OpenSettlers.csproj >"$log" 2>&1; then
    how=build
    status=3
  else
    extra=
    play
  fi
  cat "$log"
  if [ "$status" -le 1 ]; then
    mkdir -p "$cache"
    tmp=$(mktemp -d "$cache/tmp.XXXXXX")
    mkdir "$tmp/out"
    for f in "$out"/*; do
      [ -e "$f" ] || continue
      case "${f##*/}" in
        frame[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9].png) ;;
        *) cp -R "$f" "$tmp/out/" ;;
      esac
    done
    grep -E 'WARN|ERROR' "$log" >"$tmp/summary"
    echo "$status" >"$tmp/status"
    # Move a replaced entry aside first so the rename never lands inside an existing entry.
    [ -d "$entry" ] && mv "$entry" "$tmp.old"
    mv "$tmp" "$entry" && rm -rf "$tmp.old"
  fi
  rm -f "$log"
fi

[ -n "${timedout:-}" ] && how=timeout
head=$(git rev-parse HEAD 2>/dev/null || echo none)
if [ -n "$(git status --porcelain)" ]; then dirty=dirty; else dirty=clean; fi
printf '%s\t%s\t%s\t%s\t%s\tmode=%s\tlayout=%s\tseed=%s\tsize=%s\tfps=%s\tcontent=%s\texit=%s\t%s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$hash" \
  "$head" "$dirty" "$stem" "$mode" "$layout" "$seed" "$size" "$fps" "$folder" "$status" "$how" >>play-out/runs.log
exit "$status"
