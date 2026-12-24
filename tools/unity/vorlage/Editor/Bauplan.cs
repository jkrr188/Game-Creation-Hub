using Basis.Hub.Editor;
using UnityEngine;
using Bau = Basis.Hub.Editor.HubSzenenBau;
using Rep = Basis.Repertoire.Repertoire;

namespace Spiele.__NAMENSRAUM__
{
    /// <summary>
    /// Baut die Szene per Code. Nach Änderungen im Hub "Bauen" oder in Unity "Hub > Szene neu bauen".
    /// Ort: Ruine eines Säulenhofs auf einer Waldlichtung, tiefe Sonne von links hinten.
    /// Materialien, Pflanzen, Himmel und Aufkleber kommen aus dem gemeinsamen Repertoire (Rep), Liste: node tools/unity/hub.mjs suchen.
    /// Maße in Metern, X = Ost, Z = Nord. Der Weg führt von Süden durch den Torbogen zu den Stufen mit dem Pfeiler.
    /// </summary>
    public static class Bauplan
    {
        /// <summary>Hier steht die Sonne (Kompass). In dieser Richtung bleibt der Wald offen, sonst läge der Hof im Schatten.</summary>
        const float SonnenRichtung = 238f;

        static Material boden, wand, stein, platten, metall, glut, kristall;

        [HubSzene("__SLUG__")]
        public static void Baue()
        {
            wand = Rep.Oberflaeche("__WAND__", tiefe: true);
            // Glatter Werkstein für Säulen, Bogen und Stufen: Bruchstein-Mauerwerk sähe dort falsch aus.
            stein = Rep.Oberflaeche("beton_rissig", 0.75f, new Color(0.86f, 0.82f, 0.74f), name: "Werkstein");
            platten = Rep.Oberflaeche("beton_abgeplatzt", 0.9f, new Color(0.66f, 0.65f, 0.62f), name: "Wegplatten");
            metall = Bau.Farbe("Dunkles Metall", new Color(0.09f, 0.08f, 0.075f), 0.55f, 1f);
            glut = Bau.Farbe("Glut", new Color(1f, 0.42f, 0.12f), 0.2f, 0f, 14000f);
            kristall = Bau.Farbe("Leuchtstein", new Color(0.35f, 0.85f, 1f), 0.85f, 0f, 9000f);

            // Himmel, Sonne, Nebel, Belichtung und Farblook in einem; die Felder hier gehen vor.
            Rep.Stimmung("abend_schleier", SonnenRichtung, new HimmelWerte { nebelSicht = 210f, nebelHoehe = 32f });

            Gelaende();
            Weg();
            Tor();
            Hof();
            Stufen(out Transform ziel, out Light zielLicht);
            Umland();
            Spuren();

            Bau.Reflexionssonde("Spiegelung Hof", new Vector3(0f, 2.5f, 5f), new Vector3(26f, 12f, 30f));
            Figur(ziel, zielLicht);

            Bau.FotoPunkt("Weg zum Tor", new Vector3(-3.4f, Hoehe(-3.4f, -19f) + 1.5f, -19f), new Vector3(0.6f, 2.3f, -4f));
            Bau.FotoPunkt("Säulenhof", new Vector3(8.7f, 2f, -5.5f), new Vector3(-2f, 2f, 11f));
            Bau.FotoPunkt("Gegen die Sonne", new Vector3(1.9f, 2.9f, 15.3f), new Vector3(-4.6f, 1.6f, -2f));
            Bau.FotoPunkt("Stufen und Pfeiler", new Vector3(-3.2f, 1.6f, 4.5f), new Vector3(0.4f, 3.1f, 17f));
            Bau.FotoPunkt("Waldrand", new Vector3(15f, Hoehe(15f, -8f) + 1.6f, -8f), new Vector3(27f, 2.2f, 9f));
        }

        // ---------- Gelände ----------

        static float Abstand(float x, float z) => Mathf.Sqrt(x * x + (z - 3f) * (z - 3f));

        /// <summary>Höhe des Bodens. Der Hof ist fast eben, außen steigen Hügel an und verdecken den Rand der Welt.</summary>
        static float Hoehe(float x, float z)
        {
            float r = Abstand(x, z);
            float h = (Mathf.PerlinNoise(x * 0.33f + 40f, z * 0.33f + 40f) - 0.5f) * 0.10f;
            h += (Mathf.PerlinNoise(x * 0.06f + 13f, z * 0.06f + 7f) - 0.5f) * 3f * Stufe(20f, 45f, r);
            h += (Mathf.PerlinNoise(x * 0.018f + 3f, z * 0.018f + 21f) - 0.35f) * 24f * Stufe(32f, 95f, r) * (1f - 0.8f * ZurSonne(x, z));
            return h + 9f * Stufe(75f, 125f, r) * (1f - 0.5f * ZurSonne(x, z));
        }

