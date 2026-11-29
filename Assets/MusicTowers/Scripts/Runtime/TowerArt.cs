using UnityEngine;

namespace MusicTowers
{
    /// <summary>
    /// Which Meshy tower model each upgrade tier shows. The art has four stages per tower (base, t1, t2, t3: each adds parts
    /// to the last, t3 is the maxed tower) and a segment has three tiers, so tier 1 shows the base model, tier 2 the t1
    /// model and tier 3 jumps to the maxed t3 model. The t2 prefab is built too, so the mapping can change here alone.
    /// Prefabs live in Resources/Towers/&lt;tower&gt;_&lt;stage&gt; and are built by Music Towers &gt; Rebuild Tower Prefabs.
    /// </summary>
    public static class TowerArt
    {
        public const string ResourcesFolder = "Towers";
        public static readonly string[] Stages = { "base", "t1", "t2", "t3" };

        /// <summary>Model stage index (into <see cref="Stages"/>) for a tier 1-3.</summary>
        public static int StageForTier(int tier) => tier switch
        {
            <= 1 => 0,
            2 => 1,
            _ => 3,
        };

        public static string PrefabName(string tower, int stage) => $"{tower}_{Stages[stage]}";

        public static GameObject Load(Instrument instrument, int tier) =>
            Resources.Load<GameObject>($"{ResourcesFolder}/{PrefabName(instrument.ToString().ToLowerInvariant(), StageForTier(tier))}");
    }
}
