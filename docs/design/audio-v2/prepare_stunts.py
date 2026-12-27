"""Render the three one-shot stunt cues from the project's own CC0 mono field edits."""
from pathlib import Path
import struct
import wave

ROOT = Path(__file__).resolve().parents[3] / "Assets/Qiefei/Runtime/Audio/Resources/QiefeiFieldAudio"
RATE = 24000


def take(name, speed, duration, skip=0):
    # Source recordings already have their EQ and anti-click fades. Keep the first transient intact.
    if name == "HopContact":
        from prepare_recordings import hop_contact
        pcm = hop_contact()
        count = len(pcm)
    else:
        with wave.open(str(ROOT / (name + ".wav")), "rb") as source:
            assert (source.getnchannels(), source.getsampwidth(), source.getframerate()) == (1, 2, RATE)
            count = source.getnframes()
            pcm = struct.unpack("<%dh" % count, source.readframes(count))
    values = []
    for n in range(round(RATE * duration)):
        pos = skip * RATE + n * speed
        index = int(pos)
        if index + 1 >= count:
            break
        values.append((pcm[index] + (pos-index) * (pcm[index+1]-pcm[index])) / 32768)
    for n in range(len(values)):
        values[n] *= min(1, n / 48, (len(values)-1-n) / 300)
    return values


def mix(name, peak, *layers):
    # Clip-local peak control leaves headroom for the wind and a catch on this same physics tick.
    output = [0.] * max(round(delay * RATE) + len(clip) for delay, _, clip in layers)
    for delay, gain, clip in layers:
        for i, value in enumerate(clip, round(delay * RATE)):
            output[i] += value * gain
    scale = 32767 * peak / max(map(abs, output))
    with wave.open(str(ROOT / (name + ".wav")), "wb") as target:
        target.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        target.writeframes(struct.pack("<%dh" % len(output), *(round(x * scale) for x in output)))


if __name__ == "__main__":
    # Rising wood taps mark a full bank. The other cues distinguish a double air stroke from a snow push.
    mix("StuntReady", .66, (0, .78, take("Catch", 1.72, .069)), (.074, 1, take("Catch", 2.25, .053)))
    mix("WingFlap", .84, (0, 1, take("Release", 1.28, .177, .019)),
        (.126, .68, take("Swing", 1.37, .16, .013)))
    mix("BellyHop", .83, (0, 1, take("HopContact", 1.28, .142, .015)),
        (.029, .83, take("Release", 1.56, .216, .008)))
