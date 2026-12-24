using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Sicht aus dem Helm. Die Augen sitzen fest über dem Sitz am Motorrad, deshalb sind Lenker, Hände und Kotflügel immer im Bild.
/// Der Kopf gleicht einen Teil von Nicken und Rollen aus. Alles, was wackelt oder verwischt, hängt an „effekte“ (0 = aus … 1).
public class Helmsicht
{
    /// Augen und Schultern bezogen auf das Motorrad in Ruhe (Meter, z nach vorn). Mit dem echten Modell gerechnet: Ebene, Rampe, Flug, Landung, Kurve, Wheelie, Whip
    public static readonly Vector3 AUGE = new(0, 1.62f, -.42f), SCHULTER = new(.21f, 1.36f, -.46f);
    public float effekte = .6f, winkel = 72;
    const float BLICK = 13, NICK = .8f, WHEELIE = .6f, ROLL_BODEN = .55f, ROLL_LUFT = .4f, WHIP = .6f;
    float nick, roll, yaw, weite, tempoAlt, schub; Vector3 kopf, kopfV; readonly Volume linse; readonly MotionBlur wisch; readonly Vignette rand; readonly ChromaticAberration saum;

    public Helmsicht(Transform wurzel)
    {
        var o = new GameObject("Helmsicht"); o.transform.SetParent(wurzel, false); linse = o.AddComponent<Volume>(); linse.isGlobal = true; linse.priority = 10; linse.weight = 0; var p = linse.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        wisch = p.Add<MotionBlur>(); wisch.intensity.Override(0); wisch.maximumVelocity.Override(110); wisch.cameraMotionBlur.Override(true); wisch.specialCameraClampMode.Override(CameraClampMode.Rotation); wisch.cameraRotationVelocityClamp.Override(.03f); // nur wenig Unschärfe beim Drehen, sonst wird einem schlecht
        rand = p.Add<Vignette>(); rand.intensity.Override(.2f); rand.smoothness.Override(.55f); saum = p.Add<ChromaticAberration>(); saum.intensity.Override(.03f);
    }
    /// Harte Landung: Der Kopf sackt kurz nach unten
    public void Stoss(float aufprall) => kopfV.y -= Mathf.Min(aufprall, 14) * .055f * effekte;
    public void Aus() => linse.weight = 0;

    public void Zeige(Transform koerper, Lage l, Camera k, float dt, bool sofort)
    {
        float F(float t) => sofort ? 1 : 1 - Mathf.Exp(-dt * t); float v = Mathf.Abs(l.tempo), schnell = Mathf.Clamp01((v - 12) / 24);
        float zNick = l.neig * Mathf.Rad2Deg * NICK + l.heben * Mathf.Rad2Deg * WHEELIE - BLICK, zRoll = l.kipp * Mathf.Rad2Deg * (l.luft ? ROLL_LUFT : ROLL_BODEN), zYaw = (l.yaw - l.whip * (1 - WHIP)) * Mathf.Rad2Deg + (l.luft ? 0 : l.lenk * 6); // in die Kurve schauen, im Whip bleibt der Blick eher auf der Landung
        nick = Mathf.LerpAngle(nick, zNick, F(16)); roll = Mathf.LerpAngle(roll, zRoll, F(10)); yaw = Mathf.LerpAngle(yaw, zYaw, F(20));

        // Kopf auf einer Feder: Gas drückt ihn zurück, Bremse nach vorn, Landungen nach unten. Dazu das Zittern von Motor und Boden
        if (sofort || dt <= 0) { kopf = kopfV = default; schub = 0; } else { schub += (Mathf.Clamp((l.tempo - tempoAlt) / dt, -20, 20) - schub) * F(8); Vector3 ziel = new(0, -(l.gabel + l.daempfer) * .22f, -schub * .0024f); ziel *= effekte; int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120), 1, 8); float h = dt / n; for (int i = 0; i < n; i++) { kopfV += ((ziel - kopf) * 190 - kopfV * 17) * h; kopf += kopfV * h; } kopf.y = Mathf.Clamp(kopf.y, -.09f, .05f); kopf.z = Mathf.Clamp(kopf.z, -.06f, .06f); }
        tempoAlt = l.tempo; float t = Time.time, z = effekte * (l.luft ? .15f : 1) * (.0010f * l.gas + .0030f * schnell); Vector3 zittern = new((Mathf.PerlinNoise(t * 21, 3) - .5f) * z, (Mathf.PerlinNoise(5, t * 27) - .5f) * z * 1.6f, 0);
        var lage = Quaternion.Euler(-nick, yaw, roll) * Quaternion.Euler((Mathf.PerlinNoise(t * 17, 9) - .5f) * z * 130, (Mathf.PerlinNoise(11, t * 13) - .5f) * z * 90, 0);
        k.transform.SetPositionAndRotation(koerper.TransformPoint(AUGE + kopf + zittern), lage); weite = sofort ? winkel : Mathf.Lerp(weite, winkel + 7 * schnell * effekte, F(3)); k.fieldOfView = weite;
        linse.weight = effekte > 0 ? 1 : 0; wisch.intensity.value = .55f * effekte * schnell; rand.intensity.value = .2f + .14f * effekte * schnell; saum.intensity.value = .03f + .10f * effekte * schnell * schnell;
    }
}
