#!/bin/zsh
# Run the automatic test of the preview ride in the open Unity editor (see WFT_Builder_PlayTest.cs) and print
# WFT_PLAYTEST_LOG.txt. Shares the lock with Tools/wft_build.sh.
#   Tools/wft_playtest.sh        simulated ride in the editor (works with Unity in the background)
#   Tools/wft_playtest.sh play   real play mode (the Unity window must be in front)
# exit:  0 PASS, 1 compile errors, 2 timeout, 3 test FAILED, 4 lock busy
cd "$(dirname "$0")/.."
source Tools/wft_lock.sh
rm -f WFT_PLAYTEST_LOG.txt
before=$(stat -f %m WFT_BUILD_LOG.txt 2>/dev/null || echo 0)
mode=ride-test; [[ "$1" == "play" ]] && mode=play-test
echo "$mode $(date +%s)" > WFT_BUILD_REQUEST.txt
for i in {1..210}; do
  sleep 2
  if [[ -f WFT_PLAYTEST_LOG.txt ]] && grep -q "^RESULT:" WFT_PLAYTEST_LOG.txt; then
    sleep 3; cat WFT_PLAYTEST_LOG.txt
    grep -q "^RESULT: PASS" WFT_PLAYTEST_LOG.txt && exit 0
    exit 3
  fi
  # the editor answers a request with a fresh "COMPILE FAILED" build log when the scripts do not compile
  now=$(stat -f %m WFT_BUILD_LOG.txt 2>/dev/null || echo 0)
  if [[ "$now" != "$before" && ! -f WFT_BUILD_REQUEST.txt ]] && grep -q "COMPILE FAILED" WFT_BUILD_LOG.txt; then
    echo "== COMPILE ERRORS =="; grep -i "^  Error" WFT_COMPILE_LOG.txt | tail -20; exit 1
  fi
done
echo "== timeout =="; cat WFT_PLAYTEST_LOG.txt 2>/dev/null; rm -f WFT_BUILD_REQUEST.txt; exit 2
