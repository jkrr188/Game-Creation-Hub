using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using UnityEngine;
#if UNITY_5_3_OR_NEWER
using UnityEngine.Rendering;
#endif

/// Zeichnet die Fahrbahn rund um die Kamera als echtes Netz aus Relief.cs: Rillen und Klumpen haben Kanten und werfen Schatten.
/// Gebaut von Editor/MotocrossBoden.cs: Das ferne Netz der ganzen Strecke liegt fertig in der Szene (Stücke von 32 m). Wo die Kamera nah ist,
/// werden sie durch immer kleinere Stücke ersetzt (16, 8, 4 m, alle mit 64 × 64 Zellen). Gerechnet wird in eigenen Threads (Bodenkachel.cs),
/// das Hauptprogramm lädt nur Fertiges hoch. Motocross.cs ruft jedes Bild Zeige auf
public class BodenNetz : MonoBehaviour
{
#if !UNITY_5_3_OR_NEWER // mxtest: rechnet ohne Bild
    public void Zeige(Relief r, Vector3 kamera, float dt) { }
#else
    // ---- Zum Nachstellen: Ab welcher Entfernung (Meter) wird ein Stück in vier kleinere geteilt? ----
    /// 32 m → 16 m (25-cm-Raster) · 16 → 8 (12,5 cm, große Klumpen) · 8 → 4 (6,25 cm, alle Klumpen). Kleinere Werte sind billiger
    public Vector3 teilen = new(80, 34, 10);
    /// Zeit je Bild zum Hochladen (Millisekunden). Ein Stück braucht rund 0,05
    public float budget = .35f;
    /// Bis zu dieser Stufe wirft die feine Fahrbahn Schatten: 1 = alle Stücke der Nähe (80 m), 2 = nur bis 34 m, 3 = nur bis 10 m, 4 = gar nicht. Dahinter wirft das Gelände
    public int schattenAb = 1;
    /// true = Netze liegen im Speicher des Prozessors und die Grafikkarte holt sie in jedem Durchgang neu über den Bus (MarkDynamic). Hochgeladen werden nur
    /// ein bis zwei Stücke je Bild, gelesen alle in jeder Schattenstufe: deshalb false. Zum Gegenmessen
    public bool dynamisch;
    /// Vorrat an Netzen, vom Bau angelegt. Jedes hat ein Kind, das nur Schatten wirft (Bodenkachel.Wirf). An und aus schaltet hier forceRenderingOff, enabled gehört dem Messwerkzeug. Bei voller Ausnutzung bleibt das gröbere Stück stehen
    public MeshRenderer[] vorrat;
    /// Ferne Stücke und ihre Ecke in 32-m-Schritten
    public MeshRenderer[] fern;
    public Vector2Int[] fernOrt;
    /// Material der Fahrbahn und das der Waldfelder im Park (Rillenplan.Waldfeld), dort liegen Nadeln statt Schutt. null = überall dasselbe
    public Material stoff, waldstoff;
    /// Bilder des Bodenmaterials: Die nahen Netze entstehen im Lauf, Unity kennt ihren Bildbedarf nicht und lüde sie sonst unscharf
    public Texture2D[] scharf;

