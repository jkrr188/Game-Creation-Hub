using Mx;
using UnityEngine;
using UnityEngine.Rendering;

/// Stoffe und leere Netze für den Werkstattplatz. Die Form entsteht erst beim Öffnen der Werkstatt (Laufzeit/Boxenplatz.cs), bis dahin ist das Objekt aus.
/// Bilder der Matte: unity/werkzeuge/boxenmatte.py
public static class MotocrossBoxenplatz
{
    /// Etwas dunkler als die lose Erde der Strecke: festgetreten und feucht, sonst überstrahlt sie im Werkstattlicht
    const float DUNKLER = .72f;

    public static void Baue(Transform welt, Strecke T, Fuhrpark park)
    {
        const string BILD = MotocrossBau.Spiel + "/Texturen/boxenmatte_";
        Stoffe.Lit("boxenmatte", new Stoffe.Satz { farbe = Stoffe.Tex(BILD + "farbe.jpg", klemmen: true), normal = Stoffe.Tex(BILD + "normal.png", normal: true, klemmen: true), maske = Stoffe.Tex(BILD + "maske.png", linear: true, klemmen: true) }, 1);
        var ton = MotocrossBoden.Lose(T.id) * DUNKLER;
        ton.a = 1;
        Stoffe.Lit("boxenerde", MotocrossNatur.Boden("lehm_locker"), 1.7f, ton.gamma, 0, .32f, 1.5f);
        var o = new GameObject("Boxenplatz");
        o.SetActive(false);
        o.transform.SetParent(welt, false);
        var platz = o.AddComponent<Boxenplatz>();
        platz.matte = Teil("Matte", o.transform, "boxenmatte");
        platz.erde = Teil("Erde", o.transform, "boxenerde");
        park.platz = platz;
    }
    static MeshFilter Teil(string name, Transform eltern, string stoff)
    {
        var o = MotocrossBau.Ding(name, eltern, null, new[] { stoff });
        o.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return o.GetComponent<MeshFilter>();
    }
}
