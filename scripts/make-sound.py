#!/usr/bin/env python3
"""Makes the sound of a code that arrives: two soft notes, going up. Ours, so there is no license to follow.

    scripts/make-sound.py    writes the same file for the Mac and the Windows app
"""
import array
import math
import pathlib
import wave

ROOT = pathlib.Path(__file__).resolve().parent.parent
FILES = ["apps/macos/Lintumi/Sounds/code.wav", "apps/windows/Branding/code.wav"]
RATE = 44_100
LENGTH = 0.7
# When it starts, its pitch and how loud it is.
NOTES = [(0.0, 880.0, 0.8), (0.11, 1318.5, 1.0)]
# The pitch over the first one, how loud, and how fast it fades: close to a small wooden bar.
PARTIALS = [(1, 1.0, 9), (2, 0.18, 14), (3.9, 0.08, 30)]
PEAK = 0.4


def sample(time):
    total = 0.0
    for start, pitch, volume in NOTES:
        t = time - start
        if t >= 0:
            attack = min(1, t / 0.004)
            total += volume * attack * sum(a * math.exp(-t * fade) * math.sin(math.tau * pitch * n * t) for n, a, fade in PARTIALS)
    return total * min(1, (LENGTH - time) / 0.05)


samples = [sample(i / RATE) for i in range(int(RATE * LENGTH))]
scale = PEAK * 32_767 / max(map(abs, samples))
data = array.array("h", (round(s * scale) for s in samples)).tobytes()
for name in FILES:
    path = ROOT / name
    path.parent.mkdir(exist_ok=True)
    with wave.open(str(path), "wb") as file:
        file.setparams((1, 2, RATE, 0, "NONE", ""))
        file.writeframes(data)
