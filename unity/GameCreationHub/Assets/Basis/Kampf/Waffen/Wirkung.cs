using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Kampf
{
    /// Alles, was ein Schuss in der Welt hinterlässt: Löcher, Funken, Splitter, Staub, Leuchtspur, Mündungsfeuer, Hülsen, Explosion.
    /// Vorlage „Waffen/Wirkung“ baut WaffenBau. Feste Töpfe, kein neuer Speicher je Schuss
    public class Wirkung : MonoBehaviour
    {
        // Reihenfolge der Löcher wie in Grund: Putz, Ziegel, Asphalt, Metall, Holz, Glas, Erde (keins), Mensch (Blut)
        public Material[] loch;
        public Material brand;
        /// Blutlache am Boden; fehlt sie in einer alten Vorlage, tut es der Spritzer aus „loch“
        public Material lache;
        /// Blutnebel: wie „staub“, nimmt aber die Farbe an. Der helle Staub zeichnet jede Farbe weiß
        public ParticleSystem nebel;
        public ParticleSystem staub,
            qualm,
            glut,
            funken,
            splitter;
        public GameObject spur,
            blitz,
            huelse;
        public Light licht;
        const int LOECHER = 110,
            SPUREN = 32,
            HUELSEN = 36,
            BLITZE = 8,
            LICHTER = 5,
            BRAENDE = 6,
            LACHEN = 16;

        struct Loch
        {
            public DecalProjector d;
            public Transform t;
        }

        struct Lache1
        {
            public DecalProjector d;
            public Transform unter;
            public Vector3 vorher;
            public float gross,
                zeit,
                lang;
            /// sucht = wartet, bis der Körper liegt; an = wächst noch
            public bool sucht,
                an;
        }

        struct Spur1
        {
            public Transform t;
            public Vector3 von,
                dir;
            public float weit,
                lang,
                breit,
                zeit;
            public bool an;
        }

        struct Huelse1
        {
            public Transform t;
            public Vector3 tempo,
                dreh;
            public float zeit,
                boden,
                gross;
            public bool an,
                liegt;
        }

        struct Blitz1
        {
            public Transform t;
            public float zeit;
            public bool an;
        }

        struct Licht1
        {
            public Light l;
            public float zeit,
                dauer,
                kraft;
            public bool an;
        }

        readonly Loch[] loecher = new Loch[LOECHER],
            braende = new Loch[BRAENDE];
        readonly Lache1[] lachen = new Lache1[LACHEN];
        readonly Spur1[] spuren = new Spur1[SPUREN];
        readonly Huelse1[] huelsen = new Huelse1[HUELSEN];
        readonly Blitz1[] blitze = new Blitz1[BLITZE];
        readonly Licht1[] lichter = new Licht1[LICHTER];
        int lochNr,
            spurNr,
            huelseNr,
            blitzNr,
            lichtNr,
            brandNr,
            lacheNr;
        Transform auge;
        static readonly string[] KLANG = { "ein:putz", "ein:ziegel", "ein:asphalt", "ein:metall", "ein:holz", "ein:glas", "ein:erde", "ein:mensch" };

        static Wirkung eins;
        public static Wirkung Eins
        {
            get
            {
                if (eins)
                    return eins;
                var v = Resources.Load<Wirkung>("Waffen/Wirkung");
                eins = v ? Instantiate(v) : new GameObject().AddComponent<Wirkung>();
                eins.name = "Wirkung";
                if (!v)
                    Debug.LogError("WAFFEN Vorlage Waffen/Wirkung fehlt: WaffenBau.Baue() läuft vor dem Szenenbau");
                return eins;
            }
        }

        /// Vor dem ersten Schuss alles anlegen, damit nichts hakt
        void Awake()
        {
            Physics.IgnoreLayerCollision(Ebene.LOSE, Ebene.KOERPER, true);
            Physics.IgnoreLayerCollision(Ebene.LOSE, Ebene.TREFFER, true);
            if (!spur)
            {
                enabled = false;
                return;
            }
            for (int i = 0; i < LOECHER; i++)
                loecher[i] = NeuesLoch(loch[0]);
            for (int i = 0; i < BRAENDE; i++)
                braende[i] = NeuesLoch(brand);
            for (int i = 0; i < LACHEN; i++)
                lachen[i].d = NeuesLoch(lache ? lache : loch[(int)Grund.Mensch]).d;
            for (int i = 0; i < SPUREN; i++)
                spuren[i].t = Kopie(spur);
            for (int i = 0; i < HUELSEN; i++)
                huelsen[i].t = Kopie(huelse);
            for (int i = 0; i < BLITZE; i++)
                blitze[i].t = Kopie(blitz);
            for (int i = 0; i < LICHTER; i++)
            {
                lichter[i].l = Instantiate(licht, transform);
                lichter[i].l.gameObject.SetActive(true);
                lichter[i].l.enabled = false;
            }
        }

        Transform Kopie(GameObject v)
        {
            var o = Instantiate(v, transform);
            o.SetActive(false);
            return o.transform;
        }

        Loch NeuesLoch(Material m)
        {
            var o = new GameObject("Loch") { layer = Ebene.LOSE };
            o.transform.SetParent(transform, false);
            o.SetActive(false); // ohne Material meldet der Decal beim Anlegen einen Fehler
            var d = o.AddComponent<DecalProjector>();
            d.material = m;
            d.size = Vector3.one * .1f;
            d.pivot = new Vector3(0, 0, .5f);
            d.drawDistance = 70;
            d.enabled = false;
            o.SetActive(true);
            return new Loch { d = d, t = o.transform };
        }

        static float Z(float a, float b) => Random.Range(a, b);

        // ---------- Einschläge ----------
        struct Art
        {
            public Color staub,
                brocken;
            public int splitter,
                funken;
            public float gross;
        }

        static readonly Art[] ARTEN =
        {
            new()
            {
                staub = new(.74f, .70f, .62f),
                brocken = new(.72f, .68f, .60f),
                splitter = 9,
                funken = 2,
                gross = .20f,
            },
            new()
            {
                staub = new(.60f, .42f, .34f),
                brocken = new(.50f, .24f, .16f),
                splitter = 9,
                funken = 2,
                gross = .17f,
            },
            new()
            {
                staub = new(.50f, .48f, .45f),
                brocken = new(.26f, .25f, .24f),
                splitter = 8,
                funken = 4,
                gross = .15f,
            },
            new()
            {
                staub = new(.60f, .59f, .56f),
                brocken = new(.40f, .40f, .41f),
                splitter = 0,
                funken = 13,
                gross = .075f,
            },
            new()
            {
                staub = new(.62f, .50f, .34f),
                brocken = new(.70f, .54f, .32f),
                splitter = 10,
                funken = 0,
                gross = .13f,
            },
            new()
            {
                staub = new(.82f, .88f, .90f),
                brocken = new(.78f, .88f, .92f),
                splitter = 14,
                funken = 1,
                gross = .32f,
            },
            new()
            {
                staub = new(.42f, .32f, .22f),
                brocken = new(.26f, .18f, .11f),
                splitter = 11,
                funken = 0,
                gross = 0,
            },
            new()
            {
                staub = new(.30f, .03f, .025f),
                brocken = new(.20f, .012f, .01f),
                splitter = 5,
                funken = 0,
                gross = 0,
            },
        };

        /// haftAn = bewegliches Teil, an dem das Loch bleiben soll (sonst null)
        public void Einschlag(Vector3 p, Vector3 n, Grund g, Vector3 richtung, bool gross, Transform haftAn, bool klang)
        {
            if (!spur)
                return;
            var a = ARTEN[(int)g];
            float weg = Weg(p),
                fern = 1 + Mathf.Clamp01((weg - 12) / 50) * 1.1f,
                k = gross ? 1.5f : 1; // weit weg etwas größer, damit der Treffer lesbar bleibt
            if (a.gross > 0)
                SetzeLoch(ref loecher[lochNr = (lochNr + 1) % LOECHER], loch[(int)g], p, n, a.gross * Z(.8f, 1.25f) * (gross ? 1.6f : 1), .14f, haftAn);
            var o = p + n * .03f;
            if (klang && weg < 60)
            {
                WaffenKlang.Eins.Spiele(KLANG[(int)g], p, .55f);
                if (g == Grund.Metall && Random.value < .3f)
                    WaffenKlang.Eins.Spiele("abpraller", p, .35f);
            }
            if (g == Grund.Mensch)
            {
                bool schwer = KampfDaten.Menschen != null && nebel; // dort zählt jeder Treffer: dunkler Nebel, der kurz stehen bleibt
                for (int i = 0; i < (gross ? 5 : 3); i++)
                    Stoss(schwer ? nebel : staub, o, richtung * Z(.4f, 1.6f) + Random.insideUnitSphere * .6f, .09f * fern * k, Z(.3f, .5f), a.staub, .75f);
                if (schwer)
                    for (int i = 0; i < 3; i++) // auch zum Schützen hin, sonst verdeckt ihn der Körper
                        Stoss(nebel, o + n * Z(.04f, .1f), n * Z(.3f, .9f) + Random.insideUnitSphere * .4f, Z(.10f, .16f) * fern, Z(.45f, .8f), new Color(.26f, .012f, .01f), .8f);
                if (schwer)
                    for (int i = 0; i < 4; i++)
                        Stoss(nebel, o + richtung * Z(.05f, .25f), richtung * Z(.5f, 1.5f) + Random.insideUnitSphere * .35f, Z(.13f, .2f) * fern, Z(.5f, .9f), new Color(.22f, .012f, .01f), .85f);
                else
                    Stoss(staub, o, n * .8f, .12f * fern, .55f, new Color(.5f, .47f, .42f), .3f); // Staub aus der Uniform
                for (int i = 0; i < a.splitter * k; i++)
                    Stoss(splitter, o, richtung * Z(.5f, 2.6f) + Random.insideUnitSphere * 1.2f, Z(.006f, .013f) * fern, .55f, a.brocken, 1);
                if (Physics.Raycast(p + richtung * .15f, richtung + Vector3.down * .12f, out var h, 2.6f, Ebene.WELT, QueryTriggerInteraction.Ignore))
                    SetzeLoch(ref loecher[lochNr = (lochNr + 1) % LOECHER], loch[(int)Grund.Mensch], h.point, h.normal, Z(.35f, .7f) * k, .2f, null); // Spritzer an der Wand dahinter
                return;
            }
            var ab = Vector3.Reflect(richtung, n); // Funken und Splitter fliegen eher in Abprall-Richtung
            for (int i = 0; i < a.funken * k; i++)
                Stoss(
                    funken,
                    o,
                    (n * Z(1, 4) + ab * Z(0, 5) + Random.insideUnitSphere * 2.6f) * (g == Grund.Metall ? 1.3f : .8f),
                    Z(.006f, .012f) * fern,
                    Z(.12f, g == Grund.Metall ? .42f : .22f),
                    Color.white,
                    1
                );
            for (int i = 0; i < a.splitter * k; i++)
                Stoss(
                    splitter,
                    o,
                    n * Z(.6f, 3) + ab * Z(0, 1.1f) + Random.insideUnitSphere * 1.3f,
                    Z(.007f, g == Grund.Holz ? .028f : .022f) * k * Mathf.Sqrt(fern),
                    Z(.6f, 1.2f),
                    a.brocken * Z(.7f, 1.1f),
                    1
                );
            float d = g is Grund.Metall or Grund.Glas ? .4f : .85f;
            for (int i = 0; i < (g == Grund.Metall ? 1 : 3); i++)
                Stoss(staub, o, n * Z(1.4f, 3.4f) + Random.insideUnitSphere * .35f, .11f * k * fern, Z(.4f, .7f), a.staub, d); // Stoß aus der Wand
            if (g is not (Grund.Metall or Grund.Glas))
                for (int i = 0; i < 2; i++)
                    Stoss(staub, o, n * Z(.5f, 1.1f) + Random.insideUnitSphere * .3f, .22f * k * fern, Z(1.3f, 2.2f), a.staub, .4f); // träge Wolke
        }

        /// Rückseite einer durchschlagenen Deckung: Splitter und Staub in Schussrichtung
        public void Austritt(Vector3 p, Vector3 d, Grund g)
        {
            if (!spur)
                return;
            var a = ARTEN[(int)g];
            for (int i = 0; i < a.splitter + 4; i++)
                Stoss(splitter, p, d * Z(1.5f, 4) + Random.insideUnitSphere * 1.4f, Z(.007f, .02f), Z(.5f, 1.1f), a.brocken, 1);
            for (int i = 0; i < 3; i++)
                Stoss(staub, p, d * Z(1, 3) + Random.insideUnitSphere * .4f, .14f, Z(.4f, .8f), a.staub, .7f);
        }

        void SetzeLoch(ref Loch l, Material m, Vector3 p, Vector3 n, float s, float tief, Transform an)
        {
            if (!l.d)
                l = NeuesLoch(m); // sein Träger wurde gelöscht
            l.t.SetParent(an ? an : transform, true);
            l.t.SetPositionAndRotation(
                p + n * (tief * .4f),
                Quaternion.LookRotation(-n, Mathf.Abs(n.y) > .9f ? Random.onUnitSphere : Quaternion.AngleAxis(Z(0, 360), n) * Vector3.up)
            );
            l.d.material = m;
            l.d.size = new Vector3(s, s, tief);
            l.d.pivot = new Vector3(0, 0, tief / 2);
            l.d.enabled = true;
        }

        static void Stoss(ParticleSystem s, Vector3 p, Vector3 v, float gr, float dauer, Color c, float deck)
        {
            c.a = deck;
            var e = new ParticleSystem.EmitParams
            {
                position = p,
                velocity = v,
                startSize = gr,
                startLifetime = dauer,
                startColor = c,
                applyShapeToPosition = false,
            };
            s.Emit(e, 1);
        }

        float Weg(Vector3 p)
        {
            if (!auge)
            {
                var c = Camera.main;
                if (c)
                    auge = c.transform;
            }
            return auge ? Vector3.Distance(auge.position, p) : 10;
        }

        // ---------- Mündung, Spur, Hülse ----------
        public void Spur(Vector3 a, Vector3 b, bool eigen)
        {
            if (!spur)
                return;
            var d = b - a;
            float l = d.magnitude;
            if (l < 1.5f)
                return;
            ref var s = ref spuren[spurNr = (spurNr + 1) % SPUREN];
            s.von = a;
            s.dir = d / l;
            s.weit = l;
            s.lang = Mathf.Min(l, eigen ? 22 : 30);
            s.breit = eigen ? .016f : .024f;
            s.zeit = 0;
            s.an = true;
            s.t.rotation = Quaternion.LookRotation(s.dir);
            s.t.localScale = Vector3.zero;
            s.t.gameObject.SetActive(true);
        }

        /// Sichtbares Feuer an einer Gegnerwaffe samt Licht und Rauch
        public void Feuer(Vector3 p, Vector3 d, float staerke, bool gross)
        {
            if (!spur)
                return;
            if (staerke > .3f)
            {
                ref var b = ref blitze[blitzNr = (blitzNr + 1) % BLITZE];
                b.t.SetPositionAndRotation(p, Quaternion.LookRotation(d) * Quaternion.Euler(0, 0, Z(0, 360)));
                b.t.localScale = Vector3.one * (gross ? 2.2f : 1.5f) * Z(.8f, 1.2f);
                b.zeit = .04f;
                b.an = true;
                b.t.gameObject.SetActive(true);
            }
            Rauch(p, d, gross, staerke);
            Leuchte(p + d * .15f, (gross ? 130000 : 60000) * staerke, .055f, 16);
        }

        public void Rauch(Vector3 p, Vector3 d, bool gross, float staerke)
        {
            if (!spur)
                return;
            for (int i = 0; i < (gross ? 4 : 1); i++)
                Stoss(
                    staub,
                    p + d * .1f,
                    d * Z(1.4f, gross ? 5 : 3) + Random.insideUnitSphere * .3f,
                    gross ? .13f : .07f,
                    Z(.4f, gross ? 1.1f : .6f),
                    new Color(.60f, .59f, .57f),
                    gross ? .4f : .24f
                );
            if (staerke > .5f)
                for (int i = 0; i < (gross ? 8 : 2); i++)
                    Stoss(funken, p, d * Z(5, 13) + Random.insideUnitSphere * 2.4f, .004f, Z(.05f, .14f), Color.white, 1);
        }

        /// Dünner Faden aus dem heißen Lauf nach einer Salve
        public void Faden(Vector3 p, float heiss)
        {
            if (spur)
                Stoss(staub, p, Vector3.up * .28f + Random.insideUnitSphere * .04f, .035f, 1.1f, new Color(.66f, .65f, .63f), .05f + heiss * .025f);
        }

        public void Raketenrauch(Vector3 p)
        {
            if (spur)
            {
                Stoss(qualm, p, Random.insideUnitSphere * .3f, .28f, Z(1.2f, 2), new Color(.6f, .59f, .57f), .6f);
                Stoss(glut, p, Vector3.zero, .22f, .12f, new Color(1, .1f, 0), .9f);
            }
        }

        /// Wie weit öffnet sich das Auge in dieser Szene? Abends 1, in dunkler Nacht rund ein Zwanzigstel: Ein Schuss leuchtet
        /// die Umgebung aus, brennt aber nicht das ganze Bild weiß
        static float Augenmass()
        {
            var e = UnityEngine.Rendering.VolumeManager.instance.stack?.GetComponent<Exposure>();
            return e == null ? 1 : Mathf.Clamp(Mathf.Pow(2, e.limitMax.value - 11.5f), .05f, 1);
        }
        static readonly Vector3[] RUNDUM = Enumerable.Range(0, 8).Select(i => Quaternion.Euler(20, i * 45, 0) * Vector3.forward).ToArray(); // leicht nach unten: trifft auch hüfthohe Sockel, nicht den Boden
        /// Licht wird mit dem Quadrat der Nähe heller: Dicht neben einer hellen Wand bliebe das ganze Bild kurz weiß.
        /// Eine Wand bekommt deshalb nie mehr ab als aus drei Metern
        static float Wandmass(Vector3 p)
        {
            float nah = 3;
            // Der Lauf steckt in der Wand (dicht davor gedreht): Von innen trifft kein Strahl, das Licht wäre ungebremst
            if (Physics.CheckSphere(p, .12f, Ebene.WELT, QueryTriggerInteraction.Ignore) || Camera.main is { } auge && (auge.transform.position - p).sqrMagnitude < 4 && Physics.Linecast(auge.transform.position, p, Ebene.WELT, QueryTriggerInteraction.Ignore))
                return .05f;
            foreach (var d in RUNDUM)
                if (Physics.Raycast(p - d * .1f, d, out var t, nah + .1f, Ebene.WELT, QueryTriggerInteraction.Ignore))
                    nah = Mathf.Max(.1f, t.distance - .1f);
            return Mathf.Max(.05f, nah * nah / 9);
        }
        public void Leuchte(Vector3 p, float candela, float dauer, float weite)
        {
            if (!licht)
                return;
            candela *= Augenmass();
            if (dauer < .1f) // nur Mündungsfeuer
                candela *= Wandmass(p);
            else // Explosionen dürfen blenden, nachts aber nur halb so stark: Eine helle Wand daneben füllt sonst das halbe Bild weiß
                candela *= Mathf.Pow(Augenmass(), .25f);
            ref var l = ref lichter[lichtNr = (lichtNr + 1) % LICHTER];
            l.l.transform.position = p;
            l.l.range = weite;
            l.l.intensity = l.kraft = candela;
            l.zeit = l.dauer = dauer;
            l.l.enabled = l.an = true;
        }

        static readonly System.Collections.Generic.Dictionary<string, float> KALIBER = new()
        {
            ["pistole"] = .62f,
            ["mp"] = .6f,
            ["schrot"] = 1.5f,
            ["sniper"] = 1.55f,
            ["mg"] = 1.15f,
            ["dmr"] = 1.15f,
        };

        public void Huelse(Vector3 p, Vector3 rechts, Vector3 vorn, Vector3 tempo, string art)
        {
            if (!spur)
                return;
            ref var h = ref huelsen[huelseNr = (huelseNr + 1) % HUELSEN];
            h.boden = Physics.Raycast(p, Vector3.down, out var b, 4, Ebene.WELT, QueryTriggerInteraction.Ignore) ? b.point.y + .006f : p.y - 1.5f;
            h.tempo = rechts * Z(2.1f, 3.2f) + vorn * Z(-.5f, .2f) + Vector3.up * Z(1.4f, 2.3f) + tempo;
            h.dreh = new Vector3(Z(-900, 1900), Z(-600, 600), Z(-900, 900));
            h.zeit = 0;
            h.liegt = false;
            h.an = true;
            h.gross = KALIBER.TryGetValue(art, out var g) ? g : 1;
            h.t.SetPositionAndRotation(p, Quaternion.LookRotation(vorn));
            h.t.localScale = Vector3.one * h.gross;
            h.t.gameObject.SetActive(true);
            WaffenKlang.Eins.Spiele("huelse", p + rechts + Vector3.down * 1.4f, .16f, Z(.38f, .55f), art is "pistole" or "mp" ? 1.15f : .9f);
        }

        // ---------- Explosion ----------
        public void Explosion(Vector3 p, float r)
        {
            if (!spur)
                return;
            float k = r / 5.5f;
            var o = p + Vector3.up * .3f;
            WaffenKlang.Eins.Spiele("knall", p, 1, Mathf.Min(.25f, Weg(p) / 343), 1, true);
            Leuchte(o + Vector3.up * .6f, 1400000 * k, .34f, 30 * k);
            for (int i = 0; i < 7; i++)
                Stoss(glut, o, Random.insideUnitSphere * 5 * k + Vector3.up * 2, 1.7f * k, Z(.12f, .2f), new Color(1, 0, 0), 1); // greller Kern
            for (int i = 0; i < 20; i++)
                Stoss(glut, o, Random.insideUnitSphere * 9 * k + Vector3.up * Z(1.5f, 5) * k, Z(.7f, 1.3f) * k, Z(.35f, .75f), new Color(.85f, .8f, 0), 1);
            for (int i = 0; i < 46; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                Stoss(funken, o, d * Z(6, 26) * k, Z(.01f, .024f), Z(.3f, 1), Color.white, 1);
            }
            for (int i = 0; i < 34; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                Stoss(splitter, o, d * Z(3, 14) * k, Z(.02f, .07f), Z(1, 2), new Color(.22f, .20f, .18f) * Z(.7f, 1.3f), 1);
            }
            for (int i = 0; i < 16; i++)
                Stoss(qualm, o, Random.insideUnitSphere * 3.6f * k + Vector3.up * Z(1, 4.5f) * k, Z(1, 1.8f) * k, Z(2.4f, 4.5f), new Color(.16f, .15f, .14f), .9f);
            for (int i = 0; i < 18; i++)
            {
                float w = i / 18f * 6.283f + Z(0, .3f);
                var d = new Vector3(Mathf.Cos(w), .05f, Mathf.Sin(w));
                Stoss(staub, p + d * .4f + Vector3.up * .15f, d * Z(6, 11) * k, .75f * k, Z(1, 1.9f), new Color(.60f, .55f, .48f), .6f);
            } // Staubring am Boden
            if (Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var h, 1.6f, Ebene.WELT, QueryTriggerInteraction.Ignore))
                SetzeLoch(ref braende[brandNr = (brandNr + 1) % BRAENDE], brand, h.point, h.normal, r * .62f, .5f, null);
        }

        /// Blutlache, die unter einem Liegenden langsam wächst (Meter Durchmesser)
        public void Lache(Transform unter, float gross)
        {
            if (!spur || !unter || gross <= 0)
                return;
            ref var l = ref lachen[lacheNr = (lacheNr + 1) % LACHEN]; // die älteste verschwindet
            l.d.enabled = false;
            l.unter = unter;
            l.vorher = unter.position;
            l.gross = gross;
            l.zeit = 0;
            l.lang = Z(.78f, .95f);
            l.sucht = true;
            l.an = false;
        }

        const float LACHE_DAUER = 12;

        void Lachen(float dt)
        {
            for (int i = 0; i < LACHEN; i++)
            {
                ref var l = ref lachen[i];
                if (!l.sucht && !l.an)
                    continue;
                l.zeit += dt;
                if (l.sucht)
                {
                    if (!l.unter || l.zeit > 8)
                    {
                        l.sucht = false;
                        continue;
                    }
                    // erst fallen lassen: frühestens nach einer Sekunde, sobald die Brust fast steht, spätestens nach vier
                    var p = l.unter.position;
                    bool ruhig = (p - l.vorher).sqrMagnitude < .12f * .12f * dt * dt;
                    l.vorher = p;
                    if (l.zeit < 1 || !ruhig && l.zeit < 4)
                        continue;
                    if (!Physics.Raycast(p + Vector3.up * .25f, Vector3.down, out var b, 1.6f, Ebene.WELT, QueryTriggerInteraction.Ignore))
                        continue; // liegt noch auf etwas oder fällt: weiter suchen
                    var t = l.d.transform;
                    // flache Kiste: trifft den Boden und höchstens den Stoff, der darin liegt, nicht den ganzen Körper
                    t.SetPositionAndRotation(b.point + b.normal * .05f, Quaternion.LookRotation(-b.normal, Random.onUnitSphere));
                    l.d.pivot = new Vector3(0, 0, .09f);
                    l.sucht = false;
                    l.an = true;
                    l.zeit = 0;
                }
                float x = Mathf.Clamp01(l.zeit / LACHE_DAUER);
                // erst quillt es, dann kriecht es nur noch; eine Seite läuft später nach, darum sieht es nicht wie Aufblasen aus
                float breit = 1 - Mathf.Pow(1 - x, 2.8f),
                    lang = 1 - Mathf.Pow(1 - x, 1.9f);
                l.d.size = new Vector3(l.gross * Mathf.Lerp(.10f, 1, breit), l.gross * l.lang * Mathf.Lerp(.08f, 1, lang), .18f);
                l.d.fadeFactor = Mathf.Clamp01(l.zeit / 1.2f);
                l.d.enabled = true;
                l.an = x < 1;
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            Lachen(dt);
            for (int i = 0; i < SPUREN; i++)
            {
                ref var s = ref spuren[i];
                if (!s.an)
                    continue;
                bool neu = s.zeit == 0;
                s.zeit += neu ? Mathf.Min(dt, .036f) : dt;
                float u = Mathf.Min(1, s.zeit / .09f),
                    kopf = s.weit * Mathf.Min(1, u * 3),
                    ende = Mathf.Max(0, kopf - s.lang * (1 - u)),
                    l = kopf - ende;
                if (u >= 1 || l < .05f)
                {
                    s.an = u < 1;
                    if (!s.an)
                        s.t.gameObject.SetActive(false);
                    else
                        s.t.localScale = Vector3.zero;
                    continue;
                }
                var p = s.von + s.dir * ende;
                float nah = 3;
                if (auge)
                {
                    var a = auge.position - p;
                    nah = (a - s.dir * Mathf.Clamp(Vector3.Dot(a, s.dir), 0, l)).magnitude;
                }
                float b = nah < .25f ? 0 : s.breit * Mathf.Clamp((nah - .2f) / 5, .10f, 1) * (1 - .7f * u);
                s.t.position = p;
                s.t.localScale = new Vector3(b, b, l); // dicht am Auge dünner
            }
            for (int i = 0; i < HUELSEN; i++)
            {
                ref var h = ref huelsen[i];
                if (!h.an)
                    continue;
                h.zeit += dt;
                if (h.zeit > 12)
                {
                    h.an = false;
                    h.t.gameObject.SetActive(false);
                    continue;
                }
                if (h.liegt)
                    continue;
                h.tempo.y -= 9.81f * dt;
                var p = h.t.position + h.tempo * dt;
                h.t.rotation = Quaternion.Euler(h.dreh * dt) * h.t.rotation;
                if (p.y < h.boden)
                {
                    p.y = h.boden;
                    if (Mathf.Abs(h.tempo.y) > .6f)
                    {
                        h.tempo.y *= -.38f;
                        h.tempo.x *= .5f;
                        h.tempo.z *= .5f;
                        h.dreh *= -.6f;
                    }
                    else
                    {
                        h.liegt = true;
                        h.t.rotation = Quaternion.Euler(0, h.t.eulerAngles.y, 90);
                    }
                }
                h.t.position = p;
            }
            for (int i = 0; i < BLITZE; i++)
            {
                ref var b = ref blitze[i];
                if (b.an && (b.zeit -= dt) <= 0)
                {
                    b.an = false;
                    b.t.gameObject.SetActive(false);
                }
            }
            for (int i = 0; i < LICHTER; i++)
            {
                ref var l = ref lichter[i];
                if (!l.an)
                    continue;
                l.zeit -= dt;
                if (l.zeit <= 0)
                {
                    l.an = l.l.enabled = false;
                    continue;
                }
                float q = l.zeit / l.dauer;
                l.l.intensity = l.kraft * q * q;
            }
        }
    }
}
