using UnityEngine;

namespace Ermo
{
    // Keeps the seed of the current run so "Novo jogo" and "Carregar" have a
    // meaning without a full save system yet. The world is deterministic from
    // its seed; the player always arrives at the Sítios spawn.
    public static class GameSession
    {
        const string SeedKey = "ermo.save.seed";
        const string HasSaveKey = "ermo.save.exists";

        static string requestedSeed;

        public static bool HasSave => PlayerPrefs.GetInt(HasSaveKey, 0) == 1;
        public static string SavedSeed => PlayerPrefs.GetString(SeedKey, "");

        // Null means "use the WorldSettings seed" for a brand new run.
        public static string RequestedSeed => requestedSeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => requestedSeed = null;

        public static void StartNewGame()
        {
            requestedSeed = null;
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.SetInt(HasSaveKey, 0);
            PlayerPrefs.Save();
        }

        public static void LoadGame()
        {
            requestedSeed = HasSave ? SavedSeed : null;
        }

        // Called by the phase that actually builds the world, once the seed
        // has been resolved from the settings.
        public static void Remember(string seed)
        {
            requestedSeed = seed;
            PlayerPrefs.SetString(SeedKey, seed);
            PlayerPrefs.SetInt(HasSaveKey, 1);
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            requestedSeed = null;
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.SetInt(HasSaveKey, 0);
            PlayerPrefs.Save();
        }
    }
}
