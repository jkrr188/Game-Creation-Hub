using UnityEngine;
public static class MotocrossTest { public static void Los() { foreach (var z in Fahrtest.Lauf(new MotorradWerte()).Split('\n')) Debug.Log("STRASSE " + z); } }
