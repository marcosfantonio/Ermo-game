using UnityEngine;

namespace Ermo
{
    // A fluorescent tube that fails every so often. Deliberately sparse:
    // only a handful of lights in the terminal are allowed to stutter.
    [RequireComponent(typeof(Light))]
    public sealed class RodoviariaFlicker : MonoBehaviour
    {
        private Light lightSource;
        private float baseIntensity;
        private float next;
        private float until;

        private void Awake()
        {
            lightSource = GetComponent<Light>();
            baseIntensity = lightSource.intensity;
            next = Time.time + Random.Range(7f, 26f);
        }

        private void Update()
        {
            if (lightSource == null) return;
            if (Time.time > next)
            {
                until = Time.time + Random.Range(.05f, .38f);
                next = until + Random.Range(9f, 34f);
            }
            lightSource.intensity = Time.time < until ? baseIntensity * Random.Range(.04f, .32f) : baseIntensity;
        }
    }

    public sealed class RodoviariaPainting : MonoBehaviour
    {
        public RodoviariaWorld World { get; set; }
        public bool Inspected { get; private set; }

        public void Inspect()
        {
            if (Inspected || World == null || World.Completed) return;
            // The sealed canteen is the only way in; this is the last guard in
            // case the player reaches the painting through a future shortcut.
            if (World.CluesFound < World.ClueCount) return;
            Inspected = true;
            World.CollectPainting(this);
        }
    }

    // Bespoke interaction for the single painting. The rest of the terminal
    // has no prompts at all; the environment is the text.
    public sealed class RodoviariaInteraction : MonoBehaviour
    {
        private Camera view;
        private RodoviariaWorld world;
        private FirstPersonWalker walker;
        private RodoviariaPainting target;
        private RodoviariaClue clueTarget;
        private RodoviariaSealedDoor doorTarget;
        private string doorNotice;
        private float doorNoticeUntil;
        private GUIStyle prompt;

        public void Initialize(Camera cameraView, RodoviariaWorld busStation)
        {
            view = cameraView;
            world = busStation;
            walker = GetComponent<FirstPersonWalker>();
        }

        private void Update()
        {
            target = null;
            clueTarget = null;
            doorTarget = null;
            if (view == null || world == null || world.Completed || walker == null) return;
            if (walker.MenuOpen || walker.WakingUp || walker.TraversalActive ||
                Cursor.lockState != CursorLockMode.Locked) return;
            Ray ray = view.ViewportPointToRay(new Vector3(.5f, .5f));
            if (!Physics.Raycast(ray, out var hit, 5.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;
            target = hit.collider.GetComponentInParent<RodoviariaPainting>();
            if (target != null && target.Inspected) target = null;
            if (target == null)
            {
                clueTarget = hit.collider.GetComponentInParent<RodoviariaClue>();
                if (clueTarget != null && clueTarget.Found) clueTarget = null;
            }
            if (target == null && clueTarget == null)
            {
                doorTarget = hit.collider.GetComponentInParent<RodoviariaSealedDoor>();
                if (doorTarget != null && doorTarget.IsOpen) doorTarget = null;
            }
            if (!GameInput.InteractPressed()) return;
            if (target != null) target.Inspect();
            else if (clueTarget != null) clueTarget.Read();
            else if (doorTarget != null)
            {
                if (world.CluesFound >= world.ClueCount) doorTarget.Open();
                else
                {
                    int missing = world.ClueCount - world.CluesFound;
                    doorNotice = (missing == 1 ? "Falta 1 lacre. " : $"Faltam {missing} lacres. ") +
                        "Leia os bilhetes: cada um tem uma chave.";
                    doorNoticeUntil = Time.unscaledTime + 5f;
                }
            }
        }

        private void OnGUI()
        {
            if (world == null || world.Completed) return;
            bool showNotice = doorNotice != null && Time.unscaledTime < doorNoticeUntil;
            if (target == null && clueTarget == null && doorTarget == null && !showNotice) return;
            if (prompt == null)
                prompt = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height / 44f, 15, 24)),
                    normal = { textColor = new Color(.94f, .92f, .78f) }
                };
            const float promptWidth = 250, noticeWidth = 430, height = 40;
            if (target != null || clueTarget != null || doorTarget != null)
            {
                string text;
                string key = GameInput.InteractPrompt;
                if (target != null) text = $"{key}   examinar o quadro";
                else if (clueTarget != null) text = $"{key}   ler o bilhete";
                else if (world.CluesFound >= world.ClueCount) text = $"{key}   abrir a sala";
                else text = $"{key}   lacres  {world.CluesFound}/{world.ClueCount}";
                GUI.Box(new Rect((Screen.width - promptWidth) * .5f, Screen.height * .58f, promptWidth, height),
                    text, prompt);
            }
            if (showNotice)
                GUI.Box(new Rect((Screen.width - noticeWidth) * .5f, Screen.height * .58f + (height + 6),
                    noticeWidth, height), doorNotice, prompt);
        }
    }
}
