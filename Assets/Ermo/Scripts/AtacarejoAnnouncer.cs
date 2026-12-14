using UnityEngine;

namespace Ermo
{
    // The supermarket PA. A chime, an unintelligible voice and a subtitle.
    // Lines fire once at places along the routes, when the player is lost,
    // after the SAÍDA door sends them back, and now and then for no reason.
    // Also draws the short controls hint on arrival.
    public sealed class AtacarejoAnnouncer : MonoBehaviour
    {
        enum Cue { Arrival, Junction, ColdNear, ColdInside, Locker, Exit, Count }

        // One line per Cue, same order. They start as ordinary store
        // announcements. Nothing here knows the player is listening.
        static readonly string[] cueLines =
        {
            "Bem-vindo ao Atacarejo. As ofertas do dia estão nos corredores iluminados.",
            "Clientes com compras no setor treze, dirijam-se ao balcão de atendimento.",
            "Setor treze: reposição de frios em andamento.",
            "Câmara treze. Produtos refrigerados em oferta.",
            "Funcionários, utilizem a entrada de serviço ao lado do açougue.",
            "Atenção, clientes: a saída de clientes está temporariamente indisponível."
        };

        // After each trip through the SAÍDA door. The last one repeats.
        static readonly string[] loopLines =
        {
            "Bem-vindo ao Atacarejo. A saída de clientes está temporariamente indisponível.",
            "Informamos que o horário de funcionamento foi estendido. Agradecemos a preferência.",
            "Bem-vindo ao Atacarejo. Bem-vindo ao Atacarejo. Setor treze, reposição."
        };

        // The PA degrades in stages. Stage 0 is a normal store. Stage 1
        // repeats, mixes sectors and announces products that do not exist.
        // Stage 2 loses the end of the sentence.
        static readonly string[][] ambientStages =
        {
            new[]
            {
                "Atenção, clientes: ofertas de hortifrúti no setor quatro.",
                "Caixa dois, chamar o próximo cliente.",
                "Reposição de bebidas no corredor central.",
                "Lembramos que o estacionamento fecha em trinta minutos.",
                "Bom dia, equipe. Iniciando o expediente.",
                "Atenção, clientes: o cartão da loja acumula pontos em todo o mercado."
            },
            new[]
            {
                "Caixa dois, chamar o próximo cliente. Caixa dois, chamar o próximo cliente.",
                "Reposição de leite no setor de ferramentas.",
                "O produto anunciado está no corredor três. O corredor três não está aberto.",
                "Atenção, clientes: o setor treze foi transferido para o setor treze.",
                "Promoção válida para os produtos do setor treze. Os produtos do setor treze estão em falta.",
                "Equipe de reposição, comparecer ao setor treze. Equipe de reposição.",
                "O horário de funcionamento foi estendido. O horário de funcionamento foi estendido."
            },
            new[]
            {
                "Atenção, clientes: ...",
                "O setor ... o setor ... o setor ...",
                "Caixa ... caixa ... caixa ...",
                "Agradecemos a preferência. Agradecemos a ... a ...",
                "Treze. Treze. Treze.",
                "Atenção, clientes. A atenção dos clientes. Os clientes."
            }
        };

        const string LostLine = "Atenção, clientes: permaneçam nas áreas iluminadas.";
        const float LostDistance = 22f;

        readonly bool[] said = new bool[(int)Cue.Count];
        AtacarejoWorld world;
        FirstPersonWalker walker;
        AudioSource chime, voice;
        System.Func<float> volume;
        string line;
        float startedAt, lineStarts, lineUntil, lastLine = -999f, lastLost = -999f, nextAmbient;
        int ambientIndex;

        public int LinesSpoken { get; private set; }
        public bool Speaking => line != null;
        public string Line => line != null && Time.time >= lineStarts ? line : null;

        public void Begin(AtacarejoWorld market, FirstPersonWalker player, System.Func<float> masterVolume)
        {
            world = market;
            walker = player;
            volume = masterVolume;
            if (chime == null) CreateSources();
            for (int i = 0; i < said.Length; i++) said[i] = false;
            line = null;
            startedAt = Time.time;
            nextAmbient = Time.time + 70f;
        }

        // The player was sent back to the vestibule by the SAÍDA door.
        public void AnnounceLoop(int loopsSoFar)
        {
            said[(int)Cue.Arrival] = true;
            said[(int)Cue.Exit] = false;
            lastLine = -999f;
            Say(loopLines[Mathf.Min(loopsSoFar, loopLines.Length - 1)]);
        }

        public void Silence()
        {
            line = null;
            if (voice != null) voice.Stop();
        }

        // The chime pitched down, used when the staff door closes behind you.
        public void LowChime()
        {
            Silence();
            if (chime.clip == null) return;
            chime.pitch = .62f;
            chime.Play();
        }