    public const int FERN = 32, STUFEN = 3;
    public static readonly VertexAttributeDescriptor[] FORMAT =
    {
        new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4), new(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
        new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm16, 2),
    };
    public static readonly VertexAttributeDescriptor[] FORMAT_WURF = { new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3) };
    public const MeshUpdateFlags STILL = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontRecalculateBounds;

    /// Ein Knoten im Baum. stufe 0 = 32 m (fertig in der Szene), 1 = 16 m, 2 = 8 m, 3 = 4 m
    sealed class Stueck
    {
        public int stufe, x, z;
        public Stueck[] kinder; public Stueck eltern;
        public MeshRenderer bild, wirft; public MeshFilter netz; public Mesh schatten;
        /// da = Netz ist hochgeladen, leer = hier liegt keine Fahrbahn, wartet = ein Thread rechnet daran
        public bool da, leer, wartet, sichtbar, geteilt, lebt;
        /// zuletzt gefragt und zuletzt gewollt, als Bildnummer
        public int stand = -1, zuletzt, gewollt; public float zeit, weit;
        public Relief.Feld feld;
    }
    sealed class Auftrag { public Stueck s; public Relief r; public int stand, lauf; public Bodenkachel k; }

    readonly Dictionary<long, Stueck> wurzeln = new();
    readonly List<Stueck> lebend = new(), offen = new(), verdeckt = new();
    List<Stueck> gezeigt = new(), neuGezeigt = new();
    readonly Stack<MeshRenderer> frei = new();
    readonly Stack<Bodenkachel> puffer = new();
    readonly Stack<Auftrag> zettel = new();
    readonly ConcurrentQueue<Auftrag> los = new(), fertig = new();
    readonly SemaphoreSlim glocke = new(0);
    readonly System.Diagnostics.Stopwatch uhr = new();
    volatile bool ende;
    Relief relief; int bildNr, lauf, unterwegs; Vector3 alt = new(1e9f, 0, 0); bool neuBauen; Vector3 kamera; float hoeheUeber;
    Transform foto;
    const int THREADS = 2, PUFFER = 8;
    /// So oft wird ein befahrenes Stück höchstens neu gerechnet (Sekunden, je Stufe)
    static readonly float[] TAKT = { 0, .5f, .12f, .03f };

    void Awake()
    {
        if (scharf != null) foreach (var t in scharf) if (t && t.streamingMipmaps) t.requestedMipmapLevel = 0;
        if (vorrat != null) foreach (var v in vorrat) if (v) { v.enabled = false; if (Kind(v) is { } w) w.forceRenderingOff = true; frei.Push(v); }
        for (int i = 0; fern != null && i < fern.Length; i++) if (fern[i]) wurzeln[Schluessel(fernOrt[i].x, fernOrt[i].y)] = new Stueck { x = fernOrt[i].x, z = fernOrt[i].y, bild = fern[i], da = true, sichtbar = true };
        for (int i = 0; i < PUFFER; i++) { puffer.Push(new Bodenkachel()); zettel.Push(new Auftrag()); }
        for (int i = 0; i < THREADS; i++) new Thread(Rechner) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Bodennetz " + i }.Start();
    }
    void OnDestroy()
    {
        ende = true; glocke.Release(THREADS);
        if (vorrat != null) foreach (var v in vorrat) if (v) foreach (var f in v.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh) Destroy(f.sharedMesh);
    }
    static long Schluessel(int x, int z) => ((long)x << 32) ^ (uint)z;
    static float Kante(int stufe) => FERN >> stufe;

    // ---------- Threads ----------
    void Rechner()
    {
        while (true)
        {
            glocke.Wait(); if (ende) return; if (!los.TryDequeue(out var a)) continue;
            try { float k = Kante(a.s.stufe); a.k.Rechne(a.r, a.s.x * k, a.s.z * k, k, a.s.stufe - 1); }
            catch (Exception e) { a.k.zahlI = 0; Debug.LogException(e); }
            fertig.Enqueue(a);
        }
    }
    static int Stand(Stueck s)
    {
        var f = s.feld; if (f == null) return 0; if (s.stufe == 1) return f.stand; int a = (s.x * (int)Kante(s.stufe) & 15) >> 2, b = (s.z * (int)Kante(s.stufe) & 15) >> 2;
        return s.stufe == 3 ? f.teil[b * 4 + a] : f.teil[b * 4 + a] + f.teil[b * 4 + a + 1] + f.teil[b * 4 + a + 4] + f.teil[b * 4 + a + 5];
    }
    /// Beauftragt ein Stück. false = hier rechnet das Relief noch nebenher, gleich noch einmal
    bool Beauftrage(Stueck s)
    {
        int k = Mathf.FloorToInt(s.x * Kante(s.stufe) / Relief.KACHEL), m = Mathf.FloorToInt(s.z * Kante(s.stufe) / Relief.KACHEL);
        if (!relief.Fertig(k, m)) return false;
        s.feld = relief.Hole(k, m); s.stand = Stand(s);
        var a = zettel.Pop(); a.s = s; a.r = relief; a.lauf = lauf; a.k = puffer.Pop(); s.wartet = true; s.zeit = Time.unscaledTime;
        if (!s.bild) unterwegs++;
        los.Enqueue(a); glocke.Release(); return true;
    }

    // ---------- Jedes Bild ----------
    /// Alles neu zeichnen, was sich seit dem letzten Bild verändert hat, und Kacheln nachladen, denen die Kamera näher kommt
    public void Zeige(Relief r, Vector3 ort, float dt)
    {
        if (r == null || wurzeln.Count == 0) return;
        if (relief != r) { relief = r; lauf++; neuBauen = true; }
        bildNr++;
        if (Basis.Hub.HubPruefung.Aktiv && bildNr % 8 == 0) foto = GameObject.Find("Hub Foto") is { } g ? g.transform : null; // Prüfbilder kommen aus einer zweiten Kamera
        if (foto) ort = foto.position;
        if (bildNr % 16 == 1) r.Vorrechnen(ort.x, ort.z, r.T.frei ? 110 : 600);
        kamera = ort; hoeheUeber = Mathf.Max(0, ort.y - r.T.Sicht(ort.x, ort.z) - 2);
        uhr.Restart(); Lade();
        if (neuBauen || (ort - alt).sqrMagnitude > .16f) { alt = ort; neuBauen = false; Baue(); }
        Nachziehen();
    }
    void Lade()
    {
        while (fertig.TryDequeue(out var a))
        {
            var s = a.s; s.wartet = false; if (!s.bild) unterwegs--; bool gilt = a.r == relief && a.lauf == lauf;
            if (gilt && a.k.zahlI == 0) { s.leer = s.da = true; }
            else if (gilt && (s.bild || Nimm(s)))
            {
                var m = s.netz.sharedMesh; var k = a.k; float kante = Kante(s.stufe);
                m.SetVertexBufferData(k.ecken, 0, 0, k.zahlE, 0, STILL); m.SetIndexBufferData(k.index, 0, 0, k.zahlI, STILL);
                m.SetSubMesh(0, new SubMeshDescriptor(0, k.zahlI) { vertexCount = k.zahlE, bounds = Huelle(k, kante) }, STILL);
                m.bounds = Huelle(k, kante); s.da = true;
                if (s.schatten)
                {
                    // Das Raster der Dreiecke liegt schon im Netz, es ändern sich nur die Orte und die Klumpen
                    bool fein = s.stufe > 1; int ab = fein ? Bodenkachel.FEIN_AB : 0, bis = fein ? Bodenkachel.RASTER.Length : Bodenkachel.FEIN_AB;
                    s.schatten.SetVertexBufferData(k.wurf, 0, 0, k.zahlW, 0, STILL); if (k.zahlWI > 0) s.schatten.SetIndexBufferData(k.wurfIndex, 0, bis, k.zahlWI, STILL);
                    s.schatten.SetSubMesh(0, new SubMeshDescriptor(ab, bis - ab + (fein ? k.zahlWI : 0)) { vertexCount = k.zahlW, bounds = m.bounds }, STILL); s.schatten.bounds = m.bounds;
                }
            }
            a.s = null; a.r = null; puffer.Push(a.k); a.k = null; zettel.Push(a); neuBauen = true;
            if (uhr.Elapsed.TotalMilliseconds > budget) break;
        }
    }
    static Bounds Huelle(Bodenkachel k, float kante) => new(new(kante / 2, (k.unten + k.oben) / 2, kante / 2), new(kante + .3f, k.oben - k.unten + .1f, kante + .3f));
    bool Nimm(Stueck s)
    {
        if (frei.Count == 0) return false; s.bild = frei.Pop(); s.netz = s.bild.GetComponent<MeshFilter>(); var m = s.netz.sharedMesh;
        if (!m)
        {
            m = new Mesh { name = "Fahrbahn nah" }; if (dynamisch) m.MarkDynamic(); m.SetVertexBufferParams(Bodenkachel.MAX_ECKEN, FORMAT); m.SetIndexBufferParams(Bodenkachel.MAX_INDEX, IndexFormat.UInt16); m.subMeshCount = 1; s.netz.sharedMesh = m;
        }
        s.wirft = Kind(s.bild);
        if (s.wirft)
        {
            var f = s.wirft.GetComponent<MeshFilter>(); s.schatten = f.sharedMesh;
            if (!s.schatten)
            {
                var w = s.schatten = f.sharedMesh = new Mesh { name = "Fahrbahn Schatten" }; if (dynamisch) w.MarkDynamic(); w.SetVertexBufferParams(Bodenkachel.WURF_ECKEN, FORMAT_WURF);
                w.SetIndexBufferParams(Bodenkachel.RASTER.Length + Bodenkachel.WURF_INDEX, IndexFormat.UInt16); w.SetIndexBufferData(Bodenkachel.RASTER, 0, 0, Bodenkachel.RASTER.Length, STILL); w.subMeshCount = 1;
            }
        }
        float k = Kante(s.stufe); s.bild.transform.position = new(s.x * k, 0, s.z * k); Kleide(s); return true;
    }
    /// Ein Netz aus dem Vorrat kommt mal in den Wald und mal auf die Wiese
    void Kleide(Stueck s)
    {
        if (!waldstoff || !stoff) return;
        var will = relief.plan.Waldfeld(s.x >> s.stufe, s.z >> s.stufe) ? waldstoff : stoff;
        if (Stil.Schalter.Original(s.bild.sharedMaterial) != will) s.bild.sharedMaterial = Stil.Schalter.Stoff(will);
    }
    static MeshRenderer Kind(MeshRenderer v) => v.transform.childCount > 0 ? v.transform.GetChild(0).GetComponent<MeshRenderer>() : null;

    // ---------- Der Baum ----------
    float Abstand(Stueck s)
    {
        float k = Kante(s.stufe), x = s.x * k, z = s.z * k, dx = Mathf.Max(0, Mathf.Max(x - kamera.x, kamera.x - x - k)), dz = Mathf.Max(0, Mathf.Max(z - kamera.z, kamera.z - z - k));
        return Mathf.Sqrt(dx * dx + dz * dz + hoeheUeber * hoeheUeber);
    }
    static bool KinderDa(Stueck s) { if (s.kinder == null) return false; foreach (var k in s.kinder) if (!k.da && !KinderDa(k)) return false; return true; }
    /// Was fehlt an dieser Stelle? Trägt es in offen ein
    void Frage(Stueck s)
    {
        s.zuletzt = bildNr; s.weit = Abstand(s);
        s.geteilt = s.stufe < STUFEN && !s.leer && s.weit < teilen[s.stufe] * (s.geteilt ? 1.12f : 1);
        if (!s.geteilt) { if (!s.da && !s.wartet) offen.Add(s); return; }
        if (s.kinder == null) { s.kinder = new Stueck[4]; for (int i = 0; i < 4; i++) s.kinder[i] = new Stueck { eltern = s, stufe = s.stufe + 1, x = s.x * 2 + (i & 1), z = s.z * 2 + (i >> 1) }; }
        foreach (var k in s.kinder) Frage(k);
    }
    /// Das Beste, was da ist: Ein Stück weicht erst, wenn alle kleineren an seiner Stelle fertig sind, und umgekehrt
    void Waehle(Stueck s)
    {
        if (s.da && !(s.geteilt && KinderDa(s)) || !KinderDa(s)) { if (s.da) { s.gewollt = bildNr; neuGezeigt.Add(s); } return; }
        foreach (var k in s.kinder) Waehle(k);
    }
    void Baue()
    {
        neuGezeigt.Clear(); offen.Clear();
        int r = Mathf.CeilToInt(teilen.x * 1.12f / FERN) + 1, kx = Mathf.FloorToInt(kamera.x / FERN), kz = Mathf.FloorToInt(kamera.z / FERN);
        for (int j = kz - r; j <= kz + r; j++) for (int i = kx - r; i <= kx + r; i++) if (wurzeln.TryGetValue(Schluessel(i, j), out var w)) { Frage(w); Waehle(w); }
        foreach (var s in neuGezeigt) Schalte(s, true);
        foreach (var s in gezeigt) if (s.gewollt != bildNr) Schalte(s, s.stufe == 0 && s.zuletzt != bildNr); // eine Wurzel außer Reichweite bleibt stehen
        // Nach einem Sprung der Kamera (Neustart, Prüfbild) liegen verdeckte Wurzeln plötzlich außer Reichweite
        for (int i = verdeckt.Count - 1; i >= 0; i--) { var w = verdeckt[i]; if (w.zuletzt != bildNr) Schalte(w, true); if (w.sichtbar) verdeckt.RemoveAt(i); }
        foreach (var s in neuGezeigt) for (var w = s; w != null; w = w.eltern) if (w.eltern == null && w != s) { Schalte(w, false); if (!verdeckt.Contains(w)) verdeckt.Add(w); }
        (gezeigt, neuGezeigt) = (neuGezeigt, gezeigt);
        // Das Nächste zuerst rechnen, so viel wie Puffer da sind
        while (puffer.Count > 1 && offen.Count > 0)
        {
            int best = 0; for (int i = 1; i < offen.Count; i++) if (offen[i].weit * offen[i].stufe < offen[best].weit * offen[best].stufe) best = i;
            var s = offen[best]; offen[best] = offen[offen.Count - 1]; offen.RemoveAt(offen.Count - 1);
            if (frei.Count <= unterwegs) break;
            if (!Beauftrage(s)) { neuBauen = true; continue; }
            if (!s.lebt) { s.lebt = true; lebend.Add(s); }
        }
        // Was lange nicht gebraucht wurde, gibt sein Netz zurück
        for (int i = lebend.Count - 1; i >= 0; i--)
        {
            var s = lebend[i]; if (s.wartet || s.sichtbar || bildNr - s.zuletzt < (frei.Count < 24 ? 3 : 60)) continue;
            Gib(s); s.lebt = false; lebend[i] = lebend[lebend.Count - 1]; lebend.RemoveAt(lebend.Count - 1);
        }
    }
    void Schalte(Stueck s, bool an) { if (s.sichtbar == an) return; s.sichtbar = an; if (s.bild) s.bild.enabled = an; if (s.wirft) s.wirft.forceRenderingOff = !an || s.stufe < schattenAb; }
    void Gib(Stueck s) { if (s.bild) { s.bild.enabled = false; if (s.wirft) s.wirft.forceRenderingOff = true; frei.Push(s.bild); s.bild = s.wirft = null; s.netz = null; s.schatten = null; } s.da = s.sichtbar = false; }

    /// Stücke, über die ein Rad gerollt ist oder deren Bahn neu gerichtet wurde, neu rechnen: nahe sofort, ferne seltener
    void Nachziehen()
    {
        float jetzt = Time.unscaledTime;
        foreach (var s in gezeigt)
        {
            if (s.stufe == 0 || s.wartet || s.leer || jetzt - s.zeit < TAKT[s.stufe]) continue;
            float k = Kante(s.stufe); var f = relief.Vorhanden(Mathf.FloorToInt(s.x * k / Relief.KACHEL), Mathf.FloorToInt(s.z * k / Relief.KACHEL));
            if (f == null || ReferenceEquals(f, s.feld) && Stand(s) == s.stand) continue;
            if (puffer.Count == 0) return;
            Beauftrage(s);
        }
    }
#endif
}
