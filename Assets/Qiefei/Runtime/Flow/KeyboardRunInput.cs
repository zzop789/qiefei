using UnityEngine.InputSystem;

namespace Qiefei
{
    // The scene samples one keyboard per render frame; the proof harness supplies its own virtual device.
    internal sealed class KeyboardRunInput
    {
        internal float Tilt { get; private set; }

        internal void Poll(Keyboard keys, RunFlow round)
        {
            if (keys == null) return;
            // Preserve the established order for simultaneous binding edges.
            if (keys.escapeKey.wasPressedThisFrame) round.TogglePause();
            if (keys.rKey.wasPressedThisFrame) round.Restart();
            if (keys.spaceKey.wasPressedThisFrame) round.Press();
            if (keys.spaceKey.wasReleasedThisFrame) round.Release();
            Tilt = (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1f : 0f)
                - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1f : 0f);
        }
    }
}
