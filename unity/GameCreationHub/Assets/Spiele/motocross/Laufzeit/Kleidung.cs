using System;
using System.Collections.Generic;
using Mx;
using UnityEngine;

/// Zieht den Fahrer um. Je Muster gibt es ein Bild mit Anteilen (Rot Hauptfarbe, Grün Akzent, Blau hell, Rest dunkel, Deckkraft unter 0,5 Schatten, darüber Staub).
/// Daraus mischt die Grafikkarte beim Umziehen einmal das fertige Farbbild. So bleibt nur das gewählte Outfit im Speicher, und Netz und Stoffe bleiben dieselben.
/// Gefüllt von Editor/MotocrossFahrer.cs
public class Kleidung : MonoBehaviour
{
    /// Ein Bild am Körper: Körper, Ego-Arme oder Helm. teile sagt je Bildpunkt, welches Kleidungsstück es ist (0 Trikot, 1 Hose, 2 Handschuh, 3 Stiefel, 4 Helm)
    [Serializable]
    public class Bild
    {
        public Renderer[] an;
        public Texture2D[] muster;
        public Texture2D teile;
        public int groesse = 2048;
        [NonSerialized] public RenderTexture fertig;
        [NonSerialized] public Material zuletzt;
    }
    [Serializable] public class Zusatz { public Extra was; public GameObject o; }

    public Bild[] bilder;
    public Zusatz[] zusaetze;
    public Renderer brille;
    bool nurSchatten;
    public Shader mischer;

    static readonly int FARBEN = Shader.PropertyToID("_Farben"), TEILE = Shader.PropertyToID("_Teile"), TON = Shader.PropertyToID("_BaseColor");
    static readonly int[] KARTE = { Shader.PropertyToID("_BaseColorMap0"), Shader.PropertyToID("_BaseColorMap") };
    readonly Vector4[] farben = new Vector4[20];
    /// Im Editor sind die Stoffe Dateien: Was geändert wurde, wird am Ende zurückgestellt
    readonly Dictionary<Material, Texture> vorher = new();
    Material mische;
    MaterialPropertyBlock block;
    Outfit outfit;
    string bike;

    /// Kopien des Spielers (Gegner, Geist) tragen keine Extras
    void Awake() { if (outfit == null && zusaetze != null) foreach (var z in zusaetze) if (z.o) z.o.SetActive(false); }

    /// bikeId entscheidet nur beim Werksoutfit über die Farben
    public void Zeige(Outfit o, string bikeId)
    {
        outfit = o;
        bike = bikeId;
        if (!mischer || bilder == null) return;
        if (!mische) mische = new Material(mischer) { hideFlags = HideFlags.HideAndDontSave };
        var b = Bikes.Finde(bikeId) ?? Bikes.Standard;
        var stuecke = new[] { o.trikot, o.hose, o.handschuh, o.stiefel, o.helm };
        for (int i = 0; i < stuecke.Length; i++)
        {
            farben[i * 4] = Farbe(stuecke[i].haupt ?? b.farbe);
            farben[i * 4 + 1] = Farbe(stuecke[i].akzent ?? b.akzent);
            farben[i * 4 + 2] = Farbe(stuecke[i].hell);
            farben[i * 4 + 3] = Farbe(stuecke[i].dunkel);
        }
        mische.SetVectorArray(FARBEN, farben);
        foreach (var x in bilder) Mische(x, (int)o.schnitt);
        foreach (var z in zusaetze) if (z.o) z.o.SetActive((o.extra & z.was) != 0);
        Brille(o, b);
        Haenge();
    }
    void Mische(Bild x, int schnitt)
    {
        if (x.muster == null || x.muster.Length == 0) return;
        if (!x.fertig)
        {
            x.fertig = new RenderTexture(x.groesse, x.groesse, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = "Outfit", useMipMap = true, autoGenerateMips = false, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            x.fertig.Create();
        }
        mische.SetTexture(TEILE, x.teile);
        var vorher = RenderTexture.active;
        Graphics.Blit(x.muster[Mathf.Min(schnitt, x.muster.Length - 1)], x.fertig, mische);
        x.fertig.GenerateMips();
        RenderTexture.active = vorher; // Blit lässt sonst das Outfit als Ziel stehen
        x.zuletzt = null;
    }
    void Brille(Outfit o, Bike b)
    {
        if (!brille) return;
        block ??= new MaterialPropertyBlock();
        var m = brille.sharedMaterials;
        for (int i = 0; i < m.Length; i++)
        {
            if (!m[i]) continue;
            string name = Stil.Schalter.Original(m[i]).name; // im Stil Retro heißen die Kopien anders
            bool glas = name == "brille";
            if (!glas && !name.EndsWith("ocker")) continue;
            block.SetColor(TON, Hex(glas ? o.glas : o.band ?? b.akzent));
            brille.SetPropertyBlock(block, i);
        }
    }
    /// Aus dem Helm gesehen werfen die Extras nur Schatten, wie der Rumpf
    public void NurSchatten(bool an)
    {
        if (an == nurSchatten || zusaetze == null) return;
        nurSchatten = an;
        foreach (var z in zusaetze)
            if (z.o && z.o.TryGetComponent<Renderer>(out var r)) r.shadowCastingMode = an ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
    }
    /// Der Fuhrpark hängt beim Wechsel des Motorrads andere Stoffe an: Dann kommt das Farbbild auch dorthin
    void LateUpdate() { if (outfit != null) Haenge(); }
    void Haenge()
    {
        foreach (var x in bilder)
        {
            if (!x.fertig || x.an.Length == 0 || !x.an[0]) continue;
            var m = x.an[0].sharedMaterial;
            if (m == x.zuletzt || !m) continue;
            x.zuletzt = m;
            foreach (var k in KARTE)
            {
                if (!m.HasProperty(k)) continue;
                if (!vorher.ContainsKey(m)) vorher[m] = m.GetTexture(k);
                m.SetTexture(k, x.fertig);
                break;
            }
        }
    }
    void OnDestroy()
    {
        foreach (var (m, t) in vorher)
            if (m) foreach (var k in KARTE) if (m.HasProperty(k)) { m.SetTexture(k, t); break; }
        if (bilder != null) foreach (var x in bilder) if (x.fertig) { x.fertig.Release(); Destroy(x.fertig); }
        if (mische) Destroy(mische);
    }
    static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
    static Vector4 Farbe(string s) => Hex(s).linear;
}
