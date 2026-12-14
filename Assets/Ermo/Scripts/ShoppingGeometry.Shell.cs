using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    public sealed partial class ShoppingGeometry
    {
        private void BuildShell()
        {
            Box("Laje do piso", new Vector3(0f, -.24f, 0f), new Vector3(52f, .48f, 92f), floor);
            Box("Tapete central oxblood", new Vector3(0f, .012f, 0f), new Vector3(7.6f, .025f, 84f), runway, false);
            Box("Borda cobalt", new Vector3(-3.9f, .028f, 0f), new Vector3(.14f, .014f, 84f), runwayBlue, false);
            Box("Borda mostarda", new Vector3(3.9f, .028f, 0f), new Vector3(.14f, .014f, 84f), runwayYellow, false);

            var pink = Neon("pink", new Color(1f, .20f, .62f), 1.7f);
            var cyan = Neon("cyan", new Color(.12f, .80f, 1f), 1.7f);
            var yellow = Neon("yellow", new Color(1f, .74f, .12f), 1.7f);
            var blue = Neon("blue", new Color(.18f, .36f, 1f), 1.7f);

            foreach (float z in new[] { -34f, -20f, -6f, 8f, 22f, 36f })
                Box("Faixa neon do piso", new Vector3(0f, .032f, z), new Vector3(8f, .02f, .10f), z < 0f ? pink : cyan, false);
            Box("Fita neon da vitrine oeste", new Vector3(-14.15f, .035f, 0f), new Vector3(.07f, .02f, 82f), pink, false);
            Box("Fita neon da vitrine leste", new Vector3(14.15f, .035f, 0f), new Vector3(.07f, .02f, 82f), cyan, false);

            // The north wall is split around the procedural corridor portal. The
            // opening is exactly the corridor's walkable width and height, so the
            // first chunk's pilasters finish the jambs and the header meets its
            // ceiling with no gap or overlapping face.
            float portalHalf = portalHalfWidth;
            float sideWidth = ShoppingLayout.HalfWidth - portalHalf;
            float sideCenter = portalHalf + sideWidth * .5f;
            // The header dips 15 cm below the corridor ceiling so the two
            // surfaces never become coplanar at the seam.
            float portalTop = Mathf.Max(2.6f, portalHeight - .15f);
            Box("Parede norte / oeste", new Vector3(-sideCenter, 4.45f, 46f),
                new Vector3(sideWidth, 8.9f, .5f), wall);
            Box("Parede norte / leste", new Vector3(sideCenter, 4.45f, 46f),
                new Vector3(sideWidth, 8.9f, .5f), wall);
            Box("Parede norte / verga", new Vector3(0f, (portalTop + 8.9f) * .5f, 46f),
                new Vector3(portalHalf * 2f, 8.9f - portalTop, .5f), wall);
            Box("Parede sul", new Vector3(0f, 4.45f, -46f), new Vector3(52f, 8.9f, .5f), wall);
            Box("Parede leste", new Vector3(26f, 4.45f, 0f), new Vector3(.5f, 8.9f, 92f), wall);
            Box("Parede oeste / trecho sul", new Vector3(-26f, 1.3f, -6.25f), new Vector3(.5f, 2.6f, 79.5f), wall);
            Box("Parede oeste / trecho norte", new Vector3(-26f, 1.3f, 41.75f), new Vector3(.5f, 2.6f, 8.5f), wall);
            // The old service wing was removed; seal the 4 m doorway it left
            // between the two lower wall segments.
            Box("Parede oeste / antigo serviço", new Vector3(-26f, 1.3f, 35.5f),
                new Vector3(.5f, 2.6f, 4f), wall);
            Box("Parede oeste / parte alta", new Vector3(-26f, 5.75f, 0f), new Vector3(.5f, 6.3f, 92f), wall);

            Box("Rodapé norte / oeste", new Vector3(-sideCenter, .62f, 45.68f),
                new Vector3(sideWidth - .5f, 1.24f, .07f), wallDark, false);
            Box("Rodapé norte / leste", new Vector3(sideCenter, .62f, 45.68f),
                new Vector3(sideWidth - .5f, 1.24f, .07f), wallDark, false);
            Box("Rodapé sul", new Vector3(0f, .62f, -45.68f), new Vector3(51.5f, 1.24f, .07f), wallDark, false);
            Box("Rodapé leste", new Vector3(25.68f, .62f, 0f), new Vector3(.07f, 1.24f, 91.5f), wallDark, false);

            NeonBar("Neon norte", root, new Vector3(-25.6f, 8.58f, 45.7f), new Vector3(25.6f, 8.58f, 45.7f), .045f, pink);
            NeonBar("Neon sul", root, new Vector3(-25.6f, 8.58f, -45.7f), new Vector3(25.6f, 8.58f, -45.7f), .045f, cyan);
            NeonBar("Neon leste", root, new Vector3(25.7f, 8.58f, -45.6f), new Vector3(25.7f, 8.58f, 45.6f), .045f, blue);
            NeonBar("Neon oeste", root, new Vector3(-25.7f, 8.58f, -45.6f), new Vector3(-25.7f, 8.58f, 45.6f), .045f, yellow);

            // The corridor entrance reads as a destination: a lintel over the
            // opening and a blank illuminated cabinet on the header. No letters.
            var portalNeon = Neon("corridor-entry", new Color(.18f, .80f, 1f), 2f);
            NeonBar("Neon da entrada do corredor", root, new Vector3(-portalHalf, portalTop + .08f, 45.66f),
                new Vector3(portalHalf, portalTop + .08f, 45.66f), .045f, portalNeon);
            float signHalf = Mathf.Min(3.2f, portalHalf * .75f);
            Box("Placa da entrada do corredor", new Vector3(0f, portalTop + 1.15f, 45.66f),
                new Vector3(signHalf * 2f, .82f, .12f), signBoard, false);
            NeonBar("Moldura da placa do corredor", root,
                new Vector3(-signHalf, portalTop + .70f, 45.60f),
                new Vector3(signHalf, portalTop + .70f, 45.60f), .035f, portalNeon);
            NeonBar("Moldura da placa do corredor", root,
                new Vector3(-signHalf, portalTop + 1.60f, 45.60f),
                new Vector3(signHalf, portalTop + 1.60f, 45.60f), .035f, portalNeon);
            SignCount++;

            // The lower concourse runs under the gallery: its soffit gets a
            // continuous neon line so the side aisles are not black tunnels.
            // The west line is cut around the two upper escalator landings;
            // otherwise it crosses the opening with no wall to sit on.
            NeonBar("Neon sob a galeria oeste", root, new Vector3(-12.4f, 4.18f, -44f),
                new Vector3(-12.4f, 4.18f, -4.7f), .035f, cyan);
            NeonBar("Neon sob a galeria oeste", root, new Vector3(-12.4f, 4.18f, -1.3f),
                new Vector3(-12.4f, 4.18f, 1.3f), .035f, cyan);
            NeonBar("Neon sob a galeria oeste", root, new Vector3(-12.4f, 4.18f, 4.7f),
                new Vector3(-12.4f, 4.18f, 44f), .035f, cyan);
            NeonBar("Neon sob a galeria leste", root, new Vector3(12.4f, 4.18f, -44f),
                new Vector3(12.4f, 4.18f, 44f), .035f, pink);
            foreach (float z in new[] { -38f, -26f, -14f, -2f, 10f, 22f, 34f, 43f })
            {
                Box("Painel sob a galeria oeste", new Vector3(-12.4f, 4.185f, z), new Vector3(3.4f, .06f, .7f), lampCool, false);
                Box("Painel sob a galeria leste", new Vector3(12.4f, 4.185f, z), new Vector3(3.4f, .06f, .7f), lampCool, false);
            }

            EmergencyDoor(new Vector3(-20f, 0f, 45.68f), 180f);
            EmergencyDoor(new Vector3(20f, 0f, -45.68f), 0f);
            EmergencyDoor(new Vector3(25.68f, 0f, 32f), -90f);
        }

        private void EmergencyDoor(Vector3 position, float yaw)
        {
            var group = Group("Saída de emergência", position, yaw);
            var doorGreen = Surface("Emergency door enamel", new Color(.035f, .16f, .10f), "metal", 0, 1.3f, .35f);
            Box("Porta dupla", group, new Vector3(0f, 1.15f, .03f), new Vector3(1.8f, 2.3f, .10f), doorGreen, false);
            Box("Batente", group, new Vector3(0f, 2.38f, .02f), new Vector3(2.15f, .16f, .16f), metal, false);
            foreach (float x in new[] { -.9f, .9f })
                Box("Batente lateral", group, new Vector3(x, 1.18f, .02f), new Vector3(.14f, 2.4f, .16f), metal, false);
            NeonBar("Barra antipânico", group, new Vector3(-.76f, 1.04f, .12f), new Vector3(.76f, 1.04f, .12f), .035f, chrome);
            var red = Neon("exit-red", new Color(1f, .12f, .10f), 2.2f);
            Box("Letreiro de saída", group, new Vector3(0f, 2.72f, .10f), new Vector3(1.15f, .34f, .08f), red, false);
            SignCount++;
        }

        private void BuildUpperGallery()
        {
            float y = ShoppingLayout.UpperY;
            Box("Galeria oeste", new Vector3(-18.25f, y - .25f, 0f), new Vector3(15.5f, .5f, 92f), upperFloor);
            Box("Galeria leste", new Vector3(18.25f, y - .25f, 0f), new Vector3(15.5f, .5f, 92f), upperFloor);
            Box("Galeria sul", new Vector3(0f, y - .25f, -32f), new Vector3(21f, .5f, 28f), upperFloor);
            Box("Galeria norte", new Vector3(0f, y - .25f, 32f), new Vector3(21f, .5f, 28f), upperFloor);

            // A clean acoustic soffit closes the central spans underneath the
            // upper slabs; without it the rose tile on the slab's underside
            // reads as a huge checkerboard ceiling over the arcade and entrance.
            Box("Forro sul do mezanino", new Vector3(0f, y - .56f, -32f), new Vector3(20.8f, .04f, 27.7f),
                ceiling, false);
            Box("Forro norte do mezanino", new Vector3(0f, y - .56f, 32f), new Vector3(20.8f, .04f, 27.7f),
                ceiling, false);

            var pink = Neon("pink", new Color(1f, .20f, .62f), 1.7f);
            var cyan = Neon("cyan", new Color(.12f, .80f, 1f), 1.7f);
            var yellow = Neon("yellow", new Color(1f, .74f, .12f), 1.7f);
            var blue = Neon("blue", new Color(.18f, .36f, 1f), 1.7f);

            // The west edge opens at each escalator landing; the short middle
            // segment keeps the gallery edge and its neon between them.
            FasciaZ(-10.35f, -18f, -4.7f, UpperEdgeTint(0));
            FasciaZ(-10.35f, -1.3f, 1.3f, UpperEdgeTint(0));
            FasciaZ(-10.35f, 4.7f, 18f, UpperEdgeTint(0));
            FasciaZ(10.35f, -18f, 18f, UpperEdgeTint(1));
            FasciaX(-18.35f, -10.5f, 10.5f, UpperEdgeTint(2));
            FasciaX(18.35f, -10.5f, 10.5f, UpperEdgeTint(3));

            Box("Borda da galeria oeste", new Vector3(-10.9f, y + .015f, 0f), new Vector3(.7f, .03f, 36f), runway, false);
            Box("Borda da galeria leste", new Vector3(10.9f, y + .015f, 0f), new Vector3(.7f, .03f, 36f), runway, false);
            Box("Borda da galeria sul", new Vector3(0f, y + .015f, -18.3f), new Vector3(21f, .03f, .7f), runway, false);
            Box("Borda da galeria norte", new Vector3(0f, y + .015f, 18.3f), new Vector3(21f, .03f, .7f), runway, false);

            foreach (float side in new[] { -1f, 1f })
                foreach (float z in new[] { -18f, -9f, 9f, 18f })
                    Column(side * ShoppingLayout.AtriumHalfX, z);

            // Slim braces under the gallery read as 1980s structural tubes.
            for (int i = 0; i < 8; i++)
            {
                float z = -40f + i * 11f;
                Pole("Tirante da galeria oeste", root, new Vector3(-13.2f, 4.18f, z), new Vector3(-22f, 4.32f, z), .035f, metal);
                Pole("Tirante da galeria leste", root, new Vector3(13.2f, 4.18f, z), new Vector3(22f, 4.32f, z), .035f, metal);
            }
        }

        private Color UpperEdgeTint(int index)
        {
            switch (index)
            {
                case 0: return new Color(1f, .20f, .62f);
                case 1: return new Color(.12f, .80f, 1f);
                case 2: return new Color(1f, .74f, .12f);
                default: return new Color(.30f, .42f, 1f);
            }
        }

        private void FasciaZ(float x, float fromZ, float toZ, Color accent)
        {
            float length = toZ - fromZ;
            if (length < .2f) return;
            float center = (fromZ + toZ) * .5f;
            Box("Sanca da galeria", new Vector3(x, ShoppingLayout.UpperY - .12f, center),
                new Vector3(.32f, .78f, length), fascia);
            float inward = x < 0f ? .17f : -.17f;
            NeonBar("Neon da sanca", root, new Vector3(x + inward, ShoppingLayout.UpperY + .20f, fromZ),
                new Vector3(x + inward, ShoppingLayout.UpperY + .20f, toZ), .03f, Neon("fascia" + accent, accent, 1.8f));
        }

        private void FasciaX(float z, float fromX, float toX, Color accent)
        {
            float length = toX - fromX;
            if (length < .2f) return;
            float center = (fromX + toX) * .5f;
            Box("Sanca da galeria", new Vector3(center, ShoppingLayout.UpperY - .12f, z),
                new Vector3(length, .78f, .32f), fascia);
            float inward = z < 0f ? .17f : -.17f;
            NeonBar("Neon da sanca", root, new Vector3(fromX, ShoppingLayout.UpperY + .20f, z + inward),
                new Vector3(toX, ShoppingLayout.UpperY + .20f, z + inward), .03f, Neon("fascia" + accent, accent, 1.8f));
        }

        private void Column(float x, float z)
        {
            Box("Pilar", new Vector3(x, 2.35f, z), new Vector3(.82f, 4.7f, .82f), wall);
            Box("Pilar superior", new Vector3(x, 6.8f, z), new Vector3(.72f, 4.2f, .72f), wall);
            Box("Cinta do pilar", new Vector3(x, .62f, z), new Vector3(.9f, .34f, .9f), darkMetal, false);
            Box("Capitel do pilar", new Vector3(x, 4.56f, z), new Vector3(.94f, .22f, .94f), darkMetal, false);
            Box("Anel neon do pilar", new Vector3(x, 4.36f, z), new Vector3(.98f, .07f, .98f),
                z < 0f ? Neon("pink", new Color(1f, .20f, .62f), 1.7f) : Neon("cyan", new Color(.12f, .80f, 1f), 1.7f), false);
        }

        private void BuildRoof()
        {
            Box("Cobertura oeste", new Vector3(-18.25f, 9.1f, 0f), new Vector3(15.5f, .4f, 92f), ceilingDark);
            Box("Cobertura leste", new Vector3(18.25f, 9.1f, 0f), new Vector3(15.5f, .4f, 92f), ceilingDark);
            Box("Cobertura sul", new Vector3(0f, 9.1f, -32f), new Vector3(21f, .4f, 28f), ceilingDark);
            Box("Cobertura norte", new Vector3(0f, 9.1f, 32f), new Vector3(21f, .4f, 28f), ceilingDark);

            Box("Claraboia oeste", new Vector3(-10.55f, 9.65f, 0f), new Vector3(.35f, 1.5f, 36f), wall);
            Box("Claraboia leste", new Vector3(10.55f, 9.65f, 0f), new Vector3(.35f, 1.5f, 36f), wall);
            Box("Claraboia sul", new Vector3(0f, 9.65f, -18f), new Vector3(21.1f, 1.5f, .35f), wall);
            Box("Claraboia norte", new Vector3(0f, 9.65f, 18f), new Vector3(21.1f, 1.5f, .35f), wall);
            Box("Céu da claraboia", new Vector3(0f, 10.42f, 0f), new Vector3(21f, .14f, 36f), skylight, false);
            Box("Vidro da claraboia", new Vector3(0f, 8.98f, 0f), new Vector3(20.9f, .04f, 35.9f), skylight, false);

            // The food court gets a dropped acoustic ceiling with its own
            // fixtures; the structural roof above it stays as dark service space.
            Box("Forro da praça de alimentação", new Vector3(0f, 8.30f, 37f), new Vector3(19.6f, .06f, 15.6f),
                ceiling, false);
            for (int i = -1; i <= 1; i++)
                Box("Luminária da praça", new Vector3(i * 6f, 8.25f, 37f), new Vector3(4.6f, .05f, .8f), lamp, false);

            var beam = Surface("Skylight truss", new Color(.20f, .22f, .24f), "metal", 0, 1.4f, .25f);
            foreach (float z in new[] { -15f, -9f, -3f, 3f, 9f, 15f })
                Box("Treliça da claraboia", new Vector3(0f, 8.94f, z), new Vector3(21f, .18f, .22f), beam, false);
            foreach (float x in new[] { -7f, 0f, 7f })
                Box("Terça da claraboia", new Vector3(x, 8.96f, 0f), new Vector3(.18f, .18f, 36f), beam, false);
            NeonBar("Neon da treliça", root, new Vector3(-10f, 8.84f, 0f), new Vector3(10f, 8.84f, 0f), .035f,
                Neon("skylight-pink", new Color(1f, .34f, .68f), 1.6f));

            foreach (float z in new[] { -38f, -26f, -14f, 14f, 26f, 38f })
            {
                Box("Luminária do teto", new Vector3(0f, 8.88f, z), new Vector3(5.4f, .06f, .8f), lamp, false);
                Point("Luz do teto", new Vector3(0f, 8.5f, z), new Color(1f, .89f, .70f), 1.15f, 20f);
            }
        }

        private void BuildBalconyRailings()
        {
            // Both parallel escalators land on the west gallery, so the west
            // railing opens at each landing and closes again between them.
            RailingZ(-ShoppingLayout.AtriumHalfX, -18f, -4.7f, 1f);
            RailingZ(-ShoppingLayout.AtriumHalfX, -1.3f, 1.3f, 1f);
            RailingZ(-ShoppingLayout.AtriumHalfX, 4.7f, 18f, 1f);
            RailingZ(ShoppingLayout.AtriumHalfX, -18f, 18f, -1f);
            RailingX(-18f, -10.5f, 10.5f, 1f);
            RailingX(18f, -10.5f, 10.5f, -1f);
        }

        private void RailingZ(float x, float fromZ, float toZ, float inward)
        {
            float length = toZ - fromZ;
            if (length < .3f) return;
            float z = (fromZ + toZ) * .5f, y = ShoppingLayout.UpperY;
            Box("Guarda-corpo de vidro", new Vector3(x, y + .56f, z), new Vector3(.10f, 1.05f, length), glassDark);
            Pole("Corrimão", root, new Vector3(x, y + 1.14f, fromZ), new Vector3(x, y + 1.14f, toZ), .055f, chrome);
            int posts = Mathf.Max(1, Mathf.CeilToInt(length / 2.6f));
            for (int i = 0; i <= posts; i++)
            {
                float pz = Mathf.Lerp(fromZ, toZ, i / (float)posts);
                Pole("Poste do corrimão", root, new Vector3(x, y + .08f, pz), new Vector3(x, y + 1.12f, pz), .038f, chrome);
            }
            NeonBar("Fita neon do guarda-corpo", root, new Vector3(x + inward * .07f, y + .28f, fromZ),
                new Vector3(x + inward * .07f, y + .28f, toZ), .022f,
                inward > 0f ? Neon("cyan", new Color(.12f, .80f, 1f), 1.7f) : Neon("pink", new Color(1f, .20f, .62f), 1.7f));
        }

        private void RailingX(float z, float fromX, float toX, float inward)
        {
            float length = toX - fromX;
            if (length < .3f) return;
            float x = (fromX + toX) * .5f, y = ShoppingLayout.UpperY;
            Box("Guarda-corpo de vidro", new Vector3(x, y + .56f, z), new Vector3(length, 1.05f, .10f), glassDark);
            Pole("Corrimão", root, new Vector3(fromX, y + 1.14f, z), new Vector3(toX, y + 1.14f, z), .055f, chrome);
            int posts = Mathf.Max(1, Mathf.CeilToInt(length / 2.6f));
            for (int i = 0; i <= posts; i++)
            {
                float px = Mathf.Lerp(fromX, toX, i / (float)posts);
                Pole("Poste do corrimão", root, new Vector3(px, y + .08f, z), new Vector3(px, y + 1.12f, z), .038f, chrome);
            }
            NeonBar("Fita neon do guarda-corpo", root, new Vector3(fromX, y + .28f, z + inward * .07f),
                new Vector3(toX, y + .28f, z + inward * .07f), .022f,
                inward > 0f ? Neon("yellow", new Color(1f, .74f, .12f), 1.7f) : Neon("blue", new Color(.18f, .36f, 1f), 1.7f));
        }

        private void BuildEscalators()
        {
            for (int i = 0; i < plan.escalators.Count; i++) Escalator(plan.escalators[i], i);
        }

        private void Escalator(ShoppingLayout.Escalator escalator, int index)
        {
            Vector3 delta = escalator.upper - escalator.lower;
            float length = delta.magnitude;
            float width = escalator.width;
            var group = Group("Escada rolante " + (index + 1), (escalator.lower + escalator.upper) * .5f);
            group.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);

            var stepMaterial = Surface("Escada rolante / degraus " + index, new Color(.56f, .57f, .58f),
                "steps", 0, 1f, .18f, unique: true);
            // UV v grows toward the upper landing, so a negative scroll pulls
            // the treads up and a positive one pushes them down.
            scrolls.Add(new ScrollTarget { material = stepMaterial, speed = new Vector2(0f, escalator.down ? .9f : -.9f) });

            const int segments = 40;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float z = Mathf.Lerp(-length * .5f, length * .5f, t);
                float v = t * length / .62f;
                vertices.Add(new Vector3(-width * .5f, .02f, z));
                vertices.Add(new Vector3(width * .5f, .02f, z));
                uv.Add(new Vector2(0f, v));
                uv.Add(new Vector2(1f, v));
                if (i == 0) continue;
                int n = i * 2;
                triangles.AddRange(new[] { n - 2, n - 1, n + 1, n - 2, n + 1, n });
            }
            var ramp = MeshObject("Correia da escada", group, vertices, triangles, stepMaterial);
            var mesh = ramp.GetComponent<MeshFilter>().sharedMesh;
            mesh.SetUVs(0, uv);
            mesh.RecalculateBounds();

            var collider = new GameObject("Rampa / colisão", typeof(BoxCollider));
            collider.transform.SetParent(group, false);
            collider.transform.localPosition = new Vector3(0f, -.16f, 0f);
            collider.GetComponent<BoxCollider>().size = new Vector3(width + .18f, .34f, length);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (width * .5f + .15f);
                Box("Baliza de vidro", group, new Vector3(x, .64f, 0f), new Vector3(.12f, 1.16f, length), glassDark);
                Box("Saia metálica", group, new Vector3(x, -.02f, 0f), new Vector3(.18f, .34f, length), metal, false);
                Pole("Corrimão", group, new Vector3(x, 1.23f, -length * .5f), new Vector3(x, 1.23f, length * .5f),
                    .065f, chrome);
                NeonBar("Neon da escada", group, new Vector3(x - side * .075f, .94f, -length * .5f),
                    new Vector3(x - side * .075f, .94f, length * .5f), .022f,
                    Neon("escalator" + index, escalator.accent, 2f));
            }

            Box("Viga da escada", group, new Vector3(0f, -.44f, 0f), new Vector3(width + .42f, .42f, length),
                darkMetal, false);
            Box("Motor da escada", group, new Vector3(0f, -.5f, length * .42f), new Vector3(width + .3f, .8f, 1.4f),
                darkMetal, false);

            Box("Patamar inferior", new Vector3(escalator.lower.x, .1f, escalator.lower.z),
                new Vector3(2.7f, .2f, width + 1.6f), metal);
            Box("Patamar superior", new Vector3(escalator.upper.x, ShoppingLayout.UpperY - .1f, escalator.upper.z),
                new Vector3(2.7f, .2f, width + 1.6f), metal);
            foreach (float side in new[] { -1f, 1f })
            {
                float z = escalator.lower.z + side * (width * .5f + .55f);
                Pole("Fila / poste", root, new Vector3(escalator.lower.x + 2.2f, 0f, z),
                    new Vector3(escalator.lower.x + 2.2f, 1.0f, z), .035f, chrome);
                Pole("Fila / poste", root, new Vector3(escalator.lower.x + 5f, 0f, z),
                    new Vector3(escalator.lower.x + 5f, 1.0f, z), .035f, chrome);
                Pole("Fila / fita", root, new Vector3(escalator.lower.x + 2.2f, .94f, z),
                    new Vector3(escalator.lower.x + 5f, .94f, z), .018f,
                    Neon("queue" + index, escalator.accent, 1.2f));
                Box("Fila / base", root, new Vector3(escalator.lower.x + 3.6f, .02f, z), new Vector3(2.9f, .04f, .22f),
                    darkMetal, false);
            }
            Point("Luz da escada", (escalator.lower + escalator.upper) * .5f + Vector3.up * 2.4f,
                new Color(1f, .86f, .68f), .9f, 8f);
        }
    }
}
