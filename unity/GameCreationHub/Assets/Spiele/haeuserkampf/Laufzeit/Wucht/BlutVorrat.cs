using Kampf;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// Fester Ring von Aufklebern. Der älteste macht Platz und verblasst vorher, damit nichts aufploppt
public class BlutVorrat
{
    /// So weit ragt ein Aufkleber aus der Fläche heraus. Klein, damit er nicht an Figuren, Schuhen oder der Ego-Waffe klebt
    const float DAVOR = .025f;
    readonly DecalProjector[] d;
    readonly Transform eltern;
    readonly string name;
    readonly float weite;
    int nr = -1, gesetzt;

    public BlutVorrat(Transform eltern, string name, int zahl, float weite)
    {
        this.eltern = eltern; this.name = name;
        d = new DecalProjector[zahl];
        this.weite = weite;
    }

    /// Fläche mit Normale n; oben = Richtung der Bildoberkante in der Fläche
    public DecalProjector Setze(Material m, Vector3 p, Vector3 n, Vector3 oben, float breit, float hoch, float deckung, float tief = .1f)
    {
        nr = (nr + 1) % d.Length;
        gesetzt++;
        var x = d[nr];
        if (!x) x = d[nr] = Neu(m);
        oben = Vector3.ProjectOnPlane(oben, n);
        if (oben.sqrMagnitude < 1e-4f) oben = Vector3.ProjectOnPlane(Random.onUnitSphere, n);
        x.transform.SetPositionAndRotation(p + n * DAVOR, Quaternion.LookRotation(-n, oben));
        x.material = m;
        x.uvScale = Vector2.one;
        x.uvBias = Vector2.zero;
        x.size = new Vector3(breit, hoch, tief);
        x.pivot = new Vector3(0, 0, tief / 2);
        x.fadeFactor = deckung;
        x.enabled = true;
        return x;
    }
    DecalProjector Neu(Material m)
    {
        var o = new GameObject(name) { layer = Ebene.LOSE };
        o.transform.SetParent(eltern, false);
        o.SetActive(false); // ohne Material meldet der Aufkleber beim Anlegen einen Fehler
        var x = o.AddComponent<DecalProjector>();
        x.material = m;
        x.drawDistance = weite;
        x.fadeScale = .85f;
        x.enabled = false;
        o.SetActive(true);
        return x;
    }

    public void Verblasse(float dt)
    {
        if (gesetzt < d.Length) return;
        for (int i = 1; i <= 3; i++)
        {
            var x = d[(nr + i) % d.Length];
            if (x && x.enabled && x.fadeFactor > 0) x.fadeFactor = Mathf.MoveTowards(x.fadeFactor, 0, dt * .3f);
        }
    }
}
