using UnityEngine;

namespace Kampf
{
    /// Was der Spieler im Menü einstellt. Gilt für alle Ego-Shooter, liegt in den PlayerPrefs
    public static class Einstellungen
    {
        public static float maus, zielmaus, sichtfeld, laut, kopfbewegung;
        public static bool umgekehrt;
        /// 0 niedrig · 1 mittel · 2 hoch
        public static int grafik;
        /// false in Prüfungen: Dort gelten die Standardwerte und nichts wird gespeichert
        static bool merken;

        public static void Lade(float standardSichtfeld, bool ausSpeicher)
        {
            merken = ausSpeicher;
            maus = Hol("maus", 1);
            zielmaus = Hol("zielmaus", 1);
            sichtfeld = Hol("sichtfeld", standardSichtfeld);
            laut = Hol("laut", .8f);
            kopfbewegung = Hol("kopfbewegung", 1);
            umgekehrt = Hol("umgekehrt", 0) > .5f;
            grafik = Mathf.RoundToInt(Hol("grafik", 2));
        }
        static float Hol(string k, float standard) => merken ? PlayerPrefs.GetFloat("kampf-" + k, standard) : standard;

        public static void Sichere()
        {
            if (!merken) return;
            PlayerPrefs.SetFloat("kampf-maus", maus);
            PlayerPrefs.SetFloat("kampf-zielmaus", zielmaus);
            PlayerPrefs.SetFloat("kampf-sichtfeld", sichtfeld);
            PlayerPrefs.SetFloat("kampf-laut", laut);
            PlayerPrefs.SetFloat("kampf-kopfbewegung", kopfbewegung);
            PlayerPrefs.SetFloat("kampf-umgekehrt", umgekehrt ? 1 : 0);
            PlayerPrefs.SetFloat("kampf-grafik", grafik);
            PlayerPrefs.Save();
        }
    }
}
