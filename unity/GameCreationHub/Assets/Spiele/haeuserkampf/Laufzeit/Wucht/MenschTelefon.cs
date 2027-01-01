using System.Collections;
using Kampf;
using UnityEngine;
using static Kampf.Zeichner;

/// Ein Telefon neben einem Toten: leuchtet, brummt auf dem Pflaster, keiner geht ran
public class MenschTelefon : MonoBehaviour
{
    AudioSource quelle;
    Light licht;
    Material stoff;
    Transform blatt;
    AudioClip brumm;
    Texture2D bild;
    Coroutine lauf;
    string von, zeile;
    float hell, soll, candela, lesbar, yaw;
    bool brummt;
    static readonly int HELL = Shader.PropertyToID("_Hell");

    public bool An => lauf != null;
    public static MenschTelefon Baue(Transform eltern)
    {
        var s = Resources.Load<Shader>("Wucht/Telefon");
        if (!s) { Debug.LogError("MENSCHEN Resources/Wucht/Telefon.shader fehlt"); return null; }
        var o = new GameObject("Telefon");
        o.transform.SetParent(eltern, false);
        var t = o.AddComponent<MenschTelefon>();
        t.Richte(s);
        o.SetActive(false);
        return t;
    }
    void Richte(Shader s)
    {
        bild = Schirm();
        stoff = new Material(s);
        stoff.SetTexture("_Bild", bild);
        blatt = new GameObject("Schirm").transform;
        blatt.SetParent(transform, false);
        const float X = .037f, Z = .077f;
        var netz = new Mesh { name = "Telefon", vertices = new Vector3[] { new(-X, 0, -Z), new(-X, 0, Z), new(X, 0, Z), new(X, 0, -Z) }, normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }, uv = new Vector2[] { new(0, 0), new(0, 1), new(1, 1), new(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        blatt.gameObject.AddComponent<MeshFilter>().sharedMesh = netz;
        var r = blatt.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = stoff;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Vorlage mit den HDRP-Werten; ein eigenes Licht, damit das Mündungsfeuer seinen Vorrat behält
        if (Wirkung.Eins.licht)
        {
            licht = Instantiate(Wirkung.Eins.licht, transform);
            licht.name = "Schein";
            licht.transform.localPosition = Vector3.up * .28f; // dicht am Boden brennt sonst ein weißer Fleck ins Pflaster
            licht.color = new Color(.72f, .84f, 1);
            licht.range = 3;
            licht.enabled = false;
            licht.gameObject.SetActive(true);
        }
        quelle = gameObject.AddComponent<AudioSource>();
        quelle.playOnAwake = false;
        quelle.spatialBlend = 1;
        quelle.minDistance = 1.1f;
        quelle.maxDistance = 22;
        quelle.dopplerLevel = 0;
        quelle.volume = .8f;
        quelle.clip = brumm = Schrittklang.Clip("Telefon brummt", Brummen(AudioSettings.outputSampleRate), 1);
    }
    void OnDestroy()
    {
        Destroy(stoff);
        Destroy(bild);
        Destroy(brumm);
        if (blatt) Destroy(blatt.GetComponent<MeshFilter>().sharedMesh);
    }

    /// false = kein Platz am Boden neben ihm
    public bool Klingle(MenschAkte a, Vector3 auge)
    {
        var hin = auge - a.Ort;
        hin.y = 0;
        var ort = a.Ort + Quaternion.Euler(0, 35, 0) * hin.normalized * .48f;
        if (!Physics.Raycast(ort + Vector3.up * .8f, Vector3.down, out var t, 2, Ebene.WELT, QueryTriggerInteraction.Ignore) || t.normal.y < .8f) return false;
        transform.SetPositionAndRotation(t.point + t.normal * .012f, Quaternion.FromToRotation(Vector3.up, t.normal) * Quaternion.Euler(0, a.person.name.Length * 47, 0));
        var e = UnityEngine.Rendering.VolumeManager.instance.stack?.GetComponent<UnityEngine.Rendering.HighDefinition.Exposure>();
        candela = 150 * (e == null ? 1 : Mathf.Clamp(Mathf.Pow(2, e.limitMax.value - 9.7f), .1f, 2)); // nachts reicht weniger
        von = a.person.anruf.von;
        hell = soll = lesbar = yaw = 0;
        if (licht) licht.enabled = false;
        gameObject.SetActive(true);
        lauf = StartCoroutine(Laeute(a.person.anruf.text));
        return true;
    }
    public void Aus()
    {
        if (lauf != null) StopCoroutine(lauf);
        lauf = null;
        brummt = false;
        gameObject.SetActive(false);
    }

    IEnumerator Laeute(string text)
    {
        if (text != null)
        {   // ungelesene Nachricht
            zeile = text;
            for (int i = 0; i < 2; i++) yield return Einmal(.25f);
            soll = .55f;
            yield return new WaitForSeconds(11);
        }
        else for (int runde = 1; runde <= 2; runde++)
        {
            zeile = "ruft an";
            for (int i = 0; i < 5; i++) yield return Einmal(1);
            zeile = runde == 1 ? "1 verpasster Anruf" : "2 verpasste Anrufe";
            soll = .45f;
            yield return new WaitForSeconds(6);
            soll = 0;
            if (runde == 1) yield return new WaitForSeconds(13);
        }
        soll = 0;
        yield return new WaitForSeconds(2);
        lauf = null; // es bleibt dunkel liegen, bis das nächste klingelt
    }
    IEnumerator Einmal(float pause)
    {
        soll = 1;
        brummt = true;
        quelle.Play();
        yield return new WaitForSeconds(.9f);
        brummt = false;
        soll = .7f;
        yield return new WaitForSeconds(pause);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        hell = Mathf.MoveTowards(hell, soll, dt * 4);
        stoff.SetFloat(HELL, hell * 1.25f);
        if (licht) { licht.enabled = hell > .01f; licht.intensity = candela * hell; }
        // es wandert beim Brummen ein wenig über den Boden
        if (brummt) yaw += dt * 5;
        blatt.localRotation = Quaternion.Euler(0, yaw + (brummt ? Mathf.Sin(Time.time * 130) * .5f : 0), 0);
    }

    /// Lesbar nur aus der Nähe und wenn man hinsieht
    public void Lies(Camera k, float dt)
    {
        var v = transform.position - k.transform.position;
        bool gut = An && hell > .05f && v.sqrMagnitude < 3.4f * 3.4f && Vector3.Angle(k.transform.forward, v) < 38;
        lesbar = Mathf.MoveTowards(lesbar, gut ? 1 : 0, dt * 3);
    }
    /// y = Oberkante in der Spalte des Ausweises
    public void Zeichne(float y)
    {
        if (!An || lesbar <= 0) return;
        var s = MenschAusweis.Spalte;
        float a = lesbar, b = Mathf.Min(s.width, Mathf.Max(260, Mathf.Max(Breite(von, 24, Schnitt.Halbfett), Breite(zeile, 20)) + 48));
        float h = Absatz(s.x + 26, y, b - 42, zeile, 20, Color.clear);
        Flaeche(new Rect(s.x, y, b, h + 56), Color.black.Mit(.74f * a));
        Flaeche(new Rect(s.x, y, 4, h + 56), new Color(.45f, .62f, .78f).Mit(a * (brummt ? .9f : .4f)), false);
        Text(s.x + 24, y + 24, von, 24, Papier.Mit(a), Schnitt.Halbfett, Rand.Links, false, b - 40);
        Absatz(s.x + 24, y + 42, b - 40, zeile, 20, Papier.Mit(.8f * a));
    }

    // ---------- Aus Zahlen ----------
    /// Anruf auf dem Sperrbild: Kreis mit Kopf, darunter Rot und Grün. Rand bleibt schwarz (Gehäuse)
    static Texture2D Schirm()
    {
        const int W = 64, HO = 132;
        var t = new Texture2D(W, HO, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var p = new Color32[W * HO];
        static float Kreis(float x, float y, float mx, float my, float r) => Mathf.Clamp01(r - Mathf.Sqrt((x - mx) * (x - mx) + (y - my) * (y - my)) + .5f);
        for (int j = 0; j < HO; j++) for (int i = 0; i < W; i++)
        {
            float x = i + .5f, y = j + .5f, v = y / HO;
            var c = Color.Lerp(new Color(.20f, .27f, .36f), new Color(.46f, .57f, .68f), v);
            float kreis = Kreis(x, y, 32, 88, 15);
            c = Color.Lerp(c, new Color(.86f, .90f, .94f), kreis);
            c = Color.Lerp(c, new Color(.40f, .47f, .55f), kreis * Mathf.Max(Kreis(x, y, 32, 92, 5), Kreis(x, y, 32, 77, 9)));
            if (Mathf.Abs(y - 64) < 1.6f && Mathf.Abs(x - 32) < 13) c = new Color(.93f, .95f, .97f); // Name, unleserlich klein
            c = Color.Lerp(c, new Color(.82f, .22f, .18f), Kreis(x, y, 17, 25, 7));
            c = Color.Lerp(c, new Color(.24f, .72f, .34f), Kreis(x, y, 47, 25, 7));
            if (x < 3 || y < 4 || x > W - 3 || y > HO - 4) c = Color.black;
            p[j * W + i] = c;
        }
        t.SetPixels32(p);
        t.Apply(true, true);
        return t;
    }
    /// Kleiner Motor mit Unwucht, das Gehäuse klappert auf Stein
    static float[] Brummen(float rate)
    {
        var d = new float[(int)(.95f * rate)];
        var z = new System.Random(5);
        float ph = 0, tief = 0, spitze = .001f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / rate, huelle = Mathf.Clamp01(t / .05f) * Mathf.Clamp01((.9f - t) / .07f);
            ph += Mathf.Lerp(120, 162, Mathf.Clamp01(t / .08f)) / rate;
            float w = ph * Mathf.PI * 2, s = Mathf.Sin(w);
            float r = (float)z.NextDouble() * 2 - 1;
            tief += (r - tief) * .35f;
            float klappern = tief * Mathf.Pow(Mathf.Max(0, Mathf.Sin(w + .6f)), 6) * .9f;
            d[i] = (s * .45f + Mathf.Sin(w * 2 + .4f) * .32f + Mathf.Sin(w * 3 + 1.1f) * .22f + Mathf.Sin(w * 5) * .08f + klappern) * huelle;
            spitze = Mathf.Max(spitze, Mathf.Abs(d[i]));
        }
        for (int i = 0; i < d.Length; i++) d[i] *= .7f / spitze;
        return d;
    }
}
