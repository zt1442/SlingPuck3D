#!/usr/bin/env python3
"""Procedurally generate all SFX WAVs for Sling Puck 3D.

Format: 44.1 kHz, 16-bit, mono. Peak normalized to ~0.8.
No external assets - pure numpy synthesis.
"""
import os
import numpy as np
import wave

SR = 44100
OUT = os.path.dirname(os.path.abspath(__file__))
PEAK = 0.8

rng = np.random.default_rng(42)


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


def exp_decay(t, tau):
    return np.exp(-t / tau)


def sine(freq, t, phase=0.0):
    return np.sin(2 * np.pi * freq * t + phase)


def sweep_sine(f0, f1, t):
    """Sine with frequency gliding linearly from f0 to f1."""
    dur = t[-1] if len(t) else 0
    phase = 2 * np.pi * (f0 * t + (f1 - f0) * t ** 2 / (2 * max(dur, 1e-9)))
    return np.sin(phase)


def noise(n):
    return rng.standard_normal(n)


def one_pole_lowpass(x, alpha):
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += alpha * (v - acc)
        y[i] = acc
    return y


def bandpass(x, f_lo, f_hi):
    """Crude band-pass: lowpass at f_hi minus lowpass at f_lo."""
    def lp(cut):
        alpha = 1 - np.exp(-2 * np.pi * cut / SR)
        return one_pole_lowpass(x, alpha)
    return lp(f_hi) - lp(f_lo)


def note(freq, dur, decay_tau, attack=0.005, harmonics=((1.0, 1.0), (0.4, 2.0), (0.15, 3.0))):
    t = t_array(dur)
    sig = np.zeros_like(t)
    for amp, mult in harmonics:
        sig += amp * sine(freq * mult, t)
    env = np.minimum(1.0, t / attack) * exp_decay(t, decay_tau)
    return sig * env


def gen_shot():
    # Elastic snap + whoosh: noise burst fast decay + low thump (300 -> 80 Hz)
    dur = 0.35
    t = t_array(dur)
    n = len(t)
    snap = bandpass(noise(n), 800, 6000) * exp_decay(t, 0.03) * 0.9
    thump = sweep_sine(300, 80, t) * exp_decay(t, 0.10) * 1.0
    whoosh = bandpass(noise(n), 300, 2500) * (1 - np.exp(-t / 0.02)) * exp_decay(t, 0.12) * 0.5
    return snap + thump + whoosh


def gen_impact():
    # Puck-on-puck click: filtered noise tick + 1200 Hz blip, ~0.08 s
    dur = 0.08
    t = t_array(dur)
    n = len(t)
    tick = bandpass(noise(n), 2000, 8000) * exp_decay(t, 0.012) * 1.0
    blip = sine(1200, t) * exp_decay(t, 0.025) * 0.8
    return tick + blip


def gen_rail():
    # Woody knock: band-passed noise + 400 Hz thump, ~0.12 s
    dur = 0.12
    t = t_array(dur)
    n = len(t)
    knock = bandpass(noise(n), 500, 3000) * exp_decay(t, 0.02) * 0.9
    thump = sine(400, t) * exp_decay(t, 0.05) * 0.9
    thump2 = sine(190, t) * exp_decay(t, 0.07) * 0.5
    return knock + thump + thump2


def gen_gate():
    # Bright chime, two-note E5 -> B5 sine with decay, ~0.5 s
    dur = 0.5
    t = t_array(dur)
    e5, b5 = 659.25, 987.77
    first = note(e5, 0.25, 0.12)
    second = note(b5, 0.35, 0.16)
    sig = np.zeros_like(t)
    sig[: len(first)] += first * 0.9
    start = int(0.15 * SR)
    sig[start : start + len(second)] += second
    return sig


