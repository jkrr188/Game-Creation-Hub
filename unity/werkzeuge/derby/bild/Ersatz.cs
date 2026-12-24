// Platzhalter für alles, was nur in Unity geht: HDRP-Licht, Decals, Partikel, Rauch-Shader, Zuschauer
using System;
using System.Collections.Generic;
using UnityEngine;
public class Zuschauer : MonoBehaviour
{
    public enum Haltung { Haengend, Verschraenkt, Taschen, Huefte, Gelaender, Klatschen, Sitzen, Posten }
    public struct Koerper { } public struct Person { public Vector3 ort; public float yaw, groesse; public int koerper; public Haltung haltung; }
    public Material stoff; public Koerper[] koerper; public Person[] leute { set => Los.leute.AddRange(value); }
}
public static class MotocrossZuschauer { public static Color32[] Bild(int g) => null; public static Zuschauer.Koerper[] Koerper(Func<Mesh, Mesh> l) => null; }
public static class Requisiten
{
    public static Mesh Rauch(string name, int n, float g0, float g1, float hoch, float drift, float dauer, float dichte, int saat, float streu = .3f) => new() { name = name };
    public static Mesh Feuer(string name, int n, float w, float h, float streu, int saat) => new() { name = name };
}
namespace UnityEngine { public enum TextureFormat { RGB24 } }
namespace Derby
{
    public static class DerbyEffekte { public static void Brand(Wagenbild w, Vector3 motor, float g) { } }
    public static class DerbyDecal { public static void Auf(Transform e, string stoff, Vector3 p, float yaw, Vector2 g, Rect bild, float deckung) => Los.Aufkleber(p, yaw, g, bild, deckung); }
    public static class DerbyLicht
    {
        public static readonly Vector3 SONNE = new(12.5f, 142, 0);
        public static void Stimmungsvoll(Transform welt) { }
        public static void Punkt(GameObject o, Color farbe, float candela, float weit) { }
        public static void Flut(Transform e, Vector3 ort, Vector3 ziel, bool schatten) => Los.flut.Add((ort, ziel));
    }
}
