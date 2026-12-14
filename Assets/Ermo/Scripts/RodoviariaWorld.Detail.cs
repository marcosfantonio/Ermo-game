using UnityEngine;

namespace Ermo
{
    public sealed partial class RodoviariaWorld
    {
        private static readonly string[] ShopNames = { "BANCA", "LOTERIAS", "CAFE", "FARMACIA", "ACHADOS" };

        private void BuildShops()
        {
            for (int i = 0; i < 10; i++)
            {
                float z = -104f + i * 12f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (HallEast - .18f);
                    Vector3 facing = side < 0 ? Vector3.right : Vector3.left;
                    var shutter = geo.Box("Closed shop shutter", new Vector3(x, 1.6f, z), new Vector3(.12f, 3.1f, 5.0f),
                        Art.Shutter, false);
                    for (int s = 0; s < 8; s++)
                        geo.Box("Shop shutter seam", new Vector3(x - side * .07f, .35f + s * .38f, z),
                            new Vector3(.02f, .035f, 4.9f), Art.DarkMetal, false, false);
                    var band = PaintFor(i + (side > 0 ? 2 : 0));
                    geo.Box("Shop sign band", new Vector3(x - side * .04f, 3.55f, z), new Vector3(.20f, .72f, 5.6f), band, false);
                    geo.Box("Shop awning", new Vector3(x - side * .7f, 4.1f, z), new Vector3(1.4f, .12f, 5.7f),
                        Art.DarkMetal, false);
                    if (i % 3 == 0)
                        Signs.Plate(props, "Shop sign", ShopNames[(i / 3 + (side > 0 ? 2 : 0)) % ShopNames.Length],
                            new Vector3(x - side * .18f, 3.55f, z), facing, .42f,
                            new Color(.88f, .84f, .68f), BandColor(i + (side > 0 ? 2 : 0)));
                    if (i == 1 || i == 7)
                        Signs.Plate(props, "Closed shop notice", "FECHADO",
                            new Vector3(x - side * .16f, 2.1f, z + 1.4f), facing, .22f,
                            new Color(.56f, .08f, .06f), new Color(.76f, .72f, .60f));
                    ShopCount++;
                    if (i % 4 == 2)
                        Art.Place("Lixeira", props, new Vector3(x - side * 1.4f, 0f, z + 2.4f), facing, 0f, 0f);
                }
            }

            // Ticket counters and their numbers, closed for the night.
            for (int n = 0; n < 12; n++)
            {
                bool east = n >= 6;
                int k = east ? n - 6 : n;
                float x = (east ? 16.5f : -34.5f) + k * 3.35f;
                var counter = Model("Guiche", "Ticket counter " + (n + 1), new Vector3(x, 0f, -113.3f), Vector3.forward, 0f);
                if (counter == null) continue;
                CounterCount++;
                Signs.Plate(props, "Counter number", (n + 1).ToString("00"),
                    new Vector3(x, 3.86f, -112.62f), Vector3.forward, .34f,
                    new Color(.90f, .86f, .68f), new Color(.09f, .20f, .16f));
            }
            for (int i = 0; i < 8; i++)
            {
                float x = -34.5f + (i < 4 ? i : i + 1) * 3.35f;
                geo.Box("Queue stanchion", new Vector3(x, .5f, -111.1f), new Vector3(.06f, 1f, .06f), Art.Metal, false);
                geo.Beam("Queue belt", new Vector3(x, .9f, -111.1f), new Vector3(x + 3.35f, .9f, -111.1f), .035f, Art.DarkMetal);
            }
            Signs.PlateWidth(props, "Guiches sign", "GUICHES", new Vector3(0f, 5.65f, -112.75f), Vector3.forward,
                5.4f, new Color(.88f, .84f, .66f), new Color(.10f, .21f, .17f));
            geo.Box("Guiches sign backing", new Vector3(0f, 5.65f, -112.9f), new Vector3(5.9f, 1.35f, .12f), Art.DarkPaint, false);
            foreach (float x in new[] { -2.2f, 2.2f })
                geo.Beam("Guiches sign wire", new Vector3(x, 5.7f, -112.9f), new Vector3(x, 7.1f, -112.9f), .025f, Art.DarkMetal);
        }

