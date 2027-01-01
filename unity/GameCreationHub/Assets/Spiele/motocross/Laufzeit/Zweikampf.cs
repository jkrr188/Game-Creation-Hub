using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Merkt, wann man an einem Gegner vorbeigefahren ist und wie eng es dabei war. Ohne Szene, läuft in Rennen.Schritt mit
    public class Zweikampf
    {
        /// Erst nach so vielen Sekunden vorn gilt es · derselbe Gegner zählt so lange nicht noch einmal · so eng (Meter zur Seite) ist knapp
        const float FEST = .5f, WIEDER = 12, ENG = 1.9f;
        class Duell { public bool vorn, da; public float wechsel, eng = 99, zuletzt = -99; }
        readonly Dictionary<Rivale, Duell> alle = new();
        /// Gegner und Güte: 1 = Lenker an Lenker
        public Action<Rivale, float> Vorbei;

        public void Neustart() => alle.Clear();
        public void Schritt(Fahrwerk b, Rivale r, float zeit)
        {
            if (!alle.TryGetValue(r, out var d)) alle[r] = d = new Duell();
            bool vorn = r.b.prog > b.prog;
            if (!d.da) { d.da = true; d.vorn = vorn; return; }
            if (Mathf.Abs(r.b.prog - b.prog) < 2.5f) d.eng = Mathf.Min(d.eng, Mathf.Abs(r.b.Seite - b.Seite));
            else if (vorn == d.vorn) d.eng = 99;
            if (vorn == d.vorn) { d.wechsel = 0; return; }
            if ((d.wechsel += Fahrwerk.DT) < FEST) return;
            d.vorn = vorn;
            d.wechsel = 0;
            float eng = d.eng;
            d.eng = 99;
            // Wer am Start losfährt oder über einen Gestürzten hinwegrollt, hat niemanden überholt
            if (vorn || zeit < 5 || b.sturz > 0 || r.b.sturz > 0 || r.b.tempo < 5 || zeit - d.zuletzt < WIEDER) return;
            d.zuletzt = zeit;
            Vorbei?.Invoke(r, eng < ENG ? 1 : .6f);
        }
    }
}
