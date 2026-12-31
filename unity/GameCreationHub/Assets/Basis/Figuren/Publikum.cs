using System;
using Basis.Hub;
using Figur;
using UnityEngine;
using UnityEngine.Rendering;

namespace Figuren
{
    /// Publikum für alle Spiele: Leute in Alltagskleidung stehen, sitzen, klatschen, filmen, schwenken Fahnen, drehen sich zum Fahrzeug mit
    /// und reißen bei Jubel(…) die Arme hoch. Billig, weil nur die nächsten sechs echte Knochen haben (Haut). Alle anderen sind fertige Netze
    /// in eingebackenen Haltungen (PublikumDaten), gezeichnet mit Graphics.RenderMeshInstanced; die fernen ohne Schatten.
    /// Benutzen: Komponente anlegen, daten = PublikumBau.Baue(), leute füllen, rad = Fahrzeug (leer = die Kamera).
    public class Publikum : MonoBehaviour
    {
        public enum Haltung { Haengend, Verschraenkt, Taschen, Huefte, Gelaender, Klatschen, Sitzen, Posten, Handy, Fahne }

        /// koerper = Aussehen: beliebige Zahl, Typ = Zahl % 8, Fassung (Farben) = Zahl / 8 % 3
        [Serializable] public struct Person { public Vector3 ort; public float yaw, groesse; public int koerper; public Haltung haltung; }

        /// Gibt es 24 verschiedene: 8 Leute in je 3 Farben
        public const int AUSSEHEN = 24;

        public PublikumDaten daten;
        public Person[] leute;
        public Transform rad;
        /// Haut bis nahBis, eingebackene Netze mit Schatten bis mittelBis, danach die grobe Stufe bis weg. spiegelBis: so weit auch hinter der Kamera
        public float nahBis = 13, mittelBis = 28, weg = 420, spiegelBis = 60;

        /// Ab VOLL Leuten in der Mitte (dicht vor einer Tribüne) reicht jedes zweite Bild der Bewegungen, das hält die Zeichenaufrufe klein
        const int NAH = 6, FASSUNGEN = 3, VOLL = 60;
        bool voll;
        /// Materialien im gerade laufenden Bildstil: je Typ drei Fassungen und die Haare, am Ende die Dinge
        Material[] stoffe;
        string stil;

        static Publikum da;

        /// Was jeder gerade tut
        struct Zustand
        {
            public float jubel, soll, warte, phase, yaw;
            /// Eigenart 0…1: wer beide Arme hebt, wer die Faust, wer danach klatscht
            public float art;
        }
        Zustand[] stand;

        // Zeichenlisten: Schlüssel = Aussehen, Stufe, Bild
        Matrix4x4[][] paket;
        int[] zahl, benutzt;
        int benutztN;
        Matrix4x4[][] dingPaket;
        int[] dingZahl;

        // Platz für die Nahen
        class Platz
        {
            public GameObject g, ding;
            public SkinnedMeshRenderer haut;
            public MeshFilter dingNetz;
            public Transform[] knochen;
            public int wer = -1;
        }
        Platz[] plaetze;
        readonly Vector3[] P = new Vector3[Masse.N];
        readonly Quaternion[] W = new Quaternion[Masse.N];
        readonly int[] naechste = new int[NAH];
        readonly float[] naechsteD = new float[NAH];
        readonly Plane[] ebenen = new Plane[6];
        static readonly int[] KEINE = new int[0];
        Vector3 radAlt;
        float gruss;

        /// Zuletzt gezeichnet, für Prüfläufe: Leute mit Haut, mittlere, ferne, Zeichenaufrufe
        [NonSerialized] public int nahZahl, mittelZahl, fernZahl, aufrufe;

