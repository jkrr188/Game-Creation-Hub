using UnityEngine;

/// Ohne Fenster (-batchmode) zeichnet Unity von selbst kein Bild. Diese Komponente an der Kamera holt es am Ende jedes Bildes nach, wenn Gras, Zuschauer
/// und Erdklumpen (Graphics.RenderMeshInstanced) schon angemeldet sind. Zu jedem anderen Zeitpunkt fehlten sie auf den Bildern
[DefaultExecutionOrder(32000)]
public class Handbild : MonoBehaviour
{
    Camera kamera;
    void OnEnable() => kamera = GetComponent<Camera>();
    void LateUpdate() => kamera.Render();
}
