#!/bin/zsh
# Record the Snow Ridge five-level demo video in the open Unity editor (see WFT_DemoVideo.cs) and print WFT_DEMO_LOG.txt.
# Output: Recordings/WFT_SnowRidge_FiveLevels_Demo.mp4, stills in Temp/WFT_Demo/. Shares the lock with Tools/wft_build.sh.
# exit:  0 PASS, 1 compile errors, 2 timeout, 3 FAILED, 4 lock busy
cd "$(dirname "$0")/.."
source Tools/wft_lock.sh
rm -f WFT_DEMO_LOG.txt
before=$(stat -f %m WFT_BUILD_LOG.txt 2>/dev/null || echo 0)
echo "demo-video scene=snowridge $(date +%s)" > WFT_BUILD_REQUEST.txt
for i in {1..600}; do
  sleep 2
  if [[ -f WFT_DEMO_LOG.txt ]] && grep -q "^RESULT:" WFT_DEMO_LOG.txt; then
    sleep 2; cat WFT_DEMO_LOG.txt
    grep -q "^RESULT: PASS" WFT_DEMO_LOG.txt && exit 0
    exit 3
  fi
  now=$(stat -f %m WFT_BUILD_LOG.txt 2>/dev/null || echo 0)
  if [[ "$now" != "$before" && ! -f WFT_BUILD_REQUEST.txt ]] && grep -q "COMPILE FAILED" WFT_BUILD_LOG.txt; then
    echo "== COMPILE ERRORS =="; grep -i "^  Error" WFT_COMPILE_LOG.txt | tail -20; exit 1
  fi
done
echo "== timeout =="; cat WFT_DEMO_LOG.txt 2>/dev/null; rm -f WFT_BUILD_REQUEST.txt; exit 2
