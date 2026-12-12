using UnityEngine;
using UnityEngine.InputSystem;

namespace Ermo
{
    // Interação da escola: E abre e fecha as portas. Substitui o
    // HouseInteraction, que nas outras fases também mexe em janelas.
    //
    // O raio central sozinho falhava quando a folha fina (5 cm) passava
    // entre dois pixels ou quando o jogador olhava para a maçaneta em vez
    // do meio da porta. A resolução tenta, nesta ordem: raio central,
    // esfera de 22 cm e, por fim, a porta mais próxima dentro de um cone
    // de 35° com linha de visão livre.
    public sealed class SchoolInteraction : MonoBehaviour
    {
        const float Reach = 3.5f;
        const float ProbeAhead = .55f;
        const float ProbeRadius = .22f;
        const float ConeDot = .82f; // cos 35°
        Camera view;
        SchoolDoor target;
        GUIStyle prompt;

        public SchoolDoor Target => target;
        public void Initialize(Camera cameraView) => view = cameraView;

        void Update()
        {
            RefreshTarget();
            if (target != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                target.Toggle(transform.position, target.LeafCenter);
        }

        // Usado também pelos testes de Play Mode, que não simulam teclado.
        public bool TryInteract()
        {
            RefreshTarget();
            if (target == null) return false;
            target.Toggle(transform.position, target.LeafCenter);
            return true;
        }

        public void RefreshTarget() => target = FindTarget();

        public SchoolDoor FindTarget()
        {
            if (view == null) return null;
            var walker = GetComponent<FirstPersonWalker>();
            if (walker != null && walker.TraversalActive) return null;
            // Durante o deslocamento do sino e o rebuild, a escola está
            // "fora do ar": nada de abrir portas no meio da troca.
            var world = SchoolWorld.Instance;
            if (world != null && world.Busy) return null;

            Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f));
            if (Physics.Raycast(ray, out var hit, Reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var door = hit.collider.GetComponentInParent<SchoolDoor>();
                if (door != null) return door;
            }

            // A esfera começa à frente da cápsula do jogador para não acertar
            // o próprio CharacterController.
            Vector3 origin = ray.origin + ray.direction * ProbeAhead;
            if (Physics.SphereCast(origin, ProbeRadius, ray.direction, out hit, Reach - ProbeAhead,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var door = hit.collider.GetComponentInParent<SchoolDoor>();
                if (door != null) return door;
            }

            return FindInCone(ray.origin, ray.direction);
        }

        static SchoolDoor FindInCone(Vector3 eye, Vector3 forward)
        {
            SchoolDoor best = null;
            float bestScore = float.MaxValue;
            Vector3 start = eye + forward * ProbeAhead;
            foreach (var door in SchoolDoor.All)
            {
                if (door == null) continue;
                Vector3 center = door.LeafCenter;
                Vector3 delta = center - eye;
                float distance = delta.magnitude;
                if (distance < .1f || distance > Reach + .4f) continue;
                float dot = Vector3.Dot(forward, delta / distance);
                if (dot < ConeDot) continue;

                Vector3 toLeaf = center - start;
                if (Physics.Raycast(start, toLeaf.normalized, out var hit, toLeaf.magnitude + .1f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<SchoolDoor>() != door)
                    continue;

                // Prefere a porta mais centralizada; o empate fica na mais perto.
                float score = distance * (2f - dot);
                if (score < bestScore) { bestScore = score; best = door; }
            }
            return best;
        }

        void OnGUI()
        {
            if (target == null) return;
            if (prompt == null)
            {
                prompt = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 42f, 16, 26)),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(.96f, .98f, .9f) }
                };
            }
            GUI.Box(new Rect((Screen.width - 280f) * .5f, Screen.height * .57f, 280f, 42f),
                target.IsOpen ? "Aperte E para fechar" : "Aperte E para abrir", prompt);
        }
    }
}
