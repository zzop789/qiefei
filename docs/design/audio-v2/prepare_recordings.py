"""Rebuild the imported mono PCM clips from the archived CC0 recording excerpts."""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfiltfilt, resample_poly, find_peaks
import soundfile as sf

ROOT = Path(__file__).resolve().parent
OUT = ROOT.parents[2] / "Assets/Qiefei/Runtime/Audio/Resources/QiefeiFieldAudio"
RATE = 24000


def source(name):
    stereo, hz = sf.read(ROOT / "sources" / (name + ".flac"), always_2d=True)
    divisor = np.gcd(hz, RATE)
    return resample_poly(stereo.mean(axis=1), RATE // divisor, hz // divisor)


def band(signal, low, high):
    return sosfiltfilt(butter(3, [low, high], btype="bandpass", fs=RATE, output="sos"), signal)


def emit(name, signal, rms):
    signal = signal - signal.mean()
    gain = min(rms / np.sqrt(np.mean(signal ** 2)), .91 / np.max(np.abs(signal)))
    sf.write(OUT / (name + ".wav"), signal * gain, RATE, subtype="PCM_16")


def loop(name, raw, start, low, high, rms, seconds=4):
    # Keep the snow pass on a longer section of the original take than the other wind beds.
    size, overlap = round(RATE * seconds), RATE // 4
    src = band(raw, low, high)[int(start * RATE):int(start * RATE) + size + overlap].copy()
    # Blend the final quarter-second into the start, then rotate to keep the circular seam continuous.
    fade = np.linspace(0, np.pi / 2, overlap)
    head = src[size:] * np.cos(fade) + src[:overlap] * np.sin(fade)
    emit(name, np.r_[head, src[overlap:size]], rms)


def cue(name, raw, stretch, low, high, rms):
    x = band(raw, low, high)
    x = np.interp(np.arange(0, len(x), stretch), np.arange(len(x)), x)
    k = min(len(x) // 4, RATE // 80)
    x[:k] *= np.linspace(0, 1, k)
    x[-k:] *= np.linspace(1, 0, k)
    emit(name, x, rms)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    wind, swish, wood = (source(n) for n in ("WinterWind-0-24s", "BambooSwing", "WoodKnocks"))
    for recipe in [
        ("Air", 2, 80, 1700, .18), ("Steady", 11, 850, 3800, .18),
        ("Roll", 8, 105, 1200, .35), ("Rise", 14, 1750, 7500, .34),
        ("Brake", 18, 75, 670, .34), ("Ground", 3, 250, 2500, .25),
        ("Skim", 5.6, 1550, 5800, .18, 5.7),
    ]:
        loop(recipe[0], wind, *recipe[1:])
    peaks, _ = find_peaks(abs(wood), height=.12 * max(abs(wood)), distance=int(.18 * RATE))
    pulse = wood[max(0, peaks[1] - 360):peaks[1] + int(.13 * RATE)]
    heavy = wood[max(0, peaks[-2] - 480):peaks[-2] + int(.16 * RATE)]
    for recipe in [
        ("Swing", swish, 1.0, 120, 7500, .20), ("Miss", swish, 1.32, 800, 5900, .14),
        ("Hit", heavy, .80, 65, 5600, .27), ("Land", heavy, .66, 55, 1400, .21),
        ("Catch", pulse, 1.14, 130, 2700, .19), ("Release", swish, .83, 240, 6300, .20),
        ("Finish", pulse, .69, 95, 2350, .18),
        ("ComicKnock", np.r_[pulse, np.zeros(RATE // 10), pulse * .7], 1.75, 250, 5200, .19),
    ]:
        cue(*recipe)
