using System.Collections.Generic;
using UnityEngine;

namespace Derby
{
    /// Verbindet einen gerechneten Wagen mit seinem Modell: Lage zwischen zwei Schritten, Turm, Schaden, Versinken
    public sealed class Bildwagen
    {
        public readonly Wagen W;
        public readonly WagenbildVertrag bild;
        Stand vor = Stand.Neu(), nun = Stand.Neu();
        public Stand zeig = Stand.Neu();
        /// Lebensbalken über dem Wagen, solange der letzte Treffer frisch ist
        public float balken;

        public Bildwagen(Wagen w, WagenbildVertrag b)
        {
            W = w;
            bild = b;
            w.f.Schreibe(ref nun);
            Kopiere(ref vor, nun);
        }
        static void Kopiere(ref Stand ziel, in Stand von)
        {
            var (a, b, c) = (ziel.federweg, ziel.raddreh, ziel.schlupf);
            ziel = von;
            ziel.federweg = a;
            ziel.raddreh = b;
            ziel.schlupf = c;
            for (int i = 0; i < 4; i++)
            {
                a[i] = von.federweg[i];
                b[i] = von.raddreh[i];
                c[i] = von.schlupf[i];
            }
        }
        /// Nach jedem Rechenschritt
        public void Schritt()
        {
            Kopiere(ref vor, nun);
            W.f.Schreibe(ref nun);
        }
        public void Zeige(float t, float dt, bool innen)
        {
            Kopiere(ref zeig, nun);
            zeig.ort = Vector3.Lerp(vor.ort, nun.ort, t) + Vector3.down * (W.versinkt * 1.6f);
            zeig.haltung = Quaternion.Slerp(vor.haltung, nun.haltung, t);
            zeig.lenk = Mathf.Lerp(vor.lenk, nun.lenk, t);
            zeig.tempo = Mathf.Lerp(vor.tempo, nun.tempo, t);
            for (int i = 0; i < 4; i++)
            {
                zeig.federweg[i] = Mathf.Lerp(vor.federweg[i], nun.federweg[i], t);
                zeig.raddreh[i] = Mathf.LerpAngle(vor.raddreh[i], nun.raddreh[i], t);
            }
            float v = Mathf.Abs(zeig.tempo);
            zeig.drehzahl = Mathf.Clamp01(.14f + Mathf.Repeat(v, 10.5f) / 10.5f * .6f + v * .008f);
            zeig.schaden = 1 - Mathf.Clamp01(W.leben / Mathf.Max(1, W.voll));
            zeig.turm = W.turm;
            zeig.turmHoch = W.turmHoch;
            zeig.innen = innen;
            balken = W.seitTreffer < 2.5f ? 1 : 0;
            if (bild) bild.Zeige(zeig, dt);
        }
    }

    /// Fertige Kopien der Wagen auf Vorrat, damit beim Einfahren nichts hakt
    public sealed class Vorrat
    {
        readonly Dictionary<string, WagenbildVertrag> vorlagen = new Dictionary<string, WagenbildVertrag>();
        readonly Dictionary<string, Stack<WagenbildVertrag>> lager = new Dictionary<string, Stack<WagenbildVertrag>>();
        readonly Transform ort;

        public Vorrat(Transform ort, WagenbildVertrag[] liste)
        {
            this.ort = ort;
            foreach (var v in liste)
            {
                if (!v) continue;
                v.gameObject.SetActive(false);
                vorlagen[v.name] = v;
                lager[v.name] = new Stack<WagenbildVertrag>();
            }
        }
        WagenbildVertrag Kopie(string typ)
        {
            if (!vorlagen.TryGetValue(typ, out var v)) return null;
            var o = Object.Instantiate(v, ort);
            o.name = typ;
            return o;
        }
        /// Höchstens eine Kopie je Bild
        public void Fuelle()
        {
            foreach (var p in lager)
            {
                int soll = p.Key == "pickup" ? 4 : p.Key == "buggy" ? 3 : 1;
                if (p.Value.Count >= soll) continue;
                p.Value.Push(Kopie(p.Key));
                return;
            }
        }
        public WagenbildVertrag Hol(string typ, int saat)
        {
            var b = lager.TryGetValue(typ, out var l) && l.Count > 0 ? l.Pop() : Kopie(typ);
            if (!b) return null;
            b.gameObject.SetActive(true);
            b.Lack(saat);
            Stil.Schalter.Melde(b.gameObject);
            return b;
        }
    }
}
