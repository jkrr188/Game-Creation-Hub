// Nachgestelltes Unity für die Ablauf-Prüfung (Ablaeufe.cs): gerade so viel, dass Motocross.cs, MotocrossPruefung.cs, Menue.cs, Anzeige.cs,
// Eingabe.cs und Bedienung.cs unverändert laufen. Es zeichnet nichts, zählt aber Bilder, Tasten, Szenen und gespeicherte Werte
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        public string name = "";
        public static implicit operator bool(Object o) => o is not null;
        public static void Destroy(Object o) { }
    }
    public class Component : Object
    {
        public Transform transform = new();
        public GameObject gameObject = new();
        public T[] GetComponentsInChildren<T>(bool alle = false) => Array.Empty<T>();
    }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour
    {
        public void StartCoroutine(IEnumerator ablauf) => Buehne.Ablauf(ablauf);
    }
    public class GameObject : Object
    {
        public SceneManagement.Scene scene;
        public static GameObject Find(string name) => name == "Hub Foto" && Basis.Hub.HubPruefung.FotoLaeuft ? new GameObject() : null;
        public T AddComponent<T>() where T : new() => new T();
    }
    public class Transform { public Vector3 position; }
    public class Material : Object { }
    public enum MotionVectorGenerationMode { Camera, Object, ForceNoMotion }
    public class Renderer : Component { public Material[] sharedMaterials = Array.Empty<Material>(); public MotionVectorGenerationMode motionVectorGenerationMode; }
    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer { }
    public class Camera : Behaviour { public RenderTexture targetTexture; public void Render() { } }
    public static class AudioListener { public static float volume = 1; }
    public static class Cursor { public static bool visible; }
    public static class Time { public static float deltaTime = 1 / 60f, unscaledDeltaTime = 1 / 60f, captureDeltaTime, time; }
    public static class QualitySettings { public static int vSyncCount; }
    public class WaitForSeconds { public readonly float sek; public WaitForSeconds(float s) => sek = s; }
    public class WaitForEndOfFrame { }

    public static class PlayerPrefs
    {
        public static readonly Dictionary<string, object> alle = new();
        static T Hol<T>(string k, T sonst) => alle.TryGetValue(k, out var v) && v is T t ? t : sonst;
        public static float GetFloat(string k, float sonst = 0) => Hol(k, sonst);
        public static int GetInt(string k, int sonst = 0) => Hol(k, sonst);
        public static string GetString(string k, string sonst = "") => Hol(k, sonst);
        public static void SetFloat(string k, float v) => alle[k] = v;
        public static void SetInt(string k, int v) => alle[k] = v;
        public static void SetString(string k, string v) => alle[k] = v;
        public static bool HasKey(string k) => alle.ContainsKey(k);
        public static void DeleteKey(string k) => alle.Remove(k);
        public static void Save() { }
    }

    public enum EventType { Layout, Repaint, MouseDown, MouseUp, MouseDrag, Used }
    public class Event
    {
        public static Event current = new();
        public EventType type;
        public int button;
        public Vector2 mousePosition;
        public void Use() => type = EventType.Used;
    }

    // Nur für die Programm-Probe: Bilder werden gezählt statt geschrieben
    public enum RenderTextureFormat { ARGB32 }
    public enum RenderTextureReadWrite { sRGB }
    public enum TextureFormat { RGB24, RGBA32 }
    public enum TextureWrapMode { Clamp }
    public enum FilterMode { Bilinear, Trilinear }
    public enum HideFlags { HideAndDontSave }
    public class RenderTexture : Object
    {
        public static RenderTexture active;
        public int width, height;
        public RenderTexture(int b, int h, int tiefe, RenderTextureFormat f, RenderTextureReadWrite r) { width = b; height = h; }
        public void Create() { }
    }
    public class Texture2D : Object
    {
        public static readonly Texture2D whiteTexture = new();
        public int width, height;
        public TextureWrapMode wrapMode;
        public FilterMode filterMode;
        public HideFlags hideFlags;
        public Color32[] farben;
        public Texture2D() { }
        public Texture2D(int b, int h, TextureFormat f, bool stufen) => (width, height) = (b, h);
        public void SetPixels32(Color32[] p) => farben = p;
        public void Apply(bool stufen, bool fest) { }
        public void ReadPixels(Rect r, int x, int y) { }
        public byte[] EncodeToPNG() => Array.Empty<byte>();
    }
    public static class ScreenCapture { public static void CaptureScreenshot(string datei) => Buehne.bilder.Add(System.IO.Path.GetFileName(datei)); }
    public struct FrameTiming { public double gpuFrameTime; }
    public static class FrameTimingManager { public static void CaptureFrameTimings() { } public static uint GetLatestTimings(uint n, FrameTiming[] t) => 0; }
    public static class SystemInfo { public static string graphicsDeviceName = "ohne"; }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { public string path; }
    public static class SceneManager { public static void LoadScene(string pfad) => Buehne.Lade(pfad); }
    public static class SceneUtility { public static int GetBuildIndexByScenePath(string pfad) => Buehne.fehlt.Contains(pfad) ? -1 : 1; }
}

