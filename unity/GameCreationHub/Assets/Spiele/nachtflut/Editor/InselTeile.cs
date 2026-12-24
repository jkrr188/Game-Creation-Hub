using UnityEngine;

namespace Nachtflut
{
    /// Alles Gebaute auf der Insel als Netz: Mast, Schuppen, Leuchtfeuer, Steg, Laternen, Zaun. Maße wie in Daten/nachtflut/insel.json.
    /// Stoffnamen: holz, holz_alt, blech, beton, stahl, rost, lampe (warm), rot, relais, stein, kabel, gelb
    public static class InselTeile
    {
        /// Netz fertigstellen. Stoffe mit „_hoch“ sind derselbe Stoff mit hochkant laufender Maserung (Bild um 90° gedreht)
        public static Mesh AlsMesh(Netz n, string name, out string[] mats)
        {
            var m = n.AlsMesh(name, out mats);
            var u = m.uv;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i].EndsWith("_hoch")) continue;
                mats[i] = mats[i].Substring(0, mats[i].Length - 5);
                var fertig = new System.Collections.Generic.HashSet<int>();
                foreach (int k in m.GetTriangles(i)) if (fertig.Add(k)) u[k] = new Vector2(u[k].y, u[k].x);
            }
            m.uv = u;
            m.RecalculateTangents();
            return m;
        }

        /// Wand aus einzelnen Brettern von x0 bis x1 in der Ebene z, leicht versetzt, mit Fugen; hier und da ist eins abgebrochen
        static void Bretter(Netz n, float x0, float x1, float h, float z, int saat, float kaputt = .08f)
        {
            var r = new Zufall(saat);
            for (float x = x0; x < x1 - .05f;)
            {
                float b = Mathf.Min(r.Z(.16f, .23f), x1 - x), oben = r.Ja(kaputt) ? r.Z(.55f, .9f) : 1;
                n.versatz = new Vector2(r.Z(0, 5), r.Z(0, 5));
                n.Push(Matrix4x4.TRS(new Vector3(x + b / 2, h * oben / 2, z + r.Z(-.012f, .012f)), Quaternion.Euler(0, 0, r.Z(-.5f, .5f)), Vector3.one));
                n.Kasten(r.Ja(.3f) ? "holz_alt_hoch" : "holz_hoch", default, new Vector3(b - .012f, h * oben, .032f), .005f);
                n.Pop();
                x += b;
            }
            n.versatz = default;
        }

        /// Unterstand: hinten und rechts zu, vorn (+Z) und links offen. Wie im Browser-Spiel begehbar
        public static Netz Schuppen(int nr)
        {
            var n = new Netz();
            var r = new Zufall(100 + nr);
            Bretter(n, -2.5f, 2.5f, 2.62f, -2, 200 + nr);
            n.Push(new Vector3(2.4f, 0, 0), 90);
            Bretter(n, -2, 2, 2.62f, 0, 220 + nr);
            n.Pop();
            // Riegel innen, Pfosten, Rähm
            foreach (float y in new[] { .45f, 1.5f, 2.45f })
            {
                n.Kasten("holz_alt", new Vector3(0, y, -1.94f), new Vector3(4.9f, .10f, .07f), .008f);
                n.Kasten("holz_alt", new Vector3(2.34f, y, 0), new Vector3(.07f, .10f, 3.9f), .008f);
            }
            foreach (float x in new[] { -2.35f, 2.35f }) foreach (float z in new[] { -1.93f, 1.95f })
                n.Kasten("holz_alt_hoch", new Vector3(x, 1.3f, z), new Vector3(.13f, 2.6f, .13f), .012f);
            foreach (float z in new[] { -1.93f, 0, 1.95f }) n.Kasten("holz_alt", new Vector3(0, 2.62f, z), new Vector3(5, .13f, .10f), .01f);
            foreach (int s in new[] { -1, 1 }) n.Rohr("holz_alt_hoch", new Vector3(s * 2.33f, 1.9f, 1.95f), new Vector3(s * 1.75f, 2.58f, 1.95f), .035f, -1, 5);
            // Dach: Blechbahnen mit Überstand, nach hinten geneigt, eine Bahn liegt schief
            for (int i = 0; i < 6; i++)
            {
                n.Push(Matrix4x4.TRS(new Vector3(-2.28f + i * .91f, 2.77f + i % 2 * .012f, .05f), Quaternion.Euler(-3.5f, i == 1 + nr * 2 % 5 ? 3.5f : 0, 0), Vector3.one));
                n.Kasten("blech", default, new Vector3(.96f, .022f, 4.75f));
                n.Pop();
            }
            // Boden aus Bohlen
            for (int i = 0; i < 17; i++)
            {
                n.versatz = new Vector2(i * 1.7f, i * .9f);
                n.Kasten("holz_alt", new Vector3(0, .012f + r.Z(-.004f, .004f), -1.85f + i * .235f), new Vector3(4.75f - r.Z(0, .12f), .05f, .222f), .006f);
            }
            n.versatz = default;
            // Sockel mit Klemmen für die Batterie
            n.Kasten("beton", new Vector3(0, .42f, 0), new Vector3(.96f, .84f, .96f), .03f);
            n.Kasten("stahl", new Vector3(0, .87f, 0), new Vector3(1, .06f, 1), .01f);
            foreach (int s in new[] { -1, 1 }) n.Rohr("kabel", new Vector3(s * .3f, .9f, -.42f), new Vector3(s * .6f, 2.55f, -1.9f), .014f, -1, 5);
            // Regal und Kram an der Rückwand
            n.Kasten("holz", new Vector3(-1.15f, 1.12f, -1.76f), new Vector3(1.9f, .035f, .34f), .005f);
            foreach (float x in new[] { -1.95f, -.35f }) n.Kasten("stahl", new Vector3(x, 1.0f, -1.76f), new Vector3(.03f, .2f, .3f));
            for (int i = 0; i < 4; i++)
            {
                float w = r.Z(.16f, .34f), h = r.Z(.12f, .28f);
                n.Push(new Vector3(-1.85f + i * .43f, 1.14f + h / 2, -1.76f), r.Z(-14, 14));
                n.Kasten(r.Aus("rost", "stahl", "holz", "gelb"), default, new Vector3(w, h, .2f), .01f);
                n.Pop();
            }
            n.Rohr("holz_hoch", new Vector3(1.7f, .05f, -1.55f), new Vector3(2.02f, 2.3f, -1.88f), .021f, -1, 6);
            n.Kasten("holz_hoch", new Vector3(2.05f, 2.35f, -1.9f), new Vector3(.15f, .5f, .025f), .008f);
            // Lampe am vorderen Rähm: Blechschirm mit Birne
            n.Rohr("kabel", new Vector3(0, 2.58f, .9f), new Vector3(0, 2.33f, .9f), .008f, -1, 5);
            n.Rohr("stahl", new Vector3(0, 2.33f, .9f), new Vector3(0, 2.24f, .9f), .03f, .19f, 12);
            n.Rohr("lampe", new Vector3(0, 2.27f, .9f), new Vector3(0, 2.19f, .9f), .045f, .03f, 8, true);
            return n;
        }

        /// Holzkiste als Deckung, 1,1 × 0,74 × 0,7 m
        public static Netz Kiste()
        {
            var n = new Netz();
            const float X = 1.1f, Y = .74f, Z = .7f;
            n.Kasten("holz", new Vector3(0, Y / 2, 0), new Vector3(X - .05f, Y - .04f, Z - .05f));
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    n.versatz = new Vector2(i * .7f + s, i * .37f);
                    n.Kasten(i == 2 ? "holz_alt" : "holz", new Vector3(0, .10f + i * .182f, s * (Z / 2 - .02f)), new Vector3(X - .04f, .172f, .026f), .005f);
                }
                foreach (float x in new[] { -X / 2 + .06f, X / 2 - .06f }) n.Kasten("holz_alt_hoch", new Vector3(x, Y / 2, s * (Z / 2 + .003f)), new Vector3(.10f, Y - .02f, .03f), .006f);
                n.Kasten("holz_alt", new Vector3(s * (X / 2 - .005f), Y / 2, 0), new Vector3(.03f, .11f, Z - .06f), .006f);
                n.Kasten("stahl", new Vector3(s * (X / 2 + .012f), Y * .68f, 0), new Vector3(.02f, .03f, .18f), .005f);
            }
            for (int i = 0; i < 4; i++)
            {
                n.versatz = new Vector2(i * 1.3f, i * .6f);
                n.Kasten("holz", new Vector3(0, Y - .012f, -.262f + i * .175f), new Vector3(X, .026f, .165f), .005f);
            }
            n.versatz = default;
            foreach (float x in new[] { -.3f, .3f }) n.Kasten("rost", new Vector3(x, Y + .003f, 0), new Vector3(.05f, .008f, Z + .01f));
            return n;
        }

        public static Netz Batterie()
        {
            var n = new Netz();
            n.Kasten("gelb", new Vector3(0, .15f, 0), new Vector3(.52f, .30f, .30f), .02f);
            n.Kasten("stahl", new Vector3(0, .315f, 0), new Vector3(.54f, .04f, .32f), .01f);
            foreach (int s in new[] { -1, 1 }) n.Rohr("rost", new Vector3(s * .16f, .33f, 0), new Vector3(s * .16f, .39f, 0), .028f, -1, 8, true);
            n.Rohr("stahl", new Vector3(-.2f, .36f, .1f), new Vector3(.2f, .36f, .1f), .012f, -1, 6);
            n.Kasten("relais", new Vector3(0, .2f, .152f), new Vector3(.12f, .03f, .01f));
            return n;
        }

        /// Gitter-Halbbreite in der Höhe y
        static float Schaft(float y, float hoehe) => Mathf.Lerp(.52f, .15f, (y - 1.4f) / (hoehe - 1.4f));

        public static Netz Mast(float hoehe)
        {
            var n = new Netz();
            n.Kasten("beton", new Vector3(0, .06f, 0), new Vector3(2.5f, .24f, 2.5f), .04f);
            n.Kasten("beton", new Vector3(0, .7f, 0), new Vector3(1.8f, 1.4f, 1.8f), .05f);
            // Schaltschrank mit drei Fächern für die Batterien, zeigt zum Steg
            n.Kasten("stahl", new Vector3(0, .82f, -.95f), new Vector3(1.30f, .86f, .16f), .015f);
            for (int i = -1; i <= 1; i++)
            {
                n.Kasten("kabel", new Vector3(i * .40f, .80f, -1.035f), new Vector3(.32f, .44f, .02f));
                n.Kasten("gelb", new Vector3(i * .40f, 1.13f, -1.035f), new Vector3(.32f, .05f, .02f));
            }
            n.Rohr("kabel", new Vector3(.45f, 1.2f, -.92f), new Vector3(.42f, 2.2f, -.46f), .03f, -1, 6);
            // Vier Beine, Riegel, Kreuze
            Vector3 E(int k, float y) { float b = Schaft(y, hoehe); return new Vector3(k is 0 or 3 ? -b : b, y, k < 2 ? -b : b); }
            for (int k = 0; k < 4; k++) n.Rohr("stahl", E(k, 1.38f), E(k, hoehe), .045f, .032f, 7);
            float schritt = (hoehe - 1.4f) / 10;
            for (int i = 0; i < 10; i++)
            {
                float y0 = 1.4f + i * schritt, y1 = y0 + schritt;
                for (int k = 0; k < 4; k++)
                {
                    n.Rohr(i % 4 == 2 ? "rost" : "stahl", E(k, y1), E((k + 1) % 4, y1), .020f, -1, 5);
                    n.Rohr("stahl", E(k, y0), E((k + 1) % 4, y1), .015f, -1, 4);
                    n.Rohr("stahl", E((k + 1) % 4, y0), E(k, y1), .015f, -1, 4);
                }
            }
            // Leiter außen, Schüsseln, Antennenstäbe
            for (int s = -1; s <= 1; s += 2) n.Rohr("stahl", new Vector3(s * .17f, 1.4f, .62f), new Vector3(s * .13f, hoehe - .4f, .24f), .014f, -1, 5);
            for (float y = 1.7f; y < hoehe - .6f; y += .3f) { float z = Mathf.Lerp(.62f, .24f, (y - 1.4f) / (hoehe - 1.8f)); n.Rohr("stahl", new Vector3(-.16f, y, z), new Vector3(.16f, y, z), .009f, -1, 4); }
            foreach (var (y, yaw, r) in new[] { (hoehe - 2.6f, 35f, .55f), (hoehe - 4.1f, 205f, .42f), (hoehe - 1.3f, 290f, .34f) })
            {
                n.Push(new Vector3(0, y, 0), yaw);
                n.Rohr("stahl", new Vector3(0, 0, .1f), new Vector3(0, 0, .52f), .03f, -1, 6);
                n.Rohr("blech", new Vector3(0, 0, .50f), new Vector3(0, 0, .56f), r * .35f, r * .75f, 18, true);
                n.Rohr("blech", new Vector3(0, 0, .56f), new Vector3(0, 0, .70f), r * .75f, r, 18);
                n.Rohr("stahl", new Vector3(0, 0, .56f), new Vector3(0, 0, .86f), .012f, .03f, 6, true);
                n.Pop();
            }
            n.Rohr("stahl", new Vector3(0, hoehe - .1f, 0), new Vector3(0, hoehe + 2.6f, 0), .035f, .010f, 6);
            n.Kasten("stahl", new Vector3(0, hoehe, 0), new Vector3(.42f, .05f, .42f), .01f);
            foreach (var (y, l) in new[] { (hoehe + .7f, .55f), (hoehe + 1.2f, .42f), (hoehe + 1.6f, .3f) }) n.Rohr("stahl", new Vector3(-l, y, 0), new Vector3(l, y, 0), .008f, -1, 4);
            // Abspannseile bis zu den Ankern
            foreach (float w in ANKER)
            {
                var d = new Vector3(Mathf.Sin(w * Mathf.Deg2Rad), 0, Mathf.Cos(w * Mathf.Deg2Rad));
                foreach (float y in new[] { hoehe * .62f, hoehe - .3f }) n.Rohr("kabel", d * Schaft(y, hoehe) + Vector3.up * y, d * 8.2f + Vector3.up * .35f, .010f, -1, 4);
                n.Push(d * 8.3f, w);
                n.Kasten("beton", new Vector3(0, .1f, 0), new Vector3(.7f, .5f, .5f), .04f);
                n.Pop();
            }
            return n;
        }
        /// Himmelsrichtungen der Seilanker (zwischen den Wegen)
        public static readonly float[] ANKER = { 50, 150, 285 };

        /// Lampenkranz einer Relais-Stufe, Ursprung in der Mastmitte
        public static Netz Relais(float y, float hoehe)
        {
            var n = new Netz();
            float b = Schaft(y, hoehe) + .09f;
            for (int k = 0; k < 4; k++)
            {
                n.Push(default, k * 90);
                n.Kasten("relais", new Vector3(0, 0, b), new Vector3(.24f, .13f, .06f), .015f);
                n.Kasten("stahl", new Vector3(0, .09f, b), new Vector3(.30f, .04f, .12f), .008f);
                n.Pop();
            }
            return n;
        }
        public static Netz Spitze() { var n = new Netz(); n.Rohr("rot", new Vector3(0, -.09f, 0), new Vector3(0, .09f, 0), .085f, .065f, 10, true); return n; }

        /// Leuchtfeuer am Strand: Steinring, Eisenkorb mit Scheiten, zwei Pfosten mit Lampen und Querseil
        public static Netz Leuchtfeuer()
        {
            var n = new Netz();
            var r = new Zufall(31);
            for (int i = 0; i < 13; i++)
            {
                float w = i * 2 * Mathf.PI / 13;
                n.Brocken("stein", new Vector3(Mathf.Sin(w) * .88f, .08f, Mathf.Cos(w) * .88f), new Vector3(r.Z(.28f, .42f), r.Z(.2f, .34f), r.Z(.26f, .36f)), r.r);
            }
            for (int i = 0; i < 9; i++)
            {
                float w = i * 2.399f, k = .16f + .22f * (i % 3) / 2;
                var a = new Vector3(Mathf.Sin(w) * .62f, .06f + .03f * (i % 3), Mathf.Cos(w) * .62f);
                n.versatz = new Vector2(i, i * .4f);
                n.Rohr("kohle_hoch", a, new Vector3(-Mathf.Sin(w) * k * .4f, .62f + .06f * (i % 4), -Mathf.Cos(w) * k * .4f), .055f, .045f, 7, true);
            }
            n.versatz = default;
            foreach (int s in new[] { -1, 1 })
            {
                n.Rohr("holz_alt_hoch", new Vector3(s * 2, -.6f, 0), new Vector3(s * 1.96f, 4, 0), .085f, .065f, 8, true);
                n.Rohr("holz_alt_hoch", new Vector3(s * 2, 3.2f, 0), new Vector3(s * 2.02f, 3.55f, -.5f), .03f, -1, 6);
                n.Push(new Vector3(s * 2.02f, 3.32f, -.5f));
                Leuchte(n);
                n.Pop();
                for (int i = 0; i < 3; i++) n.Rohr("kabel", new Vector3(s * 2, 1.1f + i * .05f, 0), new Vector3(s * 2, 1.14f + i * .05f, 0), .10f, -1, 8);
            }
            // Seil mit Wimpeln
            Vector3 S(float t) => new(-1.96f + 3.92f * t, 3.85f - .45f * 4 * t * (1 - t), 0);
            for (int i = 0; i < 10; i++)
            {
                n.Rohr("kabel", S(i / 10f), S((i + 1) / 10f), .009f, -1, 4);
                if (i % 2 == 0 || i > 8) continue;
                var p = S(i / 10f);
                foreach (int s in new[] { -1, 1 }) n.Flaeche("gelb", p + new Vector3(-.13f, 0, 0), p + new Vector3(.13f, 0, 0), p + new Vector3(.02f, -.34f, .03f), p + new Vector3(-.02f, -.34f, .03f), new Vector3(0, 0, s));
            }
            return n;
        }

        /// Sturmlaterne, Ursprung am Haken
        static void Leuchte(Netz n)
        {
            n.Rohr("stahl", default, new Vector3(0, -.06f, 0), .006f, -1, 4);
            n.Rohr("stahl", new Vector3(0, -.05f, 0), new Vector3(0, -.12f, 0), .02f, .09f, 8);
            n.Rohr("lampe", new Vector3(0, -.12f, 0), new Vector3(0, -.28f, 0), .055f, .055f, 8);
            for (int i = 0; i < 4; i++) { float w = i * Mathf.PI / 2; var d = new Vector3(Mathf.Sin(w), 0, Mathf.Cos(w)) * .072f; n.Rohr("stahl", d + Vector3.up * -.11f, d + Vector3.up * -.30f, .006f, -1, 4); }
            n.Rohr("stahl", new Vector3(0, -.28f, 0), new Vector3(0, -.34f, 0), .085f, .075f, 8, true);
        }
        /// Pfahl mit Laterne; das Licht sitzt bei LATERNE
        public static readonly Vector3 LATERNE = new(.42f, 1.92f, 0);
        public static Netz Laterne()
        {
            var n = new Netz();
            n.Rohr("holz_alt_hoch", new Vector3(0, -.5f, 0), new Vector3(.02f, 2.35f, 0), .065f, .05f, 8, true);
            n.Rohr("holz_alt_hoch", new Vector3(-.12f, 2.16f, 0), new Vector3(.5f, 2.2f, 0), .032f, .026f, 6, true);
            n.Rohr("holz_alt_hoch", new Vector3(.02f, 1.8f, 0), new Vector3(.3f, 2.17f, 0), .022f, -1, 5);
            n.Push(new Vector3(.42f, 2.16f, 0));
            Leuchte(n);
            n.Pop();
            return n;
        }

        /// Steg von z0 (Land) bis z1 (See), Oberkante .12
        public static Netz Steg(float x0, float x1, float z0, float z1)
        {
            var n = new Netz();
            var r = new Zufall(12);
            float l = Mathf.Abs(z1 - z0), m = (x0 + x1) / 2;
            for (float z = 0; z < l; z += .19f)
            {
                n.versatz = new Vector2(z * 3.1f, z * 1.3f);
                n.Push(new Vector3(m + r.Z(-.03f, .03f), .095f + r.Z(-.006f, .006f), z0 - z), r.Z(-1.2f, 1.2f));
                n.Kasten(r.Ja(.4f) ? "holz" : "holz_alt", default, new Vector3(x1 - x0 + r.Z(-.05f, .06f), .045f, .172f), .006f);
                n.Pop();
            }
            n.versatz = default;
            foreach (float x in new[] { x0 + .2f, x1 - .2f })
            {
                n.Kasten("holz_alt", new Vector3(x, 0, (z0 + z1) / 2), new Vector3(.12f, .15f, l), .01f);
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(z0 - .5f, z1 + .15f, i / 3f), hoch = i == 3 || (i == 1 && x < m) ? .75f : .04f;
                    n.Rohr("holz_alt_hoch", new Vector3(x + (x < m ? -.18f : .18f), -3.2f, z), new Vector3(x + (x < m ? -.18f : .18f), hoch, z), .085f, .075f, 8, true);
                }
            }
            return n;
        }

        /// Ein Feld Weidezaun, Mitte = Pfosten, Riegel reichen bis zum Nachbarn
        public static Netz Zaun(int form)
        {
            var n = new Netz();
            var r = new Zufall(300 + form);
            n.Rohr("holz_alt_hoch", new Vector3(0, -.7f, 0), new Vector3(r.Z(-.07f, .07f), r.Z(1.02f, 1.2f), r.Z(-.06f, .06f)), .065f, .05f, 7, true);
            foreach (float y in new[] { .48f, .88f })
            {
                if (form == 2 && y > .6f) continue; // Riegel fehlt
                float tief = form == 3 && y > .6f ? -.55f : r.Z(-.08f, .08f);
                n.versatz = new Vector2(form, y * 7);
                n.Push(Matrix4x4.TRS(new Vector3(0, y + tief / 2, .07f), Quaternion.Euler(0, 0, Mathf.Atan2(tief, 3.2f) * Mathf.Rad2Deg), Vector3.one));
                n.Kasten("holz_alt", default, new Vector3(3.3f, .11f, .032f), .008f);
                n.Pop();
            }
            return n;
        }
    }
}
