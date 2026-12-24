using System;
using UnityEngine;
using UnityEngine.AI;

namespace Kampf
{
    /// Begleiter in der Szene (Mara, Geiseln): verbindet den Begleitkopf mit Körper und Trefferzonen.
    /// Aufstellen: Begleiter.Stelle("mara", ort, yaw). Folgen: b.folgt = spieler.Koerper. Missionen nehmen M.Geisel(…)
    public class Begleiter : MonoBehaviour, ITreffbar
    {
        const float DT = 1 / 60f;
        /// Verirrte Gegnerkugeln zählen nur zu einem Teil: Sie zielen nie auf ihn
        const float VERIRRT = .3f;

        public Koerper koerper;
        public Begleitkopf kopf;
        /// Wem er folgt; null = er bleibt, wo er ist
        public Transform folgt;
        public float leben = 60, maxLeben = 60;
        public event Action<Begleiter> Gefallen;

        public Seite Seite => Seite.Neutral;
        public bool Lebt => leben > 0;
        UnityUmwelt welt;
        float rest, ruhe;

        public static Begleiter Stelle(string typ, Vector3 ort, float yaw, Transform eltern = null)
        {
            var welt = new UnityUmwelt { netz = NavMesh.SamplePosition(ort, out var t, 6, NavMesh.AllAreas) };
            if (welt.netz) ort = t.position;
            ort.y = welt.Hoehe(ort);
            var k = Figuren.Stelle(typ, ort, yaw, eltern);
            if (!k) return null;
            var b = k.gameObject.AddComponent<Begleiter>();
            b.name = "Begleiter " + typ;
            b.koerper = k;
            b.welt = welt;
            b.kopf = new Begleitkopf(welt, Regie.Hol().Fuehrung.deckung, ort, yaw);
            foreach (var z in k.GetComponentsInChildren<Trefferzone>(true)) z.besitzer = b;
            Stil.Schalter.Melde(k.gameObject);
            Lage.Kugel += b.KugelFlog;
            return b;
        }

        void OnDestroy() => Lage.Kugel -= KugelFlog;

        void Update()
        {
            if (!Lebt || kopf == null) return;
            ruhe += Time.deltaTime;
            if (ruhe > 6) leben = Mathf.Min(maxLeben, leben + 5 * Time.deltaTime);
            kopf.folgt = folgt ? folgt.position : (Vector3?)null;
            rest += Mathf.Min(Time.deltaTime, .1f);
            while (rest >= DT) { rest -= DT; kopf.Schritt(DT); }
            float a = rest / DT;
            float yaw = kopf.yawVorher + Taktik.Wickle(kopf.yaw - kopf.yawVorher) * a;
            transform.SetPositionAndRotation(Vector3.Lerp(kopf.vorher, kopf.ort, a), Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0));
            koerper.Bewege(kopf.tempo, null, kopf.hocke, 0);
        }

        /// Kugeln, die näher als 2,5 m vorbeigehen, lassen ihn in Deckung gehen
        void KugelFlog(Vector3 a, Vector3 b, Seite von)
        {
            if (!Lebt) return;
            var r = b - a;
            float lang = r.magnitude;
            if (lang < .01f) return;
            r /= lang;
            var v = transform.position + Vector3.up - a;
            float t = Vector3.Dot(v, r);
            if (t <= 0 || t > lang + 2 || (v - r * t).magnitude > 2.5f) return;
            if (von == Seite.Spieler) kopf.unterFeuer = Mathf.Max(kopf.unterFeuer, .6f); // duckt sich aus der Schusslinie
            else kopf.Beschuss(a, 1.5f);
        }

        public float Treffe(in Treffer t)
        {
            if (!Lebt || t.schaden <= 0) return 0;
            // Granaten der Gegner verschonen ihn wie im Browser-Spiel, eigene nicht
            if (t.von == Seite.Gegner && t.explosion) return 0;
            float n = Mathf.Min(leben, t.schaden * (t.von == Seite.Gegner ? VERIRRT : 1));
            leben -= n;
            ruhe = 0;
            if (t.von == Seite.Gegner) kopf.Beschuss(t.ort - t.richtung * 20, 2.5f);
            var wirklich = t;
            wirklich.schaden = n;
            if (Lebt) { koerper.Zuck(wirklich); return n; }
            koerper.Stirb(wirklich);
            Gefallen?.Invoke(this);
            return n;
        }
    }
}
