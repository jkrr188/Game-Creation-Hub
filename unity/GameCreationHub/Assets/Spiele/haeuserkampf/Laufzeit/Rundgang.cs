using UnityEngine;

/// -laufprobe läuft von selbst je 1,5 s vor, zurück, rechts und links, schreibt „LAUFPROBE …“ ins Log und beendet sich.
/// Einfache Kamera zum Herumlaufen: WASD, Maus, Umschalt = rennen, Leertaste = springen, F1 = Bildrate, Esc = Maus frei / beenden
[RequireComponent(typeof(CharacterController))]
public class Rundgang : MonoBehaviour
{
    public Transform kopf; public float tempo = 3.2f, rennen = 6.2f, maus = 2.0f;
    CharacterController k; float neig, fall, ms = 16, probe = -1; bool zeigen; Vector3 anfang;
    void Start() { k = GetComponent<CharacterController>(); k.minMoveDistance = 0; /* sonst bleibt man bei sehr hoher Bildrate stehen */ if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-laufprobe") > 0) { probe = 0; anfang = transform.position; Debug.Log("LAUFPROBE Start " + anfang); } else if (!Application.isBatchMode && !Fotograf.Aktiv) Maus(true); }
    static void Maus(bool fest) { Cursor.lockState = fest ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !fest; }
    void Update()
    {
        if (Fotograf.Aktiv) return; ms = Mathf.Lerp(ms, Time.unscaledDeltaTime * 1000, .05f);
        if (Input.GetKeyDown(KeyCode.F1)) zeigen = !zeigen; if (Input.GetKeyDown(KeyCode.Escape)) { if (Cursor.lockState == CursorLockMode.Locked) Maus(false); else Application.Quit(); } if (Input.GetMouseButtonDown(0)) Maus(true);
        if (Cursor.lockState == CursorLockMode.Locked) { transform.Rotate(0, Input.GetAxisRaw("Mouse X") * maus, 0); neig = Mathf.Clamp(neig - Input.GetAxisRaw("Mouse Y") * maus, -88, 88); kopf.localRotation = Quaternion.Euler(neig, 0, 0); }
        var w = Vector3.ClampMagnitude(transform.right * Input.GetAxisRaw("Horizontal") + transform.forward * Input.GetAxisRaw("Vertical"), 1) * (Input.GetKey(KeyCode.LeftShift) ? rennen : tempo);
        if (probe >= 0)
        {
            int alt = (int)(probe / 1.5f); probe += Time.deltaTime; int nun = (int)(probe / 1.5f); w = (alt switch { 0 => transform.forward, 1 => -transform.forward, 2 => transform.right, _ => -transform.right }) * tempo;
            if (nun != alt) { Debug.Log($"LAUFPROBE {new[] { "vor", "zurück", "rechts", "links" }[alt]}: {transform.position - anfang}, am Boden {k.isGrounded}"); anfang = transform.position; if (nun > 3) { probe = -1; Application.Quit(); } }
        }
        fall = k.isGrounded ? (Input.GetKeyDown(KeyCode.Space) ? 4.6f : -1) : fall - 9.81f * Time.deltaTime; k.Move((w + Vector3.up * fall) * Time.deltaTime);
    }
    void OnGUI() { if (zeigen) GUI.Label(new Rect(12, 10, 400, 30), $"{1000 / ms:0} Bilder/s   {ms:0.0} ms"); }
}
