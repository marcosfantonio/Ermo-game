using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Development shortcuts available in every phase: 1 = sítios, 2 = balneário,
    // 3 = atacarejo, 4 = escola, 5 = rodoviária, 6 = shopping, 7 = prólogo. The
    // balneário is additive to the sítios, so entering it from the atacarejo
    // first loads the sítios and then uses its water passage.
    public sealed class PhaseHotkeys : MonoBehaviour
    {
        private const string Sitios = "Assets/Ermo/Scenes/Sitios.unity";
        private const string Atacarejo = AtacarejoWorld.ScenePath;
        private const string Escola = SchoolWorld.ScenePath;
        private const string Rodoviaria = RodoviariaBootstrap.ScenePath;
        private const string Shopping = ShoppingWorld.ScenePath;
        private const string Prologo = PrologoBootstrap.ScenePath;
        // The development shortcuts stay locked until this word is typed once
        // per session, so ordinary play cannot trigger a phase jump.
        private const string UnlockCode = "ermogame";
        private const string CisternCode = "cisterna";
        private const string TobogaCode = "toboga";
        private const string CinemaCode = "cinema";
        // Only letters used by the typed shortcuts reach the buffer, so plain
        // WASD movement cannot fill it with unrelated characters.
        private static readonly Key[] CodeLetterKeys =
            { Key.A, Key.B, Key.C, Key.E, Key.G, Key.I, Key.M, Key.N, Key.O, Key.R, Key.S, Key.T };
        private static bool pendingBalnearioEntry;
        private static bool cheatsUnlocked;
        private FirstPersonWalker walker;
        private string typed = "";
        private float typedAt;

        public void Initialize(FirstPersonWalker player) => walker = player;

        private void Update()
        {
            if (walker == null || walker.MenuOpen || walker.InputLocked ||
                PhaseTransition.Busy || Keyboard.current == null) return;
            var keyboard = Keyboard.current;
            TickTypedCodes(keyboard);
            if (!cheatsUnlocked) return;
            if (Pressed(keyboard.digit1Key, keyboard.numpad1Key)) Load(Sitios);
            else if (Pressed(keyboard.digit2Key, keyboard.numpad2Key)) EnterBalneario();
            else if (Pressed(keyboard.digit3Key, keyboard.numpad3Key)) Load(Atacarejo);
            else if (Pressed(keyboard.digit4Key, keyboard.numpad4Key)) Load(Escola);
            else if (Pressed(keyboard.digit5Key, keyboard.numpad5Key)) Load(Rodoviaria);
            else if (Pressed(keyboard.digit6Key, keyboard.numpad6Key)) Load(Shopping);
            else if (Pressed(keyboard.digit7Key, keyboard.numpad7Key)) Load(Prologo);
        }

        // Typing "cisterna" teleports the player to the nearest authored
        // cistern; "toboga" reaches the special tobogã. Only those letters
        // matter, so WASD never interferes beyond its own A/S presses.
        private void TickTypedCodes(Keyboard keyboard)
        {
            if (walker.TraversalActive || walker.WakingUp) { typed = ""; return; }
            for (int i = 0; i < CodeLetterKeys.Length; i++)
            {
                var key = CodeLetterKeys[i];
                if (!keyboard[key].wasPressedThisFrame) continue;
                if (Time.unscaledTime - typedAt > 3f) typed = "";
                typedAt = Time.unscaledTime;
                typed += (char)('a' + ((int)key - (int)Key.A));
                if (typed.Length > 24) typed = typed.Substring(typed.Length - 24);
                if (typed.EndsWith(UnlockCode))
                {
                    typed = "";
                    if (cheatsUnlocked) return;
                    cheatsUnlocked = true;
                    Debug.Log("ERMO: atalhos de desenvolvimento liberados.");
                    return;
                }
                if (!cheatsUnlocked) return;
                if (typed.EndsWith(CisternCode)) { typed = ""; TeleportToCistern(); return; }
                if (typed.EndsWith(TobogaCode)) { typed = ""; TeleportToToboga(); return; }
                if (typed.EndsWith(CinemaCode)) { typed = ""; TeleportToCinema(); return; }
            }
        }

        private static PropRecord FindCisternAtRadius(ProceduralWorld world, Vector2Int chunk, Vector3 from,
            bool specialOnly, int radius)
        {
            PropRecord best = null; float bestDistance = float.MaxValue;
            for (int x = chunk.x-radius; x <= chunk.x+radius; x++)
                for (int z = chunk.y-radius; z <= chunk.y+radius; z++)
                {
                    // Only the perimeter of this ring: earlier radii were
                    // already searched and rejected.
                    if (radius > 0 && Mathf.Abs(x-chunk.x) != radius && Mathf.Abs(z-chunk.y) != radius) continue;
                    var coordinate = new Vector2Int(x,z);
                    var record = world.Store.Load(coordinate) ?? world.Sampler.Generate(coordinate);
                    foreach (var prop in record.props)
                    {
                        if (prop.kind != PropKind.WaterTower) continue;
                        if (specialOnly && !WorldGeometry.IsSpecialCistern(prop.id,prop.position,world.Settings)) continue;
                        float distance = (new Vector2(prop.position.x-from.x,prop.position.z-from.z)).sqrMagnitude;
                        if (distance >= bestDistance) continue;
                        bestDistance = distance; best = prop;
                    }
                }
            return best;
        }

        private void TeleportToCistern()
        {
            var world = walker.GetComponentInParent<ProceduralWorld>();
            if (world == null || world.Settings == null)
            {
                Debug.LogWarning("Atalho 'cisterna': nenhuma cisterna nesta cena.");
                return;
            }

            // Look at real chunk data, not only the loaded ring: the nearest
            // special cistern is often outside the streamed chunks around the
            // player. Search outward ring by ring and stop at the first ring
            // that contains the passage.
            Vector3 from = walker.transform.position;
            Vector2Int chunk = world.Coordinate(from);
            int specialRadius = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(world.Settings.specialCisternDistance,900f)/world.Settings.chunkSize),4,14);
            PropRecord best = null;
            for (int radius = 0; radius <= specialRadius && best == null; radius++)
                best = FindCisternAtRadius(world,chunk,from,true,radius);
            if (best == null)
            {
                int fallbackRadius = Mathf.Clamp(Mathf.CeilToInt(world.Settings.locationSpacing/world.Settings.chunkSize)+1,2,4);
                for (int radius = 0; radius <= fallbackRadius && best == null; radius++)
                    best = FindCisternAtRadius(world,chunk,from,false,radius);
                if (best != null)
                    Debug.LogWarning("Atalho 'cisterna': nenhuma especial no raio de busca; indo para uma cisterna normal.");
            }
            if (best == null)
            {
                Debug.LogWarning("Atalho 'cisterna': não encontrei uma cisterna próxima.");
                return;
            }

            // If this cistern is already built, use its authored hatch to pick
            // the side; otherwise the hatch sits on the model's local +Z.
            Vector3 root = best.position;
            CisternAccess built = null;
            foreach (var access in CisternAccess.Live)
            {
                Vector2 delta = new Vector2(access.transform.position.x - root.x, access.transform.position.z - root.z);
                if (delta.sqrMagnitude < 2.25f) { built = access; break; }
            }
            Vector3 outward = built != null
                ? new Vector3(built.OpeningCenter.x - root.x, 0f, built.OpeningCenter.z - root.z)
                : Quaternion.Euler(0f, best.rotation, 0f) * Vector3.forward;
            if (outward.sqrMagnitude < .01f) outward = Vector3.forward;
            outward.Normalize();
            Vector3 spot = root + outward * 3.2f;
            spot.y = world.Sampler.MeshHeight(spot.x, spot.z) + .06f;
            float yaw = Quaternion.LookRotation(new Vector3(root.x - spot.x, 0f, root.z - spot.z)).eulerAngles.y;
            walker.Teleport(spot, yaw);
            bool special = WorldGeometry.IsSpecialCistern(best.id,best.position,world.Settings);
            float distance = Vector2.Distance(new Vector2(from.x,from.z),new Vector2(best.position.x,best.position.z));
            Debug.Log($"Atalho 'cisterna': {distance:0} m até {best.id} ({(special ? "especial" : "normal")}).");
        }

        // Finds the closest generated sector whose tobogã is the special one,
        // builds it, and stands the player at the top of its stairs.
        private void TeleportToToboga()
        {
            var world = WaterWorld.Instance;
            if (world == null || !world.Visible)
            {
                Debug.LogWarning("Atalho 'toboga': entre no balneário para usar o tobogã especial.");
                return;
            }
            Vector2Int center = world.CurrentSector;
            const int maxRadius = 8;
            for (int radius = 0; radius <= maxRadius; radius++)
            {
                for (int x = -radius; x <= radius; x++)
                for (int z = -radius; z <= radius; z++)
                {
                    if (radius > 0 && Mathf.Abs(x) != radius && Mathf.Abs(z) != radius) continue;
                    var cell = center+new Vector2Int(x,z);
                    var layout = new BalnearioLayout(world.Seed,cell);
                    if (!layout.slideSpecial) continue;
                    world.EnsureSector(cell);
                    var root = world.GetSectorRoot(cell);
                    var sequence = root != null ? root.GetComponent<TobogaSequence>() : null;
                    if (sequence == null) continue;
                    Vector3 feet = root.TransformPoint(sequence.Approach);
                    float yaw = root.eulerAngles.y+sequence.ApproachForward;
                    walker.Teleport(feet,yaw);
                    Debug.Log($"Atalho 'toboga': setor {cell}, variante {layout.slideVariant}.");
                    return;
                }
            }
            Debug.LogWarning("Atalho 'toboga': nenhum tobogã especial por perto.");
        }

        private void TeleportToCinema()
        {
            var world = ShoppingWorld.Instance;
            if (world == null)
            {
                Debug.LogWarning("Atalho 'cinema': entre no shopping para usar a sala de cinema.");
                return;
            }
            world.DebugEnterAnomalousCinema();
        }

        private void EnterBalneario()
        {
            var passage = walker.GetComponentInParent<WaterPassage>();
            if (passage != null)
            {
                passage.JumpToWaterWorld();
                return;
            }

            // Atacarejo has no water passage. Return to its host phase first;
            // ErmoBootstrap completes this request once the player is created.
            pendingBalnearioEntry = true;
            Load(Sitios);
        }

        private static void Load(string path)
        {
            if (PhaseTransition.Busy || SceneManager.GetActiveScene().path == path) return;
            PhaseTransition.Go(new PhaseDestination { scenePath = path, useSceneSpawn = true }, Color.black);
        }

        private static bool Pressed(KeyControl topRow, KeyControl keypad) =>
            topRow.wasPressedThisFrame || keypad.wasPressedThisFrame;

        public static void CompletePendingBalnearioEntry(WaterPassage passage)
        {
            if (!pendingBalnearioEntry || passage == null) return;
            pendingBalnearioEntry = false;
            passage.JumpToWaterWorld();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pendingBalnearioEntry = false;
            cheatsUnlocked = false;
        }
    }
}
