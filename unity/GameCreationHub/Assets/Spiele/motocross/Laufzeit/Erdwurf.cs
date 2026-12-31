using System;
using UnityEngine;

namespace Mx
{
    /// Flugbahnen der Erde, die ein Rad losreißt: Klumpen und Krümel werden vom Stollen mitgenommen, fliegen mit Luftwiderstand,
    /// prallen auf dem echten Gelände auf, zerfallen oder bleiben liegen. Rechnet ohne Szene, gezeichnet wird in Dreck.cs
    public sealed class Erdwurf
    {
        /// Netze (Editor/MotocrossDreck.cs baut sie in dieser Reihenfolge): 0 = großer Klumpen, 1 und 2 = mittlere, 3 und 4 = Krümel.
        /// So viele Stücke jeder Sorte gibt es höchstens. Ist der Ring voll, verschwindet das älteste
        public static readonly int[] PLATZ = { 110, 190, 190, 600, 600 };
        public const int SORTEN = 5, KRUEMEL = 3;
        /// Ab dieser Größe (Meter) zerspringt ein Klumpen beim harten Aufprall
        const float ZERFALL = .05f, HART = 6.5f;
        /// So lange liegen Klumpen und Krümel, bevor sie einsinken (Sekunden)
        const float LIEGT = 14, LIEGT_KRUEMEL = 6, SINKT = .6f;
        const float SCHWER = 9.81f;
        /// Luftwiderstand je Meter = WIDERSTAND / Durchmesser: ein Krümel (1 cm) bremst fünfmal so stark wie ein Klumpen (5 cm)
        const float WIDERSTAND = 3.6e-4f;

        struct Stueck
        {
            public Vector3 ort, v, achse;
            public float winkel, dreh, groesse, uhr;
            /// 0 = frei · 1 = fliegt · 2 = liegt · 3 = sinkt ein
            public byte stand;
        }
        /// Aufbau, den Graphics.RenderMeshInstanced verlangt: Die Namen der Felder sind vorgeschrieben.
        /// Mit der Lage vom vorigen Bild bekommt jedes Stück richtige Bewegungsunschärfe und zieht keine Schlieren
        public struct Bild { public Matrix4x4 objectToWorld, prevObjectToWorld; }

        readonly Stueck[][] stuecke = new Stueck[SORTEN][];
        readonly Matrix4x4[][] lagen = new Matrix4x4[SORTEN][];
        readonly int[] naechstes = new int[SORTEN];
        /// Fertig zum Zeichnen, nach Sorte; nur die ersten zahl[sorte] gelten
        public readonly Bild[][] bilder = new Bild[SORTEN][];
        public readonly int[] zahl = new int[SORTEN];
        /// Zum Prüfen: So viele fliegen gerade
        public int Fliegend { get; private set; }

        readonly Func<float, float, float> hoehe, fein;
        uint zufall = 2463534242;

        /// hoehe = grobes Gelände, fein = genaue Höhe mit Rillen (nur beim Aufprall gefragt, darf null sein)
        public Erdwurf(Func<float, float, float> hoehe, Func<float, float, float> fein = null)
        {
            this.hoehe = hoehe;
            this.fein = fein;
            for (int i = 0; i < SORTEN; i++)
            {
                stuecke[i] = new Stueck[PLATZ[i]];
                lagen[i] = new Matrix4x4[PLATZ[i]];
                bilder[i] = new Bild[PLATZ[i]];
            }
        }

        /// 0 … 1
        public float Zufall()
        {
            zufall ^= zufall << 13;
            zufall ^= zufall >> 17;
            zufall ^= zufall << 5;
            return zufall * (1f / 4294967296f);
        }
        public float Zufall(float a, float b) => a + (b - a) * Zufall();

        /// Wie schnell ein Stück den Reifen verlässt. Der Stollen bewegt sich auf seinem Kreis gegen den Boden mit fahrt − felge in Fahrtrichtung
        /// und steigt hinten hoch; die Erde nimmt nur einen Teil davon mit.
        /// fahrt = Geschwindigkeit des Rads · vorn, auf = Richtung und Hochachse des Rads · felge = Umfangsgeschwindigkeit (m/s)
        /// winkel = wie weit der Stollen schon hochgelaufen ist (Bogenmaß) · mit = Anteil 0 … 1
        public static Vector3 Schleuder(Vector3 fahrt, Vector3 vorn, Vector3 auf, float felge, float winkel, float mit)
            => (fahrt - vorn * (felge * Mathf.Cos(winkel)) + auf * (felge * Mathf.Sin(winkel))) * mit;

