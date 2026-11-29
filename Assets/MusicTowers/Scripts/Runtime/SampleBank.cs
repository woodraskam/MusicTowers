using System.Collections.Generic;
using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// One AudioClip per instrument sample. A recording at Resources/Samples/&lt;Instrument&gt;/&lt;sample&gt; (wav, ogg or
    /// aiff, recorded at the sample's rootMidi in Design/Instruments.json) wins; otherwise the sample's placeholder
    /// voice is synthesised. See Tools/Audio/README.md for recording the FM-1 samples.
    /// </summary>
    public sealed class SampleBank
    {
        readonly Dictionary<string, AudioClip> _clips = new();
        readonly DesignData _data;

        public int Recorded { get; private set; }
        public int Placeholders { get; private set; }

        public SampleBank(DesignData data)
        {
            _data = data;
            foreach (var inst in data.Instruments.Values)
                foreach (var s in inst.samples)
                    Get(inst.Instrument, s.name);
            Debug.Log($"[MusicTowers] Samples: {Recorded} recorded, {Placeholders} placeholder voices");
        }

        public AudioClip Get(Instrument instrument, string sample)
        {
            var key = instrument + "/" + sample;
            if (_clips.TryGetValue(key, out var clip)) return clip;

            clip = Resources.Load<AudioClip>("Samples/" + key);
            if (clip != null)
            {
                Recorded++;
            }
            else
            {
                var def = _data.Instruments.TryGetValue(instrument, out var inst) ? inst.Sample(sample) : null;
                var voice = def != null && !string.IsNullOrEmpty(def.placeholder) ? def.placeholder : sample;
                clip = PlaceholderSynth.Render(voice, def?.rootMidi ?? 60, "placeholder_" + key.Replace('/', '_'));
                Placeholders++;
            }
            _clips[key] = clip;
            return clip;
        }
    }
}
