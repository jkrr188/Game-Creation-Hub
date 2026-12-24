using Kampf;
using UnityEngine;

/// Macht aus dem Auto am Nordrand den Sendewagen: Mast mit Lampe auf dem Dach, brummender Generator. Läuft der Sender hoch,
/// blinkt die Lampe schneller, am Ende leuchtet sie grün. Der Wagen selbst hält jeden Beschuss aus
public class Sendewagen : MonoBehaviour
{
    static readonly Color ROT = new(1, .16f, .1f), GRUEN = new(.2f, 1, .45f);
    static readonly int FARBE = Shader.PropertyToID("_BaseColor"), LICHT = Shader.PropertyToID("_EmissiveColor");
    /// 0…1: Wie weit ist der Sender? Setzt die Mission
    public float laeuft;
    Material dunkel, lampe;
    Light schein;
    AudioSource generator;
    float blinkt;

    /// stoff = leuchtendes HDRP-Material aus der Szene (Einsatz.ringStoff), damit kein Shader im Programm fehlt
    public static Sendewagen Baue(Fahrzeug wagen, Vector3 ort, Material stoff)
    {
        var o = new GameObject("Sendewagen");
        if (wagen)
        {
            wagen.leben = 1e6f;
            var netz = wagen.GetComponent<MeshFilter>().sharedMesh;
            float dach = netz ? netz.bounds.max.y : 1.5f;
            o.transform.SetPositionAndRotation(wagen.transform.position + Vector3.up * dach, wagen.transform.rotation);
        }
        else o.transform.position = ort;
        var s = o.AddComponent<Sendewagen>();
        if (stoff) s.Mast(stoff);
        s.Ton();
        Stil.Schalter.Melde(o);
        return s;
    }

    void Mast(Material stoff)
    {
        dunkel = new Material(stoff);
        dunkel.SetColor(FARBE, new Color(.09f, .1f, .085f));
        dunkel.SetColor(LICHT, Color.black);
        lampe = new Material(stoff);
        lampe.SetColor(FARBE, new Color(.05f, .01f, .01f));
        var kasten = Wuerfel();
        Teil(kasten, dunkel, new(0, .09f, -.35f), new(.9f, .18f, .6f)); // Senderkasten auf dem Dach
        Teil(kasten, dunkel, new(0, 1.7f, -.35f), new(.06f, 3.2f, .06f));
        for (int i = 0; i < 4; i++) Teil(kasten, dunkel, new(0, 1.6f + i * .45f, -.35f), new(1.3f - i * .24f, .03f, .03f)); // Antennenstäbe
        Teil(kasten, lampe, new(0, 3.38f, -.35f), new(.11f, .16f, .11f));
        var l = new GameObject("Schein").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = new Vector3(0, 3.4f, -.35f);
        l.type = LightType.Point;
        l.range = 14;
        l.color = ROT;
        l.shadows = LightShadows.None;
        l.intensity = 0;
        schein = l;
    }
    void Teil(Mesh m, Material stoff, Vector3 ort, Vector3 mass)
    {
        var o = new GameObject("Teil");
        o.transform.SetParent(transform, false);
        o.transform.localPosition = ort;
        o.transform.localScale = mass;
        o.AddComponent<MeshFilter>().sharedMesh = m;
        o.AddComponent<MeshRenderer>().sharedMaterial = stoff;
    }
    /// Würfel mit Kantenlänge 1 und harten Kanten
    static Mesh Wuerfel()
    {
        var v = new Vector3[24];
        var n = new Vector3[24];
        var t = new int[36];
        var seiten = new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        for (int s = 0; s < 6; s++)
        {
            var w = seiten[s];
            var u = new Vector3(w.y, w.z, w.x);
            var q = Vector3.Cross(w, u);
            for (int i = 0; i < 4; i++)
            {
                v[s * 4 + i] = (w + u * (i is 1 or 2 ? 1 : -1) + q * (i >= 2 ? 1 : -1)) * .5f;
                n[s * 4 + i] = w;
            }
            int a = s * 4, k = s * 6;
            (t[k], t[k + 1], t[k + 2], t[k + 3], t[k + 4], t[k + 5]) = (a, a + 1, a + 2, a, a + 2, a + 3);
        }
        var m = new Mesh { name = "Sendewagen Teil", vertices = v, normals = n, triangles = t };
        m.RecalculateBounds();
        return m;
    }

    void Ton()
    {
        generator = gameObject.AddComponent<AudioSource>();
        float rate = AudioSettings.outputSampleRate;
        var d = new float[(int)rate]; // eine Sekunde, ganze Schwingungen: läuft ohne Knacken im Kreis
        var z = new System.Random(9);
        float tief = 0;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / rate * Mathf.PI * 2;
            tief += (((float)z.NextDouble() * 2 - 1) - tief) * .08f;
            float rand = Mathf.Min(1, Mathf.Min(i, d.Length - i) / (rate * .02f));
            d[i] = .3f * Mathf.Sin(t * 50) + .18f * Mathf.Sin(t * 100 + .4f) + .08f * Mathf.Sin(t * 150) + .5f * tief * rand * (.7f + .3f * Mathf.Sin(t * 25));
        }
        generator.clip = Schrittklang.Clip("Generator", d, 1);
        generator.loop = true;
        generator.spatialBlend = 1;
        generator.minDistance = 3;
        generator.maxDistance = 45;
        generator.rolloffMode = AudioRolloffMode.Linear;
        generator.dopplerLevel = 0;
        generator.volume = 0;
    }

    void Update()
    {
        if (laeuft > 0 && generator && !generator.isPlaying) generator.Play();
        if (generator)
        {
            generator.volume = Mathf.MoveTowards(generator.volume, laeuft > 0 ? .5f : 0, Time.deltaTime * .4f);
            generator.pitch = Mathf.Lerp(.7f, 1.05f, Mathf.Clamp01(laeuft * 4));
        }
        if (!lampe) return;
        blinkt += Time.deltaTime * Mathf.Lerp(.8f, 5, laeuft);
        bool fertig = laeuft > .98f; // mit dem Sieg endet der Einsatz, bis dahin zählt die letzte Sekunde
        float hell = fertig ? 1 : blinkt % 1 < .35f ? 1 : .03f;
        var c = fertig ? GRUEN : ROT;
        lampe.SetColor(LICHT, c * (hell * 6000));
        schein.color = c;
        schein.intensity = hell * 700;
    }
    void OnDestroy()
    {
        if (dunkel) Destroy(dunkel);
        if (lampe) Destroy(lampe);
    }
}
