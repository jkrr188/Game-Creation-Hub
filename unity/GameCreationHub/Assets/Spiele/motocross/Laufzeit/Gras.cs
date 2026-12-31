using System;
using UnityEngine;
using UnityEngine.Rendering;

/// Gras, Kräuter und Farn rund um die Kamera, bis 150 m weit. Der Boden ist in Felder geteilt, je Feld liegt dasselbe fertige Netz voller Büschel da
/// (gebaut von Editor/MotocrossGras.cs). Der Shader „Motocross/Pflanze“ setzt jedes Büschel aufs Gelände, lässt es dort weg, wo keins wächst, und wechselt
/// für jedes Büschel einzelnen die Stufe. Deshalb gibt es kein Objekt je Feld, keine sichtbare Grenze, und die CPU sucht je Bild nur etwa 250 Felder aus.
[DefaultExecutionOrder(900)] // nach der Kamera
public class Gras : MonoBehaviour
{
    /// Ein Netz mit einem Material. von–bis = so weit können Büschel daraus zu sehen sein (Meter, Streuung schon eingerechnet)
    [Serializable] public struct Schicht { public Material stoff; public Mesh netz; public int art; public float kante, von, bis; public bool schatten; }

    // ---------- Stellschrauben ----------
    /// 1 = wie geplant. Weite verkürzt die Sicht (nah bleibt alles, wie es ist), Dichte unter 1 lässt Büschel weg (Laufzeit/Guete.cs darf beides senken). Schatten = Meter, 0 = aus
    public static float Weite = 1, Dichte = 1, Schatten = 1;
    public static bool An = true;
    /// Meter, dahinter ist nur noch Bodenfarbe. Im Park sieht man von den Kuppen weit über die Wiesen, dort stehen weiter draußen wenige große Büschel
    float SICHT => fern.a > .5f ? 215 : 150;
    const float WIND = .55f, WIND_RICHTUNG = 235;  // Stärke 0…1; Grad, woher er weht (wie auf der Wetterkarte)
    const float FAHRTWIND = 2.1f, HOEHE_AB = 1.4f; // Meter neben dem Motorrad; ab so viel Luft unter den Rädern wirkt er nicht mehr

    // ---------- Vom Bau eingetragen ----------
    public Schicht[] schichten;
    public Texture2D hoehe, maskeA, maskeB, maskeC;
    public Vector4 feld;          // xy = Ecke, z = Kantenlänge des Geländes, w = Punkte der Höhenkarte je Kante
    public Vector2 hub;           // tiefster Punkt, Spanne
    public int zahl;              // kleine Felder je Kante
    public byte[] waechst;        // je kleinem Feld ein Bit je Art
    public float[] unten, oben;   // Gelände je kleinem Feld
    public Color staub = new(.24f, .165f, .10f, .7f), fern = new(.18f, .20f, .062f); // mittlere Farbe der losen Erde (a = wie dick sie auf den Halmen liegt) und der gemalten Wiese (a = 1: kurzes Gras nimmt sie auch nah an), linear

    public const float KLEIN = 8; public const int BUENDEL = 4; // große Felder sind 4 × 4 kleine
    /// Folgt der Fahrtwind; trägt Natur ein
    [NonSerialized] public Transform rad;
    [NonSerialized] public Strecke T;

    static readonly int ID_WIND = Shader.PropertyToID("_MxWind"), ID_FELD = Shader.PropertyToID("_MxGrasFeld"), ID_HUB = Shader.PropertyToID("_MxGrasHub"), ID_DRUCK = Shader.PropertyToID("_MxGrasDruck"),
        ID_STAUB = Shader.PropertyToID("_MxGrasStaub"), ID_TON = Shader.PropertyToID("_MxGrasTon"), ID_HOEHE = Shader.PropertyToID("_MxGrasHoehe"), ID_A = Shader.PropertyToID("_MxGrasMaskeA"), ID_B = Shader.PropertyToID("_MxGrasMaskeB"), ID_C = Shader.PropertyToID("_MxGrasMaskeC");
    Matrix4x4[][] lage; int[] menge; byte[] waechstGross; float[] untenGross, obenGross; int gross; float weitKlein, weitGross;
    readonly Plane[] rahmen = new Plane[6]; Camera[] kameras = new Camera[4];
    /// Zuletzt gezeichnet, für Messungen
    public static int Dreiecke, Aufrufe;

