using System;
using UnityEngine;

namespace Kampf
{
    /// Füllt die Delegaten in Kampf.Schuss: Kugeln (Hitscan), Explosionen, Würfe, Mündungsfeuer. Für Spieler und Gegner gleich
    public static class Ballistik
    {
        const float DURCH_REST = .6f,
            DURCH_DICKE = .25f; // nach einem Durchschlag bleiben 60 % Schaden; so dünn darf Deckung höchstens sein

        struct Summe
        {
            public ITreffbar ziel;
            public Treffer t;
        }

        static readonly RaycastHit[] funde = new RaycastHit[32];
        static readonly Collider[] nahe = new Collider[96];
        static readonly Summe[] summen = new Summe[24];
        static int anzahl;
        static readonly ITreffbar[] erledigt = new ITreffbar[64];
        static readonly System.Random z = new(17);

        static float Z() => (float)z.NextDouble();

        /// Jeder Treffer (Kugel, Explosion) und ob er tödlich war
        public static event Action<Treffer, bool> Getroffen;

        /// Setzt die Bewaffnung vor dem Schuss: Faktor für Autos (Panzermunition) und Lärm
        public static float autoFaktor = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Anschluss()
        {
            Getroffen = null;
            autoFaktor = 1;
            Schuss.Feuere = Feuere;
            Schuss.Explodiere = Explodiere;
            Schuss.Granate = (von, tempo, zuender, seite) => Geschosse.Eins.Wirf(von, tempo, zuender, seite);
            Schuss.Blitz = Blitz;
        }

        /// Richtung ist die genaue Schusslinie (Gegner zielen selbst daneben). Nur Schrot streut hier, innerhalb von w.spread
        public static RaycastHit? Feuere(Vector3 von, Vector3 richtung, WaffenWerte w, float faktor, Seite seite, Vector3 muendung)
        {
            RaycastHit? erster = null;
            int kugeln = Mathf.Max(1, w.pellets);
            anzahl = 0;
            richtung.Normalize();
            bool gegner = seite == Seite.Gegner;
            var quer = Vector3.Cross(Mathf.Abs(richtung.y) > .95f ? Vector3.right : Vector3.up, richtung).normalized;
            var hoch = Vector3.Cross(richtung, quer);
            for (int k = 0; k < kugeln; k++)
            {
                var d = richtung;
                if (kugeln > 1)
                {
                    float a = Z() * Mathf.PI * 2,
                        r = Mathf.Sqrt(Z()) * w.spread;
                    d = (richtung + quer * (Mathf.Cos(a) * r) + hoch * (Mathf.Sin(a) * r)).normalized;
                }
                var ende = Kugel(von, d, w, faktor / (gegner ? kugeln : 1), seite, k, ref erster);
                if (k % 3 == 0)
                    Wirkung.Eins.Spur(muendung, ende, !gegner);
                if (k == 0)
                {
                    Lage.Flug(von, ende, seite);
                    if (gegner)
                        Pfeifen(von, ende);
                }
            }
            for (int i = 0; i < anzahl; i++)
                Trage(summen[i]);
            Array.Clear(summen, 0, anzahl);
            return erster;
        }

