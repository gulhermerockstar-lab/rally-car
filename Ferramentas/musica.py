"""Compõe a trilha original do Rally Car e grava em Assets/WebGLTemplates/RallyCar/musica.

Tudo é sintetizado aqui: nenhuma amostra, melodia ou gravação de outra pessoa.
Uso: pip install numpy scipy; precisa do ffmpeg. python3 Ferramentas/musica.py
"""
import os, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfilt

R = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "WebGLTemplates", "RallyCar", "musica")
rng = np.random.default_rng(7)

def hz(n): return 440.0 * 2 ** ((n - 69) / 12)
def filt(x, kind, f, order=2): return sosfilt(butter(order, np.clip(np.array(f) / (R / 2), 1e-4, 0.99), kind, output="sos"), x)
def env(n, a, d, s, r):
    t = np.arange(n) / R; dur = n / R
    e = np.minimum(1, t / max(a, 1e-4)) * (s + (1 - s) * np.exp(-np.maximum(0, t - a) / max(d, 1e-4)))
    return e * np.clip((dur - t) / max(r, 1e-4), 0, 1)
def saw(f, n, phase=0.0):
    # Dente de serra suavizado (polyBLEP), sem chiado de aliasing.
    dt = f / R; p = (phase + np.arange(n) * dt) % 1.0; y = 2 * p - 1
    a = p < dt; y[a] -= (2 * p[a] / dt - (p[a] / dt) ** 2 - 1)
    b = p > 1 - dt; q = (p[b] - 1) / dt; y[b] -= q * q + 2 * q + 1
    return y

class Song:
    def __init__(self, bpm, bars, swing=0.0):
        self.beat = 60 / bpm; self.bars = bars; self.swing = swing
        self.n = int((bars * 4 * self.beat + 2.5) * R)
        self.bus = {k: np.zeros((self.n, 2)) for k in ("drums", "bass", "keys", "lead", "wet")}
        self.kicks = []
    def at(self, bar, step):  # step em semicolcheias
        s = step + (self.swing if int(step) % 2 == 1 else 0)
        return int((bar * 4 + s / 4) * self.beat * R)
    def add(self, bus, i, x, gain=1.0, pan=0.0, wet=0.0):
        x = x[: max(0, self.n - i)]
        st = np.stack([x * np.cos((pan + 1) * np.pi / 4), x * np.sin((pan + 1) * np.pi / 4)], 1) * gain * 1.414
        self.bus[bus][i:i + len(x)] += st
        if wet: self.bus["wet"][i:i + len(x)] += st * wet

def kick(low=48, long=0.32, punch=1.0):
    n = int(long * R); t = np.arange(n) / R
    f = low + 190 * np.exp(-t * 38) + 700 * np.exp(-t * 260) * punch
    return np.tanh(np.sin(2 * np.pi * np.cumsum(f) / R) * np.exp(-t * 4.2 / long * 0.8) * 1.7) * np.clip((long - t) / 0.02, 0, 1)
def snare(tone=190, long=0.22, bright=1.0):
    n = int(long * R); t = np.arange(n) / R
    body = np.sin(2 * np.pi * np.cumsum(tone + 120 * np.exp(-t * 60)) / R) * np.exp(-t * 26)
    return np.tanh(body * 0.9 + filt(rng.standard_normal(n), "bandpass", [1300, 9000]) * np.exp(-t * 17) * bright)
def clap():
    n = int(0.25 * R); t = np.arange(n) / R; x = filt(rng.standard_normal(n), "bandpass", [900, 5200])
    e = sum(np.exp(-np.maximum(0, t - o) * 120) * (t >= o) for o in (0, 0.011, 0.023)) * 0.6 + np.exp(-t * 18) * 0.7
    return np.tanh(x * e * 1.6)
def hat(long=0.05):
    n = int(long * 3 * R); t = np.arange(n) / R
    return filt(rng.standard_normal(n), "highpass", 7600, 4) * np.exp(-t / long) * 0.55
