using UnityEngine;

/// Schiebt die Wolkenschatten langsam über die Strecke. Sie liegen als Schablone (Light Cookie) auf der Sonne und wiederholen sich, deshalb reicht es,
/// das Licht zu verschieben: Seine Richtung und die Schatten bleiben gleich. Kostet eine Zeile Rechnung je Bild
public class Wolkenzug : MonoBehaviour
{
    /// Meter je Sekunde quer und längs zur Sonne · Kantenlänge der Schablone in Metern
    public Vector2 tempo = new(6, 2);
    public float groesse = 1100;
    Vector3 anfang;

    void Awake() => anfang = transform.position;

    void Update()
    {
        float t = Time.timeSinceLevelLoad;
        transform.position = anfang + transform.right * Mathf.Repeat(tempo.x * t, groesse) + transform.up * Mathf.Repeat(tempo.y * t, groesse);
    }
}
