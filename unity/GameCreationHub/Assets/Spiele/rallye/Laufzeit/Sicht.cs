using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Rallye
{
    public enum Blick { Cockpit, Verfolger, Haube, Weit }

    /// Kamera der Rallye. Im Cockpit sitzt der Kopf im Auto und bewegt sich mit: Fliehkraft und Bremsen schieben ihn ein paar Zentimeter,
    /// der Blick geht in die Kurve, Nicken und Wanken werden zum Teil ausgeglichen. kopf (Regler) 0 = ruhig … 1,5 = kräftig
    public class Sicht
    {
        public static readonly string[] NAMEN = { "Cockpit", "Verfolger", "Haube", "Weit" };
        public Blick blick = Blick.Cockpit; public float kopf = 1, winkel = 62;
        readonly Strecke T; readonly Transform wagen, auge, haube; readonly Volume linse; readonly MotionBlur wisch; readonly Vignette rand; readonly ChromaticAberration saum;
        Vector3 k, kv, vAlt, fahrt; float gier, hoehe, schau, nick, roll, weite = 62; Quaternion ruhig = Quaternion.identity;

        public Sicht(Transform wurzel, Strecke t, Transform wagen)
        {
            T = t; this.wagen = wagen; auge = Finde(wagen, "Auge"); haube = Finde(wagen, "Haube"); var o = new GameObject("Kameraeffekte"); o.transform.SetParent(wurzel, false);
            linse = o.AddComponent<Volume>(); linse.isGlobal = true; linse.priority = 10; linse.weight = 1; var p = linse.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            wisch = p.Add<MotionBlur>(); wisch.intensity.Override(0); wisch.maximumVelocity.Override(110); wisch.cameraMotionBlur.Override(true); wisch.specialCameraClampMode.Override(CameraClampMode.Rotation); wisch.cameraRotationVelocityClamp.Override(.03f); // wenig Unschärfe beim Drehen, sonst wird einem schlecht
            rand = p.Add<Vignette>(); rand.intensity.Override(.2f); rand.smoothness.Override(.55f); saum = p.Add<ChromaticAberration>(); saum.intensity.Override(.03f);
        }
        static Transform Finde(Transform w, string name) { if (!w) return null; foreach (var t in w.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }

        public bool Innen => blick == Blick.Cockpit;
        public void Stoss(float staerke) => kv.y -= Mathf.Min(staerke, 9) * .05f * kopf;

        public void Zeige(in Stand s, Vector3 v, float gierrate, Camera c, float dt, bool sofort)
        {
            float F(float t) => sofort ? 1 : 1 - Mathf.Exp(-dt * t); float tempo = Mathf.Abs(s.tempo), schnell = Mathf.Clamp01((tempo - 12) / 28); bool drin = blick == Blick.Cockpit || blick == Blick.Haube;
            // Kopf auf einer Feder
            if (sofort || dt <= 0) { k = kv = default; vAlt = v; fahrt = v; }
            else
            {
                var a = Quaternion.Inverse(s.haltung) * ((v - vAlt) / dt); vAlt = v; a.x = Mathf.Clamp(a.x, -14, 14); a.y = Mathf.Clamp(a.y, -25, 25); a.z = Mathf.Clamp(a.z, -14, 14); var ziel = new Vector3(-a.x * .0042f, -a.y * .0014f, -a.z * .0038f) * kopf;
                int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120), 1, 8); float h = dt / n; for (int i = 0; i < n; i++) { kv += ((ziel - k) * 150 - kv * 19) * h; k += kv * h; } k.x = Mathf.Clamp(k.x, -.06f, .06f); k.y = Mathf.Clamp(k.y, -.06f, .04f); k.z = Mathf.Clamp(k.z, -.06f, .06f);
            }
            if (drin)
            {
                bool cockpit = blick == Blick.Cockpit; var e = s.haltung.eulerAngles; float n = Mathf.DeltaAngle(0, e.x), r = Mathf.DeltaAngle(0, e.z); nick = Mathf.Lerp(nick, n, F(14)); roll = Mathf.Lerp(roll, r, F(9));
                schau = Mathf.Lerp(schau, Mathf.Clamp(gierrate * 7 + s.lenk * .28f, -13, 13) * Mathf.Min(1, kopf), F(3.2f)); float z = kopf * (s.luft ? .1f : 1) * (.0008f * s.gas + .0026f * schnell), t = Time.time; // feines Zittern von Motor und Straße
                var zittern = new Vector3((Mathf.PerlinNoise(t * 19, 3) - .5f) * z, (Mathf.PerlinNoise(5, t * 25) - .5f) * z * 1.6f, 0); var platz = cockpit ? auge : haube; var fest = cockpit ? Masse.AUGE : Masse.HAUBE; float mit = cockpit ? 1 : .35f;
                var ort = platz ? platz.position : wagen ? wagen.TransformPoint(fest) : s.ort + s.haltung * fest; ort += s.haltung * ((k + zittern) * mit);
                // Der Blick gleicht Nicken und Wanken zur Hälfte aus, damit der Horizont ruhig bleibt. Kopfüber (Überschlag) dreht alles mit
                bool stabil = (s.haltung * Vector3.up).y > .4f; var lage = stabil ? Quaternion.Euler(Mathf.Lerp(n, nick, .5f) * .85f + (cockpit ? 3.2f : 4), e.y + schau, roll * .5f) : s.haltung; ruhig = sofort ? lage : Quaternion.Slerp(ruhig, lage, F(28));
                c.transform.SetPositionAndRotation(ort, ruhig); c.nearClipPlane = cockpit ? .05f : .1f;
            }
            else
            {
                // Verfolger schaut dorthin, wohin der Wagen fährt, nicht wohin er zeigt: So sieht man den Drift und trotzdem die Straße
                float ab = blick == Blick.Weit ? 10.5f : 6.3f, rauf = blick == Blick.Weit ? 4.4f : 2.15f; fahrt = Vector3.Lerp(fahrt, v, F(8)); var vorn = s.haltung * Vector3.forward; float nase = Mathf.Atan2(vorn.x, vorn.z) * Mathf.Rad2Deg, bahn = fahrt.x * fahrt.x + fahrt.z * fahrt.z > 16 && s.tempo > 0 ? Mathf.Atan2(fahrt.x, fahrt.z) * Mathf.Rad2Deg : nase;
                gier = Mathf.LerpAngle(gier, Mathf.LerpAngle(nase, bahn, .62f), F(6.5f)); hoehe = sofort ? s.ort.y : Mathf.Lerp(hoehe, s.ort.y, F(s.luft ? 6 : 11)); var d = Quaternion.Euler(0, gier, 0) * Vector3.forward; float steil = Mathf.Clamp((T.Hoch(s.ort.x + d.x * 7, s.ort.z + d.z * 7) - s.ort.y) / 7, -.25f, .25f);
                var fuss = new Vector3(s.ort.x, hoehe, s.ort.z); var ort = fuss - d * (ab + tempo * .022f) + Vector3.up * (rauf - steil * ab * .75f); float boden = T.Hoch(ort.x, ort.z) + .6f; if (ort.y < boden) ort.y = boden;
                float w = kopf * schnell * .012f; ort += new Vector3((Mathf.PerlinNoise(Time.time * 13, 1) - .5f) * w, (Mathf.PerlinNoise(2, Time.time * 15) - .5f) * w, 0); var blickAuf = fuss + d * (4 + tempo * .12f) + Vector3.up * (.85f + steil * 4);
                c.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(blickAuf - ort)); c.nearClipPlane = .15f;
            }
            float grund = drin ? winkel - (blick == Blick.Haube ? 4 : 0) : blick == Blick.Weit ? 50 : 54, zu = Mathf.Min(1.5f, kopf) * schnell; weite = sofort ? grund : Mathf.Lerp(weite, grund + 7 * zu, F(3)); c.fieldOfView = weite;
            wisch.intensity.value = .40f * zu; rand.intensity.value = .2f + .10f * zu; saum.intensity.value = .03f + .05f * zu * schnell;
        }
    }
}
