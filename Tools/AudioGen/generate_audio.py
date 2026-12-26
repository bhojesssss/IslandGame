"""
Synthesizes every sound of Pulau Kristal (music, ambience and effects) as WAV files.

    python Tools/AudioGen/generate_audio.py            # all sounds
    python Tools/AudioGen/generate_audio.py sfx_coin   # only the named ones

Output: Assets/_Game/Resources/Audio/*.wav (mono, 16-bit, 44.1 kHz), loaded at runtime by GameAudio.
Only the Python standard library is used, and every random choice is seeded, so running it again
always produces the same files.
"""
import functools
import math
import os
import random
import struct
import sys
import time
import wave

SR = 44100
TAU = 2.0 * math.pi
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Resources", "Audio")


# =============================================================================== basics

def n(sec):
    return max(1, int(round(sec * SR)))


def midi(m):
    return 440.0 * 2.0 ** ((m - 69) / 12.0)


def silence(sec):
    return [0.0] * n(sec)


def mix(dst, src, at=0.0, gain=1.0):
    """Adds src into dst starting at `at` seconds, growing dst if needed."""
    start = int(at * SR)
    end = start + len(src)
    if end > len(dst):
        dst.extend([0.0] * (end - len(dst)))
    for i, v in enumerate(src):
        dst[start + i] += v * gain
    return dst


def scale(x, g):
    return [v * g for v in x]


def normalize(x, peak_db=-1.0):
    peak = max(1e-9, max(abs(v) for v in x))
    return scale(x, 10 ** (peak_db / 20.0) / peak)