namespace UnityEngine
{
    public static class Resources
    {
        public static T Load<T>(string name) where T : Object, new()
        {
            var o = new T { name = name };
            if (o is Texture2D t) (t.width, t.height) = name.StartsWith("Vorschau") ? (1920, 1080) : (512, 256);
            return o;
        }
    }
    public static class Screen { public static int width = 1920, height = 1080; }
}
namespace UnityEngine.InputSystem.Controls { }
namespace UnityEngine.InputSystem
{
    public enum Key { None, W, A, S, D, E, F, G, Q, R, N, C, P, X, T, B, F1, F2, F12, Escape, Enter, NumpadEnter, Space, Tab, CapsLock, LeftShift, RightShift, LeftCtrl, RightCtrl, LeftAlt, RightAlt, Backspace, UpArrow, DownArrow, LeftArrow, RightArrow }
    public class ButtonControl
    {
        readonly Func<bool> da;
        bool war, ist;
        public ButtonControl(Func<bool> da) => this.da = da;
        public void Bild() { war = ist; ist = da(); }
        public bool isPressed => ist;
        public bool wasPressedThisFrame => ist && !war;
        public float ReadValue() => ist ? 1 : 0;
        public string displayName;
        public Key keyCode;
    }
    public class InputDevice
    {
        readonly List<ButtonControl> alle = new();
        protected ButtonControl Taste(Func<bool> da) { var t = new ButtonControl(da); alle.Add(t); return t; }
        public void Bild() { foreach (var t in alle) t.Bild(); }
    }
    /// Ohne Maus: Bedienung nimmt dann den Ort aus dem Ereignis
    public class Mouse { public static Mouse current; public readonly Ort position = new(); public class Ort { public Vector2 wert; public Vector2 ReadValue() => wert; } }
    public class Keyboard : InputDevice
    {
        public static Keyboard current;
        public HashSet<Key> unten = new();
        public readonly List<ButtonControl> allKeys = new();
        ButtonControl K(Key k)
        {
            var t = Taste(() => unten.Contains(k));
            (t.keyCode, t.displayName) = (k, k.ToString().ToLowerInvariant());
            allKeys.Add(t);
            return t;
        }
        public ButtonControl this[Key k] => allKeys.Find(t => t.keyCode == k) ?? throw new ArgumentOutOfRangeException(nameof(k), k.ToString());
        public readonly ButtonControl wKey, aKey, sKey, dKey, eKey, fKey, gKey, qKey, rKey, nKey, cKey, pKey, xKey, f2Key, escapeKey, enterKey, numpadEnterKey, spaceKey, shiftKey, ctrlKey, backspaceKey,
            upArrowKey, downArrowKey, leftArrowKey, rightArrowKey, anyKey;
        public Keyboard()
        {
            wKey = K(Key.W); aKey = K(Key.A); sKey = K(Key.S); dKey = K(Key.D); eKey = K(Key.E); fKey = K(Key.F); gKey = K(Key.G); qKey = K(Key.Q); rKey = K(Key.R); nKey = K(Key.N); cKey = K(Key.C); pKey = K(Key.P); xKey = K(Key.X);
            f2Key = K(Key.F2); escapeKey = K(Key.Escape); enterKey = K(Key.Enter); numpadEnterKey = K(Key.NumpadEnter); spaceKey = K(Key.Space); shiftKey = K(Key.LeftShift); ctrlKey = K(Key.LeftCtrl); backspaceKey = K(Key.Backspace);
            upArrowKey = K(Key.UpArrow); downArrowKey = K(Key.DownArrow); leftArrowKey = K(Key.LeftArrow); rightArrowKey = K(Key.RightArrow);
            K(Key.T); K(Key.B);
            anyKey = Taste(() => unten.Count > 0);
        }
    }
    public class StickControl { public Vector2 wert; public Vector2 ReadUnprocessedValue() => wert; }
    public class TriggerControl { public float wert; public float ReadValue() => wert; }
    public class DpadControl { public ButtonControl up, down, left, right; }
    public class Gamepad : InputDevice
    {
        public static Gamepad current;
        public readonly StickControl leftStick = new(), rightStick = new();
        public readonly TriggerControl leftTrigger = new(), rightTrigger = new();
        public readonly ButtonControl buttonSouth, buttonNorth, buttonEast, buttonWest, startButton, selectButton, rightShoulder, leftShoulder;
        public readonly DpadControl dpad;
        public float motor;
        /// Gedrückte Knöpfe beim Namen, z. B. „south“, „rb“, „dpad.down“
        public HashSet<string> unten = new();
        public Gamepad()
        {
            ButtonControl K(string name) => Taste(() => unten.Contains(name));
            buttonSouth = K("south"); buttonNorth = K("north"); buttonEast = K("east"); buttonWest = K("west"); startButton = K("start"); selectButton = K("select"); rightShoulder = K("rb"); leftShoulder = K("lb");
            dpad = new() { up = K("dpad.up"), down = K("dpad.down"), left = K("dpad.left"), right = K("dpad.right") };
        }
        public void SetMotorSpeeds(float tief, float hoch) => motor = Math.Max(tief, hoch);
    }
    public class InputSettings { public enum BackgroundBehavior { IgnoreFocus } public BackgroundBehavior backgroundBehavior; }
    public static class InputSystem
    {
        public static readonly InputSettings settings = new();
        public static T AddDevice<T>() where T : InputDevice, new()
        {
            var g = new T();
            if (g is Keyboard k) Keyboard.current = k;
            if (g is Gamepad p) Gamepad.current = p;
            return g;
        }
        public static void QueueStateEvent(Keyboard k, LowLevel.KeyboardState s) => k.unten = new HashSet<Key>(s.tasten);
        public static void QueueStateEvent(Gamepad p, LowLevel.GamepadState s) { p.rightTrigger.wert = s.rightTrigger; p.leftStick.wert = s.leftStick; }
    }
}
namespace UnityEngine.InputSystem.LowLevel
{
    public struct KeyboardState { public Key[] tasten; public KeyboardState(params Key[] t) => tasten = t; }
    public struct GamepadState { public float rightTrigger; public Vector2 leftStick; }
}

namespace Basis.Hub
{
    public static class HubPruefung { public static bool Aktiv, FotoLaeuft; }
    public static class HubWerte
    {
        public static readonly Dictionary<string, float> werte = new();
        public static event Action Geaendert;
        public static float Zahl(string key, float sonst) => werte.TryGetValue(key, out float v) ? v : sonst;
        public static void Setze(string key, float v) { werte[key] = v; Geaendert?.Invoke(); }
        /// Wer nach einem Szenenwechsel noch zuhört, wurde nicht abgemeldet
        public static int Hoerer => Geaendert?.GetInvocationList().Length ?? 0;
    }
}
