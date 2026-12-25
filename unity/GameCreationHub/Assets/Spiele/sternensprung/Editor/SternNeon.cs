using System.Collections.Generic;
using UnityEngine;

namespace Sternensprung
{
    /// Leuchtkanten an allem, worauf man stehen kann, nur im Stil Neon. Sie hängen am Baustein und fahren, wackeln und verschwinden mit ihm.
    /// Türkis = Insel, Pink = feste Plattform, Grün = fährt, Orange = bröckelt, Rot = Stacheln
    public static class SternNeon
    {
        const float HOCH = .10f, BREIT = .12f;

        public static void Baue(LevelWelt[] welten)
        {
            foreach (var w in welten)
            {
                int zahl = 0;
                foreach (var b in w.Lies().teile)
                {
                    if (b.nr >= w.teile.Length || !w.teile[b.nr]) continue;
                    var (kanten, farbe) = Kante(b);
                    if (kanten == null) continue;
                    var o = kanten.Fertig(w.teile[b.nr], "Leuchtkante", farbe);
                    if (o && b.Bewegt) o.GetComponent<MeshRenderer>().motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                    zahl++;
                }
                Debug.Log($"NEON {w.name}: {zahl} Leuchtkanten");
            }
        }

        /// Kante im Raum des Bausteins, die Trittfläche liegt auf y = 0. Maße wie in SternBild
        public static (StilNeon.Kanten, string) Kante(Baustein b)
        {
            var k = new StilNeon.Kanten();
            bool faehrt = b.weg != null && b.weg.Length > 0 || b.dreh != 0;
            string fest = faehrt ? StilNeon.GRUEN : StilNeon.PINK;
            switch (b.art)
            {
                case "insel":
                    // Über den hängenden Grasrand hinaus, sonst stecken die Halme davor
                    k.Linie(Kreis(b.Rand, .04f, Mathf.Clamp(Mathf.RoundToInt(b.r * 9), 32, 96)), true, .15f, .14f);
                    return (k, StilNeon.TUERKIS);
                case "scheibe":
                    float r = b.r > 0 ? b.r : 1.8f;
                    k.Linie(Kreis(_ => r, 0, 40), true, HOCH, BREIT);
                    return (k, fest);
                case "block": return (Rechteck(k, Mass(b, new(3, 1, 3)), b.gras ? .05f : 0), fest);
                case "band": return (Rechteck(k, Mass(b, new(2.4f, .5f, 8)), 0), StilNeon.GRUEN);
                case "wackel": return (Rechteck(k, Mass(b, new(2.6f, .6f, 2.6f)), 0), StilNeon.ORANGE);
                case "stacheln": return (Rechteck(k, Mass(b, new(3, .2f, 3)), .05f, .06f), StilNeon.ROT); // Der Sockel steht 0,2 m über dem Boden
                case "bruecke":
                    // Zwei Leisten entlang der Bretter, die Seile bleiben frei
                    float w = (b.breite > 0 ? b.breite : 1.8f) / 2;
                    var quer = Quaternion.LookRotation(b.bis.normalized, Vector3.up) * Vector3.right * w;
                    k.Linie(new[] { -quer, b.bis - quer }, false, HOCH, BREIT).Linie(new[] { quer, b.bis + quer }, false, HOCH, BREIT);
                    return (k, fest);
                default: return (null, null);
            }
        }
        static Vector3 Mass(Baustein b, Vector3 sonst) => b.groesse.x > 0 ? b.groesse : sonst;

        static StilNeon.Kanten Rechteck(StilNeon.Kanten k, Vector3 g, float mehr, float y = -.02f)
        {
            float x = g.x / 2 + mehr, z = g.z / 2 + mehr;
            return k.Rahmen(new(-x, y, -z), new(-x, y, z), new(x, y, z), new(x, y, -z), HOCH, BREIT);
        }
        public static List<Vector3> Kreis(System.Func<float, float> rand, float mehr, int n)
        {
            var p = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n, r = rand(a) + mehr;
                p.Add(new Vector3(Mathf.Cos(a) * r, -.03f, Mathf.Sin(a) * r));
            }
            return p;
        }
    }
}
