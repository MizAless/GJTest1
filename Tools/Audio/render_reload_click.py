"""Render the synthetic, mono PCM click used when the drum closes."""
import math
from pathlib import Path
import random
import struct
import wave

SAMPLE_RATE = 44100
SECONDS = 0.085


def render_click(path):
    random_stream = random.Random(139)
    samples = []
    previous_noise = 0.0
    for index in range(round(SAMPLE_RATE * SECONDS)):
        time = index / SAMPLE_RATE
        noise = random_stream.uniform(-1.0, 1.0)
        strike = (noise - previous_noise) * math.exp(-time / 0.0028)
        previous_noise = noise
        ring = (
            0.49 * math.sin(math.tau * 1820 * time) * math.exp(-time / 0.011)
            + 0.24 * math.sin(math.tau * 3190 * time) * math.exp(-time / 0.006)
            + 0.31 * math.sin(math.tau * 570 * time) * math.exp(-time / 0.005)
        )
        attack = min(1.0, time / 0.001)
        tail = min(1.0, (SECONDS - time) / 0.008)
        samples.append((0.31 * strike + ring) * attack * tail)

    scale = 0.55 / max(map(abs, samples))
    pcm = [round(sample * scale * 32767) for sample in samples]
    with wave.open(str(path), 'wb') as output:
        output.setparams((1, 2, SAMPLE_RATE, 0, 'NONE', 'not compressed'))
        output.writeframes(struct.pack(f'<{len(pcm)}h', *pcm))

    return {
        'name': path.stem,
        'seconds': SECONDS,
        'peak_dbfs': round(20 * math.log10(0.55), 2),
        'rms_dbfs': round(20 * math.log10(math.sqrt(sum((value / 32768) ** 2 for value in pcm) / len(pcm))), 2),
    }


if __name__ == '__main__':
    root = Path(__file__).resolve().parents[2]
    render_click(root / 'Assets/_game/Resources/Audio/Clips/ReloadClose_1.wav')