        static Vector3 Kugel(Vector3 von, Vector3 d, WaffenWerte w, float faktor, Seite seite, int nr, ref RaycastHit? erster)
        {
            bool gegner = seite == Seite.Gegner;
            float weite = gegner ? Mathf.Max(150, w.range) : w.range,
                mal = 1;
            int durch = Mathf.Max(0, w.pierce);
            int n = Physics.RaycastNonAlloc(von, d, funde, weite, Ebene.SCHUSS, QueryTriggerInteraction.Collide);
            Sortiere(n);
            var letzte = von + d * weite;
            ITreffbar getroffen = null;
            Collider vorher = null;
            for (int i = 0; i < n; i++)
            {
                var h = funde[i];
                var c = h.collider;
                if (c == vorher)
                    continue;
                bool zone = c.TryGetComponent<Trefferzone>(out var tz);
                if (c.isTrigger && !zone)
                    continue;
                var ziel = zone ? tz.Ziel : c.GetComponentInParent<ITreffbar>();
                if (zone && (ziel == null || ziel.Seite == seite || !ziel.Lebt || ziel == getroffen))
                    continue;
                if (h.distance <= 0)
                {
                    h.point = von;
                    h.normal = -d;
                } // Strahl beginnt im Körper
                erster ??= h;
                letzte = h.point;
                bool mensch = zone && tz.zone != Zone.Schild,
                    gross = w.dmg >= 40;
                var grund =
                    mensch ? Grund.Mensch
                    : zone ? Grund.Metall
                    : Untergrund.Von(h);
                float f = w.falloff is { Length: >= 3 } fo && !gegner ? Mathf.Lerp(1, fo[2], Mathf.Clamp01((h.distance - fo[0]) / (fo[1] - fo[0]))) : 1;
                if (ziel != null)
                    Merke(
                        ziel,
                        new Treffer
                        {
                            schaden = w.dmg * faktor * f * mal * (zone ? 1 : autoFaktor),
                            ort = h.point,
                            richtung = d,
                            normale = h.normal,
                            zone = zone ? tz.zone : Zone.Rumpf,
                            von = seite,
                            waffe = w.id,
                            wucht = w.dmg * .32f * mal,
                        }
                    );
                Wirkung.Eins.Einschlag(
                    h.point,
                    h.normal,
                    grund,
                    d,
                    gross || mensch && tz.zone == Zone.Kopf,
                    zone || ziel != null && !c.gameObject.isStatic ? c.transform : null,
                    nr == 0 || nr % 3 == 1
                );
                if (durch <= 0)
                    break;
                if (zone)
                {
                    getroffen = tz.zone == Zone.Schild ? null : ziel;
                } // hinter dem Schild steht der Träger
                else
                {
                    if (!Duenn(c, h.point, d))
                        break;
                    Wirkung.Eins.Austritt(h.point + d * DURCH_DICKE, d, grund);
                }
                durch--;
                mal *= DURCH_REST;
                vorher = c;
            }
            return letzte;
        }

        static void Sortiere(int n)
        {
            for (int i = 1; i < n; i++)
            {
                var x = funde[i];
                int k = i - 1;
                while (k >= 0 && funde[k].distance > x.distance)
                {
                    funde[k + 1] = funde[k];
                    k--;
                }
                funde[k + 1] = x;
            }
        }

        /// Dünne Deckung: höchstens 25 cm hinter dem Einschlag kommt die Kugel wieder heraus
        static bool Duenn(Collider c, Vector3 p, Vector3 d) => c.Raycast(new Ray(p + d * DURCH_DICKE, -d), out var h, DURCH_DICKE) && h.distance > 1e-3f;

        // Schrot: alle Kugeln auf dasselbe Ziel zählen als ein Treffer
        static void Merke(ITreffbar ziel, in Treffer t)
        {
            for (int i = 0; i < anzahl; i++)
            {
                if (summen[i].ziel != ziel || (summen[i].t.zone == Zone.Schild) != (t.zone == Zone.Schild))
                    continue;
                ref var s = ref summen[i].t;
                s.schaden += t.schaden;
                s.wucht += t.wucht;
                if (t.zone == Zone.Kopf)
                {
                    s.zone = Zone.Kopf;
                    s.ort = t.ort;
                }
                return;
            }
            if (anzahl < summen.Length)
                summen[anzahl++] = new Summe { ziel = ziel, t = t };
        }

        static void Trage(in Summe s)
        {
            if (!s.ziel.Lebt)
                return;
            var t = s.t;
            t.schaden = s.ziel.Treffe(t);
            Getroffen?.Invoke(t, !s.ziel.Lebt);
        }

        /// Kugel knapp am Ohr vorbei
        static void Pfeifen(Vector3 a, Vector3 b)
        {
            var s = Lage.spieler;
            if (s == null || !s.Lebt)
                return;
            var o = s.Auge;
            var d = b - a;
            float l = d.magnitude;
            if (l < 1)
                return;
            d /= l;
            float t = Vector3.Dot(o - a, d);
            if (t < 2 || t > l)
                return;
            var p = a + d * t;
            float weg = Vector3.Distance(p, o);
            if (weg > .12f && weg < 2.6f)
                WaffenKlang.Eins.Spiele("pfeif", p, .9f * (1 - weg / 3.2f), 0);
        }