def gen_win_round():
    # Ascending 4-note arpeggio C5 E5 G5 C6, ~0.9 s
    freqs = [523.25, 659.25, 783.99, 1046.50]
    dur = 0.9
    t = t_array(dur)
    sig = np.zeros_like(t)
    for i, f in enumerate(freqs):
        start = int(i * 0.15 * SR)
        n = note(f, 0.45, 0.18)
        sig[start : start + len(n)] += n
    return sig


def gen_win_match():
    # Longer ascending 6-note arpeggio + final chord, ~1.5 s
    freqs = [523.25, 659.25, 783.99, 1046.50, 1318.51, 1567.98]
    dur = 1.5
    t = t_array(dur)
    sig = np.zeros_like(t)
    for i, f in enumerate(freqs):
        start = int(i * 0.13 * SR)
        n = note(f, 0.55, 0.20)
        sig[start : start + len(n)] += n
    # Final chord: C6 + E6 + G6 at ~0.85 s
    chord_start = int(0.85 * SR)
    for f in (1046.50, 1318.51, 1567.98):
        n = note(f, 0.65, 0.28)
        sig[chord_start : chord_start + len(n)] += n * 0.6
    return sig


def gen_click():
    # Tiny 2000 Hz blip, ~0.05 s
    dur = 0.05
    t = t_array(dur)
    return sine(2000, t) * exp_decay(t, 0.015) * 0.9 + sine(3200, t) * exp_decay(t, 0.008) * 0.3


def gen_countdown():
    # 880 Hz sine blip, ~0.15 s
    dur = 0.15
    t = t_array(dur)
    env = np.minimum(1.0, t / 0.005) * exp_decay(t, 0.06)
    return sine(880, t) * env


def gen_go():
    # 1320 Hz sine blip, ~0.3 s
    dur = 0.30
    t = t_array(dur)
    env = np.minimum(1.0, t / 0.005) * exp_decay(t, 0.12)
    return sine(1320, t) * env + 0.3 * sine(2640, t) * env


def gen_overtime():
    # Two-tone alert 660 -> 520 Hz, ~0.6 s
    dur = 0.6
    t = t_array(dur)
    sig = np.zeros_like(t)
    for i, f in enumerate((660, 520)):
        start = int(i * 0.28 * SR)
        n = sine(f, t_array(0.28)) * np.minimum(1.0, t_array(0.28) / 0.01) * exp_decay(t_array(0.28), 0.12)
        sig[start : start + len(n)] += n
    return sig


def gen_stretch():
    # Soft rising filtered noise, ~0.4 s, quiet
    dur = 0.4
    t = t_array(dur)
    n = len(t)
    raw = bandpass(noise(n), 400, 3000)
    rise = np.linspace(0.15, 1.0, n)  # rising amplitude
    env = rise * np.minimum(1.0, t / 0.05) * exp_decay(np.maximum(0, t - 0.3), 0.05)
    return raw * env * 0.5


def gen_lose():
    # Descending two-note A4 -> E4, ~0.7 s, soft
    dur = 0.7
    t = t_array(dur)
    sig = np.zeros_like(t)
    for i, f in enumerate((440.0, 329.63)):
        start = int(i * 0.30 * SR)
        n = note(f, 0.45, 0.22, harmonics=((1.0, 1.0), (0.25, 2.0)))
        end = min(start + len(n), len(sig))
        sig[start:end] += n[: end - start] * 0.7
    return sig


GENERATORS = [
    ("shot.wav", gen_shot),
    ("impact.wav", gen_impact),
    ("rail.wav", gen_rail),
    ("gate.wav", gen_gate),
    ("win_round.wav", gen_win_round),
    ("win_match.wav", gen_win_match),
    ("click.wav", gen_click),
    ("countdown.wav", gen_countdown),
    ("go.wav", gen_go),
    ("overtime.wav", gen_overtime),
    ("stretch.wav", gen_stretch),
    ("lose.wav", gen_lose),
]


def main():
    for name, fn in GENERATORS:
        path, dur = write_wav(name, fn())
        print(f"{name}: {os.path.getsize(path)} bytes, {dur:.3f} s")


if __name__ == "__main__":
    main()