def bass808(note, dur, drive=2.0, slide=None):
    n = int(dur * R); t = np.arange(n) / R; f = np.full(n, hz(note))
    if slide is not None: f = np.where(t > dur * 0.6, hz(note) + (hz(slide) - hz(note)) * np.clip((t - dur * 0.6) / 0.09, 0, 1), f)
    f = f * (1 + 1.2 * np.exp(-t * 55)); x = np.sin(2 * np.pi * np.cumsum(f) / R)
    return np.tanh(x * drive) * env(n, 0.003, dur * 0.8, 0.45, 0.04) * 0.8
def saws(note, dur, voices=5, detune=0.10, cut=2600, a=0.01, d=0.3, s=0.7, r=0.08):
    n = int(dur * R); x = sum(saw(hz(note + detune * (v - (voices - 1) / 2) / voices * 2), n, rng.random()) for v in range(voices)) / voices ** 0.6
    return filt(x, "lowpass", cut) * env(n, a, d, s, r)
def pluck(note, dur=0.5, bright=1.0):
    n = int(dur * R); t = np.arange(n) / R; f = hz(note)
    x = sum(np.sin(2 * np.pi * f * k * t) * np.exp(-t * (4 + 2.6 * k / bright)) / k ** 1.1 for k in range(1, 9))
    return x * np.clip(t / 0.002, 0, 1) * np.clip((dur - t) / 0.03, 0, 1) * 0.55
def cowbell(note, dur=0.32):
    n = int(dur * R); t = np.arange(n) / R; f = hz(note)
    sq = lambda q: np.sign(np.sin(2 * np.pi * q * t)) * 0.5
    return filt(sq(f) + sq(f * 1.483), "bandpass", [f * 0.8, 6000]) * (np.exp(-t * 11) * 0.8 + np.exp(-t * 60) * 0.5)

def reverb(x, size=0.9, seconds=1.3):
    n = int(seconds * R); t = np.arange(n) / R; out = np.zeros_like(x); m = 1
    while m < len(x) + n: m *= 2
    for c in (0, 1):
        ir = filt(rng.standard_normal(n), "bandpass", [280, 6500]) * np.exp(-t * 5.2 / seconds); ir /= np.sqrt((ir ** 2).sum())
        out[:, c] = np.fft.irfft(np.fft.rfft(x[:, c], m) * np.fft.rfft(ir, m), m)[: len(x)]
    return out * size

