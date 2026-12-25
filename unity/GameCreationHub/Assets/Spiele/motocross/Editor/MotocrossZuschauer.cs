using System;
using System.Collections.Generic;
using System.Linq;
using Figuren;
using UnityEngine;

/// Plätze der Leute auf der Tribüne, hinter den Gittern und der Streckenposten (aus Bewuchs.Lager). Wie die Leute aussehen und sich
/// bewegen: Basis/Figuren (Publikum.cs, Modelle/Zivil)
public static class MotocrossZuschauer
{
    /// Regenjacke in Gelb: Streckenposten
    const int POSTEN = 3;

    public static Zuschauer.Person[] Leute(Strecke T, Bewuchs plan)
    {
        var z = new Zufall(77);
        var o = new List<Zuschauer.Person>();
        var baum = plan.alle.Where(p => p.art != Art.Farn).ToList();
        int letzter = -1;

        // Nebeneinander nie zweimal dieselbe Figur
        int Wer()
        {
            int k;
            do k = z.I(0, Publikum.AUSSEHEN); while (k % 8 == letzter);
            letzter = k % 8;
            return k;
        }
        void Hin(Vector3 p, float yaw, int k, Zuschauer.Haltung h) => o.Add(new() { ort = p, yaw = yaw + z.Z(-.22f, .22f), groesse = z.Z(.95f, 1.05f), koerper = k, haltung = h });

        foreach (var p in Bewuchs.Lager(T))
        {
            Vector3 vorn = new(Mathf.Sin(p.yaw), 0, Mathf.Cos(p.yaw)), seit = new(Mathf.Cos(p.yaw), 0, -Mathf.Sin(p.yaw));
            Vector3 O(float x, float y, float v) => p.ort + seit * x + Vector3.up * y + vorn * v;
            if (p.was == Bewuchs.Bau.Tribuene)
            {
                // Maße wie MotocrossKulisse.Tribuene
                for (int r = 0; r < 6; r++) for (float x = -4.0f; x < 4.1f; x += .58f)
                {
                    if (!z.Ja(r == 0 ? .30f : .52f)) continue;
                    float y = .45f + r * .42f, v = 1.6f - r * .78f;
                    Hin(O(x + z.Z(-.06f, .06f), y + .425f, v - .08f), p.yaw, Wer(), Zuschauer.Haltung.Sitzen);
                }
            }
            else if (p.was == Bewuchs.Bau.Posten) Hin(p.ort, p.yaw, POSTEN, Zuschauer.Haltung.Posten);
            else if (p.was == Bewuchs.Bau.Zaun)
            {
                float dicht = Bewuchs.Rausch(p.ort.x * .06f, p.ort.z * .06f, 55);
                for (int reihe = 0; reihe < 2; reihe++) for (int i = 0; i < 2; i++)
                {
                    if (!z.Ja(Mathf.Clamp01((dicht - .30f) * 2.6f) * (reihe == 0 ? .85f : .35f))) continue;
                    var q = O((i - .5f) * 1.12f + z.Z(-.22f, .22f), 0, reihe == 0 ? -.42f - z.Z(0, .22f) : -1.25f - z.Z(0, .5f));
                    if (T.lat[T.Zelle(q.x, q.z)] < T.W + 5 || baum.Any(b => (b.x - q.x) * (b.x - q.x) + (b.z - q.z) * (b.z - q.z) < 1.4f)) continue;
                    q.y = T.Sicht(q.x, q.z);
                    Hin(q, p.yaw, Wer(), Publikum.Steht(z.Z(), reihe == 0));
                }
            }
        }
        return o.ToArray();
    }

    /// lege wird nicht mehr gebraucht: Die Netze gehören allen Spielen gemeinsam und liegen in Erzeugt/Publikum
    public static Zuschauer Bauen(Transform welt, Strecke T, Bewuchs plan, string aus, Transform rad, Func<Mesh, Mesh> lege)
    {
        var o = new GameObject("Zuschauer");
        o.transform.SetParent(welt, false);
        var z = o.AddComponent<Zuschauer>();
        z.daten = PublikumBau.Baue();
        z.rad = rad;
        z.leute = Leute(T, plan);
        Debug.Log($"STRASSE Zuschauer: {z.leute.Length}");
        return z;
    }
}