        static float Stufe(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>1 = genau in Richtung Sonne, 0 = weiter als 38 Grad daneben.</summary>
        static float ZurSonne(float x, float z)
        {
            float w = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(x, z - 3f) * Mathf.Rad2Deg, SonnenRichtung));
            return 1f - Stufe(24f, 38f, w);
        }

        static float Fleck(float x, float z, float fein, float versatz) => Mathf.PerlinNoise(x * fein + versatz, z * fein + versatz * 0.6f);

        /// <summary>Wie dicht der Wald steht: Lichtung in der Mitte, offen zur Sonne.</summary>
        static float Wald(float x, float z)
        {
            float r = Abstand(x, z) + (Fleck(x, z, 0.05f, 31f) - 0.5f) * 14f;
            return Stufe(24f, 34f, r) * (1f - ZurSonne(x, z));
        }

        /// <summary>Trampelpfad außerhalb des Hofs, 0 bis 1.</summary>
        static float Pfad(float x, float z)
        {
            float breit = 1.7f + Fleck(x, z, 0.6f, 5f) * 0.9f;
            return z < 13f ? 1f - Stufe(breit - 0.5f, breit + 0.5f, Mathf.Abs(x)) : 0f;
        }

        static void Gelaende()
        {
            boden = Rep.Untergrund("Boden", 270f, 270f, (x, z) =>
            {
                float imHof = 1f - Stufe(8.5f, 11.5f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z - 5f) * 0.72f));
                float erde = Mathf.Max(Pfad(x, z), imHof * Stufe(0.38f, 0.62f, Fleck(x, z, 0.3f, 17f)) * 0.9f);
                float kies = Stufe(0.60f, 0.74f, Fleck(x, z, 0.21f, 51f)) * Mathf.Max(imHof, Pfad(x, z)) * 0.85f;
                return new Color(erde, Mathf.Clamp01(Wald(x, z) * 1.3f - 0.1f) * Mathf.Lerp(0.45f, 1f, Stufe(0.32f, 0.55f, Fleck(x, z, 0.13f, 37f))), kies);
            },
                new BodenLage("rep:gras_wild"), new BodenLage("rep:__BODEN__"), new BodenLage("rep:nadelboden"), new BodenLage("rep:kies", toenung: new Color(1f, 0.87f, 0.72f)));
            Bau.Boden("Wiese", 270f, 270f, boden, Hoehe, 1f);

            Material gras = Bau.GrasMaterial("Gras", new Color(0.10f, 0.13f, 0.045f), new Color(0.44f, 0.47f, 0.19f));
            Bau.Gras("Gras vorn", new Vector2(-4f, -4f), new Vector2(76f, 66f), gras, Hoehe, (x, z) => Bewuchs(x, z) > 0.4f, 28f, 0.2f);
            Bau.Streuen("Grasbüschel", Rep.Sorten("grasbueschel_kurz"), new Vector2(-4f, -2f), new Vector2(76f, 66f), 0.7f,
                Hoehe, (x, z) => Bewuchs(x, z) * 0.85f, 0.75f, 1.35f, 0.01f, 0.7f, false, 3);
            Bau.Streuen("Hohes Gras", Rep.Sorten("grasbueschel_hoch"), new Vector2(-4f, -2f), new Vector2(76f, 66f), 1.1f,
                Hoehe, (x, z) => Bewuchs(x, z) * Stufe(0.5f, 0.7f, Fleck(x, z, 0.12f, 71f)), 0.7f, 1.2f, 0.01f, 0.5f, false, 4);
            Bau.Streuen("Löwenzahn", Rep.Sorten("loewenzahn"), new Vector2(0f, -4f), new Vector2(46f, 44f), 1.8f,
                Hoehe, (x, z) => Bewuchs(x, z) * Stufe(0.55f, 0.72f, Fleck(x, z, 0.16f, 91f)) * 0.7f, 0.8f, 1.2f, 0f, 0.6f, false, 5);
            // Kräuter wachsen am dichtesten dort, wo Mauern und Steine Schatten werfen.
            Bau.Streuen("Wegerich", Rep.Sorten("wegerich"), new Vector2(0f, 3f), new Vector2(30f, 34f), 1.5f,
                Hoehe, (x, z) => Bewuchs(x, z) * Stufe(0.45f, 0.65f, Fleck(x, z, 0.2f, 113f)) * 0.6f, 0.8f, 1.3f, 0f, 0.6f, false, 6);
        }

        /// <summary>Wie dicht es hier wächst (0 bis 1): nichts auf Weg und Stufen, wenig im Hof und unter Bäumen.</summary>
        static float Bewuchs(float x, float z)
        {
            if (Mathf.Abs(x) < 6f && z > 11.4f && z < 21.6f) return 0f; // Stufen
            float fleck = Fleck(x, z, 0.17f, 8f);
            bool imHof = Mathf.Abs(x) < 10f && z > -7f && z < 22f;
            float dicht = imHof ? Stufe(0.42f, 0.66f, fleck) : Stufe(0.12f, 0.34f, fleck);
            return dicht * (1f - Pfad(x, z)) * (1f - 0.85f * Wald(x, z));
        }

        static Vector3 AmBoden(float x, float z, float tiefer = 0f)
        {
            return new Vector3(x, Hoehe(x, z) - tiefer, z);
        }

        static void Weg()
        {
            Transform gruppe = Bau.Gruppe("Weg");
            var zufall = new System.Random(7);
            float Z(float a, float b) => a + (b - a) * (float)zufall.NextDouble();
            for (float z = -24f; z < 11.4f; z += 1.12f)
            {
                float mitte = Z(-0.12f, 0.12f);
                for (int seite = -1; seite <= 1; seite += 2)
                {
                    if (zufall.NextDouble() < 0.16) continue; // fehlende Platte
                    // Wenige feste Größen: So teilen sich die Platten ihre Netze.
                    var groesse = new Vector3(new[] { 1.05f, 1.2f, 1.32f }[zufall.Next(3)], 0.2f, zufall.Next(2) == 0 ? 0.92f : 1.02f);
                    float x = mitte + seite * 0.71f;
                    Quaternion lage = Quaternion.Euler(Z(-1.6f, 1.6f), Z(-4f, 4f) + (zufall.Next(2) == 0 ? 0f : 180f), Z(-1.6f, 1.6f));
                    Bau.Quader("Platte", AmBoden(x, z, Z(0.145f, 0.185f)), groesse, platten, lage, 0.035f, gruppe);
                }
            }
        }

        // ---------- Bauwerk ----------

        static void Tor()
        {
            Transform gruppe = Bau.Gruppe("Tor");
            const float z = -7f, weite = 1.6f, kaempfer = 2.9f;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (weite + 0.6f);
                Bau.Quader("Sockel", new Vector3(x, -0.3f, z), new Vector3(1.5f, 0.75f, 1.35f), stein, 0f, 0.05f, gruppe);
                // Pfeiler aus Lagen, jede ein wenig anders gedreht: die Fugen fangen Licht.
                for (int i = 0; i < 4; i++)
                    Bau.Quader("Pfeiler", new Vector3(x + (i % 2 == 0 ? 0.008f : -0.008f), 0.45f + i * 0.5575f, z), new Vector3(1.2f, 0.555f, 1.05f), stein, i % 2 * 180f, 0.03f, gruppe);
                Bau.Quader("Kämpfer", new Vector3(x, kaempfer - 0.22f, z), new Vector3(1.42f, 0.22f, 1.25f), stein, 0f, 0.03f, gruppe);
            }
            const int steine = 11;
            for (int i = 0; i < steine; i++)
            {
                float w = (i + 0.5f) / steine * 180f;
                Quaternion lage = Quaternion.Euler(0f, 0f, w - 90f);
                bool schluss = i == steine / 2;
                var groesse = new Vector3(0.545f, schluss ? 0.86f : 0.68f, schluss ? 1.12f : 1f);
                Bau.Quader("Bogenstein", new Vector3(0f, kaempfer, z) + lage * Vector3.up * weite, groesse, stein, lage * Quaternion.Euler(0f, i % 2 * 180f, 0f), 0.025f, gruppe);
            }
            // Zweiter Ring, um einen halben Stein versetzt: füllt die Fugen, damit kein Himmel durchscheint.
            for (int i = 0; i < steine - 1; i++)
            {
                Quaternion lage = Quaternion.Euler(0f, 0f, (i + 1f) / steine * 180f - 90f);
                Bau.Quader("Bogenfüllung", new Vector3(0f, kaempfer, z) + lage * Vector3.up * (weite + 0.03f), new Vector3(0.4f, 0.6f, 0.92f), stein, lage, 0.01f, gruppe);
            }
            // Mauern, nach außen immer weiter zerfallen.
            Mauer(gruppe, new Vector3(-2.78f, 0f, z), Vector3.left, 11, 3.1f, 2.9f, 1.9f, 0.8f, 0.3f);
            Mauer(gruppe, new Vector3(2.78f, 0f, z), Vector3.right, 12, 3f, 2.3f, 1.1f, 0.4f);
        }

        /// <summary>Verfallene Mauer: eine Höhe alle 2 m, dazwischen fließend mit gebrochener Krone. Schutt am Fuß.</summary>
        static void Mauer(Transform gruppe, Vector3 anfang, Vector3 richtung, int keim, params float[] hoehen)
        {
            const float unter = 0.4f;
            float lang = (hoehen.Length - 1) * 2f;
            Vector3 fuss = anfang + Vector3.down * unter;
            float Krone(float m)
            {
                float t = Mathf.Clamp(m / 2f, 0f, hoehen.Length - 1.001f);
                return Mathf.Lerp(hoehen[(int)t], hoehen[(int)t + 1], Stufe(0.25f, 0.75f, t % 1f));
            }
            Bau.Mauer("Mauer", fuss, fuss + richtung * lang, m => unter + Krone(m), 0.75f, wand, 0.17f, keim, gruppe);

            var zufall = new System.Random(keim);
            // Lose Steine stecken in der Krone und brechen die Treppenform.
            for (float m = 0.3f; m < lang - 0.3f; m += 0.34f + (float)zufall.NextDouble() * 0.3f)
            {
                float g = zufall.Next(2) == 0 ? 0.42f : 0.56f;
                Bau.Fels("Kronenstein", anfang + richtung * m + Vector3.up * (Krone(m) - 0.3f), new Vector3(g, 0.46f, 0.7f), wand, 60 + zufall.Next(4), Mathf.Atan2(-richtung.z, richtung.x) * Mathf.Rad2Deg + zufall.Next(-14, 15), gruppe);
            }
            Vector3 quer = Vector3.Cross(Vector3.up, richtung);
            for (int i = 0; i < lang * 2.2f; i++)
            {
                float m = (float)zufall.NextDouble() * lang, seite = zufall.Next(2) == 0 ? -1f : 1f, g = new[] { 0.18f, 0.27f, 0.4f }[zufall.Next(3)];
                Vector3 ort = anfang + richtung * m + quer * (seite * (0.45f + (float)zufall.NextDouble() * 0.75f));
                Bau.Fels("Bruchstein", AmBoden(ort.x, ort.z, g * 0.2f), new Vector3(g * 1.35f, g * 0.8f, g), platten, 30 + zufall.Next(5), zufall.Next(360), gruppe);
            }
        }

        static void Hof()
        {
            Transform gruppe = Bau.Gruppe("Hof");
            float[] links = { 4.2f, 4.2f, 1.7f, 4.2f }, rechts = { 4.2f, 0.8f, 4.2f, 2.9f };
            for (int i = 0; i < 4; i++)
            {
                float z = -2.4f + i * 4.2f;
                Saeule(gruppe, new Vector3(-5.2f, 0f, z), links[i], i);
                Saeule(gruppe, new Vector3(5.2f, 0f, z), rechts[i], i + 4);
            }
            // Gebälk, wo links zwei ganze Säulen stehen.
            Bau.Quader("Gebälk", new Vector3(-5.2f, 4.78f, -0.3f), new Vector3(0.85f, 0.42f, 5.3f), stein, 0f, 0.04f, gruppe);
            Bau.Quader("Gesims", new Vector3(-5.2f, 5.2f, -0.25f), new Vector3(1.12f, 0.2f, 5.15f), stein, 0f, 0.05f, gruppe);

            // Umgestürzte Säule rechts, liegt in Trommeln zerbrochen im Hof.
            float[] weg = { 0f, 1.0f, 2.12f };
            for (int i = 0; i < 3; i++)
            {
                Quaternion liegend = Quaternion.Euler(0f, 28f + (i - 1) * 9f, 0f) * Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, i * 70f, 0f);
                GameObject trommel = Bau.Zylinder("Gestürzte Säule", Vector3.zero, 0.42f, 0.94f, stein, 0.41f, 36, gruppe);
                float x = 6.55f + weg[i] * 0.47f, z = -3.6f + weg[i] * 0.88f;
                trommel.transform.SetPositionAndRotation(AmBoden(x, z) + Vector3.up * 0.33f, liegend);
            }

            // Seitenmauern: links geschlossen, rechts eine Lücke fürs Licht und den Blick.
            Mauer(gruppe, new Vector3(-10.4f, 0f, -5.4f), Vector3.forward, 21, 1.4f, 2.7f, 3.5f, 3.3f, 2.3f, 1.3f, 3.1f, 2.2f, 0.9f, 0.3f);
            Mauer(gruppe, new Vector3(9.8f, 0f, 5.6f), Vector3.forward, 22, 0.5f, 2.6f, 3.3f, 1.7f, 0.4f);
        }

        /// <summary>Säule aus Trommeln mit schmalen Fugen; ganze Säulen tragen ein Kapitell.</summary>
        static void Saeule(Transform gruppe, Vector3 fuss, float hoehe, int nummer)
        {
            Bau.Quader("Säulenfuß", fuss + Vector3.down * 0.25f, new Vector3(1.15f, 0.45f, 1.15f), stein, nummer * 90f, 0.04f, gruppe);
            Bau.Zylinder("Säulenwulst", fuss + Vector3.up * 0.2f, 0.52f, 0.14f, stein, 0.46f, 36, gruppe);
            float schaft = hoehe >= 4f ? hoehe - 0.3f : hoehe;
            int trommeln = Mathf.Max(1, Mathf.RoundToInt(schaft / 0.98f));
            float hoch = schaft / trommeln;
            Bau.Zylinder("Säulenkern", fuss + Vector3.up * 0.34f, 0.39f, schaft - 0.02f, stein, 0.37f - 0.014f * hoehe, 36, gruppe);
            for (int i = 0; i < trommeln; i++)
            {
                float r1 = 0.42f - 0.014f * hoch * i, r2 = r1 - 0.014f * hoch;
                GameObject t = Bau.Zylinder("Säulentrommel", fuss + Vector3.up * (0.34f + i * hoch), r1, hoch - 0.018f, stein, r2, 36, gruppe);
                t.transform.localRotation = Quaternion.Euler(0f, (nummer * 53 + i * 97) % 360, 0f);
            }
            if (hoehe < 4f)
            {
                // Abgebrochen: ein schräger Rest sitzt obenauf.
                GameObject bruch = Bau.Fels("Bruchfläche", fuss + Vector3.up * (0.34f + schaft - 0.13f), new Vector3(0.74f, 0.34f, 0.72f), stein, 40 + nummer, nummer * 77f, gruppe);
                bruch.transform.localRotation *= Quaternion.Euler(6f, 0f, 4f);
                return;
            }
            Bau.Zylinder("Kapitell", fuss + Vector3.up * (0.34f + hoehe - 0.3f), 0.38f, 0.3f, stein, 0.55f, 36, gruppe);
            Bau.Quader("Kapitellplatte", fuss + Vector3.up * (0.34f + hoehe), new Vector3(1.15f, 0.24f, 1.15f), stein, nummer * 90f, 0.03f, gruppe);
        }

        static void Stufen(out Transform ziel, out Light zielLicht)
        {
            Transform gruppe = Bau.Gruppe("Stufen");
            const int stufen = 5;
            const float hoch = 0.24f;
            for (int i = 0; i < stufen; i++)
            {
                float vorn = 12f + i * 0.5f, hinten = 21f, breit = 10.4f - i * 0.5f;
                // Je Stufe drei Blöcke mit versetzten Fugen statt einer Platte.
                float[] teile = i % 2 == 0 ? new[] { 0.31f, 0.38f, 0.31f } : new[] { 0.40f, 0.27f, 0.33f };
                float x = -breit * 0.5f;
                foreach (float t in teile)
                {
                    float b = breit * t;
                    Bau.Quader("Stufe", new Vector3(x + b * 0.5f, i * hoch - (i == 0 ? 0.3f : 0f), (vorn + hinten) * 0.5f),
                        new Vector3(b - 0.012f, hoch + (i == 0 ? 0.3f : 0f), hinten - vorn), stein, 0f, 0.03f, gruppe);
                    x += b;
                }
            }
            const float oben = stufen * hoch;
            Bau.Quader("Pfeilerfuß", new Vector3(0f, oben, 17.8f), new Vector3(1.9f, 0.3f, 1.9f), stein, 0f, 0.05f, gruppe);
            Bau.Quader("Pfeilersockel", new Vector3(0f, oben + 0.3f, 17.8f), new Vector3(1.5f, 0.5f, 1.5f), stein, 90f, 0.05f, gruppe);
            // Der hohe Pfeiler ist von überall zu sehen und zeigt, wohin es geht.
            GameObject pfeiler = Bau.Zylinder("Pfeiler", new Vector3(0f, oben + 0.8f, 17.8f), 0.72f, 5.7f, stein, 0.46f, 4, gruppe);
            pfeiler.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            GameObject spitze = Bau.Zylinder("Pfeilerspitze", new Vector3(0f, oben + 6.5f, 17.8f), 0.46f, 0.7f, stein, 0.02f, 4, gruppe);
            spitze.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            Bau.Quader("Leuchtband", new Vector3(0f, oben + 4.3f, 17.8f), new Vector3(0.83f, 0.07f, 0.83f), kristall, 0f, 0.01f, gruppe);

            for (int s = -1; s <= 1; s += 2)
            {
                var ort = new Vector3(s * 3.3f, oben, 15.2f);
                Bau.Zylinder("Schalenfuß", ort, 0.2f, 0.85f, metall, 0.09f, 20, gruppe);
                Bau.Zylinder("Feuerschale", ort + Vector3.up * 0.8f, 0.16f, 0.3f, metall, 0.46f, 28, gruppe);
                Bau.Zylinder("Glut", ort + Vector3.up * 1.03f, 0.36f, 0.1f, glut, 0.28f, 20, gruppe);
                Bau.Lampe("Feuerlicht", ort + Vector3.up * 1.5f, 45000f, 1900f, 9f).transform.SetParent(gruppe, true);
            }

            ziel = Bau.Gruppe("Ziel", gruppe);
            ziel.position = new Vector3(0f, oben, 16.2f);
            zielLicht = Bau.Lampe("Ziellicht", new Vector3(0f, oben + 2.6f, 16.3f), 160000f, 8500f, 14f);
            zielLicht.transform.SetParent(gruppe, true);
        }

        // ---------- Wald und Felsen ----------

        static void Umland()
        {
            Transform gruppe = Bau.Gruppe("Umland");
            // Große Steine rahmen den Weg am Anfang.
            Stein(gruppe, -4.6f, -15.2f, new Vector3(2.6f, 1.9f, 2.1f), 3, 20f);
            Stein(gruppe, -6.1f, -13.4f, new Vector3(1.4f, 0.9f, 1.2f), 4, 100f);
            Stein(gruppe, 5.4f, -17.6f, new Vector3(3.2f, 2.5f, 2.4f), 5, 60f);
            Stein(gruppe, 7.6f, -15.9f, new Vector3(1.3f, 0.8f, 1.5f), 6, 10f);
            Stein(gruppe, 12.6f, -1.5f, new Vector3(2.2f, 1.5f, 1.8f), 7, 200f);

            // Einzelne Säulen in der Ferne geben dem Ort Größe.
            int fern = 20;
            foreach (Vector3 s in new[] { new Vector3(-21f, 4.2f, 21f), new Vector3(18f, 1.9f, 25f), new Vector3(20f, 3.4f, 15f) })
                Saeule(gruppe, AmBoden(s.x, s.z, 0.1f), s.y, fern++);

            var mitte = new Vector2(0f, 3f);
            Bau.Streuen("Fichten", Rep.Sorten("fichte_mittel"), mitte, new Vector2(230f, 230f), 5.4f, Hoehe,
                (x, z) => Wald(x, z) * Mathf.Lerp(0.85f, 0.5f, Stufe(50f, 110f, Abstand(x, z))), 0.8f, 1.3f, 0.12f, 0f, true, 11);
            Bau.Streuen("Alte Fichten", Rep.Sorten("fichte_gross"), mitte, new Vector2(200f, 200f), 13f, Hoehe,
                (x, z) => Stufe(0.6f, 1f, Wald(x, z)) * 0.55f, 0.8f, 1.05f, 0.15f, 0f, true, 15);
            Bau.Streuen("Junge Fichten", Rep.Sorten("fichte_jung"), mitte, new Vector2(110f, 110f), 3.4f, Hoehe,
                (x, z) => Stufe(0.05f, 0.45f, Wald(x, z)) * (1f - 0.6f * Wald(x, z)) * 0.6f, 0.7f, 1.4f, 0.05f, 0f, true, 12);
            Bau.Streuen("Büsche", Rep.Sorten("busch_laub"), mitte, new Vector2(90f, 90f), 6f, Hoehe,
                (x, z) => Stufe(0.05f, 0.3f, Wald(x, z)) * (1f - Wald(x, z)) * Stufe(0.45f, 0.6f, Fleck(x, z, 0.11f, 83f)), 0.5f, 0.95f, 0.08f, 0.2f, true, 16);
            Bau.Streuen("Farn", Rep.Sorten("farn"), mitte, new Vector2(84f, 84f), 1.25f, Hoehe,
                (x, z) => Stufe(0.1f, 0.6f, Wald(x, z)) * Stufe(0.42f, 0.6f, Fleck(x, z, 0.14f, 23f)), 0.8f, 1.5f, 0.02f, 0.4f, false, 13);
            Bau.Streuen("Moosfelsen", Rep.Sorten("fels_moos_klein", fest: true), mitte, new Vector2(120f, 120f), 5.5f, Hoehe,
                (x, z) => (Abstand(x, z) > 17f && Mathf.Abs(x) > 4f ? 1f : 0f) * Stufe(0.5f, 0.72f, Fleck(x, z, 0.09f, 63f)) * 0.75f, 0.6f, 1.6f, 0.12f, 0.6f, true, 14);
            Bau.Streuen("Äste", Rep.Sorten("aeste_boden"), mitte, new Vector2(80f, 80f), 3.2f, Hoehe,
                (x, z) => Stufe(0.2f, 0.7f, Wald(x, z)) * 0.5f, 0.8f, 1.3f, 0.02f, 0.8f, false, 17);

            // Von Hand gesetzt: gestürzte Stämme, Wurzelstock und Stumpf am Weg, Farn an den Mauern, eine Fichte für lange Schatten.
            GameObject[] stamm = Rep.Sorten("totholz", fest: true), stumpf = Rep.Sorten("baumstumpf", fest: true);
            Bau.Lege("Toter Stamm", stamm[0], -9.5f, -12.2f, Hoehe, 24f, 1f, 0.1f, gruppe);
            Bau.Lege("Toter Stamm", stamm[stamm.Length - 1], 19f, 3.5f, Hoehe, 35f, 1.1f, 0.1f, gruppe);
            Bau.Setze("Wurzelstock", Rep.Sorten("wurzelstock", fest: true)[0], AmBoden(-14.5f, -16.5f, 0.12f), 130f, 1f, gruppe);
            Bau.Setze("Stumpf", stumpf[0], AmBoden(6.4f, -11.6f, 0.06f), 70f, 1f, gruppe);
            GameObject[] farn = Rep.Sorten("farn"), nessel = Rep.Sorten("brennnessel");
            var orte = new[] { new Vector2(-9.7f, 2.2f), new Vector2(-9.6f, 3.1f), new Vector2(-9.5f, 9.4f), new Vector2(8.9f, 8.8f), new Vector2(9f, 9.6f), new Vector2(-3.9f, -6.2f), new Vector2(4.4f, -8f), new Vector2(-5.9f, -14.3f), new Vector2(6.9f, -16.6f), new Vector2(-8.6f, -11.4f), new Vector2(6.2f, 13.2f), new Vector2(-6.1f, 13.6f) };
            for (int i = 0; i < orte.Length; i++)
            {
                GameObject[] art = i % 3 == 2 ? nessel : farn;
                Bau.Setze("Kraut", art[i % art.Length], AmBoden(orte[i].x, orte[i].y, 0.02f), i * 67f, 1f + i % 3 * 0.18f, gruppe);
            }
            Bau.Setze("Fichte", Rep.Sorten("fichte_mittel")[0], AmBoden(-12f, -33f, 0.1f), 24f, 0.9f, gruppe);
        }

        static void Stein(Transform gruppe, float x, float z, Vector3 groesse, int keim, float drehung)
        {
            // Vorlagen räumt das Werkzeug nach dem Bauplan weg, dann neu holen.
            if (felsen == null || felsen[0] == null) felsen = Rep.Sorten("fels_moos", fest: true);
            GameObject f = felsen[keim % felsen.Length];
            var netz = f.GetComponentInChildren<MeshFilter>(true);
            Vector3 m = Vector3.Scale(netz.sharedMesh.bounds.size, netz.transform.lossyScale);
            Bau.Setze("Stein", f, AmBoden(x, z, groesse.y * 0.16f), drehung, groesse.x / Mathf.Max(0.1f, m.x, m.y, m.z), gruppe);
        }

        static GameObject[] felsen;

        /// <summary>Was die Zeit hinterlässt: Moos und Läufer an den Mauern, Laub und Risse am Boden, Ruß an den Feuerschalen.</summary>
        static void Spuren()
        {
            Transform gruppe = Bau.Gruppe("Spuren");
            // von → bis läuft von links nach rechts, wenn man vor der Fläche steht.
            Rep.Verwittern("Tormauer links", new Vector3(-6.8f, 0f, -7.38f), new Vector3(-2.8f, 0f, -7.38f), 1.8f, 0.6f, 3, true, gruppe);
            Rep.Verwittern("Tormauer rechts", new Vector3(2.8f, 0f, -7.38f), new Vector3(7.2f, 0f, -7.38f), 1.5f, 0.6f, 4, true, gruppe);
            Rep.Verwittern("Seitenmauer", new Vector3(-10.02f, 0f, -3.4f), new Vector3(-10.02f, 0f, 9f), 2.2f, 0.6f, 5, true, gruppe);
            // Stärke 0: Ölflecken, Reifenspuren und Asphaltrisse gehören nicht in eine Waldruine, nur das Laub.
            Rep.BodenSchmutz("Hofboden", new Vector2(0f, 4f), new Vector2(16f, 15f), 0f, 0f, true, Hoehe, null, 6, gruppe);
            for (int s = -1; s <= 1; s += 2)
                Rep.Aufkleber("brandfleck_boden", new Vector3(s * 3.3f, 1.2f, 15.2f), Vector3.down, 1.5f, s * 40f, 0.7f, eltern: gruppe);
        }

        // ---------- Spiel ----------

        static void Figur(Transform ziel, Light zielLicht)
        {
            var go = new GameObject("Spielfigur");
            go.transform.position = AmBoden(0f, -21f) + Vector3.up * 0.1f;
            var koerper = go.AddComponent<CharacterController>();
            koerper.height = 1.8f;
            koerper.radius = 0.35f;
            koerper.center = new Vector3(0f, 0.9f, 0f);
            koerper.stepOffset = 0.35f;
            koerper.slopeLimit = 50f;
            var figur = go.AddComponent<Spielfigur>();
            Vector3 auge = go.transform.position + Vector3.up * 1.66f;
            figur.kamera = Bau.Kamera(auge, auge + Vector3.forward, 60f, go.transform);

            var spiel = new GameObject("Spiel").AddComponent<Spiel>();
            spiel.figur = figur;
            spiel.ziel = ziel;
            spiel.zielLicht = zielLicht;
            // In dieser Reihenfolge läuft auch der Autopilot der Hub-Prüfung.
            Vector2[] orte =
            {
                new Vector2(1.1f, -12.5f), // vor dem Tor
                new Vector2(-2.6f, 8.6f), // im Hof
                new Vector2(-7.8f, 1.8f), // hinter der linken Säulenreihe
                new Vector2(7.4f, 3.2f), // rechts an der Mauerlücke
                new Vector2(13.5f, 1.4f), // draußen beim großen Stein
            };
            spiel.leuchtsteine = new Transform[orte.Length];
            for (int i = 0; i < orte.Length; i++) spiel.leuchtsteine[i] = Leuchtstein(orte[i]);
        }

        static Transform Leuchtstein(Vector2 ort)
        {
            Transform stein = Bau.Gruppe("Leuchtstein");
            stein.position = AmBoden(ort.x, ort.y) + Vector3.up * 1.05f;
            // Schlanker Doppelkegel, vierkantig wie ein Kristall.
            for (int s = 0; s < 2; s++)
            {
                GameObject h = Bau.Zylinder("Hälfte", Vector3.zero, 0.15f, s == 0 ? 0.36f : 0.22f, kristall, 0.004f, 4, stein, false);
                h.transform.localRotation = Quaternion.Euler(s * 180f, 0f, 0f);
                Object.DestroyImmediate(h.GetComponent<Collider>());
            }
            Bau.Lampe("Schein", stein.position, 30000f, 9500f, 5f).transform.SetParent(stein, true);
            return stein;
        }
    }
}
