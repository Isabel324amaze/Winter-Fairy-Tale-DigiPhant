# Shared by wft_build.sh / wft_playtest.sh (sourced): one request at a time for the open Unity editor.
# Exit codes of the callers: 0 ok, 1 compile errors, 2 timeout (editor closed / busy / in play mode), 3 build or test failed, 4 lock busy.
lock=.wft_build.lock
got=0
for i in {1..450}; do
  if mkdir $lock 2>/dev/null; then got=1; break; fi
  # stale lock (its holder was killed): older than 10 minutes, longer than any request can take
  if [[ -d $lock && $(( $(date +%s) - $(stat -f %m $lock 2>/dev/null || date +%s) )) -gt 600 ]]; then rmdir $lock 2>/dev/null; fi
  sleep 2
done
if [[ $got != 1 ]]; then echo "== another build / test has held the Unity lock for 15 minutes; giving up =="; exit 4; fi
trap 'rmdir $lock 2>/dev/null' EXIT
trap 'rm -f WFT_BUILD_REQUEST.txt; exit 130' INT TERM HUP
