using UnityEngine;

namespace Game.Unity
{
    /// <summary>Local campaign progress: highest unlocked level and best score per level.</summary>
    public static class SkyProgress
    {
        const string UnlockedKey = "hc.unlocked";
        const string BestPrefix = "hc.best.";

        public static int Unlocked => Mathf.Max(0, PlayerPrefs.GetInt(UnlockedKey, 0));

        public static bool IsUnlocked(int index) => index <= Unlocked;

        public static int Best(string levelId) => PlayerPrefs.GetInt(BestPrefix + levelId, 0);

        public static void Complete(int index, string levelId, int score)
        {
            if (index + 1 > Unlocked) PlayerPrefs.SetInt(UnlockedKey, index + 1);
            if (score > Best(levelId)) PlayerPrefs.SetInt(BestPrefix + levelId, score);
            PlayerPrefs.Save();
        }
    }
}
