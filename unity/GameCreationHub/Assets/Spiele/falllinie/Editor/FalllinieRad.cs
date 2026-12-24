using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Falllinie
{
    /// Baut das Downhill-Rad aus Einzelteilen: Doppelbrückengabel, Hinterbau mit Wippe und Dämpfer, Speichenräder, Antrieb, Bremsen, Züge.
    /// Alle Maße in Metern, z nach vorn, y nach oben, Räder stehen auf y = 0. Die Gelenkpunkte stehen in Laufzeit/Rad.cs, dort wird bewegt.
    public static class FalllinieRad
    {
        static readonly Vector3 HOCH = Rad.LENKACHSE, VOR = Rad.LENKVOR, FUSS = Rad.GABELFUSS;
        const float HOLM = .072f; // Abstand der Gabelholme von der Mitte

        static Vector3 V(float x, float y, float z) => new(x, y, z);
        static Vector2 P(float z, float y) => new(z, y);
        /// Punkt an der Gabel: hoch entlang der Lenkachse, vor davor, x seitlich
        static Vector3 G(float x, float hoch, float vor = 0) => FUSS + HOCH * hoch + VOR * vor + Vector3.right * x;

        public static Rad Baue(Transform eltern)
        {
            var o = new GameObject("Rad");
            o.transform.SetParent(eltern, false);
            var r = o.AddComponent<Rad>();
            r.kippe = Leer("Kippe", o.transform);
            r.koerper = Leer("Körper", r.kippe);
            r.strebe = Leer("Kettenstrebe", r.koerper);
            r.sitzstrebe = Leer("Sitzstrebe", r.koerper);
            r.wippe = Leer("Wippe", r.koerper);
            r.daempferOben = Leer("Dämpfer oben", r.koerper);
            r.daempferUnten = Leer("Dämpfer unten", r.koerper);
            r.feder = Leer("Feder", r.koerper);
            r.lenkung = Leer("Lenkung", r.koerper);
            r.gabel = Leer("Gabel", r.lenkung);
            r.vorderrad = Leer("Vorderrad", r.gabel);
            r.hinterrad = Leer("Hinterrad", r.strebe);
            r.kurbel = Leer("Kurbel", r.koerper);
            r.pedalL = Leer("Pedal links", r.kurbel);
            r.pedalR = Leer("Pedal rechts", r.kurbel);
            r.ketteOben = Leer("Kette oben", r.koerper);
            r.ketteUnten = Leer("Kette unten", r.koerper);
            r.Auge = Leer("Auge", o.transform);

            Rahmen(r.koerper);
            Strebe(r.strebe);
            Sitzstrebe(r.sitzstrebe);
            Wippe(r.wippe);
            Daempfer(r);
            Lenkung(r.lenkung);
            Gabel(r.gabel);
            Laufrad(r.vorderrad, true);
            Laufrad(r.hinterrad, false);
            Kurbel(r.kurbel);
            Pedal(r.pedalL);
            Pedal(r.pedalR);
            Kette(r.ketteOben, 26);
            Kette(r.ketteUnten, 24);
            r.reiter = FalllinieReiter.Baue(r);
            r.Ruhe();
            return r;
        }

        static Transform Leer(string n, Transform e)
        {
            var o = new GameObject(n).transform;
            o.SetParent(e, false);
            return o;
        }

        static void Haengen(string n, Transform e, Bauteil b, bool stufen = true)
        {
            var o = Leer(n, e).gameObject;
            var m = b.AlsMesh(n, out var mats);
            o.AddComponent<MeshFilter>().sharedMesh = FalllinieBild.Lege(m, stufen ? 3 : 0);
            o.AddComponent<MeshRenderer>().sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
        }

        /// Stoffe des Rads. Aufruf aus FalllinieBild.Material
        public static void Material()
        {
            Stoffe.Glatt("rahmen", "#0b5c59", .84f, .4f, x => x.SetFloat("_CoatMask", .8f));
            Stoffe.Glatt("rahmen_hell", "#e9e4d6", .7f, 0, x => x.SetFloat("_CoatMask", .5f));
            Stoffe.Glatt("rad_schwarz", "#17181b", .55f, .2f);
            Stoffe.Glatt("carbon", "#101114", .72f, .1f, x => x.SetFloat("_CoatMask", .6f));
            Stoffe.Glatt("gabel_unten", "#1b1c20", .74f, .15f, x => x.SetFloat("_CoatMask", .5f));
            Stoffe.Glatt("standrohr", "#a9772c", .9f, 1);
            Stoffe.Glatt("alu_roh", "#a9adb1", .66f, 1);
            Stoffe.Glatt("stahl", "#c3c6c9", .74f, 1);
            Stoffe.Glatt("kettenstahl", "#4a4a4d", .55f, 1);
            Stoffe.Glatt("reifen", "#141413", .16f);
            Stoffe.Glatt("flanke", "#2a2118", .2f);
            Stoffe.Glatt("griffgummi", "#1a1b1e", .22f);
            Stoffe.Glatt("orange", "#f0531c", .6f);
            Stoffe.Glatt("zug", "#0d0d0f", .4f);
            Stoffe.Glatt("sattel", "#15161a", .36f);
        }

        // ---------- Rahmen ----------
        static void Rahmen(Transform e)
        {
            var b = new Bauteil();
            Vector3 oben = G(0, .745f), unten = G(0, .640f), tl = Rad.TRETLAGER;
            // Steuerrohr mit Lagerschalen
            b.Schlauch("rahmen", new[] { unten, (oben + unten) / 2, oben }, new[] { .031f, .027f, .029f }, 20);
            b.Stab("rad_schwarz", G(0, .632f), G(0, .641f), .033f, -1, 20);
            b.Stab("rad_schwarz", G(0, .744f), G(0, .752f), .031f, -1, 20);
            // Unterrohr: kräftig, leicht geschwungen, zum Tretlager hin breiter
            var ur = new[] { G(0, .662f, -.012f), V(0, .800f, .205f), V(0, .590f, .050f), V(0, .440f, -.075f), tl + V(0, .012f, .006f) };
            b.Schlauch("rahmen", ur, new[] { .034f, .036f, .038f, .043f, .044f }, 22, 6, .84f);
            // Oberrohr fällt steil ab, damit die Knie Platz haben
            b.Schlauch("rahmen", new[] { G(0, .728f, -.012f), V(0, .905f, .080f), V(0, .800f, -.110f), V(0, .742f, -.268f) }, new[] { .027f, .026f, .023f, .021f }, 20, 6, .88f);
            // Knotenblech zwischen Ober- und Unterrohr
            b.Schlauch("rahmen", new[] { V(0, .905f, .150f), V(0, .835f, .135f), V(0, .775f, .165f) }, new[] { .018f, .014f, .020f }, 14, 4, .6f);
            // Sitzrohr, Klemme, Sattelstütze
            var sr0 = tl + V(0, .03f, -.018f);
            var sr1 = V(0, .775f, -.290f);
            b.Schlauch("rahmen", new[] { sr0, V(0, .56f, -.232f), sr1 }, new[] { .025f, .022f, .020f }, 18, 5);
            b.Stab("rad_schwarz", V(0, .762f, -.287f), V(0, .784f, -.292f), .0235f);
            b.Stab("rad_schwarz", V(0, .77f, -.289f), V(0, .868f, -.312f), .0152f);
            Sattel(b, V(0, .892f, -.325f));
            // Tretlagergehäuse, Hauptlager, Dämpferaufnahme
            b.Dreh("rahmen", new[] { P(-.046f, .001f), P(-.046f, .030f), P(-.040f, .034f), P(.040f, .034f), P(.046f, .030f), P(.046f, .001f) }, 24, tl);
            Lager(b, Rad.HAUPTLAGER, .046f, .021f);
            Lager(b, Rad.WIPPENLAGER, .043f, .017f);
            foreach (int s in new[] { -1, 1 })
            {
                float x0 = s < 0 ? -.024f : .017f, x1 = x0 + .007f;
                b.Blech("rahmen", new[] { P(-.150f, .345f), P(-.085f, .365f), P(-.075f, .425f), P(-.092f, .445f), P(-.120f, .440f), P(-.165f, .400f) }, x0, x1, .0015f);
                // Verbindung Sitzrohr zum Wippenlager
                b.Blech("rahmen", new[] { P(-.275f, .575f), P(-.215f, .600f), P(-.212f, .640f), P(-.262f, .668f), P(-.285f, .640f) }, s < 0 ? -.030f : .018f, s < 0 ? -.018f : .030f, .002f);
                b.Blech("rahmen", new[] { P(-.200f, .385f), P(-.140f, .385f), P(-.138f, .448f), P(-.176f, .462f), P(-.215f, .440f) }, s < 0 ? -.040f : .026f, s < 0 ? -.026f : .040f, .002f);
            }
            b.Stab("alu_roh", Rad.DAEMPFER_UNTEN + V(-.028f, 0, 0), Rad.DAEMPFER_UNTEN + V(.028f, 0, 0), .007f);
            // Kettenführung mit Schutzplatte
            b.Blech("rad_schwarz", new[] { P(-.155f, .255f), P(-.095f, .275f), P(-.078f, .33f), P(-.105f, .425f), P(-.150f, .440f), P(-.172f, .40f), P(-.182f, .33f), P(-.178f, .275f) }, .043f, .0465f, .001f);
            b.Kasten("rad_schwarz", V(.056f, .423f, -.158f), V(.030f, .020f, .055f), Quaternion.Euler(6, 0, 0), 5);
            b.Schlauch("rad_schwarz", new[] { V(.062f, .275f, -.205f), V(.062f, .262f, -.165f), V(.062f, .272f, -.120f), V(.062f, .295f, -.092f) }, new[] { .006f, .009f, .009f, .006f }, 10, 4);
            // Steinschlagschutz am Unterrohr und heller Streifen
            b.Schlauch("rad_schwarz", new[] { V(0, .515f, .024f), V(0, .420f, -.056f), V(0, .345f, -.118f) }, new[] { .035f, .0405f, .043f }, 16, 5, .82f);
            foreach (int s in new[] { -1, 1 })
            {
                b.Schlauch("rahmen_hell", new[] { V(s * .0275f, .868f, .245f), V(s * .0295f, .735f, .152f), V(s * .0305f, .620f, .068f) }, new[] { .004f, .009f, .003f }, 8, 6, .5f);
                b.Schlauch("rahmen_hell", new[] { V(s * .0205f, .925f, .115f), V(s * .0198f, .856f, -.010f), V(s * .0185f, .800f, -.110f) }, new[] { .002f, .006f, .002f }, 8, 6, .5f);
            }
            // Züge: verschwinden vorn im Rahmen, hinten zur Schwinge
            b.Schlauch("zug", new[] { V(-.020f, .43f, -.12f), V(-.034f, .40f, -.20f), V(-.050f, .405f, -.30f) }, new[] { .0026f }, 6, 6);
            Haengen("Rahmen", e, b);
        }

        static void Lager(Bauteil b, Vector3 ort, float breit, float r)
        {
            b.Dreh("rad_schwarz", new[] { P(-breit, .001f), P(-breit, r * .8f), P(-breit + .003f, r), P(breit - .003f, r), P(breit, r * .8f), P(breit, .001f) }, 20, ort);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * breit;
                b.Stab("orange", ort + V(x - s * .002f, 0, 0), ort + V(x + s * .0015f, 0, 0), r * .55f, -1, 12);
            }
        }

        static void Sattel(Bauteil b, Vector3 ort)
        {
            // Rohr entlang der Fahrtrichtung: Nase vorn, breit und leicht hochgezogen hinten
            var m = Matrix4x4.TRS(ort, Quaternion.Euler(84, 0, 0), Vector3.one);
            b.Rohr("sattel", new[]
            {
                new Vector4(-.125f, .052f, .010f, .012f), new Vector4(-.095f, .068f, .017f, .007f), new Vector4(-.05f, .060f, .019f, 0),
                new Vector4(.01f, .032f, .017f, -.002f), new Vector4(.07f, .021f, .014f, 0), new Vector4(.125f, .017f, .011f, .004f),
            }, 20, .014f, m, 2.4f);
            foreach (int s in new[] { -1, 1 })
                b.Schlauch("stahl", new[] { ort + V(s * .020f, -.012f, .085f), ort + V(s * .021f, -.030f, .045f), ort + V(s * .021f, -.031f, -.035f), ort + V(s * .030f, -.010f, -.085f) }, new[] { .0035f }, 8);
            b.Kasten("rad_schwarz", ort + V(0, -.032f, .005f), V(.052f, .018f, .034f), null, 4);
        }

        // ---------- Hinterbau: Ursprung der Kettenstrebe = Hauptlager ----------
        static void Strebe(Transform e)
        {
            var b = new Bauteil { ursprung = Rad.HAUPTLAGER };
            Vector3 d = Rad.HAUPTLAGER, h = Rad.HINTEN, a = Rad.STREBENLAGER;
            foreach (int s in new[] { -1, 1 })
            {
                b.Schlauch("rahmen", new[] { d + V(s * .050f, 0, -.005f), d + V(s * .056f, -.012f, -.08f), V(s * .062f, .392f, -.37f), V(s * .073f, .378f, -.52f), h + V(s * .073f, .010f, .030f) },
                    new[] { .021f, .017f, .014f, .013f, .013f }, 16, 5, .72f);
                // Ausfallende
                float x0 = s < 0 ? -.080f : .066f;
                b.Blech("rad_schwarz", new[] { P(h.z - .026f, h.y - .012f), P(h.z + .004f, h.y - .028f), P(h.z + .048f, h.y - .005f), P(a.z + .020f, a.y + .014f), P(a.z - .012f, a.y + .018f), P(h.z - .022f, h.y + .020f) }, x0, x0 + .014f, .002f);
                b.Stab("alu_roh", a + V(s * .064f, 0, 0), a + V(s * .084f, 0, 0), .0085f);
            }
            b.Stab("rahmen", d + V(-.05f, -.006f, -.030f), d + V(.05f, -.006f, -.030f), .015f, -1, 14); // Steg vor dem Reifen
            // Schutz auf der Kettenseite
            b.Schlauch("griffgummi", new[] { d + V(.057f, .004f, -.09f), V(.064f, .403f, -.37f), V(.074f, .389f, -.50f) }, new[] { .0165f, .0135f, .0125f }, 12, 5, .7f);
            // Steckachse
            b.Stab("alu_roh", h + V(-.086f, 0, 0), h + V(.084f, 0, 0), .0095f);
            // Bremssattel links, Zug auf der Strebe
            Bremssattel(b, h + V(-.050f, .062f, .078f), 40);
            b.Schlauch("zug", new[] { V(-.050f, .405f, -.30f), V(-.066f, .402f, -.40f), V(-.082f, .410f, -.50f), h + V(-.060f, .070f, .085f) }, new[] { .0026f }, 6, 6);
            // Schaltwerk mit kurzem Käfig
            var sw = h + V(.082f, -.045f, -.012f);
            b.Stab("rad_schwarz", h + V(.078f, -.012f, -.006f), sw, .010f, .012f);
            b.Kasten("rad_schwarz", sw + V(-.004f, -.010f, .008f), V(.026f, .030f, .050f), Quaternion.Euler(-25, 0, 0), 4);
            foreach (float x in new[] { .058f, .070f })
                b.Blech("rad_schwarz", new[] { P(Rad.ROLLE.z - .012f, Rad.ROLLE.y - .012f), P(Rad.ROLLE.z + .014f, Rad.ROLLE.y - .008f), P(h.z + .022f, h.y - .060f), P(h.z + .006f, h.y - .050f), P(h.z - .008f, h.y - .060f) }, x - .001f, x + .001f);
            foreach (var p in new[] { Rad.ROLLE, V(0, h.y - .068f, h.z + .008f) })
                Zahnkranz(b, "kettenstahl", V(.064f, p.y, p.z), .019f, 11, .0015f);
            b.Schlauch("zug", new[] { V(.060f, .405f, -.36f), V(.082f, .378f, -.55f), h + V(.092f, .022f, -.055f), h + V(.088f, -.028f, -.050f), sw }, new[] { .0024f }, 6, 6);
            Haengen("Strebe", e, b);
        }

        static void Bremssattel(Bauteil b, Vector3 ort, float nick)
        {
            var q = Quaternion.Euler(nick, 0, 0);
            b.Kasten("rad_schwarz", ort, V(.036f, .034f, .056f), q, 4);
            b.Kasten("orange", ort + V(-.017f, 0, 0), V(.006f, .018f, .030f), q, 4);
            foreach (float z in new[] { -.018f, .018f })
                b.Stab("alu_roh", ort + q * V(-.020f, .008f, z), ort + q * V(.010f, .008f, z), .0042f, -1, 8);
        }

        /// Ursprung = Gelenk am Ausfallende
        static void Sitzstrebe(Transform e)
        {
            var b = new Bauteil { ursprung = Rad.STREBENLAGER };
            Vector3 a = Rad.STREBENLAGER, w = Rad.WIPPE_HINTEN;
            foreach (int s in new[] { -1, 1 })
            {
                b.Schlauch("rahmen", new[] { a + V(s * .072f, 0, 0), a + (w - a) * .3f + V(s * .066f, .004f, 0), a + (w - a) * .72f + V(s * .054f, .004f, 0), w + V(s * .050f, 0, 0) }, new[] { .0125f, .0125f, .0125f, .0135f }, 14, 5, .72f);
                b.Stab("alu_roh", w + V(s * .034f, 0, 0), w + V(s * .061f, 0, 0), .0085f);
                b.Schlauch("rahmen_hell", new[] { a + (w - a) * .30f + V(s * .0755f, .004f, 0), a + (w - a) * .5f + V(s * .0708f, .005f, 0), a + (w - a) * .70f + V(s * .0645f, .004f, 0) }, new[] { .002f, .005f, .002f }, 8, 5, .4f);
            }
            Haengen("Streben", e, b);
        }

        /// Ursprung = Wippenlager am Sitzrohr. Hinten hängen die Sitzstreben, vorn der Dämpfer
        static void Wippe(Transform e)
        {
            var b = new Bauteil { ursprung = Rad.WIPPENLAGER };
            Vector2 r = P(Rad.WIPPENLAGER.z, Rad.WIPPENLAGER.y), w = P(Rad.WIPPE_HINTEN.z, Rad.WIPPE_HINTEN.y), d = P(Rad.WIPPE_VORN.z, Rad.WIPPE_VORN.y);
            foreach (int s in new[] { -1, 1 })
            {
                float x0 = s < 0 ? -.041f : .031f;
                b.Blech("rad_schwarz", new[]
                {
                    w + P(-.014f, -.002f), w + P(-.004f, -.013f), r + P(-.060f, -.016f), r + P(0, -.022f), r + P(.020f, -.016f), d + P(.010f, -.010f),
                    d + P(.013f, .006f), d + P(0, .013f), r + P(.012f, .034f), r + P(-.040f, .040f), w + P(.004f, .013f), w + P(-.010f, .010f),
                }, x0, x0 + .010f, .002f);
                b.Stab("orange", Rad.WIPPENLAGER + V(s * .040f, 0, 0), Rad.WIPPENLAGER + V(s * .0445f, 0, 0), .012f);
            }
            b.Stab("alu_roh", Rad.WIPPE_VORN + V(-.043f, 0, 0), Rad.WIPPE_VORN + V(.043f, 0, 0), .007f);
            b.Stab("rad_schwarz", Rad.WIPPENLAGER + V(-.034f, .026f, -.030f), Rad.WIPPENLAGER + V(.034f, .026f, -.030f), .009f);
            Haengen("Wippe", e, b);
        }

        /// Beide Hälften zeigen mit +y von unten nach oben, Ursprung jeweils am eigenen Auge. Die Feder ist 1 m lang gebaut und wird gestaucht
        static void Daempfer(Rad r)
        {
            var o = new Bauteil();
            o.Stab("rad_schwarz", V(-.016f, 0, 0), V(.016f, 0, 0), .013f, -1, 14);
            o.Stab("rad_schwarz", V(0, -.010f, 0), V(0, -.118f, 0), .0175f, -1, 18);
            o.Rohr("orange", new[] { new Vector4(-.036f, .029f, .029f), new Vector4(-.030f, .029f, .029f) }, 22, .01f);
            Haengen("Dämpferkörper", r.daempferOben, o, false);
            var u = new Bauteil();
            u.Stab("rad_schwarz", V(-.016f, 0, 0), V(.016f, 0, 0), .013f, -1, 14);
            u.Stab("stahl", V(0, .008f, 0), V(0, .150f, 0), .0075f, -1, 12);
            u.Stab("griffgummi", V(0, .020f, 0), V(0, .034f, 0), .013f, -1, 12);
            u.Rohr("orange", new[] { new Vector4(.012f, .029f, .029f), new Vector4(.019f, .029f, .029f) }, 22, .01f);
            Haengen("Kolbenstange", r.daempferUnten, u, false);
            const int WINDUNGEN = 7, JE = 14;
            var p = Enumerable.Range(0, WINDUNGEN * JE + 1).Select(i =>
            {
                float w = i * Mathf.PI * 2 / JE;
                return V(Mathf.Cos(w) * .0245f, i / (float)(WINDUNGEN * JE), Mathf.Sin(w) * .0245f);
            }).ToArray();
            var f = new Bauteil();
            f.Schlauch("rahmen_hell", p, new[] { .0044f }, 8, 1);
            Haengen("Schraubenfeder", r.feder, f, false);
        }

        // ---------- Lenkung: Ursprung = Rad.STEUER ----------
        static void Lenkung(Transform e)
        {
            var b = new Bauteil { ursprung = Rad.STEUER };
            foreach (int s in new[] { -1, 1 })
            {
                b.Stab("standrohr", G(s * HOLM, .185f), G(s * HOLM, .772f), .0200f, -1, 20);
                b.Stab("rad_schwarz", G(s * HOLM, .770f), G(s * HOLM, .779f), .0215f, .019f, 18);
                b.Stab(s < 0 ? "orange" : "standrohr", G(s * HOLM, .778f), G(s * HOLM, .787f), .0105f, .009f, 14);
            }
            // Zwei Brücken: aus Klemmen und einem geschwungenen Steg
            foreach (var (h, hoch) in new[] { (.608f, .030f), (.762f, .024f) })
            {
                foreach (int s in new[] { -1, 1 })
                {
                    b.Stab("rad_schwarz", G(s * HOLM, h - hoch / 2), G(s * HOLM, h + hoch / 2), .0275f, -1, 20);
                    b.Schlauch("rad_schwarz", new[] { G(s * (HOLM - .010f), h, -.004f), G(s * .040f, h, -.014f), G(0, h, -.016f) }, new[] { hoch * .56f, hoch * .50f, hoch * .62f }, 12, 4);
                    b.Stab("alu_roh", G(s * HOLM, h, -.036f), G(s * HOLM, h, -.018f), .0040f, -1, 8);
                }
                b.Stab("rad_schwarz", G(0, h - hoch * .55f), G(0, h + hoch * .55f), .024f, -1, 18);
            }
            b.Stab("orange", G(0, .772f), G(0, .780f), .017f, .014f, 16); // Steuersatzdeckel
            // Vorbau, direkt auf der oberen Brücke
            foreach (int s in new[] { -1, 1 })
            {
                b.Schlauch("rad_schwarz", new[] { G(s * .026f, .770f, .008f), G(s * .026f, .792f, .026f), G(s * .026f, .803f, .050f) }, new[] { .013f, .014f, .017f }, 12, 4);
                b.Stab("rad_schwarz", G(s * .036f, .803f, .050f), G(s * .016f, .803f, .050f), .0225f, -1, 18);
                foreach (float h in new[] { -.017f, .017f }) b.Stab("alu_roh", G(s * .026f, .803f + h, .060f), G(s * .026f, .803f + h, .077f), .0036f, -1, 8);
            }
            // Lenker 780 mm mit Anstieg und Rückbiegung
            var l = new List<Vector3>();
            foreach (var p in Rad.LENKER.Reverse()) l.Add(V(-p.x, p.y, p.z));
            l.AddRange(Rad.LENKER.Skip(1));
            b.Schlauch("carbon", l.ToArray(), new[] { .0112f, .0112f, .0125f, .0160f, .0160f, .0160f, .0125f, .0112f, .0112f }, 16, 5);
            foreach (int s in new[] { -1, 1 }) Cockpit(b, s);
            Zuege(b);
            Haengen("Lenkung", e, b);
        }

        /// Griff, Bremshebel, rechts dazu der Schalthebel
        static void Cockpit(Bauteil b, int s)
        {
            Vector3 innen = Rad.GriffOrt(s, -.066f), aussen = Rad.GriffOrt(s, .064f), quer = (aussen - innen).normalized;
            b.Stab("griffgummi", innen, aussen, .0158f, -1, 16);
            for (int i = 0; i < 15; i++) // Rillen
            {
                var p = Vector3.Lerp(innen, aussen, (i + 1) / 16f);
                b.Stab("griffgummi", p - quer * .0022f, p + quer * .0022f, .0172f, -1, 14);
            }
            b.Stab("orange", innen - quer * .007f, innen + quer * .003f, .0185f, -1, 16);
            b.Stab("rad_schwarz", aussen - quer * .002f, aussen + quer * .010f, .0190f, .0165f, 16);
            // Bremse: Schelle, Geberzylinder vor dem Lenker, Hebel für einen Finger
            var sch = innen - quer * .040f;
            Vector3 vor = V(0, -.34f, .94f).normalized;
            b.Stab("rad_schwarz", sch - quer * .007f, sch + quer * .007f, .0172f, -1, 16);
            b.Schlauch("rad_schwarz", new[] { sch + vor * .024f - quer * .048f, sch + vor * .030f - quer * .010f, sch + vor * .034f + quer * .024f }, new[] { .0085f, .0125f, .0105f }, 14, 5);
            b.Stab("alu_roh", sch + vor * .040f + quer * .020f + V(0, .011f, 0), sch + vor * .040f + quer * .020f - V(0, .011f, 0), .0050f, -1, 10);
            b.Schlauch("alu_roh", new[]
            {
                sch + vor * .040f + quer * .018f, sch + vor * .057f + quer * .040f, sch + vor * .056f + quer * .068f, sch + vor * .050f + quer * .094f, sch + vor * .056f + quer * .108f,
            }, new[] { .0062f, .0055f, .0052f, .0054f, .0044f }, 10, 5, .72f, Vector3.up);
            b.Stab("orange", sch + vor * .046f + quer * .010f, sch + vor * .054f + quer * .016f, .0045f, -1, 10);
            if (s < 0) return;
            var schalt = sch - quer * .020f;
            b.Stab("rad_schwarz", schalt - quer * .005f, schalt + quer * .005f, .0165f, -1, 14);
            b.Kasten("rad_schwarz", schalt + V(-.004f, -.026f, .008f), V(.040f, .022f, .036f), Quaternion.Euler(12, 0, 0), 3.5f);
            b.Schlauch("rad_schwarz", new[] { schalt + V(.004f, -.028f, .000f), schalt + V(.018f, -.030f, -.020f), schalt + V(.034f, -.026f, -.030f) }, new[] { .0045f, .0045f, .0062f }, 10, 4, .6f, Vector3.up);
        }

        static void Zuege(Bauteil b)
        {
            Vector3 L = Rad.GriffOrt(-1, -.066f), R = Rad.GriffOrt(1, -.066f);
            var port = G(-.026f, .705f, .020f);
            // links vorn: Leitung zum Bremssattel der Gabel, rechts: hintere Bremse und Schaltung in den Rahmen
            b.Schlauch("zug", new[] { L + V(.095f, -.010f, .030f), L + V(.170f, -.020f, .075f), G(-.030f, .735f, .090f), G(-.062f, .610f, .055f), G(-.074f, .470f, .036f) }, new[] { .0026f }, 7, 7);
            b.Schlauch("zug", new[] { R + V(-.095f, -.010f, .030f), R + V(-.175f, -.022f, .072f), G(.030f, .760f, .086f), G(-.018f, .735f, .062f), port }, new[] { .0026f }, 7, 7);
            b.Schlauch("zug", new[] { R + V(-.080f, -.036f, .010f), R + V(-.150f, -.060f, .060f), G(.030f, .725f, .080f), G(.036f, .705f, .050f), G(.025f, .690f, .016f) }, new[] { .0024f }, 7, 7);
        }

        // ---------- Tauchrohre: Ursprung = Rad.STEUER, bewegen sich beim Einfedern entlang der Lenkachse ----------
        static void Gabel(Transform e)
        {
            var b = new Bauteil { ursprung = Rad.STEUER };
            foreach (int s in new[] { -1, 1 })
            {
                b.Schlauch("gabel_unten", new[] { G(s * HOLM, -.020f, .004f), G(s * HOLM, .040f), G(s * HOLM, .200f), G(s * HOLM, .392f) }, new[] { .0215f, .0255f, .0245f, .0262f }, 20, 5);
                b.Stab("rad_schwarz", G(s * HOLM, .390f), G(s * HOLM, .400f), .0268f, .0225f, 18);
                // Ausfallende mit Achsklemmung
                b.Schlauch("gabel_unten", new[] { G(s * HOLM, .030f, .004f), G(s * HOLM, .006f, .036f), G(s * HOLM, -.002f, .050f) }, new[] { .022f, .021f, .0185f }, 14, 4);
                b.Schlauch("rahmen_hell", new[] { G(s * (HOLM + .0225f), .10f, .002f), G(s * (HOLM + .0232f), .20f, .004f), G(s * (HOLM + .0240f), .33f, .002f) }, new[] { .002f, .008f, .002f }, 8, 6, .4f);
            }
            b.Stab("alu_roh", Rad.VORN + V(-.100f, 0, 0), Rad.VORN + V(.100f, 0, 0), .0105f);
            b.Stab("rad_schwarz", Rad.VORN + V(.094f, 0, 0), Rad.VORN + V(.103f, 0, 0), .013f);
            // Brücke über dem Reifen
            var bogen = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float w = Mathf.PI * i / 10;
                bogen.Add(G(-Mathf.Cos(w) * HOLM, .372f + Mathf.Sin(w) * .046f, .030f - .006f * Mathf.Sin(w)));
            }
            b.Schlauch("gabel_unten", bogen.ToArray(), new[] { .017f, .015f, .013f, .012f, .012f, .012f, .012f, .012f, .013f, .015f, .017f }, 14, 3, .8f, VOR);
            // Kleines Schutzblech unter der Brücke
            Spritzschutz(b);
            Bremssattel(b, G(-.053f, .095f, -.052f), -30);
            b.Schlauch("zug", new[] { G(-.074f, .470f, .036f), G(-.100f, .360f, .022f), G(-.101f, .220f, .004f), G(-.066f, .115f, -.046f) }, new[] { .0026f }, 7, 7);
            Haengen("Tauchrohre", e, b);
        }

        static void Spritzschutz(Bauteil b)
        {
            const float R = Rad.RAD_VORN + .014f;
            for (int seite = 0; seite < 2; seite++)
            {
                // Außen- und Innenseite getrennt, damit das dünne Blech von beiden Seiten zu sehen ist
                float r = R + seite * .003f;
                var profil = new[] { P(-.042f, r - .016f), P(-.031f, r - .005f), P(-.014f, r), P(.014f, r), P(.031f, r - .005f), P(.042f, r - .016f) };
                b.Bogen("rad_schwarz", profil, 14, Rad.VORN, 92, 146, seite == 0);
            }
        }

        // ---------- Laufräder: Ursprung = Achse ----------
        static void Laufrad(Transform e, bool vorn)
        {
            float R = vorn ? Rad.RAD_VORN : Rad.RAD_HINTEN, kern = R - .041f;
            var b = new Bauteil();
            // Karkasse, Flanken in eigener Farbe
            var quer = new List<Vector2>();
            for (int i = 0; i <= 12; i++) { float w = Mathf.Lerp(-122, 122, i / 12f) * Mathf.Deg2Rad; quer.Add(P(Mathf.Sin(w) * .0305f, kern + Mathf.Cos(w) * .0315f)); }
            b.Dreh("reifen", quer.ToArray(), 72, default, false, 40);
            // Stollen: Mitte paarweise, dazwischen Übergang, außen kräftige Schulterstollen
            const int N = 66;
            for (int i = 0; i < N; i++)
            {
                float w = i * 360f / N;
                bool gerade = i % 2 == 0;
                foreach (int s in new[] { -1, 1 })
                {
                    Knopf(b, kern, w, s * (gerade ? 14 : 24), gerade ? .0068f : .0056f, .0082f, .0062f);
                    Knopf(b, kern, w + 180f / N + (gerade ? 0 : .8f), s * 57, .0062f, gerade ? .0098f : .0080f, .0068f);
                }
            }
            // Felge: Hohlkammer mit schrägen Flanken
            float f = R - .058f;
            b.Dreh("rad_schwarz", new[] { P(-.0125f, f - .004f), P(-.0165f, f + .004f), P(-.0170f, f - .006f), P(-.0125f, f - .017f), P(0, f - .0205f), P(.0125f, f - .017f), P(.0170f, f - .006f), P(.0165f, f + .004f), P(.0125f, f - .004f) }.Reverse().ToArray(), 72, default, false);
            for (int i = 0; i < 3; i++) Aufkleber(b, f - .0115f, i * 120 + 20, 34);
            // Nabe
            b.Dreh("rad_schwarz", new[] { P(-.050f, .001f), P(-.050f, .013f), P(-.034f, .015f), P(-.031f, .029f), P(-.027f, .029f), P(-.020f, .016f), P(.020f, .016f), P(.027f, .029f), P(.031f, .029f), P(.034f, .016f), P(.050f, .014f), P(.050f, .001f) }, 24, default);
            // 32 Speichen, dreifach gekreuzt, mit Nippeln
            for (int i = 0; i < 32; i++)
            {
                int s = i % 2 == 0 ? -1 : 1, zug = i % 4 < 2 ? -1 : 1;
                float an = i * 11.25f * Mathf.Deg2Rad, na = an + zug * 1.08f;
                Vector3 felge = V(s * .003f, Mathf.Sin(an) * (f - .019f), Mathf.Cos(an) * (f - .019f)), nabe = V(s * .029f, Mathf.Sin(na) * .0265f, Mathf.Cos(na) * .0265f);
                b.Stab("stahl", nabe, felge, .0013f, -1, 5);
                b.Stab("orange", Vector3.Lerp(nabe, felge, .955f), felge, .0025f, -1, 6);
            }
            Bremsscheibe(b, vorn ? -.0445f : -.0465f);
            if (!vorn) // Ritzelpaket rechts, sieben Kränze
                for (int i = 0; i < 7; i++) Zahnkranz(b, "kettenstahl", V(.034f + i * .0047f, 0, 0), .052f - i * .0046f, 25 - i * 2, .0010f);
            Haengen(vorn ? "Laufrad vorn" : "Laufrad hinten", e, b);
        }

        static void Knopf(Bauteil b, float kern, float umfang, float quer, float bx, float bz, float hoch)
        {
            var q = Quaternion.AngleAxis(-umfang, Vector3.right) * Quaternion.identity;
            // y zeigt vom Mittelpunkt nach außen, danach um die Lauflinie zur Seite gekippt
            var M = Matrix4x4.Rotate(q) * Matrix4x4.Translate(V(0, kern, 0)) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, -quer)) * Matrix4x4.Translate(V(0, .0312f + hoch * .5f - .001f, 0));
            b.Stollen("reifen", M, V(bx, hoch * .5f + .001f, bz), .80f);
        }

        static void Aufkleber(Bauteil b, float r, float von, float weit)
        {
            foreach (int s in new[] { -1, 1 })
                b.Bogen("rahmen_hell", new[] { P(s * .0172f, r + .0040f), P(s * .0156f, r - .0030f) }, 10, default, von, von + weit, s > 0);
        }

        static void Bremsscheibe(Bauteil b, float x)
        {
            const float R = .100f;
            b.Dreh("stahl", new[] { P(-.0010f, .083f), P(-.0010f, R), P(.0010f, R), P(.0010f, .083f), P(-.0010f, .083f) }, 60, V(x, 0, 0));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60 * Mathf.Deg2Rad, c = a + .42f;
                Vector3 A = V(x, Mathf.Sin(a) * .030f, Mathf.Cos(a) * .030f), B = V(x, Mathf.Sin(c) * .085f, Mathf.Cos(c) * .085f);
                b.Schlauch("rad_schwarz", new[] { A, Vector3.Lerp(A, B, .5f) + V(0, Mathf.Sin(a) * .006f, Mathf.Cos(a) * .006f), B }, new[] { .0065f, .0046f, .0055f }, 8, 3, .2f);
            }
            b.Dreh("rad_schwarz", new[] { P(-.0014f, .001f), P(-.0014f, .034f), P(.0014f, .034f), P(.0014f, .001f) }, 24, V(x, 0, 0));
            for (int i = 0; i < 30; i++) // Löcher als dunkle Punkte, kosten kaum etwas
            {
                float w = i * 12 * Mathf.Deg2Rad, r = .0875f + i % 3 * .004f;
                var p = V(x, Mathf.Sin(w) * r, Mathf.Cos(w) * r);
                b.Stab("zug", p - V(.0013f, 0, 0), p + V(.0013f, 0, 0), .0026f, -1, 6);
            }
        }

        static void Zahnkranz(Bauteil b, string mat, Vector3 ort, float r, int zaehne, float dick)
        {
            var u = new Vector2[zaehne * 4];
            for (int i = 0; i < u.Length; i++)
            {
                float w = i * Mathf.PI * 2 / u.Length, rr = i % 4 < 2 ? r + .0028f : r - .0022f;
                u[i] = P(ort.z + Mathf.Cos(w) * rr, ort.y + Mathf.Sin(w) * rr);
            }
            b.Blech(mat, u, ort.x - dick, ort.x + dick);
        }

        // ---------- Antrieb ----------
        /// Ursprung = Tretlager, Kurbelarme stehen waagrecht (rechts vorn)
        static void Kurbel(Transform e)
        {
            var b = new Bauteil();
            b.Stab("stahl", V(-.075f, 0, 0), V(.075f, 0, 0), .012f);
            foreach (int s in new[] { -1, 1 })
            {
                b.Schlauch("carbon", new[] { V(s * .068f, 0, 0), V(s * .078f, 0, s * .05f), V(s * .086f, 0, s * .12f), V(s * .088f, 0, s * Rad.KURBEL) }, new[] { .022f, .0155f, .0135f, .0155f }, 16, 5, .62f);
                b.Stab("orange", V(s * .080f, 0, 0), V(s * .084f, 0, 0), .0095f);
                b.Stab("alu_roh", V(s * .092f, 0, s * Rad.KURBEL), V(s * .099f, 0, s * Rad.KURBEL), .008f);
            }
            Zahnkranz(b, "rad_schwarz", V(.0535f, 0, 0), Rad.KETTENBLATT, 34, .0016f);
            b.Dreh("alu_roh", new[] { P(.0545f, .001f), P(.0565f, .034f), P(.0545f, .044f) }.Reverse().ToArray(), 30, default, false);
            for (int i = 0; i < 5; i++) { float w = i * 72 * Mathf.Deg2Rad; b.Stab("orange", V(.0525f, Mathf.Sin(w) * .050f, Mathf.Cos(w) * .050f), V(.0570f, Mathf.Sin(w) * .050f, Mathf.Cos(w) * .050f), .0052f, -1, 10); }
            Haengen("Kurbelarme", e, b);
        }

        /// Breites Plattformpedal mit Pins
        static void Pedal(Transform e)
        {
            var b = new Bauteil();
            foreach (float z in new[] { -.047f, .047f }) b.Kasten("rad_schwarz", V(0, 0, z), V(.100f, .014f, .012f), null, 5);
            foreach (float x in new[] { -.045f, 0, .045f }) b.Kasten("rad_schwarz", V(x, 0, 0), V(x == 0 ? .030f : .012f, x == 0 ? .017f : .013f, .092f), null, 5);
            foreach (float x in new[] { -.040f, -.015f, .015f, .040f })
                foreach (float z in new[] { -.047f, .047f })
                    b.Stab("stahl", V(x, -.0115f, z), V(x, .0115f, z), .0017f, -1, 6);
            Haengen("Pedal", e, b, false);
        }

        /// Kettenstück der Länge 1 entlang z, wird auf die Strecke gelegt
        static void Kette(Transform e, int glieder)
        {
            var b = new Bauteil();
            for (int i = 0; i < glieder; i++)
            {
                float z = (i + .5f) / glieder, x = i % 2 == 0 ? .0034f : .0022f;
                foreach (int s in new[] { -1, 1 }) b.Stollen("kettenstahl", Matrix4x4.TRS(V(s * x, 0, z), Quaternion.Euler(0, 0, -90 * s), Vector3.one), V(.0040f, .0008f, .62f / glieder), 1);
                b.Stollen("kettenstahl", Matrix4x4.TRS(V(0, 0, z - .5f / glieder), Quaternion.identity, Vector3.one), V(.0040f, .0030f, .11f / glieder), 1);
                b.Stollen("kettenstahl", Matrix4x4.TRS(V(0, 0, z - .5f / glieder), Quaternion.Euler(0, 0, 180), Vector3.one), V(.0040f, .0030f, .11f / glieder), 1);
            }
            Haengen("Kette", e, b, false);
        }
    }
}
