using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Keeps the seed and last phase of the current run so "Novo jogo" starts
    // a fresh world and "Carregar" resumes the last saved phase with the same
    // seed. The world is deterministic from its seed; a new run begins at the
    // prologue with a new random seed.
    public static class GameSession
    {
        const string SeedKey = "ermo.save.seed";
        const string PhaseKey = "ermo.save.phase";
        const string HasSaveKey = "ermo.save.exists";

        static string requestedSeed;
        static string requestedPhase;
        static string lastGeneratedSeed;
        static bool finishedRun;

        public static bool ShowThanks => finishedRun;

        public static bool HasSave => PlayerPrefs.GetInt(HasSaveKey, 0) == 1;
        public static string SavedSeed => PlayerPrefs.GetString(SeedKey, "");
        public static string SavedPhase => PlayerPrefs.GetString(PhaseKey, "");

        // Null means "use the fallback WorldSettings seed" for a brand new run.
        public static string RequestedSeed => requestedSeed;
        public static string RequestedPhase => requestedPhase;

        // Raised by the prologue right before it loads the Sítios, so the rural
        // phase can start with the lying-in-the-grass wake and the earbuds still
        // on. It only lives for that one arrival.
        public static bool ArrivingFromPrologue { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            requestedSeed = null;
            requestedPhase = null;
            lastGeneratedSeed = null;
            ArrivingFromPrologue = false;
            finishedRun = false;
        }

        public static void MarkFinished() => finishedRun = true;

        static string NewSeed()
        {
            string seed;
            do
            {
                seed = "ermo-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            }
            while (seed == lastGeneratedSeed);
            lastGeneratedSeed = seed;
            return seed;
        }

        // Host creates the shared seed and both players start from the same
        // prologue phase. Saves are not reused by a LAN session.
        public static string PrepareMultiplayerRun()
        {
            requestedSeed = NewSeed();
            requestedPhase = PhaseDestination.PrologoScene;
            ArrivingFromPrologue = false;
            finishedRun = false;
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.DeleteKey(PhaseKey);
            PlayerPrefs.SetInt(HasSaveKey, 0);
            PlayerPrefs.Save();
            return requestedSeed;
        }

        public static void JoinMultiplayerRun(string seed, string scenePath)
        {
            requestedSeed = string.IsNullOrWhiteSpace(seed) ? NewSeed() : seed.Trim();
            requestedPhase = string.IsNullOrWhiteSpace(scenePath)
                ? PhaseDestination.PrologoScene : scenePath;
            ArrivingFromPrologue = false;
            finishedRun = false;
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.DeleteKey(PhaseKey);
            PlayerPrefs.SetInt(HasSaveKey, 0);
            PlayerPrefs.Save();
        }

        public static string StartNewGame()
        {
            requestedSeed = NewSeed();
            requestedPhase = PhaseDestination.PrologoScene;
            ArrivingFromPrologue = false;
            finishedRun = false;
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.DeleteKey(PhaseKey);
            PlayerPrefs.SetInt(HasSaveKey, 0);
            PlayerPrefs.Save();
            return requestedPhase;
        }

        public static string LoadGame()
        {
            if (HasSave)
            {
                requestedSeed = string.IsNullOrWhiteSpace(SavedSeed) ? null : SavedSeed;
                requestedPhase = string.IsNullOrWhiteSpace(SavedPhase) ? null : SavedPhase;
            }
            else
            {
                requestedSeed = null;
                requestedPhase = null;
            }
            ArrivingFromPrologue = false;
            finishedRun = false;
            return string.IsNullOrWhiteSpace(requestedPhase)
                ? PhaseDestination.SitioScene : requestedPhase;
        }

        // Returns the run's seed when there is one; otherwise falls back to the
        // settings seed so direct scene execution still works in the editor.
        public static string ResolveSeed(string fallback)
        {
            if (!string.IsNullOrWhiteSpace(requestedSeed)) return requestedSeed;
            return fallback ?? "";
        }

        public static bool IsRequestedPhase(string scenePath) =>
            !string.IsNullOrEmpty(requestedPhase) && requestedPhase == scenePath;

        // Called by the phase that actually builds the world, once the seed
        // has been resolved from the settings. Persists both values so
        // "Carregar" opens the last phase with the same seed.
        public static void Remember(string seed, string scenePath = null)
        {
            if (string.IsNullOrWhiteSpace(seed)) return;
            seed = seed.Trim();
            string phase = string.IsNullOrWhiteSpace(scenePath)
                ? SceneManager.GetActiveScene().path : scenePath;
            if (string.IsNullOrWhiteSpace(phase)) return;
            requestedSeed = seed;
            requestedPhase = phase;
            PlayerPrefs.SetString(SeedKey, seed);
            PlayerPrefs.SetString(PhaseKey, phase);
            PlayerPrefs.SetInt(HasSaveKey, 1);
            PlayerPrefs.Save();
        }

        // Records a phase hand-off while keeping the run's current seed. A
        // direct scene run has no requested seed yet: its bootstrap will call
        // Remember with the settings fallback, so do not adopt an old save
        // seed here.
        public static void RememberPhase(string scenePath)
        {
            if (string.IsNullOrWhiteSpace(scenePath)) return;
            if (string.IsNullOrWhiteSpace(requestedSeed)) return;
            Remember(requestedSeed, scenePath);
        }

        public static void Clear()
        {
            requestedSeed = null;
            requestedPhase = null;
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.DeleteKey(PhaseKey);
            PlayerPrefs.SetInt(HasSaveKey, 0);
            PlayerPrefs.Save();
        }
    }
}
