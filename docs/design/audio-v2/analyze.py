"""Measure captured Unity stereo WAVs. Outputs absolute amplitude and 50 ms envelope percentiles."""
import argparse
import csv
import hashlib
from pathlib import Path
import numpy as np
import soundfile as sf
from scipy.signal import welch


def db(value):
    return 20.0 * np.log10(np.maximum(value, 1e-12))


def analyze(path):
    x, hz = sf.read(path, always_2d=True)
    n = int(hz * .05)
    y = x[:len(x) // n * n].reshape(-1, n, x.shape[1])
    env = db(np.sqrt(np.mean(y ** 2, axis=(1, 2))))
    freq, bands = welch(x, hz, window='hann', nperseg=2048, noverlap=1024, axis=0)
    power = np.mean(bands, axis=1)
    def energy(low, high):
        return power[(freq >= low) & (freq < high)].sum()
    ref = energy(20, 8000)
    return [path.stem, hz, len(x), round(db(np.sqrt(np.mean(x ** 2))), 2), round(db(abs(x).max()), 2),
            *[round(100 * energy(lo, hi)/ref, 2) for lo, hi in [(20,300),(300,2000),(2000,8000)]],
            *[round(np.percentile(env,p),2) for p in [10,90]], int(np.sum(abs(x)>=.999969)),
            hashlib.sha256(path.read_bytes()).hexdigest()], env


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument('folder',type=Path)
    opt = parser.parse_args()
    header = ['clip','rate','samples_per_channel','rms_dBFS','peak_dBFS','20_300_pct','300_2000_pct',
              '2000_8000_pct','p10_envelope_dBFS','p90_envelope_dBFS','clipped_samples','sha256']
    with (opt.folder/'spectra.csv').open('w',newline='') as metrics, (opt.folder/'envelopes.csv').open('w',newline='') as envelope:
        m, e = csv.writer(metrics), csv.writer(envelope)
        m.writerow(header); e.writerow(['clip','start_seconds','rms_dBFS'])
        for name in ['steady','roll','rise','brake']:
            row,env=analyze(opt.folder/(name+'.wav'));m.writerow(row)
            e.writerows((name,round(i*.05,2),round(v,2)) for i,v in enumerate(env))
            print(*row[:-1],sep=' | ')
