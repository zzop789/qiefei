#if UNITY_EDITOR
using System;
using System.Threading;
using UnityEngine;

namespace Qiefei
{
    // Attached only to the listening room's active AudioListener. Copy the final mixed PCM
    // without allocating, logging, or calling scene APIs on Unity's audio thread.
    public sealed class WindMasterTap : MonoBehaviour
    {
        private float[] buffer;
        private int written;
        public int Frames => Volatile.Read(ref written) / 2;
        public void Arm(int stereoFrames) => Volatile.Write(ref buffer, new float[stereoFrames * 2]);
        public float[] ReadFrames(int firstFrame, int count)
        {
            if (Frames < firstFrame + count) throw new InvalidOperationException("Waiting for DSP samples.");
            var result = new float[count * 2];
            Array.Copy(buffer, firstFrame * 2, result, 0, result.Length);
            return result;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var target = Volatile.Read(ref buffer);
            if (target == null || channels != 2) return;
            int pos = Volatile.Read(ref written);
            int count = Math.Min(data.Length, target.Length - pos);
            if (count <= 0) return;
            Array.Copy(data, 0, target, pos, count);
            Volatile.Write(ref written, pos + count);
        }
    }
}
#endif