        // ---------- Leben ----------
        void OnEnable()
        {
            da = this;
            HubStopp.JedesBild += Update; // solange F8 das Spiel anhält, sonst wäre die Tribüne leer
            int n = leute?.Length ?? 0;
            stand = new Zustand[n];
            for (int i = 0; i < n; i++) stand[i] = new Zustand { phase = Zahl(i, 3) * 40, art = Zahl(i, 9), yaw = leute[i].yaw * Mathf.Rad2Deg };
            if (!daten || daten.typen == null || daten.typen.Length == 0) { benutzt = zahl = KEINE; return; }
            // Je Typ: drei Fassungen in zwei Stufen, dazu eine Liste für die Schatten
            int k = daten.typen.Length * (FASSUNGEN * 2 + 1) * Posen.GESAMT;
            paket = new Matrix4x4[k][];
            zahl = new int[k];
            benutzt = new int[k];
            benutztN = 0;
            int d = 1 + daten.fahne.Length;
            dingPaket = new Matrix4x4[d][];
            dingZahl = new int[d];
            Stoffe();
            plaetze = new Platz[NAH];
            for (int i = 0; i < NAH; i++) plaetze[i] = NeuerPlatz(i);
        }

        void OnDisable()
        {
            if (da == this) da = null;
            HubStopp.JedesBild -= Update;
            if (plaetze != null) foreach (var p in plaetze) if (p?.g) Destroy(p.g);
            plaetze = null;
        }

        /// Retro (Taste T) tauscht nur Renderer aus. Was hier von Hand gezeichnet wird, muss selbst fragen, sonst steht ein glattes Publikum
        /// in der groben Welt. Nur beim Wechsel, denn jede Frage kostet Speicher
        void Stoffe()
        {
            if (stoffe != null && stil == Stil.Schalter.Aktuell) return;
            stil = Stil.Schalter.Aktuell;
            const int JE = FASSUNGEN + 1;
            stoffe = new Material[daten.typen.Length * JE + 1];
            for (int i = 0; i < daten.typen.Length; i++)
            {
                for (int f = 0; f < FASSUNGEN; f++) stoffe[i * JE + f] = Stil.Schalter.Stoff(daten.typen[i].stoff[f]);
                stoffe[i * JE + FASSUNGEN] = Stil.Schalter.Stoff(daten.typen[i].haar);
            }
            stoffe[^1] = Stil.Schalter.Stoff(daten.dinge);
        }
        Material Stoff(int typ, int fassung) => stoffe[typ * (FASSUNGEN + 1) + fassung];

        Platz NeuerPlatz(int nr)
        {
            var p = new Platz { g = new GameObject("Zuschauer nah " + nr) { layer = gameObject.layer }, knochen = new Transform[Masse.N] };
            p.g.transform.SetParent(transform, false);
            for (int i = 0; i < Masse.N; i++)
            {
                p.knochen[i] = new GameObject(((K)i).ToString()).transform;
                p.knochen[i].SetParent(i == 0 ? p.g.transform : p.knochen[Masse.ELTERN[i]], false);
            }
            p.haut = p.g.AddComponent<SkinnedMeshRenderer>();
            p.haut.bones = p.knochen;
            p.haut.localBounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(2.4f, 3, 2.4f));
            p.haut.quality = SkinQuality.Bone4;
            // Wer den Platz wechselt, springt: ohne eigene Bewegungsvektoren verwischt dabei nichts
            p.haut.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            p.haut.skinnedMotionVectors = false;
            p.ding = new GameObject("Ding") { layer = gameObject.layer };
            p.ding.transform.SetParent(p.g.transform, false);
            p.dingNetz = p.ding.AddComponent<MeshFilter>();
            var z = p.ding.AddComponent<MeshRenderer>();
            z.sharedMaterial = stoffe[^1];
            z.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            p.g.SetActive(false);
            return p;
        }

        /// Übliche Mischung für Stehende, zufall 0…1. gelaender = steht direkt an einem Gitter
        public static Haltung Steht(float zufall, bool gelaender = false)
        {
            if (gelaender && zufall < .34f) return Haltung.Gelaender;
            float u = gelaender ? (zufall - .34f) / .66f : zufall;
            return u < .20f ? Haltung.Haengend : u < .36f ? Haltung.Verschraenkt : u < .53f ? Haltung.Taschen : u < .62f ? Haltung.Huefte : u < .81f ? Haltung.Klatschen : u < .94f ? Haltung.Handy : Haltung.Fahne;
        }

