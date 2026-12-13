#!/usr/bin/env python3
"""Rebuild Dawn's original score and signals. Dependencies: NumPy, SciPy, FFmpeg.
All oscillators, instrument timbres, percussion and note sequences are synthesized here.
Run at the repository root. No downloads or external samples.
"""
from pathlib import Path
import subprocess
import numpy as np
from scipy import signal

OUTPUT = Path("Assets/ZombieRoad/Resources/Afterlight")
SR = 32000
TAU = np.pi * 2
random = np.random.default_rng(412001)


def pitch(n):
    return 440 * 2 ** ((n - 69) / 12)


def noise(t, low=80, high=9800):
    sos = signal.butter(3, [low, high], "bandpass", fs=SR, output="sos")
    return signal.sosfilt(sos, random.normal(size=t.size))


def voice(length, f, tone, bend=0):
    t = np.arange(int(length * SR)) / SR
    p = TAU * (t * f + bend * t * t * .5 / length)
    env = np.minimum(1, t / .006) * np.minimum(1, (length - t) / .02)
    if tone == "glass":
        x = np.sin(p + 1.3 * np.sin(p * 2) * np.exp(-t * 9)) + .18 * np.sin(p * 3.01)
        x *= np.exp(-t * 3.1)
    elif tone == "reed":
        x = np.sin(p + .042 * np.sin(TAU * 4.2 * t)) + .21 * np.sin(2 * p) + .09 * np.sin(3 * p)
        x *= np.sin(np.pi * t / length) ** .65
    elif tone == "mist":
        x = (np.sin(.997 * p) + np.sin(1.003 * p) + .30 * np.sin(2 * p)) * .5
        x *= np.sin(np.pi * t / length) ** 1.7
    elif tone == "bass":
        x = (np.sin(p) + .32 * np.sin(2 * p) + .16 * np.sin(3 * p)) * np.exp(-t * 2.7)
    elif tone == "thump":
        x = np.sin(TAU * (f * t + 3.4 * (1 - np.exp(-t * 42)))) * np.exp(-t * 12.5)
    elif tone == "brush":
        x = (noise(t, 700, 8200) * .7 + .42 * np.sin(p)) * np.exp(-t * 21)
    elif tone == "tick":
        x = noise(t, 6700, 12300) * np.exp(-t * 52)
    elif tone == "surf":
        x = noise(t, 260, 1700) * np.sin(np.pi * t / length) ** 3
    elif tone == "bloom":
        x = np.sin(p + .4 * np.sin(p * .5)) * (1 - t / length) ** 1.5
    elif tone == "dust":
        x = (noise(t, 55, 1350) + .25 * np.sin(p)) * np.exp(-t * 8)
    else:
        raise ValueError(tone)
    return x * env


def write(name, arr, gain, is_music=False):
    arr -= arr.mean(axis=0)
    arr = np.tanh(arr * (gain / np.sqrt(np.mean(arr ** 2))))
    arr *= min(1., .82 / np.max(np.abs(arr)))
    target = OUTPUT / (name + (".ogg" if is_music else ".wav"))
    codec = ["-c:a", "libvorbis", "-q:a", "5"] if is_music else ["-c:a", "pcm_s16le"]
    subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-y", "-f", "f32le",
                    "-ar", str(SR), "-ac", str(arr.shape[1]), "-i", "pipe:0", *codec, str(target)],
                   input=arr.astype("<f4").tobytes(), check=True)