        private void BuildRestrooms()
        {
            float[,] positions = { { -46f, -107.4f }, { 46f, -107.4f }, { -62f, 152f }, { 62f, 152f } };
            for (int i = 0; i < 4; i++)
            {
                var restroom = Model("Banheiro", "Restrooms " + (i + 1),
                    new Vector3(positions[i, 0], 0f, positions[i, 1]), Vector3.forward, 0f);
                if (restroom == null) continue;
                RestroomCount++;
                float z = positions[i, 1];
                float x = positions[i, 0];
                if (z < 0f)
                {
                    geo.Box("Restroom sign backing", new Vector3(x, 4.15f, z + 3.5f), new Vector3(4.2f, 1.1f, .14f),
                        Art.BluePaint, false);
                    Signs.Plate(props, "Restroom sign", "BANHEIROS", new Vector3(x, 4.15f, z + 3.58f),
                        Vector3.forward, .52f, new Color(.92f, .93f, .88f), new Color(.08f, .18f, .32f));
                }
                else
                {
                    geo.Box("Restroom sign backing", new Vector3(x, 4.15f, z + 3.5f), new Vector3(4.2f, 1.1f, .14f),
                        Art.BluePaint, false);
                    Signs.Plate(props, "Restroom sign", "BANHEIROS", new Vector3(x, 4.15f, z + 3.58f),
                        Vector3.forward, .52f, new Color(.92f, .93f, .88f), new Color(.08f, .18f, .32f));
                }
                AddPointLight("Restroom light", new Vector3(x, 3.2f, z + 3.2f), new Color(.82f, .94f, .86f), 7f, .8f);
            }
        }