        /// Feste Zufallszahl 0…1 je Person
        static float Zahl(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + 77 * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        // ---------- Jubel ----------
        /// Die Leute im Umkreis (25 bis 70 m) reißen die Arme hoch, die nächsten zuerst und am längsten. staerke 0…1
        public static void Jubel(Vector3 ort, float staerke)
        {
            if (!da || da.stand == null || staerke <= 0) return;
            staerke = Mathf.Clamp01(staerke);
            float umkreis = 25 + 45 * staerke;
            int wuerfel = (int)(Time.time * 3);
            for (int i = 0; i < da.leute.Length; i++)
            {
                float d = Vector3.Distance(da.leute[i].ort, ort);
                if (d > umkreis || da.leute[i].haltung == Haltung.Posten) continue;
                float s = staerke * (1.25f - d / umkreis) * (.7f + .6f * Zahl(i, wuerfel));
                if (s < .22f || s < da.stand[i].soll) continue;
                da.stand[i].soll = Mathf.Clamp01(s * 1.3f);
                da.stand[i].warte = d / 90 + .25f * Zahl(i, 5);
            }
        }

        // ---------- Jedes Bild ----------
        // In Update, damit auch das Bilder-Werkzeug (Kamera.Render in einer Coroutine) die Leute sieht
        void Update()
        {
            if (!daten || plaetze == null || leute == null || stand.Length != leute.Length || Camera.main is not { } kam) return;
            Stoffe();
            float t = Time.time, dt = Mathf.Min(Time.deltaTime, .05f);
            var auge = kam.transform.position;
            var blick = rad ? rad.position : auge;
            if (rad)
            {
                float v = (rad.position - radAlt).magnitude / Mathf.Max(dt, .001f);
                radAlt = rad.position;
                gruss -= dt;
                // Wer dicht dran ist, winkt auch ohne Sprung
                if (gruss < 0 && v > 9 && v < 80) { gruss = .5f; Jubel(rad.position, .32f); }
            }
            for (int i = 0; i < benutztN; i++) zahl[benutzt[i]] = 0;
            benutztN = 0;
            Array.Clear(dingZahl, 0, dingZahl.Length);
            voll = mittelZahl > VOLL;
            mittelZahl = fernZahl = aufrufe = 0;
            GeometryUtility.CalculateFrustumPlanes(kam, ebenen);

            Naechste(auge);
            for (int i = 0; i < leute.Length; i++)
            {
                ref var z = ref stand[i];
                if (z.warte > 0) z.warte -= dt;
                else
                {
                    z.jubel = Mathf.MoveTowards(z.jubel, z.soll, dt * (z.soll > z.jubel ? 5 : 1.3f));
                    if (z.jubel >= z.soll) z.soll = Mathf.Max(0, z.soll - dt * .42f);
                }
                float d = (leute[i].ort - auge).sqrMagnitude;
                if (d > weg * weg) continue;
                Folge(leute[i], ref z, blick, dt);
                if (Array.IndexOf(naechste, i) >= 0) continue;
                bool sichtbar = Sichtbar(leute[i].ort);
                if (!sichtbar && d > spiegelBis * spiegelBis) continue;
                bool mittel = sichtbar && d < mittelBis * mittelBis;
                Lege(i, t, mittel);
                if (mittel) mittelZahl++; else fernZahl++;
            }
            foreach (var p in plaetze) Zeige(p, t);
            Zeichne(auge);
        }

        bool Sichtbar(Vector3 fuss)
        {
            for (int i = 0; i < 6; i++)
            {
                var e = ebenen[i];
                if (e.normal.x * fuss.x + e.normal.y * (fuss.y + .9f) + e.normal.z * fuss.z + e.distance < -1.8f) return false;
            }
            return true;
        }

        /// Die nächsten Leute vor der Kamera bekommen die sechs Plätze. Wer schon einen hat, behält ihn etwas länger, sonst flackert der Wechsel
        void Naechste(Vector3 auge)
        {
            int n = 0;
            float grenze = nahBis * nahBis;
            for (int i = 0; i < leute.Length; i++)
            {
                float d = (leute[i].ort + Vector3.up - auge).sqrMagnitude;
                if (d > grenze * 1.3f || !Sichtbar(leute[i].ort)) continue;
                if (HatPlatz(i)) d *= .75f;
                if (d > grenze || n == NAH && d >= naechsteD[NAH - 1]) continue;
                int j = n < NAH ? n++ : NAH - 1;
                for (; j > 0 && naechsteD[j - 1] > d; j--) { naechsteD[j] = naechsteD[j - 1]; naechste[j] = naechste[j - 1]; }
                naechsteD[j] = d;
                naechste[j] = i;
            }
            nahZahl = n;
            for (int i = n; i < NAH; i++) naechste[i] = -1;
            // Erst frei machen, dann neu besetzen
            foreach (var p in plaetze) if (p.wer >= 0 && Array.IndexOf(naechste, p.wer) < 0) { p.wer = -1; p.g.SetActive(false); }
            for (int i = 0; i < n; i++)
            {
                if (HatPlatz(naechste[i])) continue;
                foreach (var p in plaetze) if (p.wer < 0) { Setze(p, naechste[i]); break; }
            }
        }

        bool HatPlatz(int wer)
        {
            foreach (var p in plaetze) if (p.wer == wer) return true;
            return false;
        }

        void Setze(Platz p, int wer)
        {
            p.wer = wer;
            Aussehen(wer, out int typ, out int fassung);
            var q = daten.typen[typ];
            p.haut.sharedMesh = q.nah;
            p.haut.sharedMaterials = new[] { Stoff(typ, fassung), Stoff(typ, FASSUNGEN) };
            for (int i = 1; i < Masse.N; i++) p.knochen[i].localPosition = q.masse.ab[i];
            p.g.SetActive(true);
        }

        void Aussehen(int wer, out int typ, out int fassung)
        {
            int n = daten.typen.Length, k = Mathf.Abs(leute[wer].koerper);
            typ = k % n;
            fassung = k / n % FASSUNGEN;
        }

        /// Mitdrehen zum Fahrzeug: stehend bis 42°, sitzend bis 16°, nicht schneller als ein Mensch
        void Folge(in Person p, ref Zustand z, Vector3 blick, float dt)
        {
            float dx = blick.x - p.ort.x, dz = blick.z - p.ort.z, weit = p.haltung == Haltung.Sitzen ? 16 : 42;
            float nah = Mathf.Clamp01(1.5f - Mathf.Sqrt(dx * dx + dz * dz) / 60), grund = p.yaw * Mathf.Rad2Deg;
            float ziel = Mathf.Clamp(Mathf.DeltaAngle(grund, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg), -weit, weit) * nah;
            z.yaw = grund + Mathf.MoveTowards(Mathf.DeltaAngle(grund, z.yaw), ziel, dt * 130);
        }

        // ---------- Wer macht was ----------
        static Satz Ruhe(in Person p, in Zustand z, float w, out float anteil)
        {
            anteil = 0;
            // Klatscht in Schüben, dazwischen steht oder sitzt er einfach
            bool schub = Mathf.Sin(w * .45f) > .1f;
            float takt = Mathf.Repeat(w * (2.2f + .5f * z.art), 1);
            switch (p.haltung)
            {
                case Haltung.Verschraenkt: return Satz.Verschraenkt;
                case Haltung.Taschen: return Satz.Taschen;
                case Haltung.Huefte: return Satz.Huefte;
                case Haltung.Gelaender: return Satz.Gelaender;
                case Haltung.Handy: return Satz.Handy;
                case Haltung.Klatschen when schub: anteil = takt; return Satz.Klatschen;
                case Haltung.Posten:
                case Haltung.Fahne: anteil = Mathf.Repeat(w * (.55f + .2f * z.art), 1); return Satz.Fahne;
                case Haltung.Sitzen:
                    if (schub && z.art > .8f) { anteil = takt; return Satz.SitzKlatschen; }
                    anteil = Mathf.Floor(Mathf.Repeat(z.art * 7.3f, 1) * 3) / 3 + .01f;
                    return Satz.Sitzen;
                default: anteil = z.phase % 2 < 1 ? 0 : .5f; return Satz.Stehen;
            }
        }

        static Satz Freude(in Person p, in Zustand z, float w, out float anteil)
        {
            anteil = Mathf.Repeat(w * (.85f + .3f * z.art), 1);
            return p.haltung == Haltung.Sitzen ? Satz.SitzJubel : z.art < .35f ? Satz.Faust : Satz.Jubel;
        }

        static float Mitmachen(in Person p, in Zustand z) => p.haltung is Haltung.Posten or Haltung.Fahne ? 0 : p.haltung == Haltung.Handy ? Mathf.Clamp01(z.jubel * 2.5f - 1.5f) : z.jubel;

        /// Schmal oder kräftig: Breite im Verhältnis zur Höhe, fest je Person
        static Vector3 Wuchs(in Person p, in Zustand z)
        {
            float b = p.groesse * (.95f + .12f * Mathf.Repeat(z.art * 13.7f, 1));
            return new Vector3(b, p.groesse, b);
        }

        Matrix4x4 Stelle(in Person p, in Zustand z, float w)
        {
            bool sitzt = p.haltung == Haltung.Sitzen;
            float hupf = sitzt ? 0 : z.jubel * z.jubel * .09f * Mathf.Abs(Mathf.Sin(w * (5.4f + z.art * 1.8f))), wiege = (sitzt ? .6f : 1.1f) * Mathf.Sin(w * .7f);
            return Matrix4x4.TRS(p.ort + new Vector3(0, hupf * p.groesse, 0), Quaternion.Euler(.8f * Mathf.Sin(w * .43f + 1), z.yaw, wiege), Wuchs(p, z));
        }

        // ---------- Ferne: fertige Netze ----------
        void Lege(int wer, float t, bool mittel)
        {
            ref readonly var p = ref leute[wer];
            ref readonly var z = ref stand[wer];
            float w = t + z.phase, j = Mitmachen(p, z), anteil;
            Satz satz;
            if (j < .12f) satz = Ruhe(p, z, w, out anteil);
            else if (j < .42f)
            {
                // Beim Nachlassen klatscht ein Teil weiter, die anderen nehmen die Arme herunter
                bool faellt = z.soll <= z.jubel && z.art > .5f, sitzt = p.haltung == Haltung.Sitzen;
                satz = faellt ? sitzt ? Satz.SitzKlatschen : Satz.Klatschen : sitzt ? Satz.SitzHeben : Satz.Heben;
                anteil = faellt ? Mathf.Repeat(w * 2.6f, 1) : (j - .12f) / .30f;
            }
            else satz = Freude(p, z, w, out anteil);
            int n = Posen.BILDER[(int)satz], bild = Mathf.Min(n - 1, (int)(anteil * n));
            if ((!mittel || voll) && Posen.Schleife(satz)) bild &= ~1;
            int nr = Posen.ANFANG[(int)satz] + bild;
            Aussehen(wer, out int typ, out int fassung);
            var M = Stelle(p, z, w);
            Dazu(paket, zahl, ((typ * FASSUNGEN + fassung) * 2 + (mittel ? 0 : 1)) * Posen.GESAMT + nr, M, true);
            // Schatten sieht man die Farbe nicht an: Fassungen zusammen, das spart Aufrufe in jeder Schattenstufe
            if (mittel) Dazu(paket, zahl, (daten.typen.Length * FASSUNGEN * 2 + typ) * Posen.GESAMT + nr, M, true);
            if (satz is Satz.Handy or Satz.Fahne) Dazu(dingPaket, dingZahl, DingBild(satz, w), M * daten.typen[typ].ding[nr], false);
        }

        /// 0 = Handy, danach die Bilder der wehenden Fahne
        int DingBild(Satz satz, float w) => satz == Satz.Handy ? 0 : 1 + (int)(Mathf.Repeat(w * 1.3f, 1) * daten.fahne.Length) % daten.fahne.Length;

        void Dazu(Matrix4x4[][] listen, int[] n, int k, in Matrix4x4 M, bool merken)
        {
            var l = listen[k] ??= new Matrix4x4[8];
            if (n[k] == 0 && merken) benutzt[benutztN++] = k;
            if (n[k] == l.Length) { Array.Resize(ref l, l.Length * 2); listen[k] = l; }
            l[n[k]++] = M;
        }

        void Zeichne(Vector3 auge)
        {
            // Die mittlere Stufe mit Schatten steht nur nah am Auge: Lampen, die dort nicht hinreichen, müssen sie nicht zeichnen
            Bounds raum = new(auge, Vector3.one * (2 * weg)), nah = new(auge, Vector3.one * (2 * (mittelBis + 4)));
            for (int i = 0; i < benutztN; i++)
            {
                int k = benutzt[i], bild = k % Posen.GESAMT, rest = k / Posen.GESAMT, aussehen = rest / 2;
                bool schatten = rest >= daten.typen.Length * FASSUNGEN * 2, mittel = schatten || rest % 2 == 0;
                int typ = schatten ? rest - daten.typen.Length * FASSUNGEN * 2 : aussehen / FASSUNGEN;
                var q = daten.typen[typ];
                var p = new RenderParams(Stoff(typ, schatten ? 0 : aussehen % FASSUNGEN))
                {
                    worldBounds = mittel ? nah : raum, layer = gameObject.layer, receiveShadows = true, shadowCastingMode = schatten ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off,
                };
                Graphics.RenderMeshInstanced(p, (mittel ? q.mittel : q.fern)[bild], 0, paket[k], zahl[k]);
                aufrufe++;
            }
            for (int i = 0; i < dingZahl.Length; i++)
            {
                if (dingZahl[i] == 0) continue;
                var p = new RenderParams(stoffe[^1]) { worldBounds = raum, layer = gameObject.layer, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
                Graphics.RenderMeshInstanced(p, i == 0 ? daten.handy : daten.fahne[i - 1], 0, dingPaket[i], dingZahl[i]);
                aufrufe++;
            }
        }

        // ---------- Nähe: echte Knochen, alles fließend ----------
        void Zeige(Platz platz, float t)
        {
            if (platz.wer < 0) return;
            ref readonly var p = ref leute[platz.wer];
            ref readonly var z = ref stand[platz.wer];
            Aussehen(platz.wer, out int typ, out _);
            var q = daten.typen[typ];
            float w = t + z.phase, j = Posen.Weich(Mitmachen(p, z) * 1.6f);
            var satz = Ruhe(p, z, w, out float anteil);
            var v = Posen.Hole(q.masse, q.umfang, satz, anteil);
            if (j > 0) v = Posen.Misch(v, Posen.Hole(q.masse, q.umfang, Freude(p, z, w, out float a), a), j);
            // Atmen, Gewicht verlagern, umsehen
            float eigen = Mathf.Repeat(z.art * 5.3f, 1) - .5f;
            v.nick += .7f * Mathf.Sin(w * 1.5f) + 3 * eigen;
            v.neig += .8f * Mathf.Sin(w * .61f);
            v.dreh += 4 * Mathf.Sin(w * .23f);
            if (!v.sitzt) v.stand = Mathf.Clamp(v.stand + .5f * Mathf.Sin(w * .19f), -1, 1);
            v.kopfDreh += 9 * Mathf.Sin(w * .37f) * Mathf.Sin(w * .83f);
            v.kopfNick += 2.5f * Mathf.Sin(w * .53f + 2);
            Posen.Rechne(q.masse, v, P, W);

            var M = Stelle(p, z, w);
            platz.g.transform.SetPositionAndRotation(M.GetColumn(3), M.rotation);
            platz.g.transform.localScale = Wuchs(p, z);
            for (int i = 0; i < Masse.N; i++) platz.knochen[i].localRotation = i == 0 ? W[0] : Quaternion.Inverse(W[Masse.ELTERN[i]]) * W[i];
            platz.knochen[0].localPosition = P[0];
            bool ding = satz is Satz.Handy or Satz.Fahne && j < .5f;
            if (platz.ding.activeSelf != ding) platz.ding.SetActive(ding);
            if (!ding) return;
            int bild = DingBild(satz, w);
            platz.dingNetz.sharedMesh = bild == 0 ? daten.handy : daten.fahne[bild - 1];
            Posen.Ding(q.masse, satz, anteil, P, W, out var ort, out var dreh);
            platz.ding.transform.localPosition = ort;
            platz.ding.transform.localRotation = dreh;
        }
    }
}
