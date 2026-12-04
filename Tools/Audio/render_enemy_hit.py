"""Render four short enemy-hit cracks for the existing GameAudio voice pool."""

from pathlib import Path
import math
import random
import struct
import wave

RATE = 44100
CLIPS = Path(__file__).resolve().parents[2] / "Assets/_game/Resources/Audio/Clips"


def render(variant):
    randomizer = random.Random(4200 + variant)
    samples = []
    previous_noise = 0.0
    for index in range(round(0.083 * RATE)):
        time = index / RATE
        noise = randomizer.uniform(-1, 1)
        snap = (noise - previous_noise) * math.exp(-time * 310)
        previous_noise = noise
        knock = math.sin(math.tau * (285 + variant * 23) * time) * math.exp(-time * 105)
        crunch = 0.0
        for offset in (0.008, 0.017, 0.028):
            age = time - offset - variant * 0.0007
            if age >= 0:
                crunch += noise * math.exp(-age * 260)
        attack = min(1.0, time * 3500)
        samples.append(attack * (0.36 * snap + 0.36 * knock + 0.21 * crunch))
    gain = 0.67 / max(map(abs, samples))
    payload = b"".join(struct.pack("<h", round(value * gain * 32767)) for value in samples)
    with wave.open(str(CLIPS / f"Hit_{variant}.wav"), "wb") as clip:
        clip.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        clip.writeframes(payload)


if __name__ == "__main__":
    for variant in range(1, 5):
        render(variant)
