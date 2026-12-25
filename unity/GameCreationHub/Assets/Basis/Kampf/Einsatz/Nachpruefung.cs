using System;
using System.Collections;
using System.Linq;
using Basis.Ton;
using UnityEngine;
using UnityEngine.AI;

namespace Kampf
{
    /// Zusatz für die Proben aller Kampfspiele: Waffen nach dem Zurücksetzen, Kartenrand, Begrenzer. Danach muss die Probe ersatz neu setzen
    public static class Nachpruefung
    {
        public static IEnumerator Waffen(Kaempfer k, Bewaffnung w, Action<string, bool, object> pruef)
        {
            var ein = new SpielerEingabe();
            k.ersatz = _ => ein;
            var vorher = w.Waffen.ToArray();
            IEnumerator Leere(string id, float hoechstens)
            {   // nur diese Waffe in der Hand, abdrücken, bis nichts mehr drin ist
                w.Tausche(new[] { id });
                yield return new WaitForSeconds(1.2f);
                for (float t = 0; t < hoechstens && w.Magazin > 0; t += Time.deltaTime)
                {
                    ein.waffe.feuerNeu = !ein.waffe.feuer;
                    ein.waffe.feuer = id != "granate" || t < .4f;
                    yield return null;
                }
                ein.waffe = default;
            }
            yield return Leere("granate", 3);
            bool leer = w.Magazin == 0;
            w.Tausche(new[] { "granate" });
            yield return new WaitForSeconds(1);
            pruef("Granate ist nach dem Zurücksetzen wieder da", leer && w.Magazin > 0, $"leer {leer}, dann {w.Magazin}");
            yield return Leere("gewehr", 12);
            leer = w.Magazin == 0;
            w.Tausche(new[] { "gewehr" });
            yield return new WaitForSeconds(4);
            pruef("Leere Waffe lädt nach dem Zurücksetzen von selbst", leer && w.Magazin > 0, $"leer {leer}, dann {w.Magazin}");
            w.Tausche(vorher);
            k.Munition(1);
        }

        /// Von sechzehn Stellen am Rand der Karte nach außen rennen und dabei ständig springen und klettern
        public static IEnumerator Rand(Kaempfer k, Bounds g, float erlaubt, Action<string, bool, object> pruef)
        {
            var ein = new SpielerEingabe { laufen = Vector2.up, sprinten = true };
            k.ersatz = _ => ein;
            var zurueck = k.transform.position;
            float yaw = k.Yaw, weit = -99, alt = Time.timeScale;
            int stellen = 0, stieg = 0;
            var wo = zurueck;
            Time.timeScale = 2.5f;
            for (int seite = 0; seite < 4; seite++)
                for (int i = 0; i < 4; i++)
                {
                    float q = (i + .5f) / 4 * 2 - 1;
                    var aus = Quaternion.Euler(0, seite * 90, 0) * Vector3.forward;
                    var quer = new Vector3(aus.z, 0, -aus.x);
                    var p = g.center + Vector3.Scale(aus, g.extents) - aus * 2 + Vector3.Scale(quer, g.extents) * q;
                    if (!NavMesh.SamplePosition(new Vector3(p.x, 0, p.z), out var h, 9, -1)) continue;
                    stellen++;
                    k.Stelle(Einsatz.Boden(h.position), seite * 90);
                    for (float t = 0; t < 2.4f; t += Time.deltaTime)
                    {
                        ein.springen = t % .3f < .1f;
                        if (k.Steigt) stieg++;
                        var d = k.transform.position - g.center;
                        float raus = Mathf.Max(Mathf.Abs(d.x) - g.extents.x, Mathf.Abs(d.z) - g.extents.z);
                        if (raus > weit) { weit = raus; wo = k.transform.position; }
                        yield return null;
                    }
                }
            Time.timeScale = alt;
            pruef("Kartenrand hält (Stellen, weitester Schritt hinaus in m)", stellen >= 4 && weit <= erlaubt, $"{stellen}, {weit:0.0} bei {wo:0}, geklettert {stieg > 0}");
            k.Stelle(zurueck, yaw);
        }

        /// Acht Schüsse und zwei Explosionen auf einmal: Die Summe übersteuert ohne Begrenzer weit
        public static void Ton(Action<string, bool, object> pruef)
        {
            var klang = new SchussKlang(5);
            var summe = new float[48000 * 2];
            void Dazu(float[] x, int ab) { for (int i = 0; i < x.Length && (ab + i) * 2 + 1 < summe.Length; i++) { summe[(ab + i) * 2] += x[i]; summe[(ab + i) * 2 + 1] += x[i]; } }
            for (int i = 0; i < 8; i++) Dazu(klang.Schuss("gewehr"), i * 900);
            Dazu(klang.Explosion(), 0);
            Dazu(klang.Explosion(), 2400);
            float Spitze(float[] x) => x.Max(v => float.IsNaN(v) ? 99 : Mathf.Abs(v));
            float roh = Spitze(summe);
            new Begrenzer(48000).Rechne(summe, 2);
            var leise = Enumerable.Range(0, 9600).Select(i => .5f * Mathf.Sin(i / 2 * .06f)).ToArray();
            float davor = Spitze(leise);
            new Begrenzer(48000).Rechne(leise, 2);
            pruef("Begrenzer: laute Summe bleibt sauber, Leises unverändert", roh > 1 && Spitze(summe) < .985f && Mathf.Abs(Spitze(leise) - davor) < .01f, $"Spitze {roh:0.00} → {Spitze(summe):0.00}, leise {davor:0.00} → {Spitze(leise):0.00}");
        }
    }
}