        private void BuildFurniture()
        {
            // Waiting rows under the south mezzanine and around the nave.
            for (int row = 0; row < 4; row++)
            {
                float z = -82f + row * 16f;
                for (int seat = 0; seat < 3; seat++)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float x = side * (13f + seat * 4.6f);
                        var bench = Art.Place("Banco", props, new Vector3(x, 0f, z), Vector3.forward, 0f, 0f,
                            row % 2 == 0 ? new Color(.16f, .30f, .58f) : new Color(.73f, .34f, .10f));
                        if (bench == null) continue;
                        bench.name = "Waiting bench";
                        BenchCount++; ModelsPlaced++;
                    }
                }
            }
            foreach (float x in new[] { -24f, 24f })
                Art.Place("Banco", props, new Vector3(x, 0f, 7f), Vector3.back, 0f, 0f, new Color(.20f, .20f, .24f));

            // Mezzanine furniture.
            for (int i = 0; i < 10; i++)
            {
                float z = -96f + i * 13f;
                Art.Place("Planta", props, new Vector3(-71f, 0f, z), Vector3.forward, 0f, MezzanineY);
                Art.Place("Planta", props, new Vector3(71f, 0f, z), Vector3.forward, 0f, MezzanineY);
                if (i % 2 == 0)
                {
                    Art.Place("Banco", props, new Vector3(-73f, 0f, z + 4f), Vector3.right, 0f, MezzanineY,
                        new Color(.13f, .28f, .50f));
                    Art.Place("Banco", props, new Vector3(73f, 0f, z + 4f), Vector3.left, 0f, MezzanineY,
                        new Color(.13f, .28f, .50f));
                }
            }
            for (int i = 0; i < 8; i++)
            {
                float x = -56f + i * 16f;
                var planter = Art.Place("Planta", props, new Vector3(x, 0f, -101.5f), Vector3.forward, 0f, MezzanineY);
                if (planter != null) ModelsPlaced++;
                if (i % 2 == 0)
                    Art.Place("Banco", props, new Vector3(x + 4f, 0f, -103f), Vector3.left, 0f, MezzanineY,
                        new Color(.70f, .36f, .12f));
            }

            // Columns, bins and the entrance clutter.
            for (int i = 0; i < 8; i++)
            {
                float z = -104f + i * 14f;
                Art.Place("Lixeira", props, new Vector3(-63.6f, 0f, z), Vector3.right, 0f, 0f);
                Art.Place("Lixeira", props, new Vector3(63.6f, 0f, z), Vector3.left, 0f, 0f);
            }
            for (int i = 0; i < 9; i++)
            {
                var cart = Art.Place("Carrinho", props, new Vector3(-8f + i * 2f, 0f, -110.5f + (i % 3) * 2.4f),
                    Quaternion.Euler(0f, 20f + i * 43f, 0f) * Vector3.forward, 0f, 0f);
                if (cart != null) ModelsPlaced++;
            }
            for (int i = 0; i < 6; i++)
            {
                var luggage = geo.Box("Luggage", new Vector3(-4f + i * 1.5f, .35f, -94f + (i % 2) * 1.2f),
                    new Vector3(.8f, .7f, .55f), i % 2 == 0 ? Art.Rubber : Art.Wood);
                luggage.transform.rotation = Quaternion.Euler(0f, i * 43f, 0f);
            }
            var paper = geo.Box("Newspaper", new Vector3(9f, .01f, -73f), new Vector3(.7f, .01f, .5f), Art.Paper, false, false);
            paper.transform.rotation = Quaternion.Euler(0f, 37f, 0f);
            for (int i = 0; i < 5; i++)
            {
                var puddle = geo.Box("Nave puddle", new Vector3(-40f + i * 21f, .012f, -55f + i * 17f),
                    new Vector3(4.5f, .01f, 2.1f), Puddle(), false, false);
                puddle.transform.rotation = Quaternion.Euler(0f, i * 31f, 0f);
            }

            // A tall clock under the ridge. Its hands are live: the schedule
            // advances them with the terminal's own accelerated night.
            var clock = new GameObject("Station clock");
            clock.transform.SetParent(props, false);
            clock.transform.position = new Vector3(0f, 12.2f, -45f);
            geo.Box("Clock body", new Vector3(0f, 12.2f, -45f), new Vector3(1.9f, 1.9f, .55f), Art.DarkMetal, false);
            ClockHourHands = new Transform[2];
            ClockMinuteHands = new Transform[2];
            int clockFace = 0;
            foreach (float z in new[] { -45.31f, -44.69f })
            {
                geo.Box("Clock face", new Vector3(0f, 12.2f, z), new Vector3(1.45f, 1.45f, .05f), Art.WhitePaint, false, false);
                float handZ = z + (z < -45f ? -.04f : .04f);
                float handLocalZ = handZ - clock.transform.position.z;
                var hourPivot = new GameObject("Clock hour hand").transform;
                hourPivot.SetParent(clock.transform, false);
                hourPivot.localPosition = new Vector3(0f, 0f, handLocalZ);
                geo.Box("Hour hand", clock.transform.TransformPoint(new Vector3(0f, .21f, handLocalZ)),
                    new Vector3(.075f, .42f, .02f), Art.DarkPaint, false, false, hourPivot);
                var minutePivot = new GameObject("Clock minute hand").transform;
                minutePivot.SetParent(clock.transform, false);
                minutePivot.localPosition = new Vector3(0f, 0f, handLocalZ + (handZ < -45f ? -.012f : .012f));
                geo.Box("Minute hand", clock.transform.TransformPoint(new Vector3(0f, .31f, handLocalZ)),
                    new Vector3(.052f, .62f, .02f), Art.DarkPaint, false, false, minutePivot);
                ClockHourHands[clockFace] = hourPivot;
                ClockMinuteHands[clockFace] = minutePivot;
                clockFace++;
            }
            geo.Beam("Clock hanger", new Vector3(0f, 13.15f, -45f), new Vector3(0f, 27.4f, -45f), .06f, Art.DarkMetal);
        }

        private void BuildSigns()
        {
            // Entrance.
            Signs.PlateWidth(structure, "Station name", "RODOVIARIA", new Vector3(0f, 8.5f, HallSouth + .55f),
                Vector3.forward, 8.2f, new Color(.90f, .86f, .68f), new Color(.10f, .20f, .17f));
            geo.Box("Station name backing", new Vector3(0f, 8.5f, HallSouth + .36f), new Vector3(9f, 1.9f, .12f),
                Art.DarkPaint, false);
            Signs.Plate(props, "Exit sign", "SAIDA", new Vector3(0f, 6.9f, HallSouth + .58f), Vector3.forward,
                .50f, new Color(.86f, .22f, .12f), new Color(.10f, .10f, .09f), true, 1.3f);

            // Departure board. The schedule rewrites it every game minute.
            const string board = "PARTIDAS\n17:40  SAO PAULO       02\n18:10  JOAO PESSOA     04\n18:40  RIO DE JANEIRO  06\n19:05  BELO HORIZONTE  07";
            geo.Box("Departure board housing", new Vector3(0f, 13.1f, 24.15f), new Vector3(31f, 8.2f, .5f),
                Art.DarkPaint, false);
            DepartureBoard = Signs.PlateWidth(props, "Departure board", board, new Vector3(0f, 13.1f, 23.87f),
                Vector3.back, 29.4f, new Color(1f, .67f, .13f), new Color(.03f, .035f, .03f), true, 2.2f);

            // Platform numbers and the overhead wayfinding.
            for (int i = 0; i < GateCount; i++)
            {
                float x = GateFirstX + GateSpacing * i;
                // Gate 01 sits under the west mezzanine slab (y 6.6 to 7.2),
                // which reaches the north wall and used to swallow most of
                // this board. Drop that one below the slab and just clear of
                // the wall band so it stays fully readable; the other gate
                // numbers keep their original height and plane.
                bool underMezzanine = i == 0;
                Signs.PlateWidth(props, "Platform number", (i + 1).ToString("00"),
                    new Vector3(x, underMezzanine ? 5.93f : 6.75f,
                        underMezzanine ? 24.30f : HallNorth - .64f), Vector3.back, 1.55f,
                    new Color(.92f, .88f, .68f), new Color(.06f, .11f, .10f), true, 1.1f);
            }
            // Food court entrance over the mezzanine opening.
            geo.Box("Food court sign backing", new Vector3(HallEast - .18f, 13.7f, -4f), new Vector3(.18f, 1.7f, 10.2f),
                Art.DarkPaint, false);
            Signs.PlateWidth(props, "Food court sign", "PRACA DE ALIMENTACAO", new Vector3(HallEast - .29f, 13.7f, -4f),
                Vector3.left, 8.9f, new Color(.90f, .86f, .68f), new Color(.08f, .22f, .16f));
            Signs.Plate(props, "Food court closed", "FECHADA", new Vector3(HallEast - .29f, 12.45f, -4f),
                Vector3.left, .34f, new Color(.62f, .09f, .06f), new Color(.90f, .86f, .68f));

        }

        private void BuildLighting()
        {
            var warm = new Color(1f, .84f, .60f);
            var cool = new Color(.70f, .82f, .92f);
            for (int i = 0; i < 5; i++)
            {
                float z = -90f + i * 26f;
                foreach (float x in new[] { -30f, 0f, 30f })
                {
                    geo.Cylinder("High bay", new Vector3(x, 14.2f, z), .52f, .22f, Art.LightWarm, false);
                    geo.Beam("High bay wire", new Vector3(x, 14.3f, z), new Vector3(x, RoofHeight(x) - .6f, z),
                        .03f, Art.DarkMetal);
                    AddPointLight("High bay light", new Vector3(x, 13.6f, z), warm, 48f, x == 0f ? 3.4f : 4.6f);
                }
            }

            // Fluorescent strips under the mezzanine and around the shops.
            for (int i = 0; i < 19; i++)
            {
                float x = -72f + i * 8f;
                geo.Box("Mezzanine strip", new Vector3(x, 6.57f, -106.5f), new Vector3(2.2f, .06f, .20f),
                    Art.LightTube, false, false);
            }
            for (int i = 0; i < 14; i++)
            {
                float z = -112f + i * 10f;
                foreach (float x in new[] { 67f, -67f })
                    geo.Box("Mezzanine strip", new Vector3(x, 6.57f, z), new Vector3(.20f, .06f, 2.2f),
                        Art.LightTube, false, false);
            }
            foreach (float z in new[] { -96f, -48f, 0f })
                foreach (float x in new[] { -67f, 67f })
                    AddPointLight("Mezzanine light", new Vector3(x, 6.2f, z), warm, 15f, 1.7f);
            foreach (float x in new[] { -36f, 0f, 36f })
                AddPointLight("Mezzanine light", new Vector3(x, 6.2f, -106f), warm, 15f, 1.6f, x == 0f);

            // Food court: long rows of tubes and a handful of real lights.
            for (int i = 0; i < 9; i++)
            {
                float z = -26f + i * 18f;
                foreach (float x in new[] { 102f, 128f })
                {
                    geo.Box("Food court tube", new Vector3(x, 13.6f, z), new Vector3(.22f, .07f, 3.4f),
                        Art.LightTube, false, false);
                    geo.Beam("Food court tube wire", new Vector3(x, 13.65f, z), new Vector3(x, WingRidge - .7f, z),
                        .025f, Art.DarkMetal);
                }
                if (i % 2 == 0)
                    foreach (float x in new[] { 102f, 128f })
                        AddPointLight("Food court light", new Vector3(x, 12.8f, z), warm, 30f, 3.2f);
            }
            AddPointLight("Food court entrance light", new Vector3(82f, 13f, -6f), warm, 26f, 2.4f);

            // Platform canopies.
            for (int row = 0; row < 2; row++)
            {
                float z = row == 0 ? 63f : 124f;
                for (int i = 0; i < 6; i++)
                {
                    float x = -65f + i * 26f;
                    geo.Box("Canopy tube", new Vector3(x, 10.55f, z), new Vector3(3.2f, .08f, .22f),
                        Art.LightTube, false, false);
                    AddPointLight("Canopy light", new Vector3(x, 10.2f, z), new Color(.86f, .90f, .82f), 26f, 2.6f);
                }
            }
            // A row of lamps just outside the gates so the apron is not a void.
            for (int i = 0; i < 6; i++)
            {
                float x = -60f + i * 24f;
                geo.Beam("Apron lamp pole", new Vector3(x, 0f, 34f), new Vector3(x, 7.4f, 34f), .12f, Art.Rust);
                geo.Box("Apron lamp head", new Vector3(x, 7.5f, 34f), new Vector3(.6f, .22f, .38f), Art.Metal, false);
                AddPointLight("Apron lamp", new Vector3(x, 7.2f, 34f), new Color(1f, .80f, .55f), 30f, 3.2f);
            }
            foreach (float x in new[] { -72f, 72f })
                foreach (float z in new[] { 80f, 150f })
                {
                    geo.Beam("Floodlight pole", new Vector3(x, 0f, z), new Vector3(x, 9.5f, z), .16f, Art.Rust);
                    geo.Box("Floodlight head", new Vector3(x, 9.7f, z), new Vector3(.7f, .25f, .4f), Art.Metal, false);
                    AddPointLight("Apron floodlight", new Vector3(x, 9.4f, z), cool, 60f, 4.2f);
                }

            // Broad grazing light on the steel roof so the trusses and the
            // underside do not disappear into the dark.
            for (int i = 0; i < 3; i++)
                foreach (float x in new[] { -42f, 42f })
                    AddSpotLight("Roof wash", new Vector3(x, 18.8f, -78f + i * 38f), Vector3.up,
                        new Color(.62f, .72f, .84f), 20f, 78f, 2.6f);

            // Cool shafts under the ridge skylight.
            for (int i = 0; i < 3; i++)
                AddSpotLight("Skylight shaft", new Vector3(0f, 26f, -78f + i * 38f), Vector3.down,
                    cool, 52f, 58f, 4.2f);
            for (int i = 0; i < 2; i++)
                AddSpotLight("Wing skylight shaft", new Vector3(115f, 22.5f, -10f + i * 70f), Vector3.down,
                    cool, 46f, 55f, 3.6f);
        }
    }
}
