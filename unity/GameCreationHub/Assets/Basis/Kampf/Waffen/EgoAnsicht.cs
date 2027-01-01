using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Waffe und Arme vor der Kamera. HDRP kennt kein Kamera-Stapeln; darum hängt alles an EINEM Punkt im Auge und ist auf 30 % verkleinert:
    /// Vom Auge aus sieht das Pixel für Pixel gleich aus, die Waffe reicht aber nur rund 25 cm weit und bleibt in der Laufkapsel, ragt also nie in Wände.
    /// Licht, Schatten der Welt, Nebel und TAA arbeiten wie bei jedem anderen Gegenstand. Eigenes Sichtfeld: Streckung in x und y
    [DefaultExecutionOrder(2000)]
    public class EgoAnsicht : MonoBehaviour
    {
        public const float KLEIN = .30f,
            SICHT = 60;
        public readonly EgoRechnung r = new();
        public Camera kamera;
        public bool ImFernrohr { get; private set; }

        /// Eigener Schuss ist gerade gefallen: Waffe und Ort der Mündung
        public static event System.Action<WaffenStand, Vector3> Gefeuert;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Leeren() => Gefeuert = null;

        readonly Dictionary<string, WaffenModell> modelle = new();
        readonly Dictionary<string, Rigidbody[]> leere = new();
        readonly Dictionary<string, int> leereNr = new();
        EgoArm armL,
            armR;
        GameObject feuer,
            fernrohr;
        Transform strahl,
            punkt;
        Transform feuerKern;
        WaffenModell m;
        WaffenStand s;
        float feuerZeit,
            heiss,
            faden;
        Vector3 tempo;

        public static EgoAnsicht Baue(Camera k)
        {
            var o = new GameObject("EgoAnsicht");
            o.transform.SetParent(k.transform, false);
            var a = o.AddComponent<EgoAnsicht>();
            a.kamera = k;
            k.nearClipPlane = Mathf.Min(k.nearClipPlane, .01f);
            k.cullingMask |= 1 << Ebene.WAFFE;
            a.armL = Hol<EgoArm>("ArmL", o.transform);
            a.armR = Hol<EgoArm>("ArmR", o.transform);
            a.feuer = Hol<Transform>("Blitz", o.transform)?.gameObject;
            if (a.feuer)
            {
                a.feuer.SetActive(false);
                a.feuerKern = a.feuer.transform.Find("kern");
            }
            a.fernrohr = Hol<Transform>("Fernrohr", k.transform)?.gameObject;
            if (a.fernrohr)
                a.fernrohr.SetActive(false);
            a.strahl = Hol<Transform>("Laserstrahl", null);
            a.punkt = Hol<Transform>("Laserpunkt", null);
            if (a.strahl)
                a.strahl.gameObject.SetActive(false);
            if (a.punkt)
                a.punkt.gameObject.SetActive(false);
            Schicht(o.transform);
            a.Massstab();
            return a;
        }

        static T Hol<T>(string n, Transform e)
            where T : Component
        {
            var v = Resources.Load<GameObject>("Waffen/" + n);
            if (!v)
            {
                Debug.LogError("WAFFEN Vorlage fehlt: Waffen/" + n);
                return null;
            }
            var o = Instantiate(v, e, false);
            Stil.Schalter.Melde(o);
            return o.GetComponent<T>();
        }

        static void Schicht(Transform t)
        {
            t.gameObject.layer = Ebene.WAFFE;
            for (int i = 0; i < t.childCount; i++)
                Schicht(t.GetChild(i));
        }

        /// Waffe laden (beim Start für alle, damit der erste Wechsel nicht hakt)
        public WaffenModell Lade(string id)
        {
            if (modelle.TryGetValue(id, out var x))
                return x;
            x = Hol<WaffenModell>(id, transform);
            modelle[id] = x;
            if (!x)
                return null;
            Schicht(x.transform);
            x.gameObject.SetActive(false);
            if (x.magazin) // drei leere Magazine zum Fallenlassen
            {
                var l = leere[id] = new Rigidbody[3];
                x.Setze(System.Array.Empty<string>());
                for (int i = 0; i < 3; i++)
                {
                    var h = new GameObject("Magazin " + id) { layer = Ebene.LOSE };
                    var k = Instantiate(x.magazin, h.transform, false);
                    k.localPosition = Vector3.zero;
                    k.localRotation = Quaternion.identity;
                    Lose(k);
                    var b = new Bounds();
                    bool erst = true;
                    foreach (var f in k.GetComponentsInChildren<MeshFilter>())
                    {
                        if (erst)
                            b = f.sharedMesh.bounds;
                        else
                            b.Encapsulate(f.sharedMesh.bounds);
                        erst = false;
                    }
                    var c = h.AddComponent<BoxCollider>();
                    c.center = b.center;
                    c.size = b.size;
                    var rb = h.AddComponent<Rigidbody>();
                    rb.mass = .35f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    h.SetActive(false);
                    l[i] = rb;
                }
            }
            return x;
        }

        static void Lose(Transform t)
        {
            t.gameObject.layer = Ebene.LOSE;
            for (int i = 0; i < t.childCount; i++)
                Lose(t.GetChild(i));
        }

        public void Zeig(string id, WaffenStand stand)
        {
            var x = Lade(id);
            if (m && m != x)
                m.gameObject.SetActive(false);
            m = x;
            s = stand;
            if (!m)
                return;
            m.gameObject.SetActive(true);
            m.Setze(s.an);
            r.Waffe(m, s);
            r.hart = WaffenKlang.hart;
            feuerZeit = 0;
        }

        /// Ort eines Ankers der Waffe in der Welt, in wahrer Größe (die sichtbare Waffe ist verkleinert)
        public Vector3 Welt(Vector3 anker)
        {
            var p = r.ort + r.dreh * anker;
            var f = Streckung();
            return kamera.transform.TransformPoint(new Vector3(p.x * f, p.y * f, p.z));
        }

        public Vector3 Muendung => m ? Welt(m.aktiv.muendung) : kamera.transform.position + kamera.transform.forward * .5f;
        public Vector3 Auswurf => m ? Welt(m.aktiv.auswurf) : kamera.transform.position;

        float Streckung() => Mathf.Tan(kamera.fieldOfView * Mathf.Deg2Rad / 2) / Mathf.Tan(SICHT * Mathf.Deg2Rad / 2);

        void Massstab()
        {
            float f = Streckung();
            transform.localScale = new Vector3(KLEIN * f, KLEIN * f, KLEIN);
        }

        public void Feuer(Vector3 wandern)
        {
            // Hart gestoßen wird so stark, wie der Regler „Rückstoß“ es will; ganz ohne Regung wirkt die Waffe tot
            r.Stoss(r.hart ? s.stoss * Mathf.Lerp(.35f, 1, s.w.recoil) * Mathf.Max(1, Mathf.Sqrt(s.w.recoil)) : s.stoss);
            heiss = Mathf.Min(8, heiss + (s.Gross ? 4 : 1));
            faden = .16f;
            tempo = wandern;
            if (!m)
                return;
            var p = Muendung;
            var d = kamera.transform.forward;
            Gefeuert?.Invoke(s, p);
            Wirkung.Eins.Rauch(p, d, s.Gross, s.feuer);
            if (s.feuer <= .3f)
                return;
            Wirkung.Eins.Leuchte(p + d * .1f, (s.Gross ? 130000 : 60000) * Mathf.Min(1.3f, s.feuer), .06f, 15);
            feuerZeit = .044f;
        }

        public void Zeichne(in EgoLage l, float dt)
        {
            if (!m || !armL || !armR)
                return;
            r.Rechne(l, dt);
            ImFernrohr = s.fernrohr && s.w.id != "pistole" && l.zielen > .9f;
            bool da = !ImFernrohr;
            if (m.gameObject.activeSelf != da)
            {
                m.gameObject.SetActive(da);
                armL.gameObject.SetActive(da);
                armR.gameObject.SetActive(da);
            }
            if (fernrohr && fernrohr.activeSelf != ImFernrohr)
                fernrohr.SetActive(ImFernrohr);
            m.transform.localPosition = r.ort;
            m.transform.localRotation = r.dreh;
            Z(m.pumpe, r.pumpeZ);
            Z(m.abzug, r.abzugZ);
            Z(m.spannhebel, r.spannZ);
            Z(m.verschluss, r.verschlussZ);
            Z(m.schlitten, r.schlittenZ);
            if (m.kammer)
            {
                float w = r.kammerDreh,
                    y = m.aktiv.kammerachse.y;
                m.kammer.localRotation = Quaternion.AngleAxis(w * Mathf.Rad2Deg, Vector3.forward);
                m.kammer.localPosition = new Vector3(Mathf.Sin(w) * y, y - Mathf.Cos(w) * y, r.kammerZ);
            }
            if (m.rakete)
            {
                Sicht(m.rakete, r.raketeDa);
                Lege(m.rakete, r.rakete);
            }
            if (m.deckel)
                Lege(m.deckel, r.deckel);
            if (m.granate)
                Sicht(m.granate, r.granateDa);
            if (m.patrone)
            {
                Sicht(m.patrone, r.patroneDa);
                Lege(m.patrone, r.patrone);
            }
            if (m.magazin)
            {
                if (r.magFaellt)
                    LassFallen();
                Sicht(m.magazin, r.magSichtbar);
                Lege(m.magazin, r.magazin);
            }
            armL.Stelle(r.handL, r.aermelL, r.ellbogenL);
            armR.Stelle(r.handR, r.aermelR, r.ellbogenR);
            armL.Greife(r.haltungL, 0, dt);
            armR.Greife(r.haltungR, r.haltungR == "pistole" ? r.abzug : 0, dt);
            Blitz(l, dt);
            Laser(l);
            if (heiss <= 0)
                return;
            heiss = Mathf.Max(0, heiss - dt * 2.2f);
            faden -= dt;
            if (heiss > 1.2f && faden <= 0)
            {
                faden = .045f;
                Wirkung.Eins.Faden(Muendung + tempo * .02f, heiss);
            }
        }

        static void Z(Transform t, float z)
        {
            if (t)
                t.localPosition = new Vector3(0, 0, z);
        }

        static void Sicht(Transform t, bool an)
        {
            if (t.gameObject.activeSelf != an)
                t.gameObject.SetActive(an);
        }

        static void Lege(Transform t, EgoRechnung.Lage2 l)
        {
            t.localPosition = l.ort;
            t.localRotation = l.dreh;
        }

        // Mündungsfeuer: ein Bild voll, dann kleiner Nachbrand. Im Visier kleiner, damit das Ziel sichtbar bleibt
        static readonly Dictionary<string, Vector2> FORM = new()
        {
            ["pistole"] = new(1.25f, .95f),
            ["mp"] = new(1.15f, 1.1f),
            ["gewehr"] = new(1.6f, 1.6f),
            ["mg"] = new(1.9f, 2.1f),
            ["dmr"] = new(1.8f, 2),
            ["schrot"] = new(2.3f, 1.7f),
            ["sniper"] = new(2.2f, 2.6f),
            ["rakete"] = new(2.4f, .8f),
        };

        void Blitz(in EgoLage l, float dt)
        {
            if (!feuer)
                return;
            bool an = feuerZeit > 0 && !ImFernrohr;
            if (feuer.activeSelf != an)
            {
                feuer.SetActive(an);
                if (an)
                    feuerKern.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
            }
            if (!an)
                return;
            bool voll = feuerZeit > .02f;
            feuerZeit -= dt;
            var f = FORM.TryGetValue(s.w.sound ?? "", out var x) ? x : new Vector2(1.6f, 1.6f);
            bool bremse = s.an.Contains("muendungsbremse");
            float g = Random.Range(.82f, 1.22f) * Mathf.Lerp(1, .42f, l.zielen) * (voll ? 1 : .5f);
            feuer.transform.localPosition = r.ort + r.dreh * m.aktiv.muendung;
            feuer.transform.localRotation = r.dreh;
            feuerKern.localScale = new Vector3(
                f.x * g * (bremse ? 1.5f : 1),
                f.x * g * (bremse ? .6f : 1),
                f.y * Random.Range(.85f, 1.15f) * (bremse ? .7f : 1) * (voll ? 1 : .6f)
            );
        }

        void Laser(in EgoLage l)
        {
            bool an = s.laser && m.aktiv.hatLaser && l.wechsel <= 0 && !l.laedt && strahl && punkt;
            if (strahl && strahl.gameObject.activeSelf != an)
            {
                strahl.gameObject.SetActive(an);
                punkt.gameObject.SetActive(an);
            }
            if (!an)
                return;
            var von = Welt(m.aktiv.laser);
            var k = kamera.transform;
            var d = l.rennt ? k.rotation * r.dreh * Vector3.forward : k.forward;
            var auge = k.position;
            bool h = Physics.Raycast(auge, d, out var t, 80, Ebene.WELT, QueryTriggerInteraction.Ignore);
            var ziel = h ? t.point + t.normal * .004f : auge + d * 80;
            float w = Vector3.Distance(von, ziel);
            strahl.SetPositionAndRotation(von, Quaternion.LookRotation(ziel - von));
            strahl.localScale = new Vector3(.0022f, .0022f, w);
            punkt.gameObject.SetActive(h);
            punkt.SetPositionAndRotation(ziel, k.rotation);
            punkt.localScale = Vector3.one * Mathf.Clamp(w * .0016f + .008f, .01f, .05f);
        }

        void LassFallen()
        {
            if (!leere.TryGetValue(m.id, out var l))
                return;
            leereNr.TryGetValue(m.id, out int i);
            leereNr[m.id] = (i + 1) % l.Length;
            var rb = l[i];
            if (!rb)
                return;
            rb.gameObject.SetActive(true);
            var q = kamera.transform.rotation * r.dreh;
            rb.transform.SetPositionAndRotation(Welt(Vector3.zero), q);
            rb.position = rb.transform.position;
            rb.rotation = q;
            rb.linearVelocity = tempo + q * Vector3.down * 1.1f;
            rb.angularVelocity = new Vector3(Random.Range(1.5f, 3.5f), Random.Range(-1.5f, 1.5f), Random.Range(-2.5f, 2.5f));
            WaffenKlang.Eins.Spiele("magazin", rb.position + Vector3.down * 1.2f, .4f, .42f);
        }

        void LateUpdate()
        {
            if (kamera)
                Massstab();
        }

        void OnDestroy()
        {
            if (strahl)
                Destroy(strahl.gameObject);
            if (punkt)
                Destroy(punkt.gameObject);
            foreach (var l in leere.Values)
            foreach (var x in l)
                if (x)
                    Destroy(x.gameObject);
            if (fernrohr)
                Destroy(fernrohr);
        }
    }
}
