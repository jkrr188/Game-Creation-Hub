using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    public enum Ton
    {
        Klick, Fehler, Waehlen, Ware, Erschliessen, Bauen, Fest, Burg, Wunder, Hafen, Ritter, Marsch, WuerfelRollen, WuerfelLiegt, Treffer, Block, Fallen, HoloAuf, HoloZu,
        Horn, Grollen, Bruellen, Feuer, Fluegel, Donner, Tausch, ZugEnde, Glocke, Auftrag, Sieg
    }

    /// <summary>Alle Klänge: einzelne Töne, Wetter-Bett, Kaminfeuer und ruhige Musik.</summary>
    public sealed class Klang : MonoBehaviour
    {
        public static Klang Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>Spielt einen Ton. ort = Weltposition für die Richtung, null = überall gleich.</summary>
        public static void Spiel(Ton t, float laut = 1f, Vector3? ort = null) { }
        /// <summary>Blendet das Wetter-Bett um.</summary>
        public static void Wetterbett(Wetter w) { }
        /// <summary>0 = still, 1 = Tischmusik, 2 = Kampf.</summary>
        public static void Musik(int stimmung) { }
        public static float LautMusik { get; set; } = 0.5f;
        public static float LautTon { get; set; } = 0.9f;
    }
}
