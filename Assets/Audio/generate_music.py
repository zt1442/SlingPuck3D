#!/usr/bin/env python3
"""Procedurally generate a calm ambient music loop for Sling Puck 3D.

music_loop.wav: 16 s, 44.1 kHz, 16-bit, mono, seamless (loops cleanly).
Four 4-second pad chords (Cmaj7 - Am7 - Fmaj7 - Gadd9) crossfaded with
circular raised-cosine windows (weights sum to 1 at every sample, so the
loop point is inaudible), a soft sine bass root per chord, sparse
pentatonic plucks, and a whisper of filtered-noise "air".
Peak normalized to ~0.45; AudioManager plays it quietly under the SFX.
No external assets - pure numpy synthesis (same approach as generate_sounds.py).
"""
import os
import numpy as np
import wave

SR = 44100
OUT = os.path.dirname(os.path.abspath(__file__))
DUR = 16.0
PEAK = 0.45

rng = np.random.default_rng(7)


def t_array(dur):
    return np.arange(int(SR * dur)) / SR


def write_wav(name, sig):
    sig = np.asarray(sig, dtype=np.float64)
    mx = np.max(np.abs(sig))
    if mx > 0:
        sig = sig / mx * PEAK
    sig = np.clip(sig, -1.0, 1.0)
    pcm = (sig * 32767).astype(np.int16)
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())
    return path, len(pcm) / SR


# Note frequencies (equal temperament, A4 = 440).
def f(midi):
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


# Chords as MIDI notes: Cmaj7, Am7, Fmaj7, Gadd9 — one per 4 s slice.
CHORDS = [
    [60, 64, 67, 71],  # C4 E4 G4 B4
    [57, 60, 64, 67],  # A3 C4 E4 G4
    [53, 57, 60, 64],  # F3 A3 C4 E4
    [55, 59, 62, 69],  # G3 B3 D4 A4
]
PENTA = [72, 74, 76, 79, 81, 84]  # C5 D5 E5 G5 A5 C6


def chord_weight(t, center):
    """Raised-cosine bump, half-width 4 s, circular over the 16 s loop.
    The four bumps (centres 2, 6, 10, 14 s) sum to 1 at every sample."""
    d = np.abs(t - center)
    d = np.minimum(d, DUR - d)
    return np.where(d < 4.0, 0.5 * (1.0 + np.cos(np.pi * d / 4.0)), 0.0)


def gen_music_loop():
    t = t_array(DUR)
    sig = np.zeros_like(t)
    for i, chord in enumerate(CHORDS):
        center = i * 4.0 + 2.0
        w = chord_weight(t, center)
        for midi in chord:
            freq = f(midi)
            sig += w * (0.22 * np.sin(2 * np.pi * freq * t)
                        + 0.07 * np.sin(2 * np.pi * freq * 2 * t))
        # Soft bass root, one octave below the chord root.
        bass = f(chord[0] - 12)
        sig += w * 0.30 * np.sin(2 * np.pi * bass * t)
    # Sparse pentatonic plucks (seeded): short decays, kept away from the
    # loop point so the wrap stays silent.
    for _ in range(10):
        start = rng.uniform(0.5, 14.5)
        midi = int(rng.choice(PENTA))
        dur = 0.7
        n = int(dur * SR)
        s0 = int(start * SR)
        tt = np.arange(n) / SR
        pluck = (np.sin(2 * np.pi * f(midi) * tt)
                 + 0.3 * np.sin(2 * np.pi * f(midi) * 2 * tt)) \
            * np.exp(-tt / 0.15) * 0.14
        sig[s0:s0 + n] += pluck
    # Whisper of air: constant low-passed noise (constant level = seamless).
    noise = rng.standard_normal(len(t))
    alpha = 1 - np.exp(-2 * np.pi * 400 / SR)
    air = np.empty_like(noise)
    acc = 0.0
    for i, v in enumerate(noise):
        acc += alpha * (v - acc)
        air[i] = acc
    sig += air * 0.012
    return sig


def main():
    path, dur = write_wav("music_loop.wav", gen_music_loop())
    print(f"music_loop.wav: {os.path.getsize(path)} bytes, {dur:.3f} s")


if __name__ == "__main__":
    main()