        /// So hoch steigt der höchste Bogen (Meter) · größer FLACH = mehr Erde dicht über dem Boden, weniger ganz oben
        public const float BOGEN = 2.3f, FLACH = 1.8f;
        static readonly float STEIGT = Mathf.Sqrt(2 * SCHWER * BOGEN);
        /// Wo der Stollen die Erde loslässt (Bogenmaß). Bei Tempo schleudert er sie viel früher weg, deshalb wird der Bogen flacher statt höher. z = Zufall 0 … 1
        public static float Winkel(float felge, float z) => .04f + Mathf.Asin(Mathf.Min(.6f, STEIGT / Mathf.Max(felge, 1))) * Mathf.Pow(z, FLACH);

        /// Klumpen je Sekunde. reibt = wie schnell das Rad gegen den Boden schrubbt (m/s, durchdrehen und querrutschen), locker 0 … 1
        public static float Klumpen(float reibt, float locker) => Mathf.Min(130, Mathf.Max(0, reibt - .4f) * 22 * (.25f + .75f * locker));
        /// Krümel je Klumpen
        public const float KRUEMEL_JE = 6;

        /// Ein Stück losschicken. groesse = Durchmesser in Metern (ab 2,2 cm Klumpen, darunter Krümel)
        public void Wirf(Vector3 ort, Vector3 v, float groesse)
        {
            int s = groesse > .055f ? 0 : groesse > .022f ? 1 + (int)(Zufall() * 1.999f) : KRUEMEL + (int)(Zufall() * 1.999f);
            int n = naechstes[s];
            naechstes[s] = (n + 1) % PLATZ[s];
            var achse = new Vector3(Zufall(-1, 1), Zufall(-1, 1), Zufall(-1, 1));
            float lang = Mathf.Sqrt(achse.x * achse.x + achse.y * achse.y + achse.z * achse.z);
            achse = lang > .05f ? achse * (1 / lang) : new Vector3(1, 0, 0);
            ref var a = ref stuecke[s][n];
            a = new Stueck { ort = ort, v = v, achse = achse, winkel = Zufall(0, 6.28f), dreh = Zufall(-22, 22), groesse = groesse, stand = 1 };
            lagen[s][n] = Lage(a, 1);
        }
        /// Zufällige Größe: viele kleine, wenige große. grob 0 … 1 = wie klumpig der Boden ist
        public float Klumpengroesse(float grob)
        {
            float g = Zufall();
            return .018f + (.024f + .040f * grob) * g * g * g * g; // große Brocken sind selten, sonst wirkt der Wurf wie ein Haufen Kugeln
        }
        public float Kruemelgroesse() => Zufall(.007f, .021f);

        /// Alles weg (Neustart, Sprung an einen anderen Ort)
        public void Leere()
        {
            foreach (var l in stuecke) Array.Clear(l, 0, l.Length);
            Array.Clear(zahl, 0, SORTEN);
        }

        /// Ein Bild weiter und die Liste zum Zeichnen füllen. auge = Kamera, weit = Sichtweite: Was dahinter oder direkt vor der Linse ist, fehlt
        public void Schritt(float dt, Vector3 auge, float weit)
        {
            Fliegend = 0;
            for (int s = 0; s < SORTEN; s++)
            {
                var liste = stuecke[s];
                var alt = lagen[s];
                var ziel = bilder[s];
                int n = 0;
                for (int i = 0; i < liste.Length; i++)
                {
                    ref var a = ref liste[i];
                    if (a.stand == 0) continue;
                    var vorher = alt[i];
                    if (a.stand == 1)
                    {
                        Fliegend++;
                        if (dt > 0) Fliege(ref a, s, dt);
                        alt[i] = Lage(a, 1);
                    }
                    else
                    {
                        a.uhr -= dt;
                        if (a.stand == 2 && a.uhr <= 0) { a.stand = 3; a.uhr = SINKT; }
                        if (a.stand == 3)
                        {
                            if (a.uhr <= 0) { a.stand = 0; continue; }
                            alt[i] = Lage(a, a.uhr / SINKT);
                        }
                    }
                    float x = a.ort.x - auge.x, y = a.ort.y - auge.y, z = a.ort.z - auge.z, d = x * x + y * y + z * z;
                    if (d > weit * weit || d < 3.2f) continue; // unter 1,8 m vor der Linse wäre ein Klumpen ein schwarzer Fleck
                    ziel[n].objectToWorld = alt[i];
                    ziel[n++].prevObjectToWorld = vorher;
                }
                zahl[s] = n;
            }
        }

