"""Generate small original paper/wood cues; deterministic, no external samples."""
import math
import random
import struct
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / 'Assets' / 'Resources' / 'Audio' / 'Battle'
OUTPUT.mkdir(parents=True, exist_ok=True)
RATE = 44100
CUES = {
    'Hover': (0.065, 420, 0.65, 0.04),
    'Select': (0.105, 210, 0.40, 0.25),
    'Cancel': (0.100, 160, 0.35, 0.18),
    'Draw': (0.155, 330, 0.70, 0.04),
    'Land': (0.155, 125, 0.45, 0.48),
    'Hit': (0.165, 86, 0.60, 0.45),
    'Death': (0.240, 95, 0.70, 0.12),
    'Fuse': (0.480, 220, 0.12, 0.55),
    'EndTurn': (0.380, 660, 0.04, 0.50),
    'Denied': (0.135, 125, 0.12, 0.25),
    'Shield': (0.255, 1100, 0.08, 0.40),
}
for index, (name, (duration, frequency, noise_weight, tone_weight)) in enumerate(CUES.items()):
    rng = random.Random(1607 + index)
    samples, low = [], 0.0
    for i in range(round(duration * RATE)):
        t = i / RATE
        k = t / duration
        noise = rng.uniform(-1, 1)
        low = low * 0.78 + noise * 0.22
        paper = noise - low
        attack = min(1, t / 0.0035)
        envelope = attack * math.exp(-k * (5 if name != 'Fuse' else 3)) * min(1, (1-k) * 20)
        f = frequency * (1 + 1.0 * k if name == 'Fuse' else 1 - 0.25 * k)
        tone = math.sin(2 * math.pi * f * t) + 0.3 * math.sin(2 * math.pi * f * 2.76 * t)
        if name in ('EndTurn', 'Shield'):
            tone = sum(math.sin(2 * math.pi * frequency * harmonic * t) / (j+1)
                       for j, harmonic in enumerate((1.0, 2.01, 2.76)))
        if name == 'Denied':
            tone = math.sin(2 * math.pi * frequency * t) * (0.6 + 0.4 * math.sin(2 * math.pi * 35 * t))
        samples.append(envelope * (paper * noise_weight + tone * tone_weight))
    peak = max(abs(value) for value in samples) or 1
    # Hover remains subtle even with repeated pointer movement.
    gain = (0.30 if name == 'Hover' else 0.62) / max(peak, 0.2)
    with wave.open(str(OUTPUT / (name + '.wav')), 'wb') as fp:
        fp.setparams((1, 2, RATE, 0, 'NONE', 'not compressed'))
        fp.writeframes(b''.join(struct.pack('<h', round(max(-1, min(1, value * gain)) * 32767)) for value in samples))
print(f'Generated {len(CUES)} cues, {sum(p.stat().st_size for p in OUTPUT.glob("*.wav"))} bytes')