        void CreateSources()
        {
            chime = AtacarejoAudio.Source(transform, "Chamada do alto-falante", AtacarejoSounds.Chime, false);
            var chimeEcho = chime.gameObject.AddComponent<AudioEchoFilter>();
            chimeEcho.delay = 210f; chimeEcho.decayRatio = .35f; chimeEcho.wetMix = .45f; chimeEcho.dryMix = 1f;
            voice = AtacarejoAudio.Source(transform, "Alto-falante", AtacarejoSounds.Babble, false);
            var echo = voice.gameObject.AddComponent<AudioEchoFilter>();
            echo.delay = 210f; echo.decayRatio = .38f; echo.wetMix = .5f; echo.dryMix = 1f;
        }

        void Update()
        {
            if (world == null || walker == null) return;
            float master = volume != null ? volume() : .7f;
            chime.volume = master * .55f;
            voice.volume = master * .42f;
            if (voice.isPlaying && Time.time > lineUntil - .4f) voice.Stop();
            if (line != null && Time.time > lineUntil) line = null;
            if (line != null || walker.MenuOpen || world.Looping) return;
            PickLine();
        }

        void PickLine()
        {
            Vector3 p = world.LayoutPosition(walker.transform.position);
            var flat = new Vector2(p.x, p.z);
            var coldDoor = new Vector2(AtacarejoLayout.ColdAisleX, AtacarejoLayout.ColdDoor.z);
            var exitDoor = new Vector2(AtacarejoLayout.ExitDoor.x, AtacarejoLayout.ExitDoor.z);
            bool onJunction = Mathf.Abs(p.x - AtacarejoLayout.PathX) < 6f && p.z > 21f && p.z < 34f;

            if (!said[(int)Cue.Arrival] && Time.time - startedAt > 5f) Speak(Cue.Arrival);
            else if (!said[(int)Cue.Junction] && onJunction) Speak(Cue.Junction);
            else if (!said[(int)Cue.Locker] && AtacarejoLayout.Locker.Contains(flat)) Speak(Cue.Locker);
            else if (!said[(int)Cue.ColdInside] && AtacarejoLayout.ColdRoom.Contains(flat)) Speak(Cue.ColdInside);
            else if (!said[(int)Cue.ColdNear] && Vector2.Distance(flat, coldDoor) < 13f) Speak(Cue.ColdNear);
            else if (!said[(int)Cue.Exit] && Vector2.Distance(flat, exitDoor) < 9f) Speak(Cue.Exit);
            else if (Time.time - lastLost > 80f && Time.time - lastLine > 20f && RouteDistance(flat) > LostDistance)
            {
                lastLost = Time.time;
                Say(LostLine);
            }
            else if (Time.time > nextAmbient && Time.time - lastLine > 30f)
            {
                nextAmbient = Time.time + Random.Range(55f, 85f);
                var lines = ambientStages[Stage];
                Say(lines[ambientIndex++ % lines.Length]);
            }
        }

        // 0: ordinary store. 1: repetition and wrong sectors. 2: sentences
        // that do not finish. Loops and time both push it along.
        int Stage
        {
            get
            {
                if (world == null) return 0;
                int byTime = Mathf.FloorToInt((Time.time - startedAt) / 150f);
                return Mathf.Clamp(world.Loops + byTime, 0, ambientStages.Length - 1);
            }
        }

        void Speak(Cue cue)
        {
            said[(int)cue] = true;
            Say(cueLines[(int)cue]);
        }

        void Say(string text)
        {
            line = text;
            LinesSpoken++;
            lastLine = Time.time;
            lineStarts = Time.time + .9f;
            lineUntil = lineStarts + Mathf.Clamp(text.Length * .065f, 3.2f, 6.5f);
            if (chime.clip != null) { chime.pitch = 1f - Stage * .02f; chime.Play(); }
            if (voice.clip == null) return;
            voice.time = Random.Range(0f, Mathf.Max(0f, voice.clip.length - 7f) + .01f);
            voice.pitch = Random.Range(.94f, 1.04f) - Stage * .03f;
            voice.PlayDelayed(1.05f);
        }

        // Distance to the nearest route (lit row, cold route, locker lane), in plan metres.
        static float RouteDistance(Vector2 p)
        {
            float x = AtacarejoLayout.PathX, coldX = AtacarejoLayout.ColdAisleX, coldZ = AtacarejoLayout.ColdRouteZ;
            float lane = AtacarejoLayout.LockerDoor.z;
            float best = Segment(p, new Vector2(x, -12f), new Vector2(x, AtacarejoLayout.ExitDoor.z));
            best = Mathf.Min(best, Segment(p, new Vector2(x, coldZ), new Vector2(coldX, coldZ)));
            best = Mathf.Min(best, Segment(p, new Vector2(coldX, coldZ), new Vector2(coldX, lane)));
            return Mathf.Min(best, Segment(p, new Vector2(coldX, lane), new Vector2(AtacarejoLayout.NextDoor.x, lane)));
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, .0001f));
            return Vector2.Distance(p, a + ab * t);
        }

    }
}
