using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Innenspiegel mit echtem Bild nach hinten: kleine zweite Kamera am Heck, jedes zweite Bild und nur, solange die Hauptkamera im Auto sitzt.
/// Das Netz liefert Rueckspiegel.Flaeche, der Stoff ist HDRP/Unlit.
[RequireComponent(typeof(MeshRenderer))]
public class Rueckspiegel : MonoBehaviour
{
    /// Platz der Kamera im Auto (Eltern-Raum), Blick nach hinten und so viel Grad nach unten
    public Vector3 heck = new(0, 1.15f, -2.1f);
    public float neigung = 3, winkel = 17, weite = 140;
    /// So nah muss die Hauptkamera sein
    public float nah = 1.6f;
    /// Gedämpft wie abgedunkeltes Spiegelglas
    public float hell = .72f;
    const int B = 512;
    Camera k; RenderTexture bild; MeshRenderer r; Material stoff; Vector3 mitte;

    void Start()
    {
        r = GetComponent<MeshRenderer>();
        var g = GetComponent<MeshFilter>().sharedMesh.bounds;
        mitte = g.center;
        float breit = Mathf.Max(g.size.x, .01f), hoch = Mathf.Max(g.size.y, .01f);
        bild = new RenderTexture(B, Mathf.Clamp(Mathf.RoundToInt(B * hoch / breit / 16) * 16, 64, B), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Rückspiegel", useMipMap = false };
        stoff = r.material;
        stoff.SetTexture("_UnlitColorMap", bild);
        stoff.SetColor("_UnlitColor", new Color(hell, hell, hell, 1));
        var o = new GameObject("Spiegelkamera");
        o.transform.SetParent(transform.parent, false);
        o.transform.localPosition = heck;
        o.transform.localRotation = Quaternion.Euler(neigung, 180, 0);
        k = o.AddComponent<Camera>();
        k.targetTexture = bild;
        k.fieldOfView = winkel;
        k.nearClipPlane = .2f;
        k.farClipPlane = weite;
        k.depth = -10;
        var h = o.AddComponent<HDAdditionalCameraData>();
        h.antialiasing = HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing;
        h.customRenderingSettings = true;
        foreach (var x in new[] { FrameSettingsField.SSGI, FrameSettingsField.SSR, FrameSettingsField.SSAO, FrameSettingsField.ContactShadows, FrameSettingsField.Volumetrics, FrameSettingsField.ReprojectionForVolumetrics,
            FrameSettingsField.MotionVectors, FrameSettingsField.ObjectMotionVectors, FrameSettingsField.MotionBlur, FrameSettingsField.DepthOfField, FrameSettingsField.Bloom, FrameSettingsField.ChromaticAberration,
            FrameSettingsField.Vignette, FrameSettingsField.FilmGrain, FrameSettingsField.LensDistortion, FrameSettingsField.CustomPass, FrameSettingsField.SubsurfaceScattering, FrameSettingsField.Refraction, FrameSettingsField.Distortion,
            FrameSettingsField.ShadowMaps, FrameSettingsField.Decals, FrameSettingsField.TransparentPrepass, FrameSettingsField.TransparentPostpass, FrameSettingsField.LightLayers })
        {
            h.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)x] = true;
            h.renderingPathCustomFrameSettings.SetEnabled(x, false);
        }
        k.enabled = false;
        r.enabled = false;
    }

    void LateUpdate()
    {
        var c = Camera.main;
        bool drin = c && (c.transform.position - transform.TransformPoint(mitte)).sqrMagnitude < nah * nah && Vector3.Dot(c.transform.forward, transform.parent.forward) > 0;
        if (drin != r.enabled) { r.enabled = drin; versatz = Time.frameCount; }
        k.enabled = drin && ((Time.frameCount - versatz) & 1) == 0;
    }
    int versatz;
    /// Ohne LateUpdate bliebe die Spiegelkamera sonst an und zeichnete jedes Bild
    void OnDisable() { if (k) k.enabled = false; }
    void OnDestroy() { if (bild) { bild.Release(); Destroy(bild); } if (stoff) Destroy(stoff); }

    /// Schneidet die Spiegelfläche aus dem Netz, hebt sie einen Millimeter zum Fahrer hin ab und legt das Bild seitenverkehrt darauf
    public static Mesh Flaeche(Mesh m, int teil, System.Func<Vector3, bool> nimm = null)
    {
        var v = m.vertices; var t = m.GetTriangles(teil); var neu = new Dictionary<int, int>(); var p = new List<Vector3>(); var d = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
            if (n.z > -.7f || nimm != null && !nimm(v[t[i]])) continue;
            for (int q = 0; q < 3; q++) { if (!neu.TryGetValue(t[i + q], out int k)) { neu[t[i + q]] = k = p.Count; p.Add(v[t[i + q]] + n * .001f); } d.Add(k); }
        }
        var e = new Mesh { name = m.name + " Spiegel" };
        if (p.Count == 0) return e;
        float x0 = p.Min(a => a.x), x1 = p.Max(a => a.x), y0 = p.Min(a => a.y), y1 = p.Max(a => a.y);
        e.SetVertices(p); e.SetTriangles(d, 0);
        e.SetUVs(0, p.Select(a => new Vector2((x1 - a.x) / (x1 - x0), (a.y - y0) / (y1 - y0))).ToList());
        e.RecalculateNormals(); e.RecalculateBounds();
        return e;
    }
}
