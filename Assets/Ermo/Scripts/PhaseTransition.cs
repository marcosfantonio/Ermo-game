using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Moves the player from one phase to another: fade out, load the next
    // scene in place of the current one, optionally place the player, fade in.
    // Every phase builds its own player when its scene starts, so phases can
    // come in any order and each can use its own trigger to call Go().
    public static class PhaseTransition
    {
        const float FadeOutSeconds = 1.6f;
        const float FadeInSeconds = 1.2f;
        const float WaitForPlayerSeconds = 5f;

        public static bool Busy { get; private set; }
        public static int Completed { get; private set; }

        // One preload at a time: an AsyncOperation already loading the next
        // phase is reused if the player crosses another anomalous screen before
        // reaching the gate, so single-scene loads never stack.
        static AsyncOperation pendingLoad;
        static PhaseDestination pendingDestination;
        static Coroutine activeRoutine;

        // Raised after the next scene is loaded and the player placed.
        public static event Action<PhaseDestination> Arrived;

        public static bool CanStartDirect => !Busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Busy = false;
            Completed = 0;
            Arrived = null;
            pendingLoad = null;
            pendingDestination = null;
            activeRoutine = null;
        }

        public static bool Go(PhaseDestination destination, Color fadeColor)
        {
            if (Busy || destination == null || !destination.IsValid) return false;
            if (MultiplayerSession.InterceptPhaseTransition(destination, fadeColor)) return true;
            Busy = true;
            var fade = ScreenFade.Instance;
            activeRoutine = fade.StartCoroutine(Run(fade, destination, fadeColor));
            return true;
        }

        // Authoritative scene change used by the LAN session and the menu
        // start handshake. It bypasses the multiplayer intercept so it cannot
        // bounce a received phase message back to the host.
        public static bool GoDirect(PhaseDestination destination, Color fadeColor)
        {
            if (destination == null || !destination.IsValid) return false;
            var fade = ScreenFade.Instance;
            if (fade == null) return false;
            if (activeRoutine != null)
            {
                fade.StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            Busy = true;
            activeRoutine = fade.StartCoroutine(RunDirect(fade, destination, fadeColor));
            return true;
        }

        static IEnumerator RunDirect(ScreenFade fade, PhaseDestination destination, Color fadeColor)
        {
            // A preload may be frozen at 90%; let it finish before asking for
            // another single-scene load.
            if (pendingLoad != null)
            {
                var stale = pendingLoad;
                pendingLoad = null;
                pendingDestination = null;
                if (!stale.isDone)
                {
                    stale.allowSceneActivation = true;
                    while (!stale.isDone) yield return null;
                }
                yield return null;
            }
            yield return fade.To(1f, FadeOutSeconds, fadeColor);
            var load = SceneManager.LoadSceneAsync(destination.scenePath, LoadSceneMode.Single);
            if (load == null)
            {
                Debug.LogError($"Próxima fase não encontrada: {destination.scenePath}. Adicione a cena à Scene List do Build Profile.");
                yield return fade.To(0f, FadeInSeconds);
                Busy = false;
                activeRoutine = null;
                yield break;
            }
            while (!load.isDone) yield return null;
            yield return null;
            if (!destination.useSceneSpawn) yield return PlacePlayer(destination);
            Completed++;
            Arrived?.Invoke(destination);
            yield return fade.To(0f, FadeInSeconds);
            Busy = false;
            activeRoutine = null;
        }

        // Starts loading the destination asynchronously but holds it at 90% so
        // the current scene keeps running. The player can walk through a
        // transition corridor while the next phase is already in memory.
        public static AsyncOperation Preload(PhaseDestination destination)
        {
            if (Busy || destination == null || !destination.IsValid) return null;
            if (pendingLoad != null)
                return pendingDestination != null &&
                    pendingDestination.scenePath == destination.scenePath ? pendingLoad : null;
            pendingLoad = SceneManager.LoadSceneAsync(destination.scenePath, LoadSceneMode.Single);
            if (pendingLoad != null)
            {
                pendingLoad.allowSceneActivation = false;
                pendingDestination = destination;
            }
            return pendingLoad;
        }

        // Activates an operation returned by Preload. The coroutine lives on the
        // persistent ScreenFade object, so it survives the scene swap and can
        // fade the new phase in. There is no loading screen: only the short fade.
        public static bool ActivatePreloaded(AsyncOperation load, PhaseDestination destination, Color fadeColor)
        {
            if (Busy || load == null || destination == null || !destination.IsValid) return false;
            if (MultiplayerSession.InterceptPhaseTransition(destination, fadeColor)) return true;
            Busy = true;
            pendingLoad = null;
            pendingDestination = null;
            var fade = ScreenFade.Instance;
            activeRoutine = fade.StartCoroutine(ActivateRoutine(fade, load, destination, fadeColor));
            return true;
        }

        static IEnumerator ActivateRoutine(ScreenFade fade, AsyncOperation load,
            PhaseDestination destination, Color fadeColor)
        {
            yield return fade.To(1f, .45f, fadeColor);
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
            yield return null; // let the new scene's Start() build its player
            if (!destination.useSceneSpawn) yield return PlacePlayer(destination);
            Completed++;
            Arrived?.Invoke(destination);
            yield return fade.To(0f, 1.1f);
            Busy = false;
            activeRoutine = null;
        }

        static IEnumerator Run(ScreenFade fade, PhaseDestination destination, Color fadeColor)
        {
            yield return fade.To(1f, FadeOutSeconds, fadeColor);
            var load = SceneManager.LoadSceneAsync(destination.scenePath, LoadSceneMode.Single);
            if (load == null)
            {
                Debug.LogError($"Próxima fase não encontrada: {destination.scenePath}. Adicione a cena à Scene List do Build Profile.");
                yield return fade.To(0f, FadeInSeconds);
                Busy = false;
                yield break;
            }
            while (!load.isDone) yield return null;
            yield return null; // let the new scene's Start() build its player

            if (!destination.useSceneSpawn) yield return PlacePlayer(destination);

            Completed++;
            Arrived?.Invoke(destination);
            yield return fade.To(0f, FadeInSeconds);
            Busy = false;
            activeRoutine = null;
        }

        static IEnumerator PlacePlayer(PhaseDestination destination)
        {
            FirstPersonWalker walker = null;
            for (float waited = 0f; walker == null && waited < WaitForPlayerSeconds; waited += Time.unscaledDeltaTime)
            {
                walker = UnityEngine.Object.FindAnyObjectByType<FirstPersonWalker>();
                if (walker == null) yield return null;
            }
            if (walker == null)
            {
                Debug.LogWarning($"Nenhum jogador em {destination.scenePath}; o spawn configurado foi ignorado.");
                yield break;
            }
            walker.SetSlidePose(destination.spawnPosition, destination.spawnYaw, -3f, 1.65f);
            Physics.SyncTransforms();
        }
    }
}