def score(name, tempo, chords, tune, energy):
    beat = 60 / tempo
    length = round(len(chords) * 4 * beat * SR)
    out = np.zeros((length, 2))

    def note(when, count, key, colour, amount, pan=0):
        x = voice(count * beat, pitch(key), colour)
        index = (np.arange(x.size) + round(when * SR * beat)) % length
        out[index, 0] += x * amount * np.sqrt(.5 - pan / 2)
        out[index, 1] += x * amount * np.sqrt(.5 + pan / 2)

    for bar, chord in enumerate(chords):
        t = 4 * bar
        root = chord[0]
        for i, key in enumerate(chord):
            note(t - .85 + i * .012, 5.7, key, "mist", .22 / (i + 1) ** .4, i / 2 - .75)
        for n, key in enumerate(tune[bar % len(tune)]):
            if key:
                note(t + n * .5, 1.9, key, "glass", .175 if energy < 2 else .12, .24 * (-1) ** n)
                note(t + .75 + n * .5, 1.32, key, "glass", .056, -.6 * (-1) ** n)
        note(t, 3.8, root - 12, "bass", .38)
        if energy == 0:
            if bar % 2 == 0:
                note(t + 1, 5.9, chord[-1], "reed", .08, .31)
            note(t - 1, 6, 38, "surf", .045, -.25)
            note(t + 2.5, 1.5, root - 5, "bass", .16)
            note(t, .88, 34, "thump", .13)
            continue
        for i in range(8):
            note(t + i / 2, .25, 48, "tick", .056 if i % 2 == 0 else .109, (-1) ** i * .2)
            if energy > 1 or i % 2:
                note(t + i / 2, .44, root - (5 if i == 5 else 12), "bass", .165)
            if i in (0, 3, 4) or (energy == 2 and i in (5, 7)):
                note(t + i / 2, .67, 33, "thump", .49)
        for i in (1, 3):
            note(t + i, .54, 52, "brush", .30)
        if bar % 4 == 3:
            note(t + 2.5, 2.9, 45, "surf", .16)
            for i in range(3):
                note(t + 3.25 + i / 4, .28, 48 - 2 * i, "brush", .16)
        if energy > 1:
            note(t + 1.5, 2, chord[-1], "reed", .13)
            note(t + 3, .37, chord[1], "reed", .2)
    # Wrap ambience and reflections across loop boundaries instead of fading out.
    for ms, level in ((83, .073), (141, .05), (268, .058)):
        out += np.roll(out[:, ::-1], round(ms * SR * .001), axis=0) * level
    write(name, out, .112, True)


def cue(name, layers):
    output = np.zeros((int((.035 + max(t + d for t, d, *_ in layers)) * SR), 1))
    for at, length, hz, colour, level, *bend in layers:
        wave = voice(length, hz, colour, *bend)
        offset = int(at * SR)
        output[offset:offset + wave.size, 0] += level * wave
    write(name, output, .117)


def arpeggio(name, keys, step, release):
    cue(name, [(i * step, release, pitch(key), "glass", 1) for i, key in enumerate(keys)])


def render():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    dm, bf, f, c = [50, 57, 60, 65], [46, 53, 57, 62], [41, 53, 57, 60], [48, 55, 62, 64]
    gm, am, a = [43, 50, 58, 62], [45, 52, 55, 60], [45, 52, 58, 61]
    motif = [[69, 0, 72, 74, 0, 0, 76, 77], [74, 0, 0, 72, 0, 69, 0, 65],
             [67, 69, 0, 0, 72, 0, 77, 0], [76, 0, 74, 0, 67, 0, 0, 0]]
    score("HarbourLight", 84, [dm, bf, f, c, dm, gm, bf, am, dm, bf, gm, c], motif, 0)
    score("Breakwater", 120, [dm, bf, f, c, dm, bf, gm, am, dm, bf, f, c, gm, bf, dm, a],
          [motif[0], [70, 0, 74, 77, 69, 0, 65, 0], motif[2], [76, 74, 72, 67, 0, 69, 0, 0]], 1)
    score("LastLantern", 144, [dm, gm, bf, a, dm, bf, gm, a],
          [[62, 69, 74, 0, 77, 74, 69, 0], [67, 70, 74, 0, 79, 74, 70, 0],
           [65, 70, 74, 77, 82, 0, 77, 0], [69, 73, 76, 0, 70, 69, 64, 0]], 2)
    arpeggio("Advance", [62, 69, 74], .056, .31)
    arpeggio("Recruit", [69, 74], .048, .18)
    arpeggio("Discover", [65, 69, 72, 77], .058, .30)
    arpeggio("Repair", [77, 81, 86], .073, .38)
    arpeggio("Home", [62, 65, 69, 74, 81, 86], .114, .86)
    arpeggio("Retreat", [65, 62, 57, 50], .155, .77)
    cue("Tap", [(0, .06, 670, "bloom", .72, -155), (0, .038, 178, "tick", .27)])
    cue("Warn", [(0, .27, 248, "bloom", .74, -124), (.005, .23, 72, "dust", .72)])
    cue("Volley", [(0, .134, 101, "thump", .64), (.016, .108, 511, "brush", .31),
                   (.033, .11, 367, "bloom", .27, -281)])
    cue("Pulse", [(0, .34, 175, "bloom", .55, 540), (.182, .41, 76, "thump", .9),
                  (.18, .66, 77, "dust", .92), (.235, .43, 821, "bloom", .18, -741)])
    cue("Frost", [(0, .56, 815, "bloom", .43, 790), (.047, .65, 500, "surf", .72),
                  (.13, .7, 1397, "glass", .27)])
    cue("Siren", [(0, .68, 146.83, "reed", .64), (.001, .68, 220, "reed", .42),
                  (.41, .55, 98, "thump", .9), (.62, .61, 130, "reed", .74)])


if __name__ == "__main__":
    render()
