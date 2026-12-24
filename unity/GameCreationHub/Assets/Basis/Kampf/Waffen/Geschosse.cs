using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Granaten und Raketen: fliegen in festen 1/60-s-Schritten, prallen ab, knallen. Modelle kommen aus einem Topf
    public class Geschosse : MonoBehaviour
    {
        const float DT = 1 / 60f;

        class Flug
        {
            public bool rakete,
                an;
            public Vector3 ort,
                vorher,
                tempo,
                dreh;
            public float zeit,
                zuender,
                radius,
                schaden;
            public Seite seite;
            public Transform bild;
            public Quaternion lage;
            public string waffe;
        }

        readonly List<Flug> fluege = new();
        float rest;
        static Geschosse eins;
        public static Geschosse Eins
        {
            get
            {
                if (!eins)
                    eins = new GameObject("Geschosse").AddComponent<Geschosse>();
                return eins;
            }
        }

        Flug Nimm(bool rakete)
        {
            foreach (var f in fluege)
                if (!f.an && f.rakete == rakete)
                {
                    f.an = true;
                    f.zeit = 0;
                    if (f.bild)
                        f.bild.gameObject.SetActive(true);
                    return f;
                }
            var n = new Flug { rakete = rakete, an = true };
            var v = Resources.Load<GameObject>("Waffen/Geschoss_" + (rakete ? "rakete" : "granate"));
            if (v)
                n.bild = Instantiate(v, transform).transform;
            fluege.Add(n);
            return n;
        }

        static WaffenWerte Werte(string id)
        {
            WaffenWerte w = null;
            KampfDaten.Waffen?.TryGetValue(id, out w);
            return w;
        }

        public void Wirf(Vector3 von, Vector3 tempo, float zuender, Seite seite)
        {
            var w = Werte("granate");
            var f = Nimm(false);
            f.ort = f.vorher = von;
            f.tempo = tempo;
            f.zuender = zuender > 0 ? zuender : 2.4f;
            f.radius = w?.splash ?? 6.5f;
            f.schaden = w?.dmg ?? 130;
            f.seite = seite;
            f.waffe = "granate";
            f.dreh = new Vector3(Random.Range(200f, 520f), Random.Range(-200f, 200f), 0);
            f.lage = Random.rotation;
            Zeig(f, 1);
            WaffenKlang.Eins.Spiele("wurf", von, .5f);
        }

        public void Rakete(Vector3 von, Vector3 richtung, WaffenStand s, Seite seite)
        {
            var f = Nimm(true);
            f.ort = f.vorher = von;
            f.tempo = richtung.normalized * s.tempo;
            f.zuender = 6;
            f.radius = s.w.splash;
            f.schaden = s.w.dmg;
            f.seite = seite;
            f.waffe = s.w.id;
            f.lage = Quaternion.LookRotation(richtung);
            Zeig(f, 1);
        }

        void Update()
        {
            rest = Mathf.Min(rest + Time.deltaTime, .1f);
            while (rest >= DT)
            {
                rest -= DT;
                for (int i = 0; i < fluege.Count; i++)
                    if (fluege[i].an)
                        Schritt(fluege[i]);
            }
            foreach (var f in fluege)
                if (f.an)
                    Zeig(f, rest / DT);
        }

        void Schritt(Flug f)
        {
            f.zeit += DT;
            f.vorher = f.ort;
            if (!f.rakete)
                f.tempo.y -= 9.81f * DT;
            float v = f.tempo.magnitude,
                l = v * DT;
            if (l > 1e-5f)
            {
                var d = f.tempo / v;
                int maske = f.rakete ? Ebene.SCHUSS : Ebene.WELT;
                float r = f.rakete ? .04f : .035f;
                if (Physics.SphereCast(f.ort - d * .02f, r, d, out var h, l + .02f, maske, QueryTriggerInteraction.Collide) && !Durch(h.collider, f))
                {
                    if (f.rakete)
                    {
                        f.ort = h.point + h.normal * .05f;
                        Knall(f);
                        return;
                    }
                    f.ort = h.point + h.normal * (r + .005f);
                    f.tempo = Vector3.Reflect(f.tempo, h.normal) * .38f;
                    f.dreh *= .6f;
                    if (h.normal.y > .6f && Mathf.Abs(f.tempo.y) < 1.2f)
                    {
                        f.tempo.y = 0;
                        f.tempo *= .6f;
                    }
                    if (f.tempo.magnitude > 1.2f)
                        WaffenKlang.Eins.Spiele("prall", f.ort, .5f);
                }
                else
                    f.ort += d * l;
            }
            if (!f.rakete)
                f.lage = Quaternion.Euler(f.dreh * (DT * Mathf.Min(1, v / 4))) * f.lage;
            else if ((int)(f.zeit * 60) % 2 == 0)
                Wirkung.Eins.Raketenrauch(f.ort - f.tempo.normalized * .4f);
            if (f.zeit >= f.zuender)
                Knall(f);
        }

        /// Eigene Trefferzonen und bloße Auslöser halten eine Rakete nicht auf
        static bool Durch(Collider c, Flug f) => c.TryGetComponent<Trefferzone>(out var z) ? z.Ziel == null || z.Ziel.Seite == f.seite || !z.Ziel.Lebt : c.isTrigger;

        void Knall(Flug f)
        {
            f.an = false;
            if (f.bild)
                f.bild.gameObject.SetActive(false);
            Schuss.Explodiere(f.ort + (f.rakete ? Vector3.zero : Vector3.up * .05f), f.radius, f.schaden, f.seite, f.waffe);
        }

        static void Zeig(Flug f, float t)
        {
            if (f.bild)
                f.bild.SetPositionAndRotation(Vector3.Lerp(f.vorher, f.ort, t), f.lage);
        }
    }
}
