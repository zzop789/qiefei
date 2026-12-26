using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Qiefei
{
    // Imported field recordings are shared across scene instances. WindSound owns only playback sources.
    internal sealed class WindClipLibrary
    {
        // EventKind values index imported action clips. All one-shots are warmed at scene load.
        internal static int CueCount => CueNames.Length;
        private const string Root = "QiefeiFieldAudio/";
        private static readonly string[] LoopNames = { "Air", "Steady", "Roll", "Rise", "Brake", "Ground", "Skim" };
        // Actions and Comic are one-shots, not loops. Preserve their original serialized solo indices.
        internal static int LoopCount => LoopNames.Length;
        internal static int Slot(WindLayer layer)
        {
            if (layer == WindLayer.Skim) return 6;
            if ((uint)layer >= 6) throw new ArgumentOutOfRangeException(nameof(layer));
            return (int)layer;
        }

        internal static WindLayer Layer(int slot)
        {
            if ((uint)slot >= LoopCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return slot == 6 ? WindLayer.Skim : (WindLayer)slot;
        }
        private static readonly string[] CueNames = { "Swing", "Hit", "Miss", "Land", "Catch", "Release", "Finish",
            "StuntReady", "WingFlap", "BellyHop", "SnowBurst" };
        private readonly AudioClip[] loops = new AudioClip[LoopNames.Length];
        private readonly AudioClip[] cues = new AudioClip[CueCount];
        private readonly AudioMixer mixer = Require<AudioMixer>("FlightMix");

        internal AudioClip GetLoop(WindLayer layer)
        {
            int i = Slot(layer);
            return loops[i] ??= Require<AudioClip>(LoopNames[i]);
        }
        internal AudioClip GetAction(EventKind kind) => cues[(int)kind] ??= Require<AudioClip>(CueNames[(int)kind]);
        internal AudioClip GetComic() => Require<AudioClip>("ComicKnock");

        internal AudioMixerGroup Bus(string name)
        {
            var groups = mixer.FindMatchingGroups("Master/" + name);
            if (groups.Length != 1) throw new InvalidOperationException("Missing or ambiguous FlightMix bus: " + name);
            return groups[0];
        }

        private static T Require<T>(string name) where T : UnityEngine.Object =>
            Resources.Load<T>(Root + name) ?? throw new InvalidOperationException("Missing recorded audio asset: " + Root + name);
    }
}
