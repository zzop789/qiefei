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


def normalized(signal, rms):
    signal = signal - signal.mean()
    gain = min(rms / np.sqrt(np.mean(signal ** 2)), .91 / np.max(np.abs(signal)))
    return signal * gain


def emit(name, signal, rms):
    sf.write(OUT / (name + ".wav"), normalized(signal, rms), RATE, subtype="PCM_16")


def loop(name, raw, start, low, high, rms, seconds=4):
    # Keep the snow pass on a longer section of the original take than the other wind beds.
    size, overlap = round(RATE * seconds), RATE // 4
    src = band(raw, low, high)[int(start * RATE):int(start * RATE) + size + overlap].copy()
    # Blend the final quarter-second into the start, then rotate to keep the circular seam continuous.
    fade = np.linspace(0, np.pi / 2, overlap)
    head = src[size:] * np.cos(fade) + src[:overlap] * np.sin(fade)
    emit(name, np.r_[head, src[overlap:size]], rms)


def edit(raw, stretch, low, high):
    x = band(raw, low, high)
    x = np.interp(np.arange(0, len(x), stretch), np.arange(len(x)), x)
    k = min(len(x) // 4, RATE // 80)
    x[:k] *= np.linspace(0, 1, k)
    x[-k:] *= np.linspace(1, 0, k)
    return x


def knocks():
    wood = source("WoodKnocks")
    peaks, _ = find_peaks(abs(wood), height=.12 * max(abs(wood)), distance=int(.18 * RATE))
    pulse = wood[max(0, peaks[1] - 360):peaks[1] + int(.13 * RATE)]
    heavy = wood[max(0, peaks[-2] - 480):peaks[-2] + int(.16 * RATE)]
    return pulse, heavy


def hop_contact():
    # The stunt used the old pitched-down contact. Keep the original body of that stunt
    # independent of later changes to the playable snow landing.
    _, heavy = knocks()
    return np.floor(normalized(edit(heavy, .66, 55, 1400), .21) * 32768).astype(int).tolist()


def touchdown(wind, swish, pulse):
    """Close snow contact from the same CC0 field takes. No change to the shared hit or catch."""
    size = round(.235 * RATE)
    t = np.arange(size) / RATE

    def slice_at(src, start, speed, low, high):
        filtered = band(src, low, high)
        sample = np.interp(start * RATE + np.arange(size) * speed, np.arange(len(src)), filtered, right=0.)
        return sample / max(1e-7, np.max(np.abs(sample)))

    # A tiny, quick contact surrounded by air. Offset the powder layers to avoid one loud spike.
    touch = slice_at(pulse, .007, 1.14, 245, 2350) * np.exp(-45 * t)
    brush = slice_at(swish, .041, 1.02, 500, 5100) * np.exp(-8 * t)
    flakes = slice_at(wind, 5.23, 1, 1670, 5630)
    powder = slice_at(wind, 13.333, 1.06, 650, 3600)
    crystals = slice_at(wind, 18.1, 1.2, 2550, 6400)
    flakes = (1.3 * flakes + .71 * powder) * (1 - np.exp(-92 * t)) * np.exp(-13.5 * t)
    crystals *= (np.exp(-((t - .019) / .007)**2) + .64 * np.exp(-((t - .048) / .020)**2)
                 + .29 * np.exp(-((t - .096) / .017)**2))
    flakes *= .86 + .14 * np.cos(153 * t)
    clip = .24 * touch + .47 * brush + 1.42 * flakes + .23 * crystals
    clip -= clip.mean()
    clip *= np.sin(.5 * np.pi * np.clip(t / .004, 0, 1)) ** 2
    clip *= np.sin(.5 * np.pi * np.clip((t[-1] - t) / .062, 0, 1)) ** 2
    # Leave room for the continuing wind and surface crossfade.
    level = min(.078 / np.sqrt(np.mean(clip ** 2)), .72 / np.max(abs(clip)))
    sf.write(OUT / "Land.wav", clip * level, RATE, subtype="PCM_16")


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    wind, swish = source("WinterWind-0-24s"), source("BambooSwing")
    for recipe in [
        ("Air", 2, 80, 1700, .18), ("Steady", 11, 850, 3800, .18),
        ("Roll", 8, 105, 1200, .35), ("Rise", 14, 1750, 7500, .34),
        ("Brake", 18, 75, 670, .34), ("Ground", 3, 430, 4200, .15),
        ("Skim", 5.6, 1550, 5800, .18, 5.7),
    ]:
        loop(recipe[0], wind, *recipe[1:])
    pulse, heavy = knocks()
    touchdown(wind, swish, pulse)
    for recipe in [
        ("Swing", swish, 1.0, 120, 7500, .20), ("Miss", swish, 1.32, 800, 5900, .14),
        ("Hit", heavy, .80, 65, 5600, .27),
        ("Catch", pulse, 1.14, 130, 2700, .19), ("Release", swish, .83, 240, 6300, .20),
        ("Finish", pulse, .69, 95, 2350, .18),
        ("ComicKnock", np.r_[pulse, np.zeros(RATE // 10), pulse * .7], 1.75, 250, 5200, .19),
    ]:
        emit(recipe[0], edit(*recipe[1:-1]), recipe[-1])
