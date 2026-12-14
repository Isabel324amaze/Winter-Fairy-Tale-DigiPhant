#!/usr/bin/env python3
"""Find flicker in a recorded playthrough: frames that pop and come straight back.

usage: flicker_scan.py <video.mp4> <out_dir>
Decodes every frame at 192x108 grey (ffmpeg), then flags
  pop    : frame i differs strongly from i-1 (mean abs diff >= 10/255) but frame i+1 or i+2 is close to i-1 again
           (diff <= 35 % of the jump): one or two frames of something that should not be there;
  flash  : mean brightness jumps >= 22/255 and is back within 3 frames;
  black  : a lone near-black frame (mean < 10) between frames that are not dark;
  strobe : brightness alternates direction 4+ times within 8 frames with steps >= 6/255.
Fades and cuts (a change that stays) are not flagged. Writes report.txt and a strip PNG (i-1, i, i+1, i+2) per hit.
"""
import subprocess, sys, os
import numpy as np

W, H, FPS = 192, 108, 30

def main(video, out):
    os.makedirs(out, exist_ok=True)
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", video, "-vf", f"scale={W}:{H}", "-pix_fmt", "gray", "-f", "rawvideo", "-"],
                         capture_output=True, check=True).stdout
    n = len(raw) // (W * H)
    f = np.frombuffer(raw[: n * W * H], np.uint8).reshape(n, H, W).astype(np.float32)
    L = f.mean(axis=(1, 2))
    d = np.zeros(n); d[1:] = np.abs(f[1:] - f[:-1]).mean(axis=(1, 2))
    hits = []
    for i in range(1, n - 2):
        jump = d[i]
        if jump >= 10:
            for k in (1, 2):
                back = np.abs(f[i + k] - f[i - 1]).mean()
                if back <= 0.35 * jump:
                    hits.append((i, "pop", f"jump {jump:.1f}, back to i-1 within {k} frame(s) (diff {back:.1f})")); break
        if abs(L[i] - L[i - 1]) >= 22:
            for k in (1, 2, 3):
                if i + k < n and abs(L[i + k] - L[i - 1]) <= 6:
                    hits.append((i, "flash", f"brightness {L[i-1]:.0f} -> {L[i]:.0f} -> {L[i+k]:.0f} within {k} frame(s)")); break
        if L[i] < 10 and L[i - 1] > 30 and L[i + 1] > 30:
            hits.append((i, "black", f"lone dark frame {L[i]:.0f} between {L[i-1]:.0f} and {L[i+1]:.0f}"))
    s = np.sign(np.diff(L)); big = np.abs(np.diff(L)) >= 6
    for i in range(0, n - 9):
        seg = [s[j] for j in range(i, i + 8) if big[j]]
        flips = sum(1 for a, b in zip(seg, seg[1:]) if a != b and a != 0 and b != 0)
        if flips >= 4:
            hits.append((i + 1, "strobe", f"{flips} brightness reversals in 8 frames"))
    # merge hits closer than 6 frames
    hits.sort(); merged = []
    for h in hits:
        if merged and h[0] - merged[-1][0] < 6:
            merged[-1] = (merged[-1][0], merged[-1][1] + "+" + h[1] if h[1] not in merged[-1][1] else merged[-1][1], merged[-1][2])
        else:
            merged.append(h)
    with open(os.path.join(out, "report.txt"), "w") as r:
        r.write(f"{video}: {n} frames ({n / FPS:.1f} s), {len(merged)} hits\n")
        for i, kind, why in merged:
            t = i / FPS
            r.write(f"{int(t // 60):02d}:{t % 60:05.2f}  frame {i:5d}  {kind:12s} {why}\n")
            strip = os.path.join(out, f"hit_{i:05d}.png")
            a, b = max(0, i - 1), min(n - 1, i + 2)
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", video, "-vf",
                            f"select='between(n\\,{a}\\,{b})',scale=480:-1,tile={b - a + 1}x1", "-frames:v", "1", strip])
    print(open(os.path.join(out, "report.txt")).read())

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
