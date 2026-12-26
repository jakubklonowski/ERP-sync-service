#!/bin/bash
# Stop hook: on failure, exit 2 sends the output back to Claude to fix before finishing.
INPUT=$(cat)

cd "$CLAUDE_PROJECT_DIR" || exit 0

STAMP=.claude/.verify-ok
FAILED=.claude/.verify-failed
MAX_BLOCKS=5

# Hash of every file except Markdown, so an unchanged tree is not checked twice.
fingerprint() {
  local files
  files=$(git -c core.quotepath=off ls-files -co --exclude-standard -- . ':!*.md' |
    while IFS= read -r f; do [ -f "$f" ] && echo "$f"; done)
  { echo "$files"; git hash-object --stdin-paths <<<"$files"; } | git hash-object --stdin
}

CURRENT=$(fingerprint)
[ "$CURRENT" = "$(cat "$STAMP" 2>/dev/null)" ] && exit 0

run() {
  local out last="" blocks=0
  out=$("$@" 2>&1) && return
  if grep -q '"stop_hook_active": *true' <<<"$INPUT"; then
    read -r last blocks 2>/dev/null < "$FAILED"
    # Nothing changed since the last block, or too many tries: warn the user and let Claude stop.
    if [ "$last" = "$CURRENT" ] || [ "${blocks:-0}" -ge "$MAX_BLOCKS" ]; then
      echo "{\"systemMessage\": \"verify hook: $1 $2 still fails\"}"
      exit 0
    fi
  fi
  echo "$CURRENT $((blocks + 1))" > "$FAILED"
  echo "Failed: $*" >&2
  tail -40 <<<"$out" >&2
  if [ "$2" = test ]; then
    echo "If these are new tests meant to fail (Tests stage), do not change them or implement anything: say so and finish." >&2
  fi
  exit 2
}

run dotnet build -warnaserror
run dotnet format --verify-no-changes
run dotnet test --no-build --filter "Category!=Integration"
echo "$CURRENT" > "$STAMP"