    void OnEnable()
    {
        if (schichten == null || schichten.Length == 0 || !hoehe) { enabled = false; return; }
        lage = new Matrix4x4[schichten.Length][]; menge = new int[schichten.Length]; weitKlein = weitGross = 0;
        for (int i = 0; i < schichten.Length; i++)
        {
            ref var s = ref schichten[i]; bool klein = s.kante <= KLEIN; if (klein) weitKlein = Mathf.Max(weitKlein, s.bis); else weitGross = Mathf.Max(weitGross, s.bis);
            int n = 2 * Mathf.CeilToInt(s.bis / s.kante) + 2; lage[i] = new Matrix4x4[Mathf.Min(1023, n * n)];
        }
        gross = (zahl + BUENDEL - 1) / BUENDEL; waechstGross = new byte[gross * gross]; untenGross = new float[gross * gross]; obenGross = new float[gross * gross]; Array.Fill(untenGross, 1e9f); Array.Fill(obenGross, -1e9f);
        for (int j = 0; j < zahl; j++) for (int i = 0; i < zahl; i++)
        {
            int k = j * zahl + i, g = j / BUENDEL * gross + i / BUENDEL; waechstGross[g] |= waechst[k]; untenGross[g] = Mathf.Min(untenGross[g], unten[k]); obenGross[g] = Mathf.Max(obenGross[g], oben[k]);
        }
        Shader.SetGlobalTexture(ID_HOEHE, hoehe); Shader.SetGlobalTexture(ID_A, maskeA); Shader.SetGlobalTexture(ID_B, maskeB); Shader.SetGlobalTexture(ID_C, maskeC ? maskeC : Texture2D.blackTexture); Shader.SetGlobalVector(ID_FELD, new(feld.x, feld.y, 1 / feld.z, feld.w)); Shader.SetGlobalVector(ID_TON, fern);
    }
    /// Ohne Gras und Wind steht alles still, auch die Bäume der nächsten Szene
    void OnDisable() { Shader.SetGlobalVector(ID_WIND, default); Shader.SetGlobalVector(ID_HUB, default); }

    void LateUpdate()
    {
        float w = WIND_RICHTUNG * Mathf.Deg2Rad; Shader.SetGlobalVector(ID_WIND, new(-Mathf.Sin(w), -Mathf.Cos(w), WIND, Time.time)); Shader.SetGlobalVector(ID_HUB, new(hub.x, hub.y, SICHT * Weite, Dichte)); Shader.SetGlobalVector(ID_STAUB, staub);
        if (rad && T != null) { var p = rad.position; float luft = p.y - T.Sicht(p.x, p.z); Shader.SetGlobalVector(ID_DRUCK, new(p.x, p.y, p.z, FAHRTWIND * Mathf.Clamp01(1 - luft / HOEHE_AB))); }
        Dreiecke = Aufrufe = 0; if (!An) return;
        int n = Camera.allCamerasCount; if (n == 0) return; if (kameras.Length < n) kameras = new Camera[n]; n = Camera.GetAllCameras(kameras);
        for (int i = 0; i < n; i++) if (kameras[i].cameraType == CameraType.Game) Zeichne(kameras[i]);
    }

