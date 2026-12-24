using Basis.Hub.Editor;
using UnityEngine;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.__NAMENSRAUM__
{
    /// <summary>
    /// Baut die Szene per Code. Nach Änderungen im Hub "Bauen" oder in Unity "Hub > Szene neu bauen".
    /// Ort: Ruine eines Säulenhofs auf einer Wiese, tiefe Sonne von links hinten.
    /// Maße in Metern, X = Ost, Z = Nord. Der Weg führt von Süden durch den Torbogen zu den Stufen mit dem Pfeiler.
    /// </summary>
    public static class Bauplan
    {
        static Material boden, wand, fels, metall, glut, kristall;

        [HubSzene("__SLUG__")]
        public static void Baue()
        {
            // Kachelgröße = scale_m des Materials in assets/library/library.json.
            boden = Bau.Material("Boden", "Texturen/boden", 2f, 0.85f);
            wand = Bau.Material("Wand", "Texturen/wand", 2f, 0.9f);
            // Ordner Texturen/fels ist freiwillig. Ohne ihn sind die Findlinge einfarbig.
            fels = Bau.Vorhanden("Texturen/fels")
                ? Bau.Material("Fels", "Texturen/fels", 2.7f, 0.8f)
                : Bau.Farbe("Fels", new Color(0.27f, 0.25f, 0.215f), 0.18f);
            metall = Bau.Farbe("Dunkles Metall", new Color(0.09f, 0.08f, 0.075f), 0.55f, 1f);
            glut = Bau.Farbe("Glut", new Color(1f, 0.42f, 0.12f), 0.2f, 0f, 14000f);
            kristall = Bau.Farbe("Leuchtstein", new Color(0.35f, 0.85f, 1f), 0.85f, 0f, 9000f);

            Bau.Sonne(hoehe: 15f, richtung: 238f);
            Bau.Himmel(new HimmelWerte { nebelSicht = 260f, nebelHoehe = 30f });

            Gelaende();
            Weg();
            Tor();
            Hof();
            Stufen(out Transform ziel, out Light zielLicht);
            Umland();

            Bau.Reflexionssonde("Spiegelung Hof", new Vector3(0f, 2.5f, 5f), new Vector3(26f, 12f, 30f));
            Figur(ziel, zielLicht);

            Bau.FotoPunkt("Weg zum Tor", new Vector3(-3.4f, Hoehe(-3.4f, -19f) + 1.5f, -19f), new Vector3(0.6f, 2.3f, -4f));
            Bau.FotoPunkt("Säulenhof", new Vector3(8.7f, 2f, -5.5f), new Vector3(-2f, 2f, 11f));
            Bau.FotoPunkt("Gegen die Sonne", new Vector3(1.9f, 2.9f, 15.3f), new Vector3(-4.6f, 1.6f, -2f));
        }

        // ---------- Gelände ----------

        /// <summary>Höhe des Bodens. Der Hof ist fast eben, außen steigen Hügel an und verdecken den Rand der Welt.</summary>
        static float Hoehe(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + (z - 3f) * (z - 3f));
            float h = (Mathf.PerlinNoise(x * 0.33f + 40f, z * 0.33f + 40f) - 0.5f) * 0.10f;
            h += (Mathf.PerlinNoise(x * 0.06f + 13f, z * 0.06f + 7f) - 0.5f) * 3f * Stufe(20f, 45f, r);
            h += (Mathf.PerlinNoise(x * 0.018f + 3f, z * 0.018f + 21f) - 0.35f) * 24f * Stufe(32f, 95f, r);
            return h + 9f * Stufe(75f, 125f, r);
        }

        static float Stufe(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static void Gelaende()
        {
            Bau.Boden("Wiese", 270f, 270f, boden, Hoehe, 2f);
            Material gras = Bau.GrasMaterial("Gras", new Color(0.07f, 0.10f, 0.03f), new Color(0.42f, 0.46f, 0.17f));
            Bau.Gras("Gras vorn", new Vector2(0f, -4f), new Vector2(60f, 62f), gras, Hoehe, Bewachsen, 14f, 0.27f);
        }

        static bool Bewachsen(float x, float z)
        {
            if (Mathf.Abs(x) < 1.9f && z < 13f) return false; // Weg
            if (Mathf.Abs(x) < 6.5f && z > 11.5f && z < 22f) return false; // Stufen
            float fleck = Mathf.PerlinNoise(x * 0.17f + 8f, z * 0.17f + 3f);
            bool imHof = Mathf.Abs(x) < 10f && z > -7f && z < 22f;
            return fleck > (imHof ? 0.52f : 0.24f);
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
                    if (zufall.NextDouble() < 0.1) continue; // fehlende Platte
                    // Wenige feste Größen: So teilen sich die Platten ihre Netze.
                    var groesse = new Vector3(zufall.Next(2) == 0 ? 1.2f : 1.35f, 0.16f, zufall.Next(2) == 0 ? 0.98f : 1.04f);
                    float x = mitte + seite * 0.71f;
                    Quaternion lage = Quaternion.Euler(Z(-1.2f, 1.2f), Z(-3f, 3f), Z(-1.2f, 1.2f));
                    Bau.Quader("Platte", AmBoden(x, z, 0.11f), groesse, wand, lage, 0.03f, gruppe);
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
                Bau.Quader("Sockel", new Vector3(x, -0.3f, z), new Vector3(1.5f, 0.75f, 1.35f), wand, 0f, 0.05f, gruppe);
                Bau.Quader("Pfeiler", new Vector3(x, 0.45f, z), new Vector3(1.2f, kaempfer - 0.67f, 1.05f), wand, 0f, 0.035f, gruppe);
                Bau.Quader("Kämpfer", new Vector3(x, kaempfer - 0.22f, z), new Vector3(1.42f, 0.22f, 1.25f), wand, 0f, 0.03f, gruppe);
            }
            const int steine = 11;
            for (int i = 0; i < steine; i++)
            {
                float w = (i + 0.5f) / steine * 180f;
                Quaternion lage = Quaternion.Euler(0f, 0f, w - 90f);
                bool schluss = i == steine / 2;
                var groesse = new Vector3(0.545f, schluss ? 0.86f : 0.68f, schluss ? 1.12f : 1f);
                Bau.Quader("Bogenstein", new Vector3(0f, kaempfer, z) + lage * Vector3.up * weite, groesse, wand, lage, 0.025f, gruppe);
            }
            // Zweiter Ring, um einen halben Stein versetzt: füllt die Fugen, damit kein Himmel durchscheint.
            for (int i = 0; i < steine - 1; i++)
            {
                Quaternion lage = Quaternion.Euler(0f, 0f, (i + 1f) / steine * 180f - 90f);
                Bau.Quader("Bogenfüllung", new Vector3(0f, kaempfer, z) + lage * Vector3.up * (weite + 0.03f), new Vector3(0.4f, 0.6f, 0.92f), wand, lage, 0.01f, gruppe);
            }
            // Mauern, nach außen immer weiter zerfallen.
            Mauer(gruppe, new Vector3(-2.78f, 0f, z), Vector3.left, 3.6f, 3.1f, 2.0f, 0.8f);
            Mauer(gruppe, new Vector3(2.78f, 0f, z), Vector3.right, 3.5f, 2.5f, 1.1f);
        }

        /// <summary>Reihe von Mauerstücken, eine Höhe je Stück. 2 m breit wie die Texturkachel, so läuft das Muster durch.</summary>
        static void Mauer(Transform gruppe, Vector3 anfang, Vector3 richtung, params float[] hoehen)
        {
            const float breite = 2f, dicke = 0.75f, unter = 0.35f;
            float drehung = Mathf.Abs(richtung.x) > 0.5f ? 0f : 90f;
            for (int i = 0; i < hoehen.Length; i++)
            {
                Vector3 ort = anfang + richtung * ((i + 0.5f) * breite) + Vector3.down * unter;
                Bau.Quader("Mauer", ort, new Vector3(breite, hoehen[i] + unter, dicke), wand, drehung, 0.012f, gruppe);
                if (hoehen[i] > 3f) // Deckplatte, wo die Mauer noch ganz ist
                    Bau.Quader("Deckplatte", ort + Vector3.up * (hoehen[i] + unter), new Vector3(breite + 0.04f, 0.14f, dicke + 0.2f), wand, drehung, 0.03f, gruppe);
                else if (i > 0) // lose Steine auf der höheren Seite brechen die Treppenform
                {
                    float hin = hoehen[i - 1] > hoehen[i] ? -1f : 1f;
                    Vector3 kante = ort + Vector3.up * (hoehen[i] + unter - 0.01f) + richtung * (hin * 0.55f);
                    Bau.Quader("Reststein", kante, new Vector3(0.88f, 0.34f, dicke - 0.06f), wand, drehung, 0.04f, gruppe);
                    if (i % 2 == 1) Bau.Quader("Reststein", kante + Vector3.up * 0.33f + richtung * (hin * 0.16f), new Vector3(0.5f, 0.27f, dicke - 0.14f), wand, drehung + 4f, 0.04f, gruppe);
                }
            }
        }

        static void Hof()
        {
            Transform gruppe = Bau.Gruppe("Hof");
            float[] links = { 4.2f, 4.2f, 1.7f, 4.2f }, rechts = { 4.2f, 0.8f, 4.2f, 2.9f };
            for (int i = 0; i < 4; i++)
            {
                float z = -2.4f + i * 4.2f;
                Saeule(gruppe, new Vector3(-5.2f, 0f, z), links[i]);
                Saeule(gruppe, new Vector3(5.2f, 0f, z), rechts[i]);
            }
            // Gebälk, wo links zwei ganze Säulen stehen.
            Bau.Quader("Gebälk", new Vector3(-5.2f, 4.78f, -0.3f), new Vector3(0.85f, 0.55f, 5.3f), wand, 0f, 0.04f, gruppe);

            // Umgestürzte Säule rechts, liegt schräg im Hof.
            Quaternion liegend = Quaternion.Euler(0f, 28f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            GameObject trommel = Bau.Zylinder("Gestürzte Säule", Vector3.zero, 0.42f, 2.7f, wand, 0.4f, 28, gruppe);
            trommel.transform.SetPositionAndRotation(new Vector3(6.7f, 0.36f, -3.4f), liegend);

            // Seitenmauern: links geschlossen, rechts eine Lücke fürs Licht und den Blick.
            Mauer(gruppe, new Vector3(-10.4f, 0f, -5.4f), Vector3.forward, 1.6f, 2.9f, 3.5f, 3.5f, 2.3f, 1.5f, 3.4f, 2.2f, 0.9f);
            Mauer(gruppe, new Vector3(9.8f, 0f, 5.6f), Vector3.forward, 2.4f, 3.3f, 1.7f);

            // Bruchstücke am Fuß der Mauern.
            var zufall = new System.Random(21);
            for (int i = 0; i < 16; i++)
            {
                float seite = i % 2 == 0 ? -1f : 1f, x = seite * (6.6f + (float)zufall.NextDouble() * 2.4f), z = -5.5f + (float)zufall.NextDouble() * 18f;
                float g = i % 4 == 0 ? 0.55f : 0.32f;
                Quaternion lage = Quaternion.Euler(zufall.Next(-18, 18), zufall.Next(360), zufall.Next(-18, 18));
                Bau.Quader("Bruchstück", AmBoden(x, z, 0.1f), new Vector3(g * 1.5f, g * 0.8f, g), wand, lage, 0.05f, gruppe);
            }
        }

        static void Saeule(Transform gruppe, Vector3 fuss, float hoehe)
        {
            Bau.Quader("Säulenfuß", fuss + Vector3.down * 0.25f, new Vector3(1.15f, 0.45f, 1.15f), wand, 0f, 0.04f, gruppe);
            Bau.Zylinder("Säulenwulst", fuss + Vector3.up * 0.2f, 0.52f, 0.14f, wand, 0.46f, 28, gruppe);
            Bau.Zylinder("Säule", fuss + Vector3.up * 0.34f, 0.42f, hoehe, wand, 0.42f - 0.014f * hoehe, 28, gruppe);
            if (hoehe < 4f) return;
            Bau.Zylinder("Kapitell", fuss + Vector3.up * (0.34f + hoehe - 0.3f), 0.38f, 0.3f, wand, 0.55f, 28, gruppe);
            Bau.Quader("Kapitellplatte", fuss + Vector3.up * (0.34f + hoehe), new Vector3(1.15f, 0.24f, 1.15f), wand, 0f, 0.03f, gruppe);
        }

        static void Stufen(out Transform ziel, out Light zielLicht)
        {
            Transform gruppe = Bau.Gruppe("Stufen");
            const int stufen = 5;
            const float hoch = 0.24f;
            for (int i = 0; i < stufen; i++)
            {
                float vorn = 12f + i * 0.5f, hinten = 21f;
                Bau.Quader("Stufe", new Vector3(0f, i * hoch - (i == 0 ? 0.3f : 0f), (vorn + hinten) * 0.5f),
                    new Vector3(10.4f - i * 0.5f, hoch + (i == 0 ? 0.3f : 0f), hinten - vorn), wand, 0f, 0.025f, gruppe);
            }
            const float oben = stufen * hoch;
            Bau.Quader("Pfeilerfuß", new Vector3(0f, oben, 17.8f), new Vector3(1.7f, 0.5f, 1.7f), wand, 0f, 0.05f, gruppe);
            // Der hohe Pfeiler ist von überall zu sehen und zeigt, wohin es geht.
            GameObject pfeiler = Bau.Zylinder("Pfeiler", new Vector3(0f, oben + 0.5f, 17.8f), 0.72f, 6.2f, wand, 0.44f, 4, gruppe);
            pfeiler.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            Bau.Quader("Leuchtband", new Vector3(0f, oben + 4.3f, 17.8f), new Vector3(0.86f, 0.09f, 0.86f), kristall, 0f, 0.01f, gruppe);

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

        static void Umland()
        {
            Transform gruppe = Bau.Gruppe("Umland");
            // Große Steine rahmen den Weg am Anfang.
            Stein(gruppe, -4.6f, -15.2f, new Vector3(2.6f, 1.9f, 2.1f), 3, 20f);
            Stein(gruppe, -6.1f, -13.4f, new Vector3(1.4f, 0.9f, 1.2f), 4, 100f);
            Stein(gruppe, 5.4f, -17.6f, new Vector3(3.2f, 2.5f, 2.4f), 5, 60f);
            Stein(gruppe, 7.6f, -15.9f, new Vector3(1.3f, 0.8f, 1.5f), 6, 10f);
            Stein(gruppe, 12.6f, -1.5f, new Vector3(2.2f, 1.5f, 1.8f), 7, 200f);

            var zufall = new System.Random(5);
            for (int i = 0; i < 26; i++)
            {
                double w = zufall.NextDouble() * System.Math.PI * 2, r = 17 + zufall.NextDouble() * 42;
                float x = (float)(System.Math.Cos(w) * r), z = (float)(System.Math.Sin(w) * r) + 3f;
                if (Mathf.Abs(x) < 4f && z < 0f) continue;
                int sorte = zufall.Next(4);
                float g = new[] { 0.7f, 1.2f, 2f, 3.4f }[sorte];
                Stein(gruppe, x, z, new Vector3(g * 1.3f, g * 0.8f, g), 10 + sorte, zufall.Next(360));
            }
            // Einzelne Säulen in der Ferne geben dem Ort Größe.
            foreach (Vector3 s in new[] { new Vector3(-31f, 5.5f, 30f), new Vector3(-26f, 3f, 38f), new Vector3(24f, 6f, 45f), new Vector3(38f, 4.5f, 24f) })
                Bau.Zylinder("Ferne Säule", AmBoden(s.x, s.z, 0.4f), 0.75f, s.y, wand, 0.62f, 20, gruppe);
        }

        static void Stein(Transform gruppe, float x, float z, Vector3 groesse, int keim, float drehung)
        {
            Bau.Fels("Stein", AmBoden(x, z, groesse.y * 0.22f), groesse, fels, keim, drehung, gruppe);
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
