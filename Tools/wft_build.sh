#!/bin/zsh
# Ask the open Unity editor to rebuild (see CLAUDE.md) and wait for the result. Safe to call from several
# shells at once: requests are queued with a lock directory.
# usage: Tools/wft_build.sh "look=pastel castle=procedural boss-sheet no-previews"
# exit:  0 built, 1 compile errors (nothing built), 2 timeout, 3 a build step failed, 4 lock busy
cd "$(dirname "$0")/.."
source Tools/wft_lock.sh
before=$(stat -f %m WFT_BUILD_LOG.txt 2>/dev/null || echo 0)
csize=$(stat -f %z WFT_COMPILE_LOG.txt 2>/dev/null || echo 0)
echo "build ${1:-} $(date +%s)" > WFT_BUILD_REQUEST.txt
for i in {1..150}; do
  sleep 2
  now=$(stat -f %m WFT_BUILD_LOG.txt 2>/dev/null || echo 0)
  if [[ ! -f WFT_BUILD_REQUEST.txt && "$now" != "$before" ]]; then
    sleep 1
    if grep -q "COMPILE FAILED" WFT_BUILD_LOG.txt; then
      echo "== COMPILE ERRORS (nothing was built) =="
      tail -c +$((csize+1)) WFT_COMPILE_LOG.txt | grep -i "^  Error" | sort -u | head -25
      exit 1
    fi
    echo "== build finished =="
    grep -n "FAIL\|FATAL\|WARN\|boss\|coaster\|render cost\|Total" WFT_BUILD_LOG.txt | tail -45
    if grep -qE '^\[FAIL\]|^FATAL|^  FAIL ' WFT_BUILD_LOG.txt; then echo "== a build step FAILED (see the FAIL lines) =="; exit 3; fi
    exit 0
  fi
done
echo "== timeout: Unity did not finish (is the editor open and not in play mode?) =="; rm -f WFT_BUILD_REQUEST.txt; exit 2