def master(s, duck=0.0, target=-15.5):
    g = np.ones(s.n)
    if duck:
        n = int(0.24 * R); shape = 1 - duck * (1 - np.linspace(0, 1, n) ** 1.6)
        for i in s.kicks:
            k = min(n, s.n - i); g[i:i + k] = np.minimum(g[i:i + k], shape[:k])
    g = g[:, None]
    # Alto-falante de celular não toca abaixo de uns 200 Hz: a melodia manda e o baixo ganha harmônicos.
    bass = s.bus["bass"]; grit = np.stack([filt(np.tanh(bass[:, c] * 4), "bandpass", [220, 1400]) for c in (0, 1)], 1)
    mix = s.bus["drums"] * 0.72 + (bass * 0.55 + grit * 0.22) * g + (s.bus["keys"] + s.bus["lead"] + reverb(s.bus["wet"]) * 0.8) * 1.9 * g
    for c in (0, 1): mix[:, c] = filt(mix[:, c], "highpass", 28)
    low = np.stack([filt(mix[:, c], "lowpass", 130) for c in (0, 1)], 1)
    mix += -low + low.mean(1, keepdims=True)  # grave no centro
    for _ in range(3):
        mix *= 10 ** ((target - 20 * np.log10(np.sqrt((mix ** 2).mean()))) / 20)
        mix = np.tanh(mix * 1.05) * 0.93
    fade = int(2.2 * R); mix[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 1.3
    return mix

def pattern(text): return [i for i, c in enumerate(text) if c not in ".- "]

def drums(s, bar, k, sn, h, snd, vel=1.0, openhat=()):
    for i in pattern(k): s.kicks.append(s.at(bar, i)); s.add("drums", s.at(bar, i), snd["k"], 0.95 * vel)
    for i in pattern(sn): s.add("drums", s.at(bar, i), snd["s"], 0.55 * vel, 0, 0.10)
    for i in pattern(h): s.add("drums", s.at(bar, i), snd["h"], (0.24 if i % 4 == 0 else 0.15) * vel * rng.uniform(0.85, 1.1), 0.25)
    for i in openhat: s.add("drums", s.at(bar, i), snd["o"], 0.17 * vel, -0.25)

def asfalto_quente():
    """Hip-hop de rua, 96 bpm: cordas curtas, 808 e resposta de metal."""
    s = Song(96, 32, 0.14); snd = dict(k=kick(50, 0.30), s=np.pad(snare(), (0, 3000)) + np.pad(clap(), (0, len(snare()) + 3000 - len(clap()))) * 0.6 if len(snare()) + 3000 >= len(clap()) else snare(), h=hat(0.035), o=hat(0.13))
    roots = [41, 41, 37, 39]; chords = [(53, 56, 60), (53, 56, 60), (49, 53, 56), (51, 55, 58)]
    for b in range(32):
        part = b // 8; r = roots[b % 4]; full = b >= 4 and not 20 <= b < 22
        if full: drums(s, b, "x..x..x...x..x.." if b % 2 else "x.....x..xx.....", "....x.......x..." if b % 4 != 3 else "....x.......x..x", "x.x.x.x.x.x.x.xx", snd, 1, (14,) if b % 2 else ())
        elif b >= 2: drums(s, b, "", "", "x.x.x.x.x.x.x.x.", snd, 0.8)
        for st, ln in ((0, 5), (6, 3), (10, 4)) if full else ((0, 12),): s.add("bass", s.at(b, st), bass808(r - 5 if r > 40 else r, ln / 4 * s.beat, 2.2, r + 2 if st == 10 and b % 4 == 3 else None), 0.62)
        for st in (0, 3, 6, 11) if b % 2 == 0 else (0, 3, 8):
            for i, n in enumerate(chords[b % 4]): s.add("keys", s.at(b, st), saws(n + 12, 0.26 if st else 0.4, 4, 0.12, 3000, 0.012, 0.12, 0.35), 0.15, (i - 1) * 0.5, 0.35)
        if part in (1, 3):
            line = [(0, 72), (3, 75), (6, 77), (8, 75), (12, 72)] if b % 4 < 2 else [(0, 73), (4, 72), (6, 68), (10, 70), (14, 72)]
            for st, n in line: s.add("lead", s.at(b, st), saws(n, 0.33, 3, 0.07, 2400, 0.02, 0.2, 0.6), 0.17, -0.15, 0.4)
        if part == 2:
            for st, n in ((2, 80), (5, 77), (10, 75), (13, 77)): s.add("lead", s.at(b, st), pluck(n, 0.5, 1.4), 0.24, 0.35, 0.5)
    return master(s, 0.25)

def neon_na_chuva():
    """Eletrônica de estrada, 126 bpm: baixo pulsando contra o bumbo e acordes largos."""
    s = Song(126, 44); snd = dict(k=kick(52, 0.26, 1.2), s=clap(), h=hat(0.03), o=hat(0.10))
    prog = [(45, (57, 60, 64, 67)), (41, (57, 60, 65, 69)), (48, (55, 60, 64, 67)), (43, (55, 59, 62, 67))]
    arp = [0, 2, 1, 3, 2, 0, 3, 1]
    for b in range(44):
        r, ch = prog[(b // 2) % 4]; brk = 20 <= b < 28; drop = 12 <= b < 20 or 28 <= b < 42
        if not brk and b >= 4: drums(s, b, "x...x...x...x...", "....x.......x..." if b >= 8 else "", "..x...x...x...x." if not drop else "x.x.x.x.x.x.x.x.", snd, 1, (2, 6, 10, 14) if drop else ())
        if b in (19, 27, 43):
            for i in range(16): s.add("drums", s.at(b, i), snd["s"], 0.10 + 0.024 * i, 0, 0.2)
        if b >= 8 and not brk:
            for st in range(16):
                if st % 4: s.add("bass", s.at(b, st), saws(r - 12 + (12 if st % 8 == 6 else 0), s.beat / 4 * 0.9, 2, 0.05, 620 if not drop else 1100, 0.003, 0.08, 0.5, 0.02), 0.50)
        for i, n in enumerate(ch):
            if b % 2 == 0 and (b < 12 or brk or drop): s.add("keys", s.at(b, 0), saws(n + (12 if drop else 0), s.beat * 8, 6, 0.16, 1100 + 50 * min(b, 30) + (1500 if drop else 0), 0.25 if not drop else 0.02, 2, 0.75, 0.3), 0.085, (i - 1.5) * 0.5, 0.35)
        if b >= 4:
            for st in range(0, 16, 2 if b < 12 or brk else 1):
                s.add("lead", s.at(b, st), pluck(ch[arp[(st // (2 if b < 12 or brk else 1)) % 8]] + 12 + (12 if st % 6 == 0 else 0), 0.35, 1.2), 0.19, 0.5 * np.sin(st), 0.45)
        if drop:
            tune = {0: [(0, 76, 6), (6, 74, 2), (8, 72, 6), (14, 74, 2)], 1: [(0, 76, 4), (4, 79, 4), (8, 74, 8)]}[b % 2]
            for st, n, ln in tune: s.add("lead", s.at(b, st), saws(n, ln / 4 * s.beat, 5, 0.12, 4200, 0.01, 0.4, 0.7), 0.15, 0, 0.35)
    return master(s, 0.55)

def fronteira():
    """Batida latina, 95 bpm: caixa em 3-3-2, violão sintético e baixo redondo."""
    s = Song(95, 32); snd = dict(k=kick(54, 0.24), s=snare(230, 0.14, 0.8), h=hat(0.025), o=hat(0.09))
    prog = [(40, (52, 55, 59, 64)), (36, (52, 55, 60, 64)), (43, (50, 55, 59, 62)), (47, (51, 54, 59, 63))]
    for b in range(32):
        r, ch = prog[b % 4]; full = b >= 4 and b not in (15, 16)
        if full: drums(s, b, "x...x...x...x...", "...x..x....x..x.", "..x...x...x...x." if b < 16 else "x.xxx.xxx.xxx.xx", snd, 1, (15,) if b % 4 == 3 else ())
        for st, up in ((0, 0), (3, 0), (6, 7), (8, 0), (11, 0), (14, 7)) if full else ((0, 0),): s.add("bass", s.at(b, st), bass808(r + (up if up else 0) - (12 if r > 42 else 0), s.beat * (0.62 if full else 3), 1.4), 0.60)
        for st, o in enumerate((0, 1, 2, 3, 2, 1, 3, 2, 0, 1, 2, 3, 2, 3, 1, 2)):
            if st % 2 == 0 or b >= 8: s.add("keys", s.at(b, st), pluck(ch[o] + 12, 0.55, 0.9), 0.24 if st % 4 == 0 else 0.17, 0.4 if st % 2 else -0.3, 0.35)
        if 8 <= b < 15 or b >= 20:
            tune = [[(0, 71, 3), (3, 72, 3), (6, 71, 2), (8, 67, 4), (12, 64, 4)], [(0, 67, 3), (3, 69, 3), (6, 67, 2), (8, 64, 8)], [(0, 74, 3), (3, 72, 3), (6, 71, 2), (8, 69, 4), (12, 71, 4)], [(0, 71, 6), (6, 69, 2), (8, 66, 8)]][b % 4]
            for st, n, ln in tune: s.add("lead", s.at(b, st), saws(n + (12 if b >= 24 else 0), ln / 4 * s.beat * 0.95, 3, 0.06, 2200, 0.02, 0.3, 0.65), 0.16, 0.1, 0.4)
    return master(s, 0.30)

def madrugada():
    """Phonk, 138 bpm: sino metálico, 808 saturado e pratos rápidos, para o drift."""
    s = Song(138, 48); snd = dict(k=kick(46, 0.30, 1.4), s=clap() , h=hat(0.022), o=hat(0.08))
    bell = [[(0, 69), (3, 69), (6, 72), (8, 69), (11, 67), (14, 64)], [(0, 69), (3, 69), (6, 76), (8, 74), (11, 72), (14, 74)], [(0, 65), (3, 65), (6, 69), (8, 65), (11, 64), (14, 60)], [(0, 64), (3, 64), (6, 68), (8, 71), (11, 72), (14, 71)]]
    root = [33, 33, 41, 40]
    for b in range(48):
        k = b % 4; full = 8 <= b < 24 or b >= 28; lead = b < 24 or b >= 28
        if full:
            drums(s, b, "x..x..x.x..x...." if b % 2 == 0 else "x..x..x.x.x..x..", "....x.......x...", "x.x.x.x.x.x.xxxx" if b % 4 != 3 else "xxxxx.x.xxxxxxxx", snd, 1, (6,))
            for st, ln in ((0, 3), (3, 3), (6, 2), (8, 3), (11, 5)): s.add("bass", s.at(b, st), bass808(root[k], ln / 4 * s.beat, 5.0, root[k] + 12 if st == 11 and k == 3 else None), 0.50)
        elif b >= 4: drums(s, b, "x.......x.......", "", "x.x.x.x.x.x.x.x.", snd, 0.8)
        if lead:
            for st, n in bell[k]: s.add("lead", s.at(b, st), cowbell(n + 12 if b >= 36 and b % 8 >= 4 else n), 0.34, 0.12 if st % 2 else -0.12, 0.35)
        if b % 4 == 0:
            for i, n in enumerate((57, 60, 64)): s.add("keys", s.at(b, 0), saws(n, s.beat * 8, 5, 0.18, 900, 0.4, 3, 0.7, 0.5), 0.09, (i - 1) * 0.7, 0.5); s.add("keys", s.at(b + 2, 0), saws(n - (4 if i else 0), s.beat * 8, 5, 0.18, 900, 0.4, 3, 0.7, 0.5), 0.09, (i - 1) * 0.7, 0.5)
    return master(s, 0.45)

for make in (asfalto_quente, neon_na_chuva, fronteira, madrugada):
    if len(sys.argv) > 1 and make.__name__ not in sys.argv[1:]: continue
    x = make(); assert np.isfinite(x).all()
    path = os.path.join(OUT, make.__name__.replace("_", "-") + ".mp3")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "f32le", "-ar", str(R), "-ac", "2", "-i", "-", "-b:a", "112k", "-map_metadata", "-1", path], input=x.astype("<f4").tobytes(), check=True)
    sp = np.abs(np.fft.rfft(x.mean(1))) ** 2; f = np.fft.rfftfreq(len(x), 1 / R); p = [sp[(f >= a) & (f < b)].sum() / sp.sum() * 100 for a, b in ((0, 120), (120, 500), (500, 2500), (2500, 20000))]
    print("%-16s %5.1f s  pico %.2f  rms %.1f dB  grave/medio-grave/medio/agudo %s%%  %d KB" % (make.__name__, len(x) / R, np.abs(x).max(), 20 * np.log10(np.sqrt((x ** 2).mean())), "/".join("%.0f" % v for v in p), os.path.getsize(path) // 1024))