def fade_edges(x, ms=5.0):
    """5 ms fades so no clip starts or ends with a click."""
    k = min(len(x) // 2, n(ms / 1000.0))
    for i in range(k):
        g = i / k
        x[i] *= g
        x[-1 - i] *= g
    return x


def soft_clip(x):
    return [math.tanh(v) for v in x]


# =============================================================================== sources

def osc(freq, dur, shape="sine", duty=0.5, slide_to=None, vib_rate=0.0, vib_depth=0.0, vib_delay=0.0, fm=None):
    """Oscillator. slide_to = exponential pitch slide over the duration; vib_depth in semitones;
    fm = (rate, depth_semitones) fast wobble."""
    N = n(dur)
    out = [0.0] * N
    ph = 0.0
    for i in range(N):
        t = i / SR
        f = freq if slide_to is None else freq * (slide_to / freq) ** (t / dur)
        if vib_depth and t > vib_delay:
            ramp = min(1.0, (t - vib_delay) / 0.2)
            f *= 2.0 ** (ramp * vib_depth * math.sin(TAU * vib_rate * (t - vib_delay)) / 12.0)
        if fm:
            f *= 2.0 ** (fm[1] * math.sin(TAU * fm[0] * t) / 12.0)
        ph += f / SR
        ph -= int(ph)
        if shape == "sine":
            v = math.sin(TAU * ph)
        elif shape == "square":
            v = (1.0 if ph < duty else -1.0) - (2.0 * duty - 1.0)  # minus the pulse's average: no DC offset
        elif shape == "tri":
            v = 4.0 * abs(ph - 0.5) - 1.0
        else:  # saw
            v = 2.0 * ph - 1.0
        out[i] = v
    return out


def noise(dur, seed, color="white"):
    rnd = random.Random(seed)
    N = n(dur)
    out = [0.0] * N
    b = 0.0
    for i in range(N):
        w = rnd.uniform(-1.0, 1.0)
        if color == "brown":
            b = (b + 0.02 * w) * 0.998
            out[i] = b * 3.5
        else:
            out[i] = w
    return out


def pluck(freq, dur, seed, damping=0.996, bright=0.5):
    """Karplus-Strong plucked string."""
    rnd = random.Random(seed)
    period = max(2, int(SR / freq))
    buf = [rnd.uniform(-1.0, 1.0) for _ in range(period)]
    N = n(dur)
    out = [0.0] * N
    for i in range(N):
        j = i % period
        v = buf[j]
        nxt = buf[(j + 1) % period]
        buf[j] = damping * (bright * v + (1.0 - bright) * nxt)
        out[i] = v
    return out


# =============================================================================== envelopes

def env(x, attack=0.005, hold=0.0, decay=None, release=None):
    """Linear attack, optional hold, then exponential decay (time constant `decay` s)
    or a linear release to zero at the end."""
    N = len(x)
    a = max(1, n(attack))
    h = n(hold)
    for i in range(N):
        if i < a:
            g = i / a
        elif i < a + h or (decay is None and release is None):
            g = 1.0
        elif decay is not None:
            g = math.exp(-(i - a - h) / (decay * SR))
        else:
            r = n(release)
            g = max(0.0, 1.0 - (i - a - h) / r)
        x[i] *= g
    return x


def adsr(x, a, d, s, r):
    """Classic ADSR; the release starts `r` seconds before the end of the buffer."""
    N = len(x)
    A, D, R = max(1, n(a)), max(1, n(d)), max(1, n(r))
    rel_start = max(A + D, N - R)
    for i in range(N):
        if i < A:
            g = i / A
        elif i < A + D:
            g = 1.0 - (1.0 - s) * (i - A) / D
        else:
            g = s
        if i >= rel_start:
            g *= max(0.0, 1.0 - (i - rel_start) / R)
        x[i] *= g
    return x


def tremolo(x, rate, depth):
    for i in range(len(x)):
        x[i] *= 1.0 - depth * (0.5 + 0.5 * math.sin(TAU * rate * i / SR))
    return x


# =============================================================================== filters

def lowpass(x, fc, fc_end=None):
    out = [0.0] * len(x)
    y = 0.0
    N = len(x)
    a = 1.0 - math.exp(-TAU * fc / SR)
    for i in range(N):
        if fc_end is not None and i % 64 == 0:
            f = fc * (fc_end / fc) ** (i / N)
            a = 1.0 - math.exp(-TAU * f / SR)
        y += a * (x[i] - y)
        out[i] = y
    return out


def highpass(x, fc):
    lp = lowpass(x, fc)
    return [x[i] - lp[i] for i in range(len(x))]


def bandpass(x, f0, q, f1=None, fn=None):
    """RBJ band-pass (0 dB peak). Centre sweeps f0 -> f1 exponentially, or follows fn(t)."""
    N = len(x)
    out = [0.0] * N
    x1 = x2 = y1 = y2 = 0.0
    b0 = b2 = a1 = a2 = 0.0
    for i in range(N):
        if i % 32 == 0:
            if fn is not None:
                f = fn(i / SR)
            elif f1 is not None:
                f = f0 * (f1 / f0) ** (i / N)
            else:
                f = f0
            f = min(f, SR * 0.45)
            w = TAU * f / SR
            alpha = math.sin(w) / (2.0 * q)
            a0 = 1.0 + alpha
            b0 = alpha / a0
            b2 = -alpha / a0
            a1 = -2.0 * math.cos(w) / a0
            a2 = (1.0 - alpha) / a0
        xi = x[i]
        y = b0 * xi + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1 = x1, xi
        y2, y1 = y1, y
        out[i] = y
    return out


def echo(x, delay, feedback, wet, tail=1.5):
    d = n(delay)
    out = x + [0.0] * n(tail)
    buf = [0.0] * len(out)
    for i in range(len(out)):
        dry = x[i] if i < len(x) else 0.0
        fb = buf[i - d] if i >= d else 0.0
        buf[i] = dry + fb * feedback
        out[i] = dry + (fb * wet)
    return out


def reverb(x, wet=0.25, room=0.82, damp=0.25, tail=2.0):
    """Small Schroeder/Freeverb-style reverb: parallel damped combs into series all-passes."""
    N = len(x) + n(tail)
    inp = x + [0.0] * (N - len(x))
    acc = [0.0] * N
    for d in (1116, 1188, 1277, 1356):
        buf = [0.0] * d
        idx = 0
        store = 0.0
        for i in range(N):
            o = buf[idx]
            store = o * (1.0 - damp) + store * damp
            buf[idx] = inp[i] * 0.03 + store * room
            idx += 1
            if idx == d:
                idx = 0
            acc[i] += o
    for d in (556, 441, 341):
        buf = [0.0] * d
        idx = 0
        for i in range(N):
            bo = buf[idx]
            o = bo - acc[i]
            buf[idx] = acc[i] + bo * 0.5
            idx += 1
            if idx == d:
                idx = 0
            acc[i] = o
    return [inp[i] + acc[i] * wet * 3.0 for i in range(N)]


def wrap_loop(x, length_sec):
    """Folds everything past the loop length (note releases, echoes, reverb) back onto the start,
    so the loop repeats without a gap or a cut-off tail."""
    L = n(length_sec)
    out = x[:L] + [0.0] * max(0, L - len(x))
    for i in range(L, len(x)):
        out[(i - L) % L] += x[i]
    return out


def crossfade_loop(x, length_sec, fade_sec):
    """For continuous noise beds: blend the extra rendered seconds into the start (equal power)."""
    L, F = n(length_sec), n(fade_sec)
    out = x[:L]
    for i in range(F):
        t = i / F
        out[i] = x[i] * math.sin(t * math.pi / 2) + x[L + i] * math.cos(t * math.pi / 2)
    return out


# =============================================================================== instruments (music)

@functools.lru_cache(maxsize=None)  # notes repeat a lot; the result is only read, never changed
def inst_lead(f, dur):
    """Soft 25% pulse with delayed vibrato, low-passed."""
    x = osc(f, dur, "square", duty=0.25, vib_rate=5.5, vib_depth=0.18, vib_delay=0.18)
    x = lowpass(x, 2600)
    return adsr(x, 0.012, 0.12, 0.7, 0.08)


@functools.lru_cache(maxsize=None)  # notes repeat a lot; the result is only read, never changed
def inst_flute(f, dur):
    """Breathy flute for the menu theme: sine + a little triangle and breath noise."""
    a = osc(f, dur, "sine", vib_rate=4.8, vib_depth=0.2, vib_delay=0.25)
    b = osc(f * 2, dur, "tri")
    br = bandpass(noise(dur, int(f)), f * 2.0, 2.5)
    x = [a[i] * 0.8 + b[i] * 0.08 + br[i] * 0.25 for i in range(len(a))]
    return adsr(x, 0.08, 0.2, 0.8, 0.25)


@functools.lru_cache(maxsize=None)  # notes repeat a lot; the result is only read, never changed
def inst_marimba(f, dur=0.5):
    """Wooden mallet: fundamental + 4th partial with fast decay (tropical feel)."""
    a = osc(f, dur, "sine")
    b = osc(f * 4.0, dur, "sine")
    c = osc(f * 9.8, dur, "sine")
    N = len(a)
    out = [0.0] * N
    for i in range(N):
        t = i / SR
        out[i] = a[i] * math.exp(-t / 0.28) + b[i] * 0.35 * math.exp(-t / 0.06) + c[i] * 0.12 * math.exp(-t / 0.015)
    return env(out, 0.002)


@functools.lru_cache(maxsize=None)  # notes repeat a lot; the result is only read, never changed
def inst_bass(f, dur):
    x = osc(f, dur, "tri")
    s = osc(f, dur, "square", duty=0.5)
    x = [x[i] + 0.12 * s[i] for i in range(len(x))]
    x = lowpass(x, 900)
    return adsr(x, 0.006, 0.18, 0.55, 0.05)


def inst_pad(freqs, dur):
    """Slow detuned chord pad."""
    out = [0.0] * n(dur)
    for k, f in enumerate(freqs):
        for det in (-0.12, 0.12):
            x = osc(f * 2 ** (det / 12.0), dur, "tri")
            mix(out, x, 0, 0.18)
    out = lowpass(out, 1500)
    return adsr(out, 0.6, 0.5, 0.8, 0.8)


def drum_kick(level=1.0):
    x = osc(120, 0.25, "sine", slide_to=45)
    x = env(x, 0.002, 0.0, decay=0.09)
    click = env(highpass(noise(0.02, 7), 2000), 0.0005, 0, decay=0.004)
    mix(x, click, 0, 0.25)
    return scale(x, level)


def drum_shaker(seed, level=1.0):
    x = highpass(noise(0.08, seed), 5000)
    return scale(env(x, 0.004, 0.0, decay=0.022), level)


def drum_wood(level=1.0):
    x = osc(1050, 0.08, "sine", slide_to=900)
    x2 = bandpass(noise(0.08, 11), 2200, 6)
    x = [x[i] + 0.5 * x2[i] for i in range(len(x))]
    return scale(env(x, 0.001, 0.0, decay=0.018), level)


# =============================================================================== music

CHORDS = {  # MIDI notes of chord tones (low voicing)
    "Am": [57, 60, 64], "F": [53, 57, 60], "C": [48, 52, 55], "G": [55, 59, 62],
    "E": [52, 56, 59], "Em": [52, 55, 59],
}
NOTE = {"A3": 57, "B3": 59, "C4": 60, "D4": 62, "E4": 64, "F4": 65, "G4": 67, "G#4": 68, "A4": 69, "B4": 71,
        "C5": 72, "D5": 74, "E5": 76, "F5": 77, "G5": 79, "G#5": 80, "A5": 81, "B5": 83, "C6": 84, "R": None}


def melody_bar(spec):
    """'E5:2 C5:1 D5:1' -> [(midi or None, eighths), ...]"""
    out = []
    for item in spec.split():
        name, length = item.split(":")
        out.append((NOTE[name], int(length)))
    return out


def bgm_island():
    """Exploration theme, 96 BPM, 24 bars (60 s), loops seamlessly."""
    bpm = 96.0
    beat = 60.0 / bpm
    eighth = beat / 2
    bar = beat * 4
    a_chords = ["Am", "F", "C", "G", "Am", "F", "G", "E"]
    b_chords = ["F", "G", "Em", "Am", "F", "G", "C", "E"]
    a_mel = ["E5:2 C5:1 D5:1 E5:2 A4:2", "F5:3 E5:1 D5:2 C5:2", "E5:2 G5:2 E5:1 D5:1 C5:2", "D5:4 B4:2 G4:2",
             "E5:2 C5:1 D5:1 E5:2 A5:2", "A5:2 G5:1 F5:1 E5:2 C5:2", "D5:2 E5:1 D5:1 B4:2 G4:2", "G#4:4 B4:2 D5:2"]
    b_mel = ["R:1 C5:1 F5:2 A5:2 G5:2", "G5:3 F5:1 D5:2 B4:2", "E5:2 G5:2 B5:2 G5:2", "A5:6 E5:2",
             "F5:2 A5:2 C6:2 A5:2", "B5:3 A5:1 G5:2 D5:2", "E5:2 G5:2 C6:4", "B5:4 G#5:2 E5:2"]
    a2_mel = a_mel[:7] + ["B4:2 G#4:2 E4:4"]
    chords = a_chords + b_chords + a_chords
    melody = a_mel + b_mel + a2_mel
    total = bar * len(chords)

    lead, arps, bass, drums = [], [], [], []
    for b, (ch, mel) in enumerate(zip(chords, melody)):
        t0 = b * bar
        # melody
        t = t0
        for note, length in melody_bar(mel):
            dur = length * eighth
            if note is not None:
                mix(lead, inst_lead(midi(note), dur * 0.94), t)
            t += dur
        # marimba arpeggio in eighths
        tones = CHORDS[ch]
        pattern = [0, 1, 2, 1, 3, 2, 1, 2]
        for k, p in enumerate(pattern):
            m = tones[p] + 12 if p < 3 else tones[0] + 24
            vel = 0.9 if k % 2 == 0 else 0.6
            mix(arps, inst_marimba(midi(m)), t0 + k * eighth, vel)
        # bass: root, root, fifth, octave, fifth
        root = tones[0] - 12
        fifth = root + 7
        for (m, start, length) in ((root, 0, 2), (root, 2, 1), (fifth, 3, 1), (root + 12, 4, 2), (fifth, 6, 2)):
            mix(bass, inst_bass(midi(m), length * eighth * 0.9), t0 + start * eighth)
        # drums: kick on 1 and 3, shaker eighths, wood block on 2 and 4 in the B section
        for k in range(8):
            if k in (0, 4):
                mix(drums, drum_kick(), t0 + k * eighth, 0.9)
            mix(drums, drum_shaker(b * 8 + k, 1.0 if k % 2 else 0.55), t0 + k * eighth, 0.5)
            if 8 <= b < 16 and k in (2, 6):
                mix(drums, drum_wood(), t0 + k * eighth, 0.35)

    lead = echo(lead, beat * 0.75, 0.28, 0.25, tail=2.0)
    song = []
    mix(song, lead, 0, 0.30)
    mix(song, arps, 0, 0.22)
    mix(song, bass, 0, 0.42)
    mix(song, drums, 0, 0.32)
    song = reverb(song, wet=0.16, tail=2.5)
    song = wrap_loop(song, total)
    return normalize(soft_clip(scale(normalize(song, 0.0), 0.9)), -3.0)


def bgm_menu():
    """Calm title theme, 72 BPM, 16 bars, loops seamlessly."""
    bpm = 72.0
    beat = 60.0 / bpm
    eighth = beat / 2
    bar = beat * 4
    chords = ["Am", "F", "C", "G", "Am", "F", "G", "E", "F", "G", "Em", "Am", "F", "G", "Am", "Am"]
    melody = ["E5:4 D5:2 C5:2", "A4:6 C5:2", "G4:4 E5:4", "D5:8", "E5:4 G5:2 E5:2", "F5:4 E5:2 C5:2",
              "D5:4 B4:4", "B4:8", "C5:4 F5:4", "D5:4 G5:4", "B4:4 E5:4", "C5:8", "A5:4 G5:2 F5:2",
              "G5:4 D5:4", "E5:4 C5:4", "A4:8"]
    total = bar * len(chords)
    lead, pads, arps, bass = [], [], [], []
    for b, (ch, mel) in enumerate(zip(chords, melody)):
        t0 = b * bar
        t = t0
        for note, length in melody_bar(mel):
            dur = length * eighth
            if note is not None:
                mix(lead, inst_flute(midi(note), dur * 0.97), t)
            t += dur
        tones = CHORDS[ch]
        mix(pads, inst_pad([midi(m + 12) for m in tones], bar * 1.05), t0)
        for k, p in enumerate([0, 1, 2, 1]):
            mix(arps, inst_marimba(midi(tones[p] + 12), 0.9), t0 + k * beat, 0.7 if k else 0.9)
        mix(bass, inst_bass(midi(tones[0] - 12), bar * 0.95), t0)
    song = []
    mix(song, echo(lead, beat, 0.3, 0.3, tail=3.0), 0, 0.34)
    mix(song, pads, 0, 0.30)
    mix(song, arps, 0, 0.16)
    mix(song, bass, 0, 0.30)
    song = reverb(song, wet=0.3, room=0.86, tail=3.5)
    song = wrap_loop(song, total)
    return normalize(soft_clip(scale(normalize(song, 0.0), 0.9)), -3.0)


def jingle_victory():
    """Short fanfare: quick pick-up into a held C major chord."""
    out = []
    step = 0.11
    for k, m in enumerate((67, 72, 76, 79)):
        mix(out, inst_lead(midi(m), step * 1.1), k * step, 0.9)
    t = 4 * step
    mix(out, inst_lead(midi(84), 1.6), t)
    mix(out, inst_lead(midi(79), 1.6), t, 0.5)
    mix(out, inst_lead(midi(76), 1.6), t, 0.45)
    mix(out, inst_bass(midi(48), 1.6), t, 0.8)
    for k, m in enumerate((72, 76, 79, 84, 88, 91)):
        mix(out, inst_marimba(midi(m)), t + 0.06 * k, 0.5)
    mix(out, drum_kick(), t, 0.7)
    out = reverb(out, wet=0.3, tail=2.0)
    return fade_edges(normalize(out, -2.0))


def jingle_gameover():
    """Slow, sad descent into a low A minor chord."""
    out = []
    step = 0.42
    for k, m in enumerate((69, 67, 65, 64)):
        mix(out, inst_flute(midi(m), step * (2.2 if k == 3 else 1.0)), k * step, 0.9)
    t = 3 * step
    mix(out, inst_pad([midi(57), midi(60), midi(64)], 2.6), t, 0.9)
    mix(out, inst_bass(midi(45), 2.4), t, 0.7)
    out = reverb(out, wet=0.35, room=0.86, tail=2.5)
    return fade_edges(normalize(out, -3.0))


# =============================================================================== ambience

def amb_island():
    """30 s seamless loop: sea bed, breaking waves with foam, light wind and a few birds."""
    L, X = 30.0, 3.0
    total = L + X
    rnd = random.Random(42)

    bed = lowpass(noise(total, 1, "brown"), 380)
    bed = scale(bed, 0.35)

    wind = bandpass(noise(total, 2), 500, 0.8, fn=lambda t: 520 + 180 * math.sin(TAU * t / 11.0))
    wind = [wind[i] * (0.55 + 0.45 * math.sin(TAU * i / SR / 7.5 + 1.0)) for i in range(len(wind))]
    beds = [bed[i] + wind[i] * 0.10 for i in range(len(bed))]
    beds = crossfade_loop(beds, L, X)

    events = []
    # waves: swell, crash, wash back
    for k, start in enumerate((0.3, 6.4, 12.2, 18.9, 24.6)):
        dur = 6.5
        amp = 0.75 + 0.25 * rnd.random()
        body = noise(dur, 100 + k, "brown")
        body = lowpass(body, 250, 1400)
        foam = highpass(noise(dur, 200 + k), 2500)
        surf = [0.0] * len(body)
        for i in range(len(body)):
            t = i / SR
            swell = (t / 2.2) ** 2 if t < 2.2 else math.exp(-(t - 2.2) / 1.6)
            if t < 2.0:
                hiss = 0.0
            elif t < 2.4:
                hiss = (t - 2.0) / 0.4
            else:
                hiss = math.exp(-(t - 2.4) / 1.1)
            surf[i] = body[i] * swell * 0.9 + foam[i] * hiss * 0.12
        mix(events, surf, start, amp)
    # birds: short chirp phrases
    for k, start in enumerate((3.1, 9.7, 15.3, 21.8, 27.2)):
        base = 2800 + rnd.random() * 1400
        t = start
        for c in range(rnd.randint(3, 5)):
            f0 = base * (1.0 + rnd.uniform(-0.08, 0.12))
            chirp = osc(f0, 0.07, "sine", slide_to=f0 * rnd.choice((1.35, 0.75)), fm=(40, 1.2))
            chirp = env(chirp, 0.008, 0.0, decay=0.025)
            mix(events, chirp, t, 0.10)
            t += rnd.uniform(0.09, 0.15)
    events = wrap_loop(events, L)

    out = [beds[i] + events[i] for i in range(n(L))]
    return normalize(out, -4.0)


# =============================================================================== sound effects

def sfx_footstep(seed):
    """Soft step on grass and sand: a dull heel thump, then a short rustle."""
    rnd = random.Random(100 + seed)
    dur = 0.16
    thump = env(osc(rnd.uniform(95, 120), dur, "sine", slide_to=55), 0.003, 0, decay=0.03)
    rustle = env(bandpass(noise(dur, 100 + seed), rnd.uniform(900, 1300), 0.8, 600), 0.012, 0.01, decay=0.03)
    x = [thump[i] * 0.7 + rustle[i] for i in range(len(thump))]
    return fade_edges(normalize(lowpass(x, 3000), -1.0))


def sfx_sword_swing(seed):
    rnd = random.Random(seed)
    dur = 0.22
    f0, f1 = rnd.uniform(700, 1000), rnd.uniform(2600, 3600)
    x = bandpass(noise(dur, seed), f0, 1.3, f1)
    x2 = bandpass(noise(dur, seed + 50), f0 * 0.5, 2.0, f1 * 0.5)
    x = [x[i] + 0.5 * x2[i] for i in range(len(x))]
    for i in range(len(x)):
        t = i / SR
        x[i] *= (t / 0.06) if t < 0.06 else math.exp(-(t - 0.06) / 0.05)
    return fade_edges(normalize(x, -1.0))


def sfx_sword_hit(seed):
    thump = env(osc(190, 0.16, "sine", slide_to=70), 0.001, 0, decay=0.05)
    crack = env(lowpass(noise(0.16, seed), 3500), 0.0008, 0, decay=0.018)
    ring = env(osc(1800 + seed * 90, 0.16, "sine", slide_to=1500), 0.001, 0, decay=0.03)
    x = [thump[i] + crack[i] * 0.8 + ring[i] * 0.15 for i in range(len(thump))]
    return fade_edges(normalize(soft_clip(scale(x, 1.6)), -1.0))


def sfx_arrow_shoot():
    twang = env(pluck(196, 0.35, 5, 0.993, 0.6), 0.001, 0, decay=0.12)
    whoosh = bandpass(noise(0.35, 6), 2500, 1.2, 5000)
    for i in range(len(whoosh)):
        t = i / SR
        whoosh[i] *= (t / 0.05 if t < 0.05 else math.exp(-(t - 0.05) / 0.07))
    x = [twang[i] * 0.9 + whoosh[i] * 0.5 for i in range(len(twang))]
    return fade_edges(normalize(x, -1.0))


def sfx_arrow_hit():
    thunk = env(osc(320, 0.12, "sine", slide_to=110), 0.001, 0, decay=0.035)
    tick = env(highpass(noise(0.12, 8), 1500), 0.0005, 0, decay=0.01)
    x = [thunk[i] + tick[i] * 0.5 for i in range(len(thunk))]
    return fade_edges(normalize(x, -1.0))


def sfx_player_hurt():
    voice = osc(330, 0.28, "square", duty=0.35, slide_to=170, vib_rate=30, vib_depth=0.6)
    voice = env(lowpass(voice, 1800), 0.004, 0.03, decay=0.08)
    hit = env(lowpass(noise(0.28, 9), 2500), 0.001, 0, decay=0.03)
    x = [voice[i] * 0.7 + hit[i] * 0.6 for i in range(len(voice))]
    return fade_edges(normalize(x, -1.0))


def sfx_player_death():
    x = osc(440, 1.3, "square", duty=0.3, slide_to=55, vib_rate=7, vib_depth=0.8)
    x = lowpass(x, 2400, 300)
    x = env(x, 0.01, 0.2, decay=0.45)
    x = tremolo(x, 9, 0.4)
    return fade_edges(normalize(reverb(x, 0.2, tail=0.8), -1.0))


def sfx_enemy_attack(seed):
    growl = osc(105, 0.34, "saw", slide_to=85, fm=(24, 1.5))
    growl = env(lowpass(growl, 900), 0.03, 0.06, decay=0.08)
    swish = bandpass(noise(0.34, seed), 600, 1.4, 1800)
    for i in range(len(swish)):
        t = i / SR
        swish[i] *= ((t - 0.1) / 0.06 if 0.1 < t < 0.16 else (math.exp(-(t - 0.16) / 0.05) if t >= 0.16 else 0.0))
    x = [growl[i] * 0.8 + swish[i] * 0.8 for i in range(len(growl))]
    return fade_edges(normalize(x, -1.0))


def sfx_enemy_hurt(seed):
    squish = env(bandpass(noise(0.16, seed), 900, 2.0, 500), 0.001, 0, decay=0.035)
    grunt = env(lowpass(osc(220, 0.16, "saw", slide_to=150), 1200), 0.003, 0, decay=0.05)
    x = [squish[i] * 0.9 + grunt[i] * 0.5 for i in range(len(squish))]
    return fade_edges(normalize(x, -1.0))


def sfx_enemy_death():
    groan = osc(170, 0.75, "saw", slide_to=45, fm=(18, 1.0))
    groan = env(lowpass(groan, 1400, 250), 0.01, 0.05, decay=0.22)
    poof = lowpass(noise(0.75, 12), 1800, 400)
    for i in range(len(poof)):
        t = i / SR
        poof[i] *= (0.0 if t < 0.12 else math.exp(-(t - 0.12) / 0.18))
    x = [groan[i] * 0.7 + poof[i] * 0.9 for i in range(len(groan))]
    return fade_edges(normalize(x, -1.0))


def sfx_coin():
    a = env(osc(988, 0.07, "square", duty=0.5), 0.001, 0.05, release=0.015)
    b = env(osc(1319, 0.28, "square", duty=0.5), 0.001, 0.02, decay=0.09)
    x = []
    mix(x, a, 0, 0.6)
    mix(x, b, 0.065, 0.6)
    return fade_edges(normalize(lowpass(x, 6000), -2.0))


def sfx_potion_pickup():
    x = []
    for k, f in enumerate((660, 880, 1175)):
        mix(x, env(osc(f, 0.12, "sine", fm=(30, 0.4)), 0.003, 0.02, decay=0.04), 0.055 * k, 0.8)
    return fade_edges(normalize(x, -2.0))


def sfx_potion_drink():
    rnd = random.Random(13)
    x = []
    t = 0.0
    for k in range(4):
        f = rnd.uniform(180, 260)
        glug = osc(f, 0.11, "sine", slide_to=f * 1.9)
        glug = env(glug, 0.004, 0.0, decay=0.03)
        bub = env(bandpass(noise(0.11, 20 + k), 600, 3.0), 0.002, 0, decay=0.02)
        mix(x, [glug[i] + bub[i] * 0.6 for i in range(len(glug))], t, 0.9)
        t += rnd.uniform(0.09, 0.13)
    for k, m in enumerate((84, 88, 91, 96)):
        mix(x, inst_marimba(midi(m), 0.35), t + 0.05 + 0.05 * k, 0.35)
    return fade_edges(normalize(reverb(x, 0.15, tail=0.5), -2.0))


def bell(f, dur, decay=0.5):
    out = [0.0] * n(dur)
    for ratio, amp, d in ((1.0, 1.0, decay), (2.76, 0.4, decay * 0.5), (5.4, 0.2, decay * 0.25), (8.93, 0.1, decay * 0.12)):
        p = osc(f * ratio, dur, "sine")
        for i in range(len(p)):
            out[i] += p[i] * amp * math.exp(-i / SR / d)
    return env(out, 0.002)


def sfx_crystal():
    x = []
    for k, m in enumerate((84, 88, 91, 96, 100)):
        mix(x, bell(midi(m), 1.0, 0.45), 0.07 * k, 0.6)
    shimmer = highpass(noise(1.2, 14), 6000)
    shimmer = tremolo(env(shimmer, 0.1, 0.1, decay=0.3), 18, 0.8)
    mix(x, shimmer, 0.05, 0.08)
    return fade_edges(normalize(reverb(x, 0.3, tail=1.0), -2.0))


def sfx_chest_open():
    creak = osc(150, 0.5, "saw", fm=(13, 2.5))
    creak = bandpass(creak, 900, 4.0)
    for i in range(len(creak)):
        t = i / SR
        creak[i] *= (t / 0.05 if t < 0.05 else 1.0) * (0.0 if t > 0.42 else 1.0 - t / 0.42 * 0.3)
    thud = env(osc(110, 0.25, "sine", slide_to=60), 0.002, 0, decay=0.06)
    knock = env(lowpass(noise(0.25, 15), 1500), 0.001, 0, decay=0.02)
    x = []
    mix(x, creak, 0, 0.9)
    mix(x, [thud[i] + knock[i] * 0.6 for i in range(len(thud))], 0.42, 1.0)
    return fade_edges(normalize(x, -1.0))


def sfx_dig():
    x = []
    for k, t in enumerate((0.0, 0.2)):
        crunch = lowpass(noise(0.18, 30 + k), 1400)
        grit = highpass(noise(0.18, 40 + k), 3000)
        y = [crunch[i] + grit[i] * 0.3 for i in range(len(crunch))]
        mix(x, env(y, 0.003, 0.02, decay=0.04), t, 1.0 if k else 0.8)
    return fade_edges(normalize(x, -1.0))


def sfx_break():
    rnd = random.Random(17)
    x = env(bandpass(noise(0.45, 16), 1600, 0.9), 0.001, 0, decay=0.06)
    for k in range(6):
        click = env(bandpass(noise(0.04, 60 + k), rnd.uniform(1500, 4000), 3.0), 0.0005, 0, decay=0.008)
        mix(x, click, rnd.uniform(0.03, 0.25), 0.7)
    thump = env(osc(140, 0.2, "sine", slide_to=70), 0.001, 0, decay=0.05)
    mix(x, thump, 0, 0.8)
    return fade_edges(normalize(x, -1.0))


def sfx_rune_on():
    a = osc(midi(72), 0.7, "sine")
    b = osc(midi(79), 0.7, "sine")
    c = osc(midi(84), 0.7, "tri")
    x = [a[i] * 0.6 + b[i] * 0.35 + c[i] * 0.15 for i in range(len(a))]
    x = tremolo(env(x, 0.02, 0.05, decay=0.25), 6, 0.3)
    return fade_edges(normalize(reverb(x, 0.3, tail=0.8), -2.0))


def sfx_rune_fail():
    a = osc(110, 0.5, "square", duty=0.5)
    b = osc(116.5, 0.5, "square", duty=0.5)
    x = lowpass([a[i] + b[i] for i in range(len(a))], 900)
    x = env(x, 0.005, 0.1, decay=0.15)
    return fade_edges(normalize(x, -2.0))


def sfx_puzzle_solved():
    x = []
    for k, m in enumerate((72, 76, 79, 83, 84, 88, 91, 96)):
        mix(x, bell(midi(m), 1.2, 0.6), 0.085 * k, 0.55)
    mix(x, inst_pad([midi(60), midi(64), midi(67)], 1.6), 0.3, 0.5)
    return fade_edges(normalize(reverb(x, 0.35, tail=1.5), -2.0))


def sfx_gate_open():
    creak = osc(95, 1.0, "saw", fm=(9, 3.0))
    creak = bandpass(creak, 700, 3.0)
    for i in range(len(creak)):
        t = i / SR
        creak[i] *= min(1.0, t / 0.1) * (1.0 if t < 0.8 else max(0.0, 1.0 - (t - 0.8) / 0.2))
    rumble = lowpass(noise(1.0, 18, "brown"), 200)
    thud = env(osc(70, 0.4, "sine", slide_to=40), 0.002, 0, decay=0.12)
    x = []
    mix(x, creak, 0, 0.7)
    mix(x, rumble, 0, 0.5)
    mix(x, thud, 0.95, 1.0)
    return fade_edges(normalize(reverb(x, 0.2, tail=0.8), -1.0))


def sfx_portal_on():
    dur = 2.2
    sweep = bandpass(noise(dur, 19), 200, 2.0, 4000)
    sweep = env(sweep, 1.2, 0.2, decay=0.4)
    tones = []
    for det in (0.0, 0.07, -0.07):
        mix(tones, osc(220 * 2 ** (det / 12), dur, "tri", slide_to=880), 0, 0.3)
    tones = env(tones, 1.0, 0.4, decay=0.4)
    x = [sweep[i] * 0.7 + tones[i] for i in range(len(sweep))]
    mix(x, bell(midi(96), 1.0, 0.5), 1.1, 0.4)
    return fade_edges(normalize(reverb(x, 0.35, tail=1.5), -2.0))


def sfx_upgrade():
    x = []
    for k, m in enumerate((72, 76, 79, 84)):
        mix(x, inst_lead(midi(m), 0.1), 0.07 * k, 0.8)
    mix(x, inst_lead(midi(88), 0.35), 0.28, 0.8)
    mix(x, sfx_potion_pickup(), 0.3, 0.3)
    return fade_edges(normalize(reverb(x, 0.2, tail=0.6), -2.0))


def sfx_ui_click():
    tick = env(bandpass(noise(0.04, 21), 3000, 1.5), 0.0005, 0, decay=0.006)
    tone = env(osc(1200, 0.04, "sine"), 0.0005, 0, decay=0.01)
    x = [tick[i] * 0.8 + tone[i] * 0.5 for i in range(len(tick))]
    return fade_edges(normalize(x, -3.0), 2.0)


def sfx_ui_open():
    x = env(osc(560, 0.15, "sine", slide_to=920), 0.004, 0.02, decay=0.04)
    return fade_edges(normalize(x, -3.0))


def sfx_paper():
    rnd = random.Random(22)
    x = highpass(noise(0.45, 23), 2500)
    for i in range(len(x)):
        t = i / SR
        x[i] *= (0.3 + 0.7 * rnd.random() ** 3) * math.sin(math.pi * min(1.0, t / 0.45))
    x = lowpass(x, 7000)
    return fade_edges(normalize(x, -3.0))


def sfx_error():
    x = []
    for k in range(2):
        mix(x, env(lowpass(osc(196, 0.09, "square"), 1500), 0.002, 0.05, release=0.02), 0.11 * k, 0.8)
    return fade_edges(normalize(x, -3.0))


# =============================================================================== output

def remove_dc(x):
    """20 Hz high-pass: removes any leftover DC offset (from noise or pulse waves)."""
    return highpass(x, 20)


def write_wav(name, samples):
    os.makedirs(OUT, exist_ok=True)
    if name.startswith("bgm_"):  # same loudness for every music track (-16 dB RMS), peak kept under -1 dB
        rms = math.sqrt(sum(v * v for v in samples) / len(samples))
        gain = min(10 ** (-16 / 20.0) / rms, 10 ** (-1 / 20.0) / max(abs(v) for v in samples))
        samples = scale(samples, gain)
    if not name.startswith(("bgm_", "amb_")):  # loops are built DC-free; filtering would break the seam
        samples = fade_edges(normalize(remove_dc(samples), 20 * math.log10(max(1e-9, max(abs(v) for v in samples)))))
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", max(-32767, min(32767, int(v * 32767)))) for v in samples))
    peak = max(abs(v) for v in samples)
    print(f"{name:22s} {len(samples) / SR:6.2f} s  peak {20 * math.log10(max(peak, 1e-9)):6.1f} dBFS")


SOUNDS = {
    "bgm_island": bgm_island,
    "bgm_menu": bgm_menu,
    "amb_island": amb_island,
    "jingle_victory": jingle_victory,
    "jingle_gameover": jingle_gameover,
    "sfx_footstep_1": lambda: sfx_footstep(1),
    "sfx_footstep_2": lambda: sfx_footstep(2),
    "sfx_footstep_3": lambda: sfx_footstep(3),
    "sfx_sword_swing_1": lambda: sfx_sword_swing(1),
    "sfx_sword_swing_2": lambda: sfx_sword_swing(2),
    "sfx_sword_swing_3": lambda: sfx_sword_swing(3),
    "sfx_sword_hit_1": lambda: sfx_sword_hit(1),
    "sfx_sword_hit_2": lambda: sfx_sword_hit(2),
    "sfx_arrow_shoot": sfx_arrow_shoot,
    "sfx_arrow_hit": sfx_arrow_hit,
    "sfx_player_hurt": sfx_player_hurt,
    "sfx_player_death": sfx_player_death,
    "sfx_enemy_attack_1": lambda: sfx_enemy_attack(1),
    "sfx_enemy_attack_2": lambda: sfx_enemy_attack(2),
    "sfx_enemy_hurt_1": lambda: sfx_enemy_hurt(1),
    "sfx_enemy_hurt_2": lambda: sfx_enemy_hurt(2),
    "sfx_enemy_death": sfx_enemy_death,
    "sfx_coin": sfx_coin,
    "sfx_potion_pickup": sfx_potion_pickup,
    "sfx_potion_drink": sfx_potion_drink,
    "sfx_crystal": sfx_crystal,
    "sfx_chest_open": sfx_chest_open,
    "sfx_dig": sfx_dig,
    "sfx_break": sfx_break,
    "sfx_rune_on": sfx_rune_on,
    "sfx_rune_fail": sfx_rune_fail,
    "sfx_puzzle_solved": sfx_puzzle_solved,
    "sfx_gate_open": sfx_gate_open,
    "sfx_portal_on": sfx_portal_on,
    "sfx_upgrade": sfx_upgrade,
    "sfx_ui_click": sfx_ui_click,
    "sfx_ui_open": sfx_ui_open,
    "sfx_paper": sfx_paper,
    "sfx_error": sfx_error,
}

if __name__ == "__main__":
    wanted = sys.argv[1:] or list(SOUNDS)
    for name in wanted:
        if name not in SOUNDS:
            sys.exit(f"Unknown sound '{name}'. Known: {', '.join(SOUNDS)}")
        started = time.time()
        write_wav(name, SOUNDS[name]())
        print(f"{'':22s} built in {time.time() - started:.1f} s")