    void Zeichne(Camera k)
    {
        GeometryUtility.CalculateFrustumPlanes(k, rahmen); var auge = k.transform.position; Array.Clear(menge, 0, menge.Length);
        Sammle(auge, KLEIN, zahl, weitKlein, waechst, unten, oben); Sammle(auge, KLEIN * BUENDEL, gross, weitGross, waechstGross, untenGross, obenGross);
        var raum = new Bounds(auge, Vector3.one * (2 * SICHT + 80));
        for (int i = 0; i < schichten.Length; i++)
        {
            if (menge[i] == 0) continue; ref var s = ref schichten[i];
            var p = new RenderParams(s.stoff) { camera = k, worldBounds = s.schatten ? new Bounds(auge, Vector3.one * (2 * (s.bis + s.kante))) : raum, /* enge Hülle: sonst käme der Grasschatten in jede der vier Schattenstufen */ layer = gameObject.layer, receiveShadows = true, shadowCastingMode = s.schatten ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMeshInstanced(p, s.netz, 0, lage[i], menge[i]); Aufrufe++; Dreiecke += menge[i] * (int)(s.netz.GetIndexCount(0) / 3);
        }
    }
    void Sammle(Vector3 auge, float kante, int n, float bis, byte[] da, float[] lo, float[] hi)
    {
        float weit = Mathf.Min(bis, SICHT * Weite), halb = kante / 2; int i0 = Mathf.Max(0, (int)((auge.x - weit - feld.x) / kante)), i1 = Mathf.Min(n - 1, (int)((auge.x + weit - feld.x) / kante)), j0 = Mathf.Max(0, (int)((auge.z - weit - feld.y) / kante)), j1 = Mathf.Min(n - 1, (int)((auge.z + weit - feld.y) / kante));
        for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
        {
            int f = j * n + i, arten = da[f]; if (arten == 0) continue;
            float x = feld.x + (i + .5f) * kante, z = feld.y + (j + .5f) * kante, dx = Mathf.Abs(x - auge.x), dz = Mathf.Abs(z - auge.z), a = Mathf.Max(0, dx - halb), b = Mathf.Max(0, dz - halb), nah = a * a + b * b, fern = (dx + halb) * (dx + halb) + (dz + halb) * (dz + halb);
            if (nah > weit * weit) continue; float y = (lo[f] + hi[f]) / 2; bool sichtbar = Sichtbar(x, y, z, halb + .8f, (hi[f] - lo[f]) / 2 + 1.5f);
            // Vier Drehungen desselben Netzes, je Feld eine: So wiederholt sich das Muster nicht im Raster
            int dreh = ((i * 73856093) ^ (j * 19349663)) >> 3 & 3; Matrix4x4 m = default; bool fertig = false;
            for (int s = 0; s < schichten.Length; s++)
            {
                ref var q = ref schichten[s]; if (q.kante != kante || (arten >> q.art & 1) == 0 || !(sichtbar || q.schatten) || nah > q.bis * q.bis || fern < q.von * q.von) continue;
                if (q.schatten && (Schatten <= 0 || nah > q.bis * q.bis * Schatten * Schatten)) continue; if (menge[s] >= lage[s].Length) continue;
                if (!fertig) { float c = dreh == 0 ? 1 : dreh == 2 ? -1 : 0, e = dreh == 1 ? 1 : dreh == 3 ? -1 : 0; m = Matrix4x4.identity; m.m00 = c; m.m02 = e; m.m20 = -e; m.m22 = c; m.m03 = x; m.m13 = y; m.m23 = z; fertig = true; }
                lage[s][menge[s]++] = m;
            }
        }
    }
    bool Sichtbar(float x, float y, float z, float halb, float hoch)
    {
        for (int i = 0; i < 5; i++) { ref var p = ref rahmen[i]; var v = p.normal; if (v.x * x + v.y * y + v.z * z + p.distance + (Mathf.Abs(v.x) + Mathf.Abs(v.z)) * halb + Mathf.Abs(v.y) * hoch < 0) return false; } return true;
    }
}
