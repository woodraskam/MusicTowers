using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// Caps the game at 30 fps to save power and heat (Mark's call: a tower defence doesn't need more). VSync is off so
    /// the cap is exact. The music doesn't care about the frame rate: the conductor schedules every note on
    /// AudioSettings.dspTime, 120 ms ahead (more than three frames at 30 fps), and towers fire when dspTime reaches
    /// the note, so a slower frame only means a hit's beam can show up to one frame (33 ms) after its sound.
    /// </summary>
    public static class FrameRate
    {
        public const int Target = 30;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Target;
        }
    }
}
