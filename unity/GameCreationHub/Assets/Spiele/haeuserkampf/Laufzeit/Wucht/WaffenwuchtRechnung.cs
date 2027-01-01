using Kampf;
using UnityEngine;

/// Stoß in den Blick, reine Rechnung: nick = Grad nach oben, roll = Grad zur Seite, zurueck = Meter nach hinten.
/// Jeder Anstoß ist ein Tempo, kein Versatz, und die Federn sind genau gelöst: kein Sprung, gleicher Weg bei jeder Bildrate, immer zurück auf null
public class WaffenwuchtRechnung
{
    EgoRechnung.Feder nickF, rollF, zurueckF;
    readonly System.Random z = new(11);
    public float Nick => nickF.x;
    public float Roll => rollF.x;
    public float Zurueck => zurueckF.x;
    public bool Ruhig => Mathf.Abs(nickF.x) + Mathf.Abs(rollF.x) + Mathf.Abs(zurueckF.x) * 50 < 1e-4f && Mathf.Abs(nickF.v) + Mathf.Abs(rollF.v) < 1e-3f;

    /// Eigener Schuss. kraft = WaffenStand.stoss (0,36 MP … 1,4 Scharfschütze), innen 0…1: Der Druck kommt von den Wänden zurück
    public void Schuss(float kraft, float innen)
    {
        float k = kraft * (1 + .7f * innen), r = (float)z.NextDouble() - .5f;
        nickF.v += 92 * k;
        rollF.v += (r > 0 ? 62 + 50 * r : -62 + 50 * r) * k;
        zurueckF.v += 1.5f * k;
    }

    /// Die Kugel ist gleich vor einem angekommen: winziger Ruck nach vorn, gegen die Richtung des Rückstoßes
    public void Ruck(float k)
    {
        nickF.v -= 30 * k;
        rollF.v += (z.Next(2) == 0 ? 24 : -24) * k;
        zurueckF.v -= .55f * k;
    }

    public void Schritt(float dt)
    {
        dt = Mathf.Min(dt, .1f);
        nickF.Genau(52, .8f, dt);
        rollF.Genau(44, .68f, dt);
        zurueckF.Genau(42, .8f, dt);
    }
}
