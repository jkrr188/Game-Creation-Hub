using System.Collections;
using Kampf;
using UnityEngine;

/// Das Funkgerät eines Toten: Die Zentrale fragt nach ihm und bekommt keine Antwort
public class MenschFunk : MonoBehaviour
{
    AudioSource quelle;
    AudioClip clip;
    Coroutine lauf;
    string wer, text;
    float da, soll;

    public bool An => lauf != null;
    public static MenschFunk Baue(Transform eltern)
    {
        var o = new GameObject("Funkgerät");
        o.transform.SetParent(eltern, false);
        var f = o.AddComponent<MenschFunk>();
        var q = f.quelle = o.AddComponent<AudioSource>();
        q.playOnAwake = false;
        q.spatialBlend = 1;
        q.minDistance = 1.4f;
        q.maxDistance = 25;
        q.dopplerLevel = 0;
        q.volume = .6f;
        return f;
    }
    void OnDestroy() { if (clip) Destroy(clip); }

    public void Rufe(MenschAkte a, string wer, string[] zeilen)
    {
        this.wer = wer;
        da = soll = 0;
        lauf = StartCoroutine(Frage(a, zeilen));
    }
    public void Aus()
    {
        if (lauf != null) StopCoroutine(lauf);
        lauf = null;
        quelle.Stop();
        da = soll = 0;
    }

    IEnumerator Frage(MenschAkte a, string[] zeilen)
    {
        for (int i = 0; i < zeilen.Length && a.gegner; i++)
        {
            string satz = zeilen[i].Replace("{nr}", a.ruf).Replace("{vor}", a.vorname);
            transform.position = a.Ort;
            if (clip) Destroy(clip);
            quelle.clip = clip = Schrittklang.Clip("Funk am Toten", KlangBau.Funk(Mathf.Clamp(satz.Length / 6, 3, 16), satz.Length * 29 + i, AudioSettings.outputSampleRate), 1);
            quelle.Play();
            text = satz;
            soll = 1;
            yield return new WaitForSeconds(Mathf.Max(3, 1.8f + satz.Length * .05f));
            soll = 0;
            yield return new WaitForSeconds(3.6f); // hier müsste er antworten
        }
        lauf = null;
    }

    /// Leiser, je weiter man weggeht
    public void Schritt(Vector3 ohr, float dt) => da = Mathf.MoveTowards(da, An ? soll * Mathf.Clamp01((14 - Vector3.Distance(ohr, transform.position)) / 5) : 0, dt * 3);
    public void Zeichne() { if (da > 0) Hud.Untertitel(Zeichner.B / 2, Zeichner.H - 178, wer, text, da, Zeichner.Papier.Mit(.6f)); }
}
