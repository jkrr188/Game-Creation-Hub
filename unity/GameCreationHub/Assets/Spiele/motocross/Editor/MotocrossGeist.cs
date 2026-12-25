using UnityEngine;

/// Stoff für den Geist der Geisterjagd. Muss als gespeichertes Material an der Szene hängen, sonst fehlt der durchsichtige Shader im Programm.
/// Anschluss in MotocrossBau.Licht: m.geistStoff = MotocrossGeist.Stoff();
public static class MotocrossGeist
{
    public static Material Stoff()
    {
        var m = Stoffe.Neu("geist", "HDRP/Lit");
        m.SetColor("_BaseColor", new Color(.45f, .8f, 1));
        m.SetFloat("_Smoothness", .3f);
        Stoffe.Durchsichtig(m, .3f);
        Stoffe.Leuchtet(m, new Color(.25f, .6f, 1), 900);
        Stoffe.Fertig(m);
        return m;
    }
}
