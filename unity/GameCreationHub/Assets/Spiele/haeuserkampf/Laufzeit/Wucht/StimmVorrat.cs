using System.Collections.Concurrent;
using System.Threading;
using Basis.Ton;
using UnityEngine;

/// Alle Stimmen und Körperklänge als fertige Clips. Ein Faden mit niedrigem Vorrang rechnet sie beim ersten Start, jedes Bild werden zwei
/// übernommen. Sie bleiben über Szenenwechsel erhalten (rund 35 MB)
public class StimmVorrat : MonoBehaviour
{
    public static readonly string[] NAMEN = System.Array.ConvertAll(LeidKlang.ARTEN, a => a.art);
    public static int ARTEN => LeidKlang.ARTEN.Length;
    public static int DINGE => LeidKlang.DINGE.Length;
    public static int Personen => LeidKlang.Personen;

    /// clips[art][person × Fassungen + Fassung], dahinter die Körperklänge
    static AudioClip[][] clips;
    static ConcurrentQueue<(int art, int nr, float[] x)> fertig;
    static StimmVorrat eins;
    static volatile int lauf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Neu() { clips = null; fertig = null; eins = null; lauf++; }

    public static void Rechne()
    {
        if (clips == null)
        {
            clips = new AudioClip[ARTEN + DINGE][];
            for (int a = 0; a < ARTEN; a++) clips[a] = new AudioClip[Personen * LeidKlang.ARTEN[a].zahl];
            for (int d = 0; d < DINGE; d++) clips[ARTEN + d] = new AudioClip[LeidKlang.DINGE[d].zahl];
            var ziel = fertig = new();
            int meiner = lauf;
            new Thread(() => Arbeite(ziel, meiner)) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Stimmen" }.Start();
        }
        if (eins) return;
        var o = new GameObject("StimmVorrat");
        DontDestroyOnLoad(o);
        eins = o.AddComponent<StimmVorrat>();
    }
    /// Erst der Körper, dann je Person eine Fassung von allem, dann der Rest
    static void Arbeite(ConcurrentQueue<(int, int, float[])> ziel, int meiner)
    {
        for (int d = 0; d < DINGE; d++) for (int v = 0; v < LeidKlang.DINGE[d].zahl; v++) ziel.Enqueue((ARTEN + d, v, LeidKlang.Koerper(LeidKlang.DINGE[d].art, v)));
        for (int v = 0; v < 8; v++)
            for (int a = 0; a < ARTEN; a++)
                for (int p = 0; p < Personen && v < LeidKlang.ARTEN[a].zahl; p++)
                {
                    if (lauf != meiner) return;
                    ziel.Enqueue((a, p * LeidKlang.ARTEN[a].zahl + v, LeidKlang.Stimme(NAMEN[a], p, v)));
                }
    }
    void Update()
    {
        if (fertig == null) return;
        for (int k = 0; k < 2 && fertig.TryDequeue(out var f); k++)
        {
            var c = AudioClip.Create(f.art < ARTEN ? NAMEN[f.art] : LeidKlang.DINGE[f.art - ARTEN].art, f.x.Length, 1, LeidKlang.RATE, false);
            c.SetData(f.x, 0);
            clips[f.art][f.nr] = c;
        }
    }

    public static int Art(string name) { for (int i = 0; i < NAMEN.Length; i++) if (NAMEN[i] == name) return i; return -1; }
    public static int Ding(string name) { for (int i = 0; i < DINGE; i++) if (LeidKlang.DINGE[i].art == name) return i; return -1; }
    /// Eine andere Fassung als beim letzten Mal; null, solange noch gerechnet wird
    public static AudioClip Hole(int art, int person, ref int letzte) => Waehle(clips[art], person * LeidKlang.ARTEN[art].zahl, LeidKlang.ARTEN[art].zahl, ref letzte);
    public static AudioClip HoleDing(int ding, ref int letzte) => Waehle(clips[ARTEN + ding], 0, LeidKlang.DINGE[ding].zahl, ref letzte);
    static AudioClip Waehle(AudioClip[] l, int ab, int zahl, ref int letzte)
    {
        int v = Random.Range(0, zahl);
        for (int i = 0; i < zahl; i++, v = (v + 1) % zahl)
            if (v != letzte && l[ab + v]) { letzte = v; return l[ab + v]; }
        return letzte >= 0 && letzte < zahl ? l[ab + letzte] : null;
    }
}
