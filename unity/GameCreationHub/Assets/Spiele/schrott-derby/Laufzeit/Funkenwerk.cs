using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Derby
{
    /// Explosionen, Funken, Staub, Leuchtspur, Mündungsfeuer, Raketen, Geschenke, Reifenspuren und Brandflecken.
    /// Gebaut von Editor/DerbyFunken.cs. Feste Töpfe, kein neuer Speicher im Spiel
    public class Funkenwerk : MonoBehaviour
    {
        public ParticleSystem staub, qualm, glut, funken, splitter;
        public GameObject spur, blitz, rakete, geschenkLeben, geschenkRaketen;
        public Light licht;
        public Material brand, gummi;

        const int SPUREN = 48, BLITZE = 12, LICHTER = 6, BRAENDE = 14, REIFEN = 1600;

        struct Strich { public Transform t; public Vector3 von, dir; public float weit, zeit; public bool an; }
        struct Kurz { public Transform t; public float zeit; }
        struct Blitzlicht { public Light l; public float zeit, dauer, kraft; }

        readonly Strich[] striche = new Strich[SPUREN];
        readonly Kurz[] blitze = new Kurz[BLITZE];
        readonly Blitzlicht[] lichter = new Blitzlicht[LICHTER];
        readonly DecalProjector[] braende = new DecalProjector[BRAENDE];
        int strichNr, blitzNr, lichtNr, brandNr;

        // Reifenspuren: ein Band-Netz als Ring, je Stück vier Ecken
        Mesh band;
        readonly Vector3[] ecken = new Vector3[REIFEN * 4];
        readonly Vector2[] uv = new Vector2[REIFEN * 4];
        int bandNr;
        bool bandNeu;
        struct Zug { public Vector3 links, rechts; public float staerke; public bool an; }
        readonly Dictionary<int, Zug[]> zuege = new Dictionary<int, Zug[]>();

        void Awake()
        {
            for (int i = 0; i < SPUREN; i++) striche[i].t = Kopie(spur).transform;
            for (int i = 0; i < BLITZE; i++) blitze[i].t = Kopie(blitz).transform;
            for (int i = 0; i < LICHTER; i++)
            {
                lichter[i].l = Instantiate(licht, transform);
                lichter[i].l.gameObject.SetActive(true);
                lichter[i].l.enabled = false;
            }
            for (int i = 0; i < BRAENDE; i++)
            {
                var o = new GameObject("Brandfleck");
                o.transform.SetParent(transform, false);
                var d = o.AddComponent<DecalProjector>();
                d.material = brand;
                d.drawDistance = 120;
                d.enabled = false;
                braende[i] = d;
            }
            Baender();
        }
        GameObject Kopie(GameObject v)
        {
            var o = Instantiate(v, transform);
            o.SetActive(false);
            return o;
        }

        static float Z(float a, float b) => Random.Range(a, b);
        static void Wirf(ParticleSystem s, Vector3 p, Vector3 v, float gross, float dauer, Color c, float deck)
        {
            c.a = deck;
            s.Emit(new ParticleSystem.EmitParams
            {
                position = p,
                velocity = v,
                startSize = gross,
                startLifetime = dauer,
                startColor = c,
                applyShapeToPosition = false,
            }, 1);
        }

        // ---------- Waffen ----------
        public void Muendung(Vector3 p, Vector3 d, bool eigen)
        {
            ref var b = ref blitze[blitzNr = (blitzNr + 1) % BLITZE];
            b.t.SetPositionAndRotation(p, Quaternion.LookRotation(d) * Quaternion.Euler(0, 0, Z(0, 360)));
            b.t.localScale = Vector3.one * Z(3f, 4.4f);
            b.zeit = .035f;
            b.t.gameObject.SetActive(true);
            Leuchte(p + d * .4f, eigen ? 90000 : 60000, .05f, 14);
            Wirf(staub, p + d * .3f, d * Z(2, 5) + Vector3.up, .16f, Z(.3f, .6f), new Color(.6f, .59f, .57f), .25f);
        }
        public void Leuchtspur(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float l = d.magnitude;
            if (l < 2) return;
            ref var s = ref striche[strichNr = (strichNr + 1) % SPUREN];
            s.von = a;
            s.dir = d / l;
            s.weit = l;
            s.zeit = 0;
            s.an = true;
            s.t.rotation = Quaternion.LookRotation(s.dir);
            s.t.localScale = Vector3.zero;
            s.t.gameObject.SetActive(true);
        }
        public void Querschlaeger(Vector3 p, Vector3 n, bool blech)
        {
            for (int i = 0; i < (blech ? 7 : 3); i++) Wirf(funken, p, n * Z(2, 7) + Random.insideUnitSphere * 4, Z(.012f, .026f), Z(.12f, .4f), Color.white, 1);
            if (blech) return;
            for (int i = 0; i < 2; i++) Wirf(staub, p, n * Z(1, 3) + Random.insideUnitSphere, .25f, Z(.4f, .8f), new Color(.52f, .47f, .40f), .6f);
        }
        public void Raketenrauch(Vector3 p, Vector3 v)
        {
            Wirf(qualm, p, v * -.05f + Random.insideUnitSphere * .5f, .4f, Z(.9f, 1.6f), new Color(.62f, .60f, .57f), .55f);
            Wirf(glut, p, v * .3f, .35f, .1f, new Color(1, .1f, 0), .9f);
        }

        // ---------- Blech ----------
        /// Zusammenstoß: Funkenregen quer zur Stoßrichtung, Splitter, Dreck vom Boden
        public void Krach(Vector3 p, Vector3 n, float wucht)
        {
            float k = Mathf.Clamp01(wucht / 28);
            for (int i = 0; i < 6 + k * 44; i++)
            {
                var d = Vector3.ProjectOnPlane(Random.onUnitSphere, n) + n * Z(-.3f, .3f);
                d.y = Mathf.Abs(d.y) * .8f;
                Wirf(funken, p, d * Z(3, 8 + 14 * k), Z(.012f, .03f), Z(.2f, .8f), Color.white, 1);
            }
            for (int i = 0; i < k * 18; i++)
            {
                var farbe = Random.value < .5f ? new Color(.30f, .29f, .28f) : new Color(.42f, .24f, .14f);
                Wirf(splitter, p, Random.insideUnitSphere * (3 + 7 * k) + Vector3.up * Z(1, 5), Z(.02f, .11f), Z(.8f, 1.8f), farbe, 1);
            }
            for (int i = 0; i < 2 + k * 8; i++) Wirf(staub, new Vector3(p.x, .2f, p.z), Random.insideUnitSphere * 3 + Vector3.up, .5f + k * .5f, Z(.7f, 1.6f), new Color(.52f, .45f, .37f), .5f);
            if (k > .5f) Leuchte(p, 60000 * k, .09f, 12);
        }
        public void Schramme(Vector3 p, Vector3 v)
        {
            for (int i = 0; i < 3; i++) Wirf(funken, p, v * Z(.3f, .8f) + Random.insideUnitSphere * 2 + Vector3.up, Z(.01f, .02f), Z(.2f, .5f), Color.white, 1);
        }
        public void Holz(Vector3 p, Vector3 v)
        {
            for (int i = 0; i < 26; i++) Wirf(splitter, p + Random.insideUnitSphere * .4f, v * Z(.3f, 1) + Random.insideUnitSphere * 5 + Vector3.up * 3, Z(.05f, .22f), Z(.9f, 2), new Color(.52f, .38f, .22f) * Z(.6f, 1.1f), 1);
            for (int i = 0; i < 5; i++) Wirf(staub, p, Random.insideUnitSphere * 2, .6f, Z(.6f, 1.3f), new Color(.55f, .47f, .36f), .5f);
        }

        // ---------- Explosion ----------
        public void Explosion(Vector3 p, float r)
        {
            float k = r / 6;
            var o = p + Vector3.up * .3f;
            Leuchte(o + Vector3.up, 1700000 * k, .4f, 34 * k);
            for (int i = 0; i < 8; i++) Wirf(glut, o, Random.insideUnitSphere * 5 * k + Vector3.up * 2, 2.1f * k, Z(.12f, .2f), new Color(1, 0, 0), 1);
            for (int i = 0; i < 22; i++) Wirf(glut, o, Random.insideUnitSphere * 9 * k + Vector3.up * Z(2, 7) * k, Z(.8f, 1.6f) * k, Z(.35f, .85f), new Color(.85f, .8f, 0), 1);
            for (int i = 0; i < 50; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                Wirf(funken, o, d * Z(7, 28) * k, Z(.015f, .035f), Z(.4f, 1.3f), Color.white, 1);
            }
            for (int i = 0; i < 26; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y);
                Wirf(splitter, o, d * Z(4, 16) * k, Z(.04f, .16f), Z(1.2f, 2.4f), new Color(.16f, .15f, .14f) * Z(.7f, 1.4f), 1);
            }
            for (int i = 0; i < 15; i++) Wirf(qualm, o, Random.insideUnitSphere * 4 * k + Vector3.up * Z(2, 7) * k, Z(1.2f, 2.2f) * k, Z(2.2f, 4.4f), new Color(.13f, .12f, .11f), .9f);
            for (int i = 0; i < 18; i++)
            {
                float w = i / 18f * 6.283f + Z(0, .3f);
                var d = new Vector3(Mathf.Cos(w), .06f, Mathf.Sin(w));
                Wirf(staub, new Vector3(p.x, Mathf.Max(.15f, p.y - 1), p.z) + d * .5f, d * Z(8, 14) * k, .9f * k, Z(1, 2), new Color(.54f, .47f, .38f), .6f);
            }
            if (p.y > 2.5f) return;
            var f = braende[brandNr = (brandNr + 1) % BRAENDE];
            f.transform.SetPositionAndRotation(new Vector3(p.x, .15f, p.z), Quaternion.Euler(90, Z(0, 360), 0));
            f.size = new Vector3(r * .85f, r * .85f, .5f);
            f.pivot = Vector3.zero;
            f.enabled = true;
        }
        void Leuchte(Vector3 p, float candela, float dauer, float weite)
        {
            ref var l = ref lichter[lichtNr = (lichtNr + 1) % LICHTER];
            l.l.transform.position = p;
            l.l.range = weite;
            l.l.intensity = l.kraft = candela;
            l.zeit = l.dauer = dauer;
            l.l.enabled = true;
        }

        // ---------- Reifen ----------
        /// Je Bild und Wagen: Spur auf dem Boden, Qualm bei viel Schlupf, Staub bei Tempo
        public void Reifen(Wagen w, in Stand s, float boden, float dt)
        {
            if (!zuege.TryGetValue(w.nummer, out var z)) zuege[w.nummer] = z = new Zug[4];
            var m = w.f.M;
            bool amBoden = w.f.raederAmBoden >= 3 && !w.wrack && s.ort.y - boden < .35f;
            for (int i = 0; i < 4; i++)
            {
                float schlupf = s.schlupf[i];
                var mitte = s.ort + s.haltung * new Vector3(i % 2 == 0 ? -m.spur : m.spur, 0, i < 2 ? m.achse : -m.achse);
                var quer = s.haltung * new Vector3(m.rad * .30f, 0, 0);
                mitte.y = boden + .012f;
                bool an = amBoden && schlupf > .22f && boden < .02f;
                ref var g = ref z[i];
                if (an)
                {
                    Vector3 l = mitte - quer, r = mitte + quer;
                    float st = Mathf.Clamp01(schlupf * 1.2f);
                    if (!g.an) { g.links = l; g.rechts = r; g.staerke = 0; g.an = true; }
                    else if ((mitte - (g.links + g.rechts) * .5f).sqrMagnitude > .09f)
                    {
                        Band(g, l, r, st);
                        g.links = l;
                        g.rechts = r;
                        g.staerke = st;
                    }
                }
                else g.an = false;
                if (!amBoden) continue;
                float tempo = Mathf.Abs(s.tempo);
                if (schlupf > .35f && Random.value < dt * 26 * schlupf)
                    Wirf(staub, mitte + Vector3.up * .15f, w.f.v * .25f + Random.insideUnitSphere * .8f + Vector3.up * .8f, .55f, Z(.8f, 1.7f), new Color(.74f, .71f, .67f), .4f * schlupf);
                else if (i >= 2 && tempo > 9 && Random.value < dt * tempo * .35f)
                    Wirf(staub, mitte + Vector3.up * .1f, w.f.v * .12f + Random.insideUnitSphere * .6f + Vector3.up * .5f, .5f, Z(.7f, 1.4f), new Color(.52f, .45f, .36f), .22f);
            }
        }
        void Baender()
        {
            band = new Mesh { name = "Reifenspuren", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            band.MarkDynamic();
            var t = new int[REIFEN * 6];
            for (int i = 0; i < REIFEN; i++)
            {
                int e = i * 4, o = i * 6;
                t[o] = e; t[o + 1] = e + 2; t[o + 2] = e + 1;
                t[o + 3] = e + 1; t[o + 4] = e + 2; t[o + 5] = e + 3;
            }
            band.vertices = ecken;
            band.uv = uv;
            var n = new Vector3[ecken.Length];
            var tan = new Vector4[ecken.Length];
            for (int i = 0; i < n.Length; i++) { n[i] = Vector3.up; tan[i] = new Vector4(1, 0, 0, 1); }
            band.normals = n;
            band.tangents = tan;
            band.triangles = t;
            band.bounds = new Bounds(Vector3.zero, new Vector3(200, 10, 200));
            var g = new GameObject("Reifenspuren");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = band;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = gummi;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void Band(in Zug g, Vector3 l, Vector3 r, float st)
        {
            int e = (bandNr = (bandNr + 1) % REIFEN) * 4;
            ecken[e] = g.links; ecken[e + 1] = g.rechts; ecken[e + 2] = l; ecken[e + 3] = r;
            // u quer über den Reifen, v = Stärke (die Textur wird nach oben dichter)
            uv[e] = new Vector2(0, g.staerke); uv[e + 1] = new Vector2(1, g.staerke);
            uv[e + 2] = new Vector2(0, st); uv[e + 3] = new Vector2(1, st);
            bandNeu = true;
        }
        /// Neues Spiel: Boden sauber
        public void Aufraeumen()
        {
            zuege.Clear();
            System.Array.Clear(ecken, 0, ecken.Length);
            bandNeu = true;
            foreach (var b in braende) b.enabled = false;
            foreach (var p in new[] { staub, qualm, glut, funken, splitter }) p.Clear();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (bandNeu)
            {
                bandNeu = false;
                band.vertices = ecken;
                band.uv = uv;
                band.bounds = new Bounds(Vector3.zero, new Vector3(200, 10, 200));
            }
            if (dt <= 0) return;
            for (int i = 0; i < SPUREN; i++)
            {
                ref var s = ref striche[i];
                if (!s.an) continue;
                s.zeit += dt;
                float kopf = Mathf.Min(s.weit, s.zeit * 420 + 3), ende = Mathf.Max(0, kopf - 9);
                if (ende >= s.weit - .5f || s.zeit > .35f) { s.an = false; s.t.gameObject.SetActive(false); continue; }
                s.t.position = s.von + s.dir * ende;
                s.t.localScale = new Vector3(.028f, .028f, kopf - ende);
            }
            for (int i = 0; i < BLITZE; i++)
            {
                ref var b = ref blitze[i];
                if (b.zeit <= 0) continue;
                b.zeit -= dt;
                if (b.zeit <= 0) b.t.gameObject.SetActive(false);
            }
            for (int i = 0; i < LICHTER; i++)
            {
                ref var l = ref lichter[i];
                if (l.zeit <= 0) continue;
                l.zeit -= dt;
                float q = Mathf.Max(0, l.zeit / l.dauer);
                l.l.intensity = l.kraft * q * q;
                if (l.zeit <= 0) l.l.enabled = false;
            }
        }
    }
}