        void Fliege(ref Stueck a, int sorte, float dt)
        {
            float tempo = Mathf.Sqrt(a.v.x * a.v.x + a.v.y * a.v.y + a.v.z * a.v.z);
            float bremst = 1 / (1 + WIDERSTAND / a.groesse * tempo * dt);
            a.v.x *= bremst;
            a.v.z *= bremst;
            a.v.y = a.v.y * bremst - SCHWER * dt;
            a.ort.x += a.v.x * dt;
            a.ort.y += a.v.y * dt;
            a.ort.z += a.v.z * dt;
            a.winkel += a.dreh * dt;
            // Erst nah am Boden die genaue Höhe mit Rillen holen, das ist teurer
            float h = hoehe(a.ort.x, a.ort.z);
            if (a.ort.y > h + .25f) return;
            if (fein != null) h = fein(a.ort.x, a.ort.z);
            h += a.groesse * .28f;
            if (a.ort.y > h) return;
            a.ort.y = h;
            if (a.v.y > 0) return; // gerade erst aus dem Boden gerissen
            Pralle(ref a, sorte, tempo);
        }
        void Pralle(ref Stueck a, int sorte, float tempo)
        {
            const float D = .4f;
            float x = a.ort.x, z = a.ort.z;
            var n = new Vector3(hoehe(x - D, z) - hoehe(x + D, z), 2 * D, hoehe(x, z - D) - hoehe(x, z + D));
            n *= 1 / Mathf.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z);
            float rein = a.v.x * n.x + a.v.y * n.y + a.v.z * n.z;
            if (sorte < KRUEMEL && a.groesse > ZERFALL && tempo > HART)
            {
                // Zerspringt: ein kleinerer Klumpen bleibt übrig, der Rest wird zu Krümeln
                for (int i = 0; i < 4; i++)
                    Wirf(a.ort, a.v * Zufall(.15f, .5f) - n * (rein * Zufall(.3f, .7f)) + new Vector3(Zufall(-1, 1), 0, Zufall(-1, 1)), Kruemelgroesse() * 1.4f);
                a.groesse *= .7f;
            }
            // Erde federt kaum: ein Fünftel zurück, längs verliert sie die Hälfte
            var quer = a.v - n * rein;
            a.v = quer * .5f - n * (rein * (sorte < KRUEMEL ? .22f : .12f));
            a.dreh *= .6f;
            if (a.v.x * a.v.x + a.v.y * a.v.y + a.v.z * a.v.z > .8f) return;
            a.stand = 2;
            a.uhr = sorte < KRUEMEL ? LIEGT : LIEGT_KRUEMEL;
        }

        /// Drehung um achse, gleichmäßig skaliert. da < 1: Das Stück sinkt in den Boden, statt plötzlich zu verschwinden
        static Matrix4x4 Lage(in Stueck a, float da)
        {
            float g = a.groesse, c = Mathf.Cos(a.winkel), s = Mathf.Sin(a.winkel), t = 1 - c, x = a.achse.x, y = a.achse.y, z = a.achse.z;
            Matrix4x4 m = default;
            m.m00 = (t * x * x + c) * g;
            m.m01 = (t * x * y - s * z) * g;
            m.m02 = (t * x * z + s * y) * g;
            m.m10 = (t * x * y + s * z) * g;
            m.m11 = (t * y * y + c) * g;
            m.m12 = (t * y * z - s * x) * g;
            m.m20 = (t * x * z - s * y) * g;
            m.m21 = (t * y * z + s * x) * g;
            m.m22 = (t * z * z + c) * g;
            m.m03 = a.ort.x;
            m.m13 = a.ort.y - (1 - da) * g * .8f;
            m.m23 = a.ort.z;
            m.m33 = 1;
            return m;
        }
    }
}