        public static void Explodiere(Vector3 ort, float radius, float schaden, Seite seite, string waffe)
        {
            Wirkung.Eins.Explosion(ort, radius);
            Lage.Laut(ort, 90, seite);
            int n = Physics.OverlapSphereNonAlloc(ort, radius, nahe, Ebene.SCHUSS | 1 << Ebene.LOSE, QueryTriggerInteraction.Collide),
                m = 0;
            var auge = ort + Vector3.up * .2f;
            for (int i = 0; i < n; i++)
            {
                var c = nahe[i];
                if (c.gameObject.layer == Ebene.LOSE)
                {
                    if (c.attachedRigidbody)
                        c.attachedRigidbody.AddExplosionForce(schaden * .05f, ort, radius, .4f, ForceMode.Impulse);
                    continue;
                }
                var ziel =
                    c.TryGetComponent<Trefferzone>(out var tz) ? tz.Ziel
                    : c.isTrigger ? null
                    : c.GetComponentInParent<ITreffbar>();
                if (ziel == null || !ziel.Lebt || Array.IndexOf(erledigt, ziel, 0, m) >= 0 || m >= erledigt.Length)
                    continue;
                erledigt[m++] = ziel;
                var mitte =
                    ziel is Gegner g ? g.transform.position + Vector3.up
                    : ziel is ISpieler s ? Vector3.Lerp(s.Koerper.position, s.Auge, .6f)
                    : c.bounds.ClosestPoint(ort);
                var d = mitte - ort;
                float l = d.magnitude;
                if (l >= radius || Verdeckt(auge, mitte, c, ziel))
                    continue;
                float k = 1 - l / radius;
                var r = l > .05f ? d / l : Vector3.up;
                float kraft =
                    ziel is ISpieler ? schaden * .5f * k
                    : ziel is Gegner ? schaden * Mathf.Pow(k, .7f)
                    : schaden * 2.6f * k;
                var t = new Treffer
                {
                    schaden = kraft,
                    ort = mitte,
                    richtung = r,
                    normale = -r,
                    zone = Zone.Rumpf,
                    von = seite,
                    waffe = waffe,
                    explosion = true,
                    wucht = 60 + schaden * k,
                };
                t.schaden = ziel.Treffe(t);
                if (ziel is not ISpieler) Getroffen?.Invoke(t, !ziel.Lebt); // Eigenschaden ist kein Treffer
            }
            Array.Clear(erledigt, 0, m);
            var sp = Lage.spieler;
            if (sp != null)
            {
                float w = Mathf.Clamp(1 - Vector3.Distance(sp.Auge, ort) / (radius * 4), 0, .9f);
                if (w > 0)
                    sp.Wackle(w);
            }
        }

        static bool Verdeckt(Vector3 a, Vector3 b, Collider selbst, ITreffbar ziel)
        {
            if (!Physics.Linecast(a, b, out var h, Ebene.WELT, QueryTriggerInteraction.Ignore) || h.collider == selbst)
                return false;
            return h.collider.GetComponentInParent<ITreffbar>() != ziel;
        }

        /// Gegnerwaffe: Feuer, Licht, Rauch und Knall an ihrer Mündung
        static void Blitz(Transform m, string waffe, bool leise)
        {
            if (!m)
                return;
            WaffenWerte w = null;
            KampfDaten.Waffen?.TryGetValue(waffe ?? "", out w);
            var art = w?.sound ?? "gewehr";
            Wirkung.Eins.Feuer(m.position, m.forward, leise ? .15f : 1, w != null && (w.pellets > 1 || w.dmg >= 50));
            WaffenKlang.Eins.Schuss(art, leise, m.position, false);
            Lage.Laut(m.position, leise ? 14 : 60, Seite.Gegner);
        }
    }
}
