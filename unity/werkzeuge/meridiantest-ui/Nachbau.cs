// Winziger Nachbau von UnityEngine und UI Toolkit: gerade so viel, dass Oberflaeche*.cs läuft und der Elementbaum als HTML herauskommt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

#if !LAUF // meridiantest-lauf bringt seinen eigenen, bewegten Nachbau mit (Motor.cs)
namespace UnityEngine
{
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class SerializeField : Attribute { }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; } public static Color white => new Color(1, 1, 1); public static Color clear => new Color(0, 0, 0, 0); }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y); }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z = 0) { this.x = x; this.y = y; this.z = z; } }
    public struct Vector2Int { public Vector2Int(int x, int y) { } }
    public static class Mathf
    {
        public static float Max(float a, float b) => Math.Max(a, b); public static int Max(int a, int b) => Math.Max(a, b); public static float Min(float a, float b) => Math.Min(a, b); public static int Min(int a, int b) => Math.Min(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static int RoundToInt(float v) => (int)Math.Round(v); public static float Abs(float v) => Math.Abs(v); public static float Repeat(float t, float l) => Clamp(t - (float)Math.Floor(t / l) * l, 0f, l); public static float Sign(float f) => f >= 0f ? 1f : -1f;
    }
    public class Object { public static T FindAnyObjectByType<T>() where T : class => null; }
    public class Component : Object { public GameObject gameObject = new GameObject(); public T GetComponent<T>() where T : class => null; }
    public class MonoBehaviour : Component { }
    public class GameObject : Object { public GameObject(string n = "") { } public T AddComponent<T>() where T : new() => new T(); }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : new() => new T(); }
    public class Texture2D : Object { public string name; }
    public static class Resources { public static string Ordner; public static HashSet<string> Fehlt = new HashSet<string>(); public static T Load<T>(string p) where T : class { if (typeof(T) != typeof(Texture2D)) return null; if (!System.IO.File.Exists(Ordner + "/" + p + ".png")) Fehlt.Add(p); return (T)(object)new Texture2D { name = p.Substring(p.IndexOf('/') + 1) }; } }
    public static class Time { public static float unscaledTime, unscaledDeltaTime = 0.02f, deltaTime = 0.02f; }
    public static class Screen { public static int width = 1920, height = 1080; }
    public enum KeyCode { None, Escape, Space, Return, KeypadEnter, Backspace, M, C, Z, LeftArrow, RightArrow, Alpha1 = 49, Keypad1 = 257 }
    public static class Input { public static KeyCode Taste; public static Vector3 mousePosition; public static bool GetKeyDown(KeyCode k) => Taste == k; }
    public static class PlayerPrefs { public static float GetFloat(string k, float v) => v; public static void SetFloat(string k, float v) { } public static void Save() { } }
    public class Camera { public Func<Vector3, Vector3> Bild; public Vector3 WorldToViewportPoint(Vector3 p) => Bild(p); }
}
namespace UnityEngine.EventSystems { public class EventSystem { } public class StandaloneInputModule { } }
#endif

