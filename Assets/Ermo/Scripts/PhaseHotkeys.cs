using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Typed development shortcuts available in every phase.
    public sealed class PhaseHotkeys : MonoBehaviour
    {
        private const string CisternCode = "cisterna";
        private const string TobogaCode = "toboga";
        private const string TrezeCode = "treze";
        private const string SkipCode = "pular";
        private const string MarlonCode = "marlon";
        private const string SinoCode = "sino";
        private const string NoclipCode = "noclip";
        private const string MotocicletaCode = "motocicleta";
        private const string TeleporteCode = "teleporte";
        // Only letters used by the typed shortcuts reach the buffer, so plain
        // WASD movement cannot fill it with unrelated characters.
        private static readonly Key[] CodeLetterKeys =
            { Key.A, Key.B, Key.C, Key.E, Key.F, Key.G, Key.I, Key.L, Key.M, Key.N, Key.O, Key.P, Key.R, Key.S, Key.T, Key.U, Key.Z };
        private FirstPersonWalker walker;
        private string typed = "";
        private float typedAt;

        public void Initialize(FirstPersonWalker player) => walker = player;

        private void Update()
        {
            if (walker == null || walker.MenuOpen || walker.InputLocked ||
                PhaseTransition.Busy || Keyboard.current == null) return;
            TickTypedCodes(Keyboard.current);
        }

        // Typing "cisterna" teleports the player to the nearest authored
        // cistern; "toboga" reaches the special tobogã; "treze" reaches the
        // level exit of the Atacarejo. Only those letters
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
                if (typed.EndsWith(CisternCode)) { typed = ""; TeleportToCistern(); return; }
                if (typed.EndsWith(TobogaCode)) { typed = ""; TeleportToToboga(); return; }
                if (typed.EndsWith(TrezeCode)) { typed = ""; TeleportToTreze(); return; }
                if (typed.EndsWith(MarlonCode)) { typed = ""; SpawnMarlonRoom(); return; }
                if (typed.EndsWith(SinoCode)) { typed = ""; SpawnFinalRoom(); return; }
                if (typed.EndsWith(SkipCode)) { typed = ""; SkipFinalWalk(); return; }
                if (typed.EndsWith(NoclipCode)) { typed = ""; ToggleNoclip(); return; }
                if (typed.EndsWith(MotocicletaCode)) { typed = ""; SpawnMotorbike(); return; }
                if (typed.EndsWith(TeleporteCode)) { typed = ""; TeleportNearOtherPlayer(); return; }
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
            int specialRadius = Mathf.Clamp(Mathf.CeilToInt(
                Mathf.Max(world.Settings.specialCisternDistance, PassageChance.FullDistance) / world.Settings.chunkSize), 4, 26);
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
            int maxRadius = Mathf.Clamp(Mathf.CeilToInt(PassageChance.FullDistance / BalnearioLayout.SectorSize), 4, 16);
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

        private void TeleportToTreze()
        {
            var world = AtacarejoWorld.Instance;
            if (world == null || !world.Started)
            {
                Debug.LogWarning("Atalho 'treze': o Atacarejo não está ativo.");
                return;
            }
            Vector3 layout = world.LayoutPosition(walker.transform.position);
            int searchRadius = Mathf.CeilToInt(PassageChance.FullDistance / AtacarejoLayout.LandmarkPeriodMeters) + 2;
            if (!AtacarejoLayout.TryNearestColdRoom(world.Seed, new Vector2(layout.x, layout.z),
                searchRadius, out int slotX, out int slotY, out Vector2 door))
            {
                Debug.LogWarning("Atalho 'treze': nenhuma câmara 13 ativa por perto.");
                return;
            }
            Vector3 point = new Vector3(
                AtacarejoLayout.NextDoor.x - 1.1f + slotX * AtacarejoLayout.LandmarkPeriodMeters,
                .1f,
                AtacarejoLayout.NextDoor.z + AtacarejoLayout.ColdFirstShift.z + slotY * AtacarejoLayout.LandmarkPeriodMeters);
            world.RevealFrigorifico(point);
            walker.Teleport(world.LayoutToWorld(point), 90f);
            Debug.Log($"Atalho 'treze': câmara 13 em ({door.x:0},{door.y:0}).");
        }

        private void SkipFinalWalk()
        {
            var sequence = walker != null ? walker.GetComponent<FinalSequence>() : null;
            if (sequence == null || !sequence.SkipWalk())
            {
                Debug.LogWarning("Atalho 'pular': só funciona durante a caminhada do Despertar.");
                return;
            }
            Debug.Log("Atalho 'pular': caminhada pulada.");
        }

        private void TeleportNearOtherPlayer()
        {
            if (!MultiplayerSession.InGame || !MultiplayerSession.TryGetRemoteWorldPosition(out Vector3 remote))
            {
                Debug.LogWarning("Atalho 'teleporte': nenhum outro jogador conectado nesta cena.");
                return;
            }
            float remoteYaw = MultiplayerSession.RemoteYaw;
            Quaternion rotation = Quaternion.Euler(0f, remoteYaw, 0f);
            Vector3 right = rotation * Vector3.right;
            Vector3 spot = remote + right * 1.15f + rotation * Vector3.forward * .15f;
            // Keep the arrival on the ground when there is a floor below.
            if (Physics.Raycast(remote + Vector3.up * 1.8f, Vector3.down, out RaycastHit hit, 6f,
                    ~0, QueryTriggerInteraction.Ignore) && hit.collider != null &&
                !hit.collider.transform.IsChildOf(walker.transform))
                spot.y = hit.point.y + .06f;
            walker.Teleport(spot, remoteYaw);
            Debug.Log("Atalho 'teleporte': você foi para perto do outro jogador.");
        }

        private void SpawnMarlonRoom()
        {
            var world = SchoolWorld.Instance;
            if (world == null || !world.Started)
            {
                Debug.LogWarning("Atalho 'marlon': o Laboratório de jogos só existe na Escola.");
                return;
            }
            if (!world.SpawnMarlonRoom())
                Debug.LogWarning("Atalho 'marlon': não foi possível abrir o Laboratório de jogos agora.");
        }

        private void SpawnFinalRoom()
        {
            var world = SchoolWorld.Instance;
            if (world == null || !world.Started)
            {
                Debug.LogWarning("Atalho 'sino': a sala final só existe na Escola.");
                return;
            }
            if (!world.SpawnFinalSpecialRoom())
                Debug.LogWarning("Atalho 'sino': não foi possível abrir a sala final agora.");
        }

        private void ToggleNoclip()
        {
            if (walker.Driving)
            {
                Debug.LogWarning("Atalho 'noclip': desmonte da moto antes de ativar o noclip.");
                return;
            }
            walker.ToggleNoclip();
            Debug.Log("Atalho 'noclip': " + (walker.Noclip ? "ativo (voo sem colisão)." : "desativado."));
        }

        private static bool AllowsMotorbike()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return false;
            string path = scene.path;
            if (path == PhaseDestination.SitioScene || path == WaterWorld.ScenePath ||
                path == AtacarejoWorld.ScenePath) return true;
            return scene.name == "Sitios" || scene.name == "Balneario" || scene.name == "Atacarejo";
        }

        private void SpawnMotorbike()
        {
            if (walker == null) return;
            if (walker.Driving)
            {
                Debug.LogWarning("Atalho 'motocicleta': você já está pilotando a moto.");
                return;
            }
            if (!AllowsMotorbike())
            {
                Debug.LogWarning("Atalho 'motocicleta': a moto só aparece em Sítios, Balneário e Atacarejo.");
                return;
            }
            if (PhaseTransition.Busy)
            {
                Debug.LogWarning("Atalho 'motocicleta': aguarde a transição de fase terminar.");
                return;
            }
            if (walker.Noclip)
            {
                Debug.LogWarning("Atalho 'motocicleta': desative o noclip antes de chamar a moto.");
                return;
            }
            if (walker.Motorbike == null || !walker.Motorbike.SpawnNearPlayer())
            {
                Debug.LogWarning("Atalho 'motocicleta': não encontrei um lugar livre perto do jogador.");
                return;
            }
            Debug.Log("Atalho 'motocicleta': moto posicionada perto de você. Pressione " +
                GameInput.InteractPrompt + " para montar.");
        }

    }
}
