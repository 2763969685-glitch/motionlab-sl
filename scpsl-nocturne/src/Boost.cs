using CustomPlayerEffects;
using LabApi.Features.Wrappers;
using UnityEngine;

namespace Nocturne
{
    // Retain a pre-existing weaker effect and its original expiry. If a different
    // owner changes the state mid-use, never overwrite it on release.
    internal sealed class Boost
    {
        NightVision effect;
        byte oldStrength, written;
        float duration, expires;
        bool mine;
        public bool Begin(Player p, byte value)
        {
            if (!p.TryGetEffect<NightVision>(out effect)) return false;
            if (effect.Intensity >= value) return true;
            oldStrength = effect.Intensity;
            duration = effect.Duration;
            expires = Time.time + effect.TimeLeft;
            written = value;
            effect.ServerSetState(value, 0, false);
            mine = effect.Intensity == value && effect.Duration == 0;
            return mine;
        }
        public bool Valid => effect != null && effect.IsEnabled &&
            (!mine || (effect.Intensity == written && effect.Duration == 0));
        public void Release()
        {
            if (!mine || !Valid) return;
            mine = false;
            float left = expires - Time.time;
            if (oldStrength == 0 || (duration > 0 && left <= 0)) effect.ServerDisable();
            else {
                effect.ServerSetState(oldStrength, duration, false);
                if (duration > 0) effect.TimeLeft = left;
            }
        }
    }
}