namespace UnityEngine.UIElements
{
    public enum PickingMode { Position, Ignore } public enum UsageHints { None, DynamicTransform } public enum TrickleDown { NoTrickleDown, TrickleDown } public enum ScrollViewMode { Vertical } public enum ScrollerVisibility { Auto, Hidden } public enum PanelScaleMode { ScaleWithScreenSize } public enum PanelScreenMatchMode { MatchWidthOrHeight } public enum LengthUnit { Pixel, Percent }
    public struct Length { public float value; public bool prozent; public static Length Percent(float v) => new Length { value = v, prozent = true }; public static implicit operator Length(float v) => new Length { value = v }; public override string ToString() => value.ToString("0.###", CultureInfo.InvariantCulture) + (prozent ? "%" : "px"); }
    public struct StyleLength { public string css; public static implicit operator StyleLength(Length l) => new StyleLength { css = l.ToString() }; public static implicit operator StyleLength(float l) => new StyleLength { css = ((Length)l).ToString() }; }
    public struct StyleColor { public string css; public static implicit operator StyleColor(Color c) => new StyleColor { css = string.Format(CultureInfo.InvariantCulture, "rgba({0:0},{1:0},{2:0},{3:0.##})", c.r * 255, c.g * 255, c.b * 255, c.a) }; }
    public struct StyleFloat { public string css; public static implicit operator StyleFloat(float f) => new StyleFloat { css = f.ToString("0.###", CultureInfo.InvariantCulture) }; }
    public struct StyleBackground { public string css; public StyleBackground(Texture2D t) { css = t == null ? "none" : "url('" + t.name + ".png')"; } }
    public struct Translate { public string css; public Translate(float x, float y, float z) { css = ((Length)x) + " " + ((Length)y); } } public struct StyleTranslate { public string css; public static implicit operator StyleTranslate(Translate t) => new StyleTranslate { css = t.css }; }
    public struct Scale { public string css; public Scale(Vector3 v) { css = v.x.ToString(CultureInfo.InvariantCulture) + " " + v.y.ToString(CultureInfo.InvariantCulture); } } public struct StyleScale { public string css; public static implicit operator StyleScale(Scale t) => new StyleScale { css = t.css }; }
    public class Stil
    {
        public readonly SortedDictionary<string, string> werte = new SortedDictionary<string, string>();
        public StyleBackground backgroundImage { set => werte["background-image"] = value.css; } public StyleColor unityBackgroundImageTintColor { set => werte["--tint"] = value.css; }
        public StyleLength width { set => werte["width"] = value.css; } public StyleLength height { set => werte["height"] = value.css; } public StyleLength left { set => werte["left"] = value.css; } public StyleLength top { set => werte["top"] = value.css; }
        public StyleColor color { set => werte["color"] = value.css; } public StyleColor backgroundColor { set => werte["background-color"] = value.css; } public StyleFloat opacity { set => werte["opacity"] = value.css; }
        public StyleTranslate translate { set => werte["translate"] = value.css; } public StyleScale scale { set => werte["scale"] = value.css; }
    }
    public class Gemessen { public float width = float.NaN, height = float.NaN; }
    public interface IPanel { VisualElement visualTree { get; } VisualElement Pick(Vector2 p); }
    public class EventBase { public int pointerId; public Vector3 localPosition, delta; public void StopImmediatePropagation() { } }
    public class ClickEvent : EventBase { } public class PointerDownEvent : EventBase { } public class PointerUpEvent : EventBase { } public class PointerMoveEvent : EventBase { } public class PointerEnterEvent : EventBase { } public class PointerLeaveEvent : EventBase { } public class PointerCaptureOutEvent : EventBase { } public class WheelEvent : EventBase { }
    public class ChangeEvent<T> { public T newValue; }
    public interface IVisualElementScheduledItem { IVisualElementScheduledItem StartingIn(long ms); void ExecuteLater(long ms); void Pause(); }
    public class Plan : IVisualElementScheduledItem
    {
        public static readonly List<Plan> alle = new List<Plan>(); public Action a; public float wann; public bool aus;
        public IVisualElementScheduledItem Execute(Action x) { var p = new Plan { a = x, wann = Time.unscaledTime }; alle.Add(p); return p; }
        public IVisualElementScheduledItem StartingIn(long ms) { wann = Time.unscaledTime + ms / 1000f; return this; } public void ExecuteLater(long ms) { wann = Time.unscaledTime + ms / 1000f; aus = false; } public void Pause() { aus = true; }
        public static void Schritt() { foreach (Plan p in alle.ToArray()) if (p.wann <= Time.unscaledTime) { alle.Remove(p); if (!p.aus) p.a(); } }
    }
    public class VisualElement
    {
        public readonly List<VisualElement> kinder = new List<VisualElement>(); readonly List<string> klassen = new List<string>(); readonly List<(Type, Delegate)> hoerer = new List<(Type, Delegate)>();
        public VisualElement parent; public Stil style = new Stil(); public Gemessen resolvedStyle = new Gemessen(); public PickingMode pickingMode; public UsageHints usageHints; public bool focusable; public Plan schedule = new Plan(); public IPanel panel => null; public int childCount => kinder.Count;
        public virtual void Add(VisualElement v) { v.RemoveFromHierarchy(); v.parent = this; kinder.Add(v); } public void Insert(int i, VisualElement v) { v.RemoveFromHierarchy(); v.parent = this; kinder.Insert(i, v); } public virtual void Clear() { foreach (var k in kinder) k.parent = null; kinder.Clear(); }
        public void RemoveFromHierarchy() { parent?.kinder.Remove(this); parent = null; } public void BringToFront() { var p = parent; if (p == null) return; p.kinder.Remove(this); p.kinder.Add(this); }
        public void AddToClassList(string k) { if (!klassen.Contains(k)) klassen.Add(k); } public void RemoveFromClassList(string k) => klassen.Remove(k); public void EnableInClassList(string k, bool an) { if (an) AddToClassList(k); else RemoveFromClassList(k); } public bool ClassListContains(string k) => klassen.Contains(k); public void ClearClassList() => klassen.Clear();
        public void RegisterCallback<T>(Action<T> a, TrickleDown t = TrickleDown.NoTrickleDown) => hoerer.Add((typeof(T), a));
        public void CapturePointer(int i) { } public void ReleasePointer(int i) { } public bool HasPointerCapture(int i) => true;
        public T Q<T>(string name = null, string className = null) where T : VisualElement => Alle().OfType<T>().FirstOrDefault(v => v != this && (className == null || v.ClassListContains(className))); public VisualElement Q(string name = null, string className = null) => Q<VisualElement>(name, className);
        public IEnumerable<VisualElement> Alle() { yield return this; foreach (var k in kinder) foreach (var x in k.Alle()) yield return x; }
        public void Sende<T>(T e) { foreach (var (t, d) in hoerer.ToArray()) if (t == typeof(T)) ((Action<T>)d)(e); }
        protected virtual string Text => null;
        public void Schreibe(StringBuilder b)
        {
            b.Append("<div class=\"ve ").Append(string.Join(" ", klassen)).Append(Text != null ? " label" : "").Append("\" style=\"").Append(string.Join(";", style.werte.Select(w => w.Key + ":" + w.Value))).Append("\">");
            if (Text != null) b.Append("<span>").Append(Text.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\n", "<br>")).Append("</span>");
            foreach (var k in kinder) k.Schreibe(b);
            b.Append("</div>\n");
        }
    }
    public class Label : VisualElement { public string text; public Label(string t) { text = t; } protected override string Text => text ?? ""; }
    public class Button : VisualElement { readonly Action a; public Button(Action a) { this.a = a; } public void Druecke() => a(); }
    public class TextField : VisualElement { readonly Label l = new Label(""); public int maxLength; public TextField() { l.AddToClassList("unity-base-field__input"); Add(l); } public string value { get => l.text; set => l.text = value; } public void RegisterValueChangedCallback(Action<ChangeEvent<string>> a) { } }
    public class Scroller : VisualElement { public float value; }
    public class ScrollView : VisualElement { public ScrollView(ScrollViewMode m) { style.werte["overflow"] = "hidden"; } public ScrollerVisibility horizontalScrollerVisibility; public Scroller verticalScroller = new Scroller(); }
    public class ThemeStyleSheet { }
    public class PanelSettings : ScriptableObject { public ThemeStyleSheet themeStyleSheet; public PanelScaleMode scaleMode; public Vector2Int referenceResolution; public PanelScreenMatchMode screenMatchMode; public float match; }
    public class UIDocument
#if LAUF
        : MonoBehaviour
#endif
    { public PanelSettings panelSettings; public VisualElement rootVisualElement = new VisualElement(); }
    public static class RuntimePanelUtils { public static float Mass = 1f; public static Vector2 ScreenToPanel(IPanel p, Vector2 v) => new Vector2(v.x / Mass, v.y / Mass); }
}

#if !LAUF
namespace Spiele.Meridian
{
    public static class Klang { public static void Spiel(Ton t, float laut = 1f, UnityEngine.Vector3? ort = null) { } public static float LautMusik = 0.6f, LautTon = 0.8f; }
}
#endif
